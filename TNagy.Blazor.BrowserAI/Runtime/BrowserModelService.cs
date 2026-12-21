using Microsoft.JSInterop;
using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Providers;

namespace TNagy.Blazor.BrowserAI.Runtime;

/// <summary>What the browser is and how much memory it may use for models.</summary>
/// <param name="Browser">The browser's identity, or null when the page could not report it.</param>
/// <param name="Memory">The memory the browser reports, or null when the page could not report it.</param>
/// <param name="MemoryBudgetMb">The memory one model may use, in MB, or null when the device memory is unknown.</param>
public sealed record BrowserEnvironment(BrowserIdentity? Browser, MemoryProbe? Memory, double? MemoryBudgetMb);

/// <summary>Lists the runtimes and models, and loads them: one model at a time, or several side by side in their own slots.</summary>
public interface IBrowserModelService
{
    /// <summary>
    /// The model that <see cref="LoadAsync"/> loaded last, or null when none is loaded. Models loaded with
    /// <see cref="LoadAlongsideAsync"/> are not current; they are in <see cref="Loaded"/>.
    /// </summary>
    IBrowserModelInstance? Current { get; }

    /// <summary>Every model that is loaded now, in the order they were loaded.</summary>
    IReadOnlyList<IBrowserModelInstance> Loaded { get; }

    /// <summary>Raised when the current model changes, including when it is unloaded.</summary>
    event EventHandler? CurrentChanged;

    /// <summary>The OpenAI-compatible endpoints the visitor added.</summary>
    IOpenAiEndpoints Endpoints { get; }

    /// <summary>The runtimes this browser can use, and whether each can run here.</summary>
    Task<IReadOnlyList<BrowserRuntimeStatus>> GetRuntimesAsync(CancellationToken ct = default);

    /// <summary>The combined list: the catalog's browser models, then the models of each OpenAI-compatible endpoint.</summary>
    Task<IReadOnlyList<BrowserModelListing>> GetModelsAsync(CancellationToken ct = default);

    /// <summary>The browser's identity and the memory it may use for models.</summary>
    Task<BrowserEnvironment> GetEnvironmentAsync(CancellationToken ct = default);

    /// <summary>
    /// Loads a listed model as the current one. Every model loaded before is unloaded first, so one model is loaded at a time.
    /// Throws <see cref="BrowserModelUnavailableException"/> when the model cannot run.
    /// </summary>
    Task<IBrowserModelInstance> LoadAsync(string modelId, IProgress<BrowserModelLoadProgress>? progress = null, CancellationToken ct = default);

    /// <summary>
    /// Loads a listed model into a slot of its own, and keeps the models already loaded. The new model is not the current one.
    /// The models loaded together must fit the browser's memory budget together, when the device memory is known. Throws
    /// <see cref="BrowserModelUnavailableException"/> when the model cannot run or does not fit with the others.
    /// </summary>
    Task<IBrowserModelInstance> LoadAlongsideAsync(string modelId, IProgress<BrowserModelLoadProgress>? progress = null, CancellationToken ct = default);

    /// <summary>Unloads every loaded model and frees its memory.</summary>
    Task UnloadAsync(CancellationToken ct = default);

    /// <summary>Unloads one loaded model and frees its memory. Other models stay loaded.</summary>
    Task UnloadAsync(IBrowserModelInstance instance, CancellationToken ct = default);
}

