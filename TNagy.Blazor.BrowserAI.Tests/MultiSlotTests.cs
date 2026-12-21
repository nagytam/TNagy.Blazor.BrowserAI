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
