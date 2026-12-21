using System.Net;
using System.Text;
using System.Text.Json;
using TNagy.Blazor.BrowserAI.Chat;
using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Providers;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Tests;

/// <summary>
/// A browser runtime that keeps a set of loaded slots. Each slot answers with its own name, so a test can tell which model
/// answered. Faults are injected per model id (<see cref="FailingModels"/>) and per slot (<see cref="FailingSlots"/>).
/// </summary>
internal sealed class FakeBrowserRuntime : IBrowserAiRuntime
{
    private readonly HashSet<string> _slots = [];

    /// <summary>The probe answer. Replace it to test another device.</summary>
    public BrowserProbeResult Probe { get; set; } = DefaultProbe();

    /// <summary>When true, every probe fails the way a closed page does.</summary>
    public bool ProbeFails { get; set; }

    /// <summary>Model ids whose boot leaves a partial load in the slot and then fails.</summary>
    public HashSet<string> FailingModels { get; } = [];

    /// <summary>Slots whose unload fails. The slot stays loaded.</summary>
    public HashSet<string> FailingSlots { get; } = [];

    public int Loaded => _slots.Count;

    public int MaxLoaded { get; private set; }

    public int Unloads { get; private set; }

    public int Boots { get; private set; }

    public static BrowserProbeResult DefaultProbe() =>
        new(new PromptApiProbe(true, "available", null), new WebGpuProbe(true, true, true), false, null, new MemoryProbe(8, 8));

    public Task<BrowserProbeResult> ProbeAsync(CancellationToken ct = default) =>
        ProbeFails
            ? throw new BrowserRuntimeException("The page closed before the browser could check the browser.")
            : Task.FromResult(Probe);

    public Task<BrowserRuntimeFacts> BootAsync(string runtimeId, string modelId, string slot, IProgress<BrowserModelLoadProgress>? progress, CancellationToken ct = default)
    {
        Boots++;
        _slots.Add(slot);
        MaxLoaded = Math.Max(MaxLoaded, _slots.Count);
        if (FailingModels.Contains(modelId))
        {
            throw new BrowserRuntimeException($"The browser could not load {modelId}.");
        }

        return Task.FromResult(new BrowserRuntimeFacts(null, null, null, "test device"));
    }

    public Task<string> GenerateAsync(string slot, IReadOnlyList<PromptMessage> messages, GenerationOptions options, CancellationToken ct = default) =>
        Task.FromResult("answer from " + slot);

    public Task InterruptAsync(string slot, CancellationToken ct = default) => Task.CompletedTask;

    public Task UnloadAsync(string slot, CancellationToken ct = default)
    {
        if (FailingSlots.Contains(slot))
        {
            throw new BrowserRuntimeException($"The browser could not unload {slot}.");
        }

        if (_slots.Remove(slot))
        {
            Unloads++;
        }

        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>Builds services over fakes, with the default catalog replaced by the given models.</summary>
internal static class TestServices
{
    public static BrowserModelService Create(
        IBrowserAiRuntime runtime,
        IOpenAiEndpoints? endpoints = null,
        Action<BrowserModelOptions>? configure = null,
        params BrowserModelDescriptor[] models) =>
        CreateWithHttp(runtime, endpoints, new HttpClient(), configure, models);

    /// <summary>Like <see cref="Create"/>, with the HTTP client the endpoint models use, so a test can answer their requests.</summary>
    public static BrowserModelService CreateWithHttp(
        IBrowserAiRuntime runtime,
        IOpenAiEndpoints? endpoints,
        HttpClient http,
        Action<BrowserModelOptions>? configure = null,
        params BrowserModelDescriptor[] models)
    {
        var options = new BrowserModelOptions();
        options.Models.Clear();
        options.Models.AddRange(models);
        configure?.Invoke(options);
        return new BrowserModelService(
            runtime,
            [new WebLlmRuntimeProvider(), new PromptApiRuntimeProvider(), new WebNnRuntimeProvider()],
            options,
            endpoints ?? new NoEndpoints(),
            http);
    }
}

/// <summary>An endpoint set that is always empty.</summary>
internal sealed class NoEndpoints : IOpenAiEndpoints
{
    public IReadOnlyList<OpenAiEndpointState> Endpoints => [];

    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    public Task<OpenAiEndpointState> AddAsync(string name, string baseUrl, string apiKey, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public Task RefreshAsync(CancellationToken ct = default) => Task.CompletedTask;

    public void Remove(string endpointId)
    {
    }

    public string? ApiKeyOf(string endpointId) => null;
}

/// <summary>A model that answers from a queue of replies, and records every prompt it was given.</summary>
internal sealed class ScriptedModel : IBrowserModelInstance
{
    private readonly Queue<string> _replies = new();

    public ScriptedModel(params string[] replies)
    {
        foreach (var reply in replies)
        {
            _replies.Enqueue(reply);
        }

        Model = TestModels.WebLlm("scripted", 100);
        Capabilities = BrowserModelCapabilities.Resolve(Model, new BrowserRuntimeFacts(null, null, null, "test device"));
    }

    public BrowserModelDescriptor Model { get; }

    public BrowserModelCapabilities Capabilities { get; }

    public List<IReadOnlyList<PromptMessage>> Prompts { get; } = [];

    public void Enqueue(string reply) => _replies.Enqueue(reply);

    public Task<string> GenerateAsync(IReadOnlyList<PromptMessage> messages, GenerationOptions options, CancellationToken ct = default)
    {
        Prompts.Add(messages.ToList());
        if (_replies.Count == 0)
        {
            throw new InvalidOperationException("The scripted model has no reply left.");
        }

        return Task.FromResult(_replies.Dequeue());
    }
}

/// <summary>A tool whose behaviour is a delegate, so a test can make it answer or fail.</summary>
internal sealed class DelegateTool(string name, Func<JsonElement, Task<string>> invoke) : IBrowserTool
{
    public string Name { get; } = name;

    public string Description => "A test tool.";

    public string ArgumentsSchema => """{"type":"object","properties":{},"required":[]}""";

    public Task<string> InvokeAsync(JsonElement arguments, CancellationToken ct) => invoke(arguments);
}

/// <summary>An HTTP handler that answers each request with a delegate, and records the requests.</summary>
internal sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    /// <summary>The body of each request, read as it is sent: a request is disposed once it has been answered.</summary>
    public List<string?> Bodies { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        Bodies.Add(request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken));
        return respond(request);
    }

    public static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
