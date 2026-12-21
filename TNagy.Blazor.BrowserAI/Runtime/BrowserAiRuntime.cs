using Microsoft.JSInterop;
using TNagy.Blazor.BrowserAI.Models;

namespace TNagy.Blazor.BrowserAI.Runtime;

/// <summary>
/// Calls the library's ai-browser-models.js module. The module is imported on first use, so a page that never shows the
/// library never loads it. Every failure in the browser is reported as a <see cref="BrowserRuntimeException"/> with the reason.
/// Cancelling a call stops the wait, not the work in the browser; a cancelled boot is undone by the caller with UnloadAsync.
/// </summary>
/// <remarks>
/// Each JS call is wrapped in its own try/catch, which is what the Blazor analyzer (BL0016) checks for. The translation
/// itself is shared through <see cref="Translate"/>.
/// </remarks>
public sealed class BrowserAiRuntime(IJSRuntime js) : IBrowserAiRuntime
{
    private const string ModulePath = "./_content/TNagy.Blazor.BrowserAI/ai-browser-models.js";
    private readonly object _moduleLock = new();
    private Task<IJSObjectReference>? _module;

    public async Task<BrowserProbeResult> ProbeAsync(CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        try
        {
            return await module.InvokeAsync<BrowserProbeResult>("probe", ct, Array.Empty<object?>());
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            throw Translate("check the browser", exception);
        }
    }

    public async Task<BrowserRuntimeFacts> BootAsync(string runtimeId, string modelId, string slot, IProgress<BrowserModelLoadProgress>? progress, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        using var sink = DotNetObjectReference.Create(new ProgressSink(progress));
        try
        {
            return await module.InvokeAsync<BrowserRuntimeFacts>("boot", ct, new object?[] { runtimeId, modelId, sink, slot });
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            throw Translate($"load {modelId}", exception);
        }
    }

    public async Task<string> GenerateAsync(string slot, IReadOnlyList<PromptMessage> messages, GenerationOptions options, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        try
        {
            return await module.InvokeAsync<string>("generate", ct, new object?[] { slot, messages, options });
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            throw Translate("run the model", exception);
        }
    }

    public async Task InterruptAsync(string slot, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        try
        {
            await module.InvokeVoidAsync("interrupt", ct, new object?[] { slot });
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            throw Translate("interrupt the model", exception);
        }
    }

    public async Task UnloadAsync(string slot, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        try
        {
            await module.InvokeVoidAsync("unload", ct, new object?[] { slot });
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            throw Translate("unload the model", exception);
        }
    }

    public async ValueTask DisposeAsync()
    {
        var cached = CachedModule();
        if (cached is null)
        {
            return;
        }

        try
        {
            var module = await cached;
            await module.DisposeAsync();
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or BrowserModelException)
        {
            // The circuit or the page is already gone, so the module has nothing left to release.
        }
    }

    private async Task<IJSObjectReference> ModuleAsync(CancellationToken ct)
    {
        // Under the lock, so two first calls cannot both start an import.
        Task<IJSObjectReference> pending;
        lock (_moduleLock)
        {
            pending = _module ??= ImportAsync();
        }

        try
        {
            return await pending.WaitAsync(ct);
        }
        finally
        {
            // A failed import is not cached, so the next call tries again.
            if (pending.IsFaulted)
            {
                lock (_moduleLock)
                {
                    if (ReferenceEquals(_module, pending))
                    {
                        _module = null;
                    }
                }
            }
        }
    }

    private Task<IJSObjectReference>? CachedModule()
    {
        lock (_moduleLock)
        {
            return _module;
        }
    }

    private async Task<IJSObjectReference> ImportAsync()
    {
        try
        {
            return await js.InvokeAsync<IJSObjectReference>("import", ModulePath);
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            throw Translate("load the browser module", exception);
        }
    }

    // A closed page is reported as such, because the visitor cannot fix it by retrying the same action.
    private static BrowserRuntimeException Translate(string action, Exception exception) => exception switch
    {
        JSDisconnectedException => new BrowserRuntimeException($"The page closed before the browser could {action}.", exception),
        _ => new BrowserRuntimeException($"The browser could not {action}: {exception.Message}", exception),
    };

    /// <summary>Receives the load progress that the JavaScript side reports during a boot.</summary>
    private sealed class ProgressSink(IProgress<BrowserModelLoadProgress>? progress)
    {
        [JSInvokable]
        public void OnProgress(double fraction, string message) => progress?.Report(new BrowserModelLoadProgress(fraction, message));
    }
}
