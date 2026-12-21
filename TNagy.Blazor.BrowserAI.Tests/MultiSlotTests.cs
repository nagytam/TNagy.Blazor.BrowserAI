using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Providers;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class MultiSlotTests
{
    [TestMethod]
    public async Task LoadAlongsideKeepsTheModelsAlreadyLoaded()
    {
        var runtime = new SlotRuntime();
        var service = ServiceOn(runtime, Model("a", 500), Model("b", 500));

        await service.LoadAlongsideAsync("a");
        await service.LoadAlongsideAsync("b");

        Assert.AreEqual(2, service.Loaded.Count);
        Assert.AreEqual(2, runtime.MaxLoaded, "both models are loaded at once");
        Assert.IsNull(service.Current, "loading alongside does not make a model current");
    }

    [TestMethod]
    public async Task EachModelRunsInItsOwnSlot()
    {
        var runtime = new SlotRuntime();
        var service = ServiceOn(runtime, Model("a", 500), Model("b", 500));

        var first = await service.LoadAlongsideAsync("a");
        var second = await service.LoadAlongsideAsync("b");

        Assert.AreEqual("answer from browser-model-1", await Ask(first));
        Assert.AreEqual("answer from browser-model-2", await Ask(second));
    }

    [TestMethod]
    public async Task LoadAsyncUnloadsEveryModelLoadedBefore()
    {
        var runtime = new SlotRuntime();
        var service = ServiceOn(runtime, Model("a", 500), Model("b", 500), Model("c", 500));
        await service.LoadAlongsideAsync("a");
        await service.LoadAlongsideAsync("b");

        var current = await service.LoadAsync("c");

        Assert.AreEqual(1, service.Loaded.Count);
        Assert.AreSame(current, service.Current);
        Assert.AreSame(current, service.Loaded[0]);
        Assert.AreEqual(2, runtime.Unloads);
    }

    [TestMethod]
    public async Task UnloadingOneModelKeepsTheOthers()
    {
        var runtime = new SlotRuntime();
        var service = ServiceOn(runtime, Model("a", 500), Model("b", 500));
        var first = await service.LoadAlongsideAsync("a");
        var second = await service.LoadAlongsideAsync("b");

        await service.UnloadAsync(first);

        Assert.AreEqual(1, service.Loaded.Count);
        Assert.AreSame(second, service.Loaded[0]);
        Assert.AreEqual(1, runtime.Unloads);
        Assert.AreEqual("answer from browser-model-2", await Ask(second));
    }

    [TestMethod]
    public async Task UnloadAllEmptiesTheService()
    {
        var runtime = new SlotRuntime();
        var service = ServiceOn(runtime, Model("a", 500), Model("b", 500));
        await service.LoadAlongsideAsync("a");
        await service.LoadAlongsideAsync("b");

        await service.UnloadAsync();

        Assert.AreEqual(0, service.Loaded.Count);
        Assert.AreEqual(0, runtime.Loaded);
    }

    [TestMethod]
    public async Task ModelsLoadedTogetherMustFitTheSharedBudget()
    {
        // 8 GB of device memory and a half for models: 4096 MB together.
        var runtime = new SlotRuntime();
        var service = ServiceOn(runtime, Model("big", 3000), Model("second", 2000));
        await service.LoadAlongsideAsync("big");

        var refusal = await RefusalOf(() => service.LoadAlongsideAsync("second"));

        StringAssert.Contains(refusal, "4,096 MB");
        Assert.AreEqual(1, service.Loaded.Count);
        Assert.AreEqual(1, runtime.Loaded);
    }

    private static async Task<string> RefusalOf(Func<Task> load)
    {
        try
        {
            await load();
        }
        catch (BrowserModelUnavailableException exception)
        {
            return exception.Message;
        }

        Assert.Fail("The model was loaded, but it should have been refused.");
        return string.Empty;
    }

    private static async Task<string> Ask(IBrowserModelInstance instance)
    {
        var reply = await instance.GenerateAsync([new PromptMessage("user", "hello")], new GenerationOptions());
        return reply;
    }

    private static BrowserModelDescriptor Model(string id, double memoryMb) =>
        new(id, "Model " + id, BrowserRuntimes.WebLlm, 1.0, ["English"], false, false, null, "Not documented", memoryMb);

    private static IBrowserModelService ServiceOn(SlotRuntime runtime, params BrowserModelDescriptor[] models)
    {
        var options = new BrowserModelOptions();
        options.Models.Clear();
        options.Models.AddRange(models);
        return new BrowserModelService(
            runtime,
            [new WebLlmRuntimeProvider()],
            options,
            new NoEndpoints(),
            new HttpClient());
    }

    /// <summary>A browser runtime that keeps a set of loaded slots and answers with the name of the slot it runs in.</summary>
    private sealed class SlotRuntime : IBrowserAiRuntime
    {
        private readonly HashSet<string> _slots = [];

        public int Loaded => _slots.Count;

        public int MaxLoaded { get; private set; }

        public int Unloads { get; private set; }

        public Task<BrowserProbeResult> ProbeAsync(CancellationToken ct = default) =>
            Task.FromResult(new BrowserProbeResult(new PromptApiProbe(true, "available", null), new WebGpuProbe(true, true, true), false, null, new MemoryProbe(8, 8)));

        public Task<BrowserRuntimeFacts> BootAsync(string runtimeId, string modelId, string slot, IProgress<BrowserModelLoadProgress>? progress, CancellationToken ct = default)
        {
            _slots.Add(slot);
            MaxLoaded = Math.Max(MaxLoaded, _slots.Count);
            return Task.FromResult(new BrowserRuntimeFacts(null, null, null, "test device"));
        }

        public Task<string> GenerateAsync(string slot, IReadOnlyList<PromptMessage> messages, GenerationOptions options, CancellationToken ct = default) =>
            Task.FromResult("answer from " + slot);

        public Task InterruptAsync(string slot, CancellationToken ct = default) => Task.CompletedTask;

        public Task UnloadAsync(string slot, CancellationToken ct = default)
        {
            if (_slots.Remove(slot))
            {
                Unloads++;
            }

            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class NoEndpoints : IOpenAiEndpoints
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
}
