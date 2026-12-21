using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Providers;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class BrowserModelServiceTests
{
    [TestMethod]
    public async Task LoadAsync_BootThatFails_ReleasesThePartialSlotAndTracksNothing()
    {
        var runtime = new FakeBrowserRuntime();
        runtime.FailingModels.Add("bad");
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("bad", 500));

        await Assert.ThrowsExactlyAsync<BrowserRuntimeException>(() => service.LoadAsync("bad"));

        Assert.AreEqual(0, service.Loaded.Count);
        Assert.IsNull(service.Current);
        Assert.AreEqual(0, runtime.Loaded, "the slot the failed boot used is released");
    }

    [TestMethod]
    public async Task LoadAsync_UnknownModelId_ThrowsArgumentException()
    {
        var service = TestServices.Create(new FakeBrowserRuntime(), null, null, TestModels.WebLlm("a", 500));

        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.LoadAsync("missing"));

        StringAssert.Contains(error.Message, "missing");
    }

    [TestMethod]
    public async Task LoadAsync_RuntimeTurnedOffByTheApp_RefusesWithoutBooting()
    {
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(
            runtime,
            null,
            options => options.RuntimeEnabled[BrowserRuntimes.WebLlm] = false,
            TestModels.WebLlm("a", 500));

        var refusal = await Assert.ThrowsExactlyAsync<BrowserModelUnavailableException>(() => service.LoadAsync("a"));

        Assert.AreEqual("Turned off in this app's configuration.", refusal.Message);
        Assert.AreEqual(0, runtime.Boots);
    }

    [TestMethod]
    public async Task LoadAsync_ModelThatDoesNotFitTheBudget_RefusesWithoutBooting()
    {
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("huge", 5000));

        await Assert.ThrowsExactlyAsync<BrowserModelUnavailableException>(() => service.LoadAsync("huge"));

        Assert.AreEqual(0, runtime.Boots);
    }

    [TestMethod]
    public async Task UnloadAsync_InstanceWhoseUnloadFails_StaysLoadedAndCanBeRetried()
    {
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500));
        var model = await service.LoadAsync("a");
        runtime.FailingSlots.Add("browser-model-1");

        await Assert.ThrowsExactlyAsync<BrowserRuntimeException>(() => service.UnloadAsync(model));

        Assert.AreEqual(1, service.Loaded.Count, "the browser still holds the model, so the service must keep tracking it");
        Assert.AreSame(model, service.Current);

        runtime.FailingSlots.Clear();
        await service.UnloadAsync(model);

        Assert.AreEqual(0, service.Loaded.Count);
        Assert.IsNull(service.Current);
        Assert.AreEqual(0, runtime.Loaded);
    }

    [TestMethod]
    public async Task UnloadAsync_AllWithOneFailure_ReleasesTheOthersAndKeepsTheFailedOneTracked()
    {
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500), TestModels.WebLlm("b", 500));
        var first = await service.LoadAlongsideAsync("a");
        await service.LoadAlongsideAsync("b");
        runtime.FailingSlots.Add("browser-model-1");

        await Assert.ThrowsExactlyAsync<BrowserRuntimeException>(() => service.UnloadAsync());

        Assert.AreEqual(1, service.Loaded.Count);
        Assert.AreSame(first, service.Loaded[0]);
        Assert.AreEqual(1, runtime.Loaded, "the model that could be unloaded is released");
    }

    [TestMethod]
    public async Task LoadAsync_FailingUnloadOfThePreviousModel_RefusesTheNewOneAndKeepsTheOldCurrent()
    {
        var runtime = new FakeBrowserRuntime();
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500), TestModels.WebLlm("b", 500));
        var previous = await service.LoadAsync("a");
        runtime.FailingSlots.Add("browser-model-1");
        var changes = 0;
        service.CurrentChanged += (_, _) => changes++;

        await Assert.ThrowsExactlyAsync<BrowserRuntimeException>(() => service.LoadAsync("b"));

        Assert.AreSame(previous, service.Current, "the old model is still loaded, so it stays current");
        Assert.AreEqual(1, service.Loaded.Count);
        Assert.AreEqual(0, changes);
    }

    [TestMethod]
    public async Task UnloadAsync_CurrentModel_RaisesCurrentChanged()
    {
        var service = TestServices.Create(new FakeBrowserRuntime(), null, null, TestModels.WebLlm("a", 500));
        await service.LoadAsync("a");
        var changes = 0;
        service.CurrentChanged += (_, _) => changes++;

        await service.UnloadAsync();

        Assert.AreEqual(1, changes);
        Assert.IsNull(service.Current);
    }

    [TestMethod]
    public async Task GetModelsAsync_ProbeFails_EveryBrowserRuntimeIsListedAsUnavailable()
    {
        var runtime = new FakeBrowserRuntime { ProbeFails = true };
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500));

        var listings = await service.GetModelsAsync();

        var listing = listings.Single();
        Assert.IsFalse(listing.IsRunnable);
        StringAssert.Contains(listing.Reason, "could not be checked");
        Assert.IsNull(listing.Fit, "without a probe the memory cannot be checked");
    }

    [TestMethod]
    public async Task GetEnvironmentAsync_ProbeFails_ReturnsAnEmptyEnvironment()
    {
        var service = TestServices.Create(new FakeBrowserRuntime { ProbeFails = true }, null, null);

        var environment = await service.GetEnvironmentAsync();

        Assert.IsNull(environment.Browser);
        Assert.IsNull(environment.Memory);
        Assert.IsNull(environment.MemoryBudgetMb);
    }

    [TestMethod]
    public async Task GetRecommendationAsync_RunnableModels_PicksTheHigherScore()
    {
        var low = TestModels.WebLlm("low", 500) with { Score = 10 };
        var high = TestModels.WebLlm("high", 500) with { Score = 40 };
        var service = TestServices.Create(new FakeBrowserRuntime(), null, null, low, high);

        var recommendation = await service.GetRecommendationAsync();

        Assert.IsNotNull(recommendation);
        Assert.AreEqual("high", recommendation.Listing.Model.Id);
    }

    [TestMethod]
    public async Task GetRecommendationAsync_NothingRunnable_ReturnsNull()
    {
        var runtime = new FakeBrowserRuntime { Probe = new(new PromptApiProbe(false, "unavailable", null), new WebGpuProbe(false, false, false)) };
        var service = TestServices.Create(runtime, null, null, TestModels.WebLlm("a", 500));

        Assert.IsNull(await service.GetRecommendationAsync());
    }
}