public sealed class BrowserModelService(
    IBrowserAiRuntime runtime,
    IEnumerable<IBrowserRuntimeProvider> providers,
    BrowserModelOptions options,
    IOpenAiEndpoints endpoints,
    HttpClient http) : IBrowserModelService, IAsyncDisposable
{
    private const string SlotPrefix = "browser-model-";
    private readonly IReadOnlyList<IBrowserRuntimeProvider> _providers = providers.ToList();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<LoadedModel> _loaded = [];
    private IBrowserModelInstance? _current;
    private int _slotCount;

    /// <summary>A loaded model and the browser slot it runs in. An endpoint model has no slot.</summary>
    private sealed record LoadedModel(IBrowserModelInstance Instance, string? Slot);

    public IBrowserModelInstance? Current => _current;

    public IReadOnlyList<IBrowserModelInstance> Loaded => _loaded.Select(entry => entry.Instance).ToList();

    public event EventHandler? CurrentChanged;

    public IOpenAiEndpoints Endpoints => endpoints;

    public async Task<IReadOnlyList<BrowserRuntimeStatus>> GetRuntimesAsync(CancellationToken ct = default)
    {
        var (probe, probeError) = await ProbeOrErrorAsync(ct);
        return RuntimeStatuses(probe, probeError).ToList();
    }

    public async Task<IReadOnlyList<BrowserModelListing>> GetModelsAsync(CancellationToken ct = default)
    {
        var (probe, probeError) = await ProbeOrErrorAsync(ct);
        var statuses = RuntimeStatuses(probe, probeError)
            .GroupBy(status => status.RuntimeId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        // Without a probe the memory is unknown, and the runtime is already unavailable, so no memory check is made.
        var browserModels = options.Models
            .Select(model => new BrowserModelListing(
                model,
                statuses.TryGetValue(model.Runtime, out var status) ? status : MissingRuntime(model.Runtime),
                probe is null ? null : BrowserMemoryPolicy.Check(model, probe.Memory, options)));

        return browserModels.Concat(EndpointListings()).ToList();
    }

    public async Task<BrowserEnvironment> GetEnvironmentAsync(CancellationToken ct = default)
    {
        var (probe, _) = await ProbeOrErrorAsync(ct);
        return probe is null
            ? new BrowserEnvironment(null, null, null)
            : new BrowserEnvironment(probe.Browser, probe.Memory, BrowserMemoryPolicy.BudgetMb(probe.Memory, options));
    }

    public async Task<IBrowserModelInstance> LoadAsync(string modelId, IProgress<BrowserModelLoadProgress>? progress = null, CancellationToken ct = default)
    {
        var listing = await ListingOfAsync(modelId, ct);

        await _gate.WaitAsync(ct);
        try
        {
            RequireRunnable(listing);
            await UnloadAllCoreAsync();
            var instance = await LoadListingCoreAsync(listing, progress, ct);
            _current = instance;
            CurrentChanged?.Invoke(this, EventArgs.Empty);
            return instance;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IBrowserModelInstance> LoadAlongsideAsync(string modelId, IProgress<BrowserModelLoadProgress>? progress = null, CancellationToken ct = default)
    {
        var listing = await ListingOfAsync(modelId, ct);

        await _gate.WaitAsync(ct);
        try
        {
            RequireRunnable(listing);
            await RequireSharedBudgetAsync(listing.Model, ct);
            return await LoadListingCoreAsync(listing, progress, ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UnloadAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (await UnloadAllCoreAsync())
            {
                CurrentChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UnloadAsync(IBrowserModelInstance instance, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(instance);
        await _gate.WaitAsync(ct);
        try
        {
            var index = _loaded.FindIndex(entry => ReferenceEquals(entry.Instance, instance));
            if (index < 0)
            {
                return;
            }

            var entry = _loaded[index];
            _loaded.RemoveAt(index);
            if (entry.Slot is not null)
            {
                await runtime.UnloadAsync(entry.Slot);
            }

            if (ReferenceEquals(_current, instance))
            {
                _current = null;
                CurrentChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await UnloadAsync();
        }
        catch (Exception exception) when (exception is BrowserModelException or JSDisconnectedException)
        {
            // The page or the circuit is gone, so the browser has already released the models.
        }

        _gate.Dispose();
    }

    private async Task<BrowserModelListing> ListingOfAsync(string modelId, CancellationToken ct) =>
        (await GetModelsAsync(ct)).FirstOrDefault(candidate => candidate.Model.Id == modelId)
            ?? throw new ArgumentException($"No model with the id {modelId} is listed.", nameof(modelId));

    private static void RequireRunnable(BrowserModelListing listing)
    {
        if (!listing.IsRunnable)
        {
            throw new BrowserModelUnavailableException(listing.Reason);
        }
    }

    private async Task<IBrowserModelInstance> LoadListingCoreAsync(BrowserModelListing listing, IProgress<BrowserModelLoadProgress>? progress, CancellationToken ct) =>
        listing.Model.Runtime == OpenAiRuntimes.Id
            ? AddEndpointModel(listing, progress)
            : await LoadBrowserModelCoreAsync(listing.Model, progress, ct);

    private async Task<IBrowserModelInstance> LoadBrowserModelCoreAsync(BrowserModelDescriptor model, IProgress<BrowserModelLoadProgress>? progress, CancellationToken ct)
    {
        var probe = await runtime.ProbeAsync(ct);
        var provider = _providers.FirstOrDefault(candidate => candidate.RuntimeId == model.Runtime)
            ?? throw new BrowserModelUnavailableException($"No runtime provider is registered for {model.Runtime}.");
        var status = Configured(provider.GetStatus(probe));
        if (!status.IsRunnable)
        {
            throw new BrowserModelUnavailableException(status.Reason);
        }

        var fit = BrowserMemoryPolicy.Check(model, probe.Memory, options);
        if (!fit.Fits)
        {
            throw new BrowserModelUnavailableException(fit.Reason);
        }

        var slot = SlotPrefix + (++_slotCount).ToString(System.Globalization.CultureInfo.InvariantCulture);
        progress?.Report(new BrowserModelLoadProgress(0, $"Loading {model.Name}"));

        BrowserRuntimeFacts facts;
        try
        {
            facts = await runtime.BootAsync(model.Runtime, model.Id, slot, progress, ct);
        }
        catch (OperationCanceledException)
        {
            // The browser keeps loading after the wait is cancelled. Unloading the slot makes the browser drop that load.
            await TryUnloadSlotAsync(slot);
            throw;
        }

        var instance = new BrowserModelInstance(model, BrowserModelCapabilities.Resolve(model, facts), runtime, slot);
        _loaded.Add(new LoadedModel(instance, slot));
        return instance;
    }

    /// <summary>
    /// Models loaded together share the browser's memory budget. A model that declares no memory counts as nothing, and
    /// the check is skipped when the device memory is unknown, as it is for one model.
    /// </summary>
    private async Task RequireSharedBudgetAsync(BrowserModelDescriptor model, CancellationToken ct)
    {
        if (model.Runtime == OpenAiRuntimes.Id || model.MemoryMb is not double need)
        {
            return;
        }

        var probe = await runtime.ProbeAsync(ct);
        if (BrowserMemoryPolicy.BudgetMb(probe.Memory, options) is not double budget)
        {
            return;
        }

        var together = need + _loaded.Sum(entry => entry.Instance.Model.MemoryMb ?? 0);
        if (together > budget)
        {
            throw new BrowserModelUnavailableException(
                $"With the models already loaded, {model.Name} would need {together:N0} MB, and the browser may use {budget:N0} MB for models.");
        }
    }

    private async Task TryUnloadSlotAsync(string slot)
    {
        try
        {
            await runtime.UnloadAsync(slot);
        }
        catch (Exception exception) when (exception is BrowserModelException or JSDisconnectedException)
        {
            // The page is gone or the browser cannot unload; either way the load cannot finish into this service.
        }
    }

    // The probe can fail when the page or the browser is not ready. That is a state of the runtimes, not an error of the caller,
    // so the failure is returned with the probe as null, and every runtime is then listed as unavailable with the reason.
    private async Task<(BrowserProbeResult? Probe, string? Error)> ProbeOrErrorAsync(CancellationToken ct)
    {
        try
        {
            return (await runtime.ProbeAsync(ct), null);
        }
        catch (Exception exception) when (exception is BrowserModelException or JSDisconnectedException)
        {
            return (null, exception.Message);
        }
    }

    private IEnumerable<BrowserRuntimeStatus> RuntimeStatuses(BrowserProbeResult? probe, string? probeError) =>
        _providers.Select(provider => Configured(probe is null
            ? new BrowserRuntimeStatus(provider.RuntimeId, provider.Name, BrowserRuntimeState.Unavailable, "The browser could not be checked: " + probeError)
            : provider.GetStatus(probe)));

    // An endpoint model needs no browser load, so it takes no slot.
    private IBrowserModelInstance AddEndpointModel(BrowserModelListing listing, IProgress<BrowserModelLoadProgress>? progress)
    {
        var endpointId = listing.Runtime.RuntimeId["openai:".Length..];
        var state = endpoints.Endpoints.First(candidate => candidate.Endpoint.Id == endpointId);
        var modelId = listing.Model.Name;

        progress?.Report(new BrowserModelLoadProgress(1, $"Using {modelId} on {state.Endpoint.Name}"));

        var facts = new BrowserRuntimeFacts(Vision: null, Audio: null, ContextWindowTokens: null, Device: "remote endpoint");
        var instance = new OpenAiModelInstance(
            listing.Model,
            BrowserModelCapabilities.Resolve(listing.Model, facts),
            http,
            state.Endpoint.BaseUrl,
            endpoints.ApiKeyOf(endpointId) ?? string.Empty,
            modelId);
        _loaded.Add(new LoadedModel(instance, null));
        return instance;
    }

    // A runtime the configuration turns off is listed as unavailable, whatever the browser can do. "openai" turns off every endpoint.
    private BrowserRuntimeStatus Configured(BrowserRuntimeStatus status)
    {
        if (IsConfiguredOn(status.RuntimeId))
        {
            return status;
        }

        return status with
        {
            State = BrowserRuntimeState.Unavailable,
            Reason = "Turned off in this app's configuration.",
        };
    }

    private bool IsConfiguredOn(string runtimeId)
    {
        if (options.RuntimeEnabled.TryGetValue(runtimeId, out var enabled))
        {
            return enabled;
        }

        if (runtimeId.StartsWith(OpenAiRuntimes.Id + ":", StringComparison.Ordinal)
            && options.RuntimeEnabled.TryGetValue(OpenAiRuntimes.Id, out var endpointsEnabled))
        {
            return endpointsEnabled;
        }

        return true;
    }

    private IEnumerable<BrowserModelListing> EndpointListings()
    {
        foreach (var state in endpoints.Endpoints)
        {
            var runtimeId = OpenAiRuntimes.Id + ":" + state.Endpoint.Id;
            var status = Configured(state.Error is null
                ? new BrowserRuntimeStatus(runtimeId, "OpenAI-compatible: " + state.Endpoint.Name, BrowserRuntimeState.Available, $"{state.ModelIds.Count} models listed from {state.Endpoint.BaseUrl}.")
                : new BrowserRuntimeStatus(runtimeId, "OpenAI-compatible: " + state.Endpoint.Name, BrowserRuntimeState.Unavailable, state.Error));

            foreach (var modelId in state.ModelIds)
            {
                var descriptor = new BrowserModelDescriptor(
                    Id: state.Endpoint.Id + "/" + modelId,
                    Name: modelId,
                    Runtime: OpenAiRuntimes.Id,
                    ParametersBillions: null,
                    Languages: [],
                    Vision: false,
                    Audio: false,
                    ContextWindowTokens: null,
                    NativeToolSupport: "Text protocol; the endpoint's own tool API is not used");
                yield return new BrowserModelListing(descriptor, status);
            }
        }
    }

    /// <summary>Unloads every loaded model. Returns true when the current model was among them.</summary>
    private async Task<bool> UnloadAllCoreAsync()
    {
        var wasCurrent = _current is not null;
        var entries = _loaded.ToList();
        _loaded.Clear();
        _current = null;
        foreach (var entry in entries)
        {
            if (entry.Slot is not null)
            {
                await runtime.UnloadAsync(entry.Slot);
            }
        }

        return wasCurrent;
    }

    private static BrowserRuntimeStatus MissingRuntime(string runtimeId) =>
        new(runtimeId, runtimeId, BrowserRuntimeState.Unavailable, "No runtime provider is registered for this runtime.");
}
