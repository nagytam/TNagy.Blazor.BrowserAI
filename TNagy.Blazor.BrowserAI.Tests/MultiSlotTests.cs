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
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500), TestModels.WebLlm("b", 500));

        await service.LoadAlongsideAsync("a");
        await service.LoadAlongsideAsync("b");

        Assert.AreEqual(2, service.Loaded.Count);
        Assert.AreEqual(2, runtime.MaxLoaded, "both models are loaded at once");
        Assert.IsNull(service.Current, "loading alongside does not make a model current");
    }

    [TestMethod]
    public async Task EachModelRunsInItsOwnSlot()
    {
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500), TestModels.WebLlm("b", 500));

        var first = await service.LoadAlongsideAsync("a");
        var second = await service.LoadAlongsideAsync("b");

        Assert.AreEqual("answer from browser-model-1", await Ask(first));
        Assert.AreEqual("answer from browser-model-2", await Ask(second));
    }

    [TestMethod]
    public async Task LoadAsyncUnloadsEveryModelLoadedBefore()
    {
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500), TestModels.WebLlm("b", 500), TestModels.WebLlm("c", 500));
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
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500), TestModels.WebLlm("b", 500));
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
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500), TestModels.WebLlm("b", 500));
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
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("big", 3000), TestModels.WebLlm("second", 2000));
        await service.LoadAlongsideAsync("big");

        var refusal = await RefusalOf(() => service.LoadAlongsideAsync("second"));

        StringAssert.Contains(refusal, "4,096 MB");
        Assert.AreEqual(1, service.Loaded.Count);
        Assert.AreEqual(1, runtime.Loaded);
    }

    [TestMethod]
    public async Task MemoryUsageSumsTheDeclaredMemoryOfEveryLoadedModel()
    {
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500), TestModels.WebLlm("b", 1200));
        await service.LoadAlongsideAsync("a");
        await service.LoadAlongsideAsync("b");

        var usage = await service.GetMemoryUsageAsync();

        Assert.AreEqual(2, usage.LoadedModels);
        Assert.AreEqual(1700, usage.MeasuredMb, 0.001);
        Assert.AreEqual(0, usage.UnmeasuredModels);
        Assert.AreEqual(4096, usage.BudgetMb!.Value, 0.001);
        Assert.AreEqual(2396, usage.RemainingMb!.Value, 0.001);
    }

    [TestMethod]
    public async Task ModelsWithoutDeclaredMemoryAreCountedAsUnmeasuredNotAsZeroSilently()
    {
        // A Prompt API model declares no memory, because Chrome manages it. It is listed as unmeasured, and the sum keeps the rest.
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 1000), TestModels.PromptApi());
        await service.LoadAlongsideAsync("a");
        await service.LoadAlongsideAsync("gemini-nano");

        var usage = await service.GetMemoryUsageAsync();

        Assert.AreEqual(2, usage.LoadedModels);
        Assert.AreEqual(1000, usage.MeasuredMb, 0.001);
        Assert.AreEqual(1, usage.UnmeasuredModels);
    }

    [TestMethod]
    public async Task ModelsOfDifferentRuntimesShareOneBudget()
    {
        // The Prompt API model is unmeasured, so the WebLLM models are checked against each other's declared memory alone.
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.PromptApi(), TestModels.WebLlm("big", 3000), TestModels.WebLlm("second", 2000));
        await service.LoadAlongsideAsync("gemini-nano");
        await service.LoadAlongsideAsync("big");

        var refusal = await RefusalOf(() => service.LoadAlongsideAsync("second"));

        StringAssert.Contains(refusal, "4,096 MB");
        Assert.AreEqual(2, service.Loaded.Count);
    }

    [TestMethod]
    public async Task UnloadingAModelReleasesItsShareOfTheBudget()
    {
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("big", 3000), TestModels.WebLlm("second", 2000));
        var big = await service.LoadAlongsideAsync("big");
        await RefusalOf(() => service.LoadAlongsideAsync("second"));

        await service.UnloadAsync(big);
        var second = await service.LoadAlongsideAsync("second");

        Assert.AreSame(second, service.Loaded[0]);
        Assert.AreEqual(2000, (await service.GetMemoryUsageAsync()).MeasuredMb, 0.001);
    }

    [TestMethod]
    public async Task LoadingOneModelReplacesTheSumWithItsOwnMemory()
    {
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500), TestModels.WebLlm("b", 1200));
        await service.LoadAlongsideAsync("a");
        await service.LoadAlongsideAsync("b");

        await service.LoadAsync("a");

        var usage = await service.GetMemoryUsageAsync();
        Assert.AreEqual(1, usage.LoadedModels);
        Assert.AreEqual(500, usage.MeasuredMb, 0.001);
    }

    [TestMethod]
    public async Task AModelAlreadyLoadedIsRefusedAndCountedOnce()
    {
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500));
        await service.LoadAlongsideAsync("a");

        var refusal = await RefusalOf(() => service.LoadAlongsideAsync("a"));

        StringAssert.Contains(refusal, "already loaded");
        Assert.AreEqual(1, service.Loaded.Count);
        Assert.AreEqual(1, runtime.Loaded);
        Assert.AreEqual(500, (await service.GetMemoryUsageAsync()).MeasuredMb, 0.001);
    }

    [TestMethod]
    public async Task WithoutADeviceMemoryReadingThereIsNoBudgetToSumAgainst()
    {
        var runtime = new FakeBrowserRuntime { Probe = FakeBrowserRuntime.DefaultProbe() with { Memory = new MemoryProbe(null, 8) } };
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("big", 3000), TestModels.WebLlm("second", 9000));
        await service.LoadAlongsideAsync("big");
        await service.LoadAlongsideAsync("second");

        var usage = await service.GetMemoryUsageAsync();

        Assert.AreEqual(12000, usage.MeasuredMb, 0.001);
        Assert.IsNull(usage.BudgetMb);
        Assert.IsNull(usage.RemainingMb);
    }

    [TestMethod]
    public async Task LoadedChangedIsRaisedForEveryChangeToTheLoadedSet()
    {
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500), TestModels.WebLlm("b", 500));
        var changes = 0;
        service.LoadedChanged += (_, _) => changes++;

        var first = await service.LoadAlongsideAsync("a");
        await service.LoadAlongsideAsync("b");
        await service.UnloadAsync(first);
        await service.UnloadAsync();

        Assert.AreEqual(4, changes);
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

    private static async Task<string> Ask(IBrowserModelInstance instance) =>
        await instance.GenerateAsync([new PromptMessage("user", "hello")], new GenerationOptions());
}
