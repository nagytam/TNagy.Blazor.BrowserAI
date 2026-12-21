using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Models;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class BrowserModelListingTests
{
    private static BrowserRuntimeStatus Runtime(BrowserRuntimeState state, string reason = "runtime reason") =>
        new("webllm", "WebLLM", state, reason);

    [TestMethod]
    public void IsRunnable_AvailableRuntimeWithoutMemoryCheck_IsRunnable()
    {
        var listing = new BrowserModelListing(TestModels.WithMemory(900), Runtime(BrowserRuntimeState.Available));

        Assert.IsTrue(listing.IsRunnable);
        Assert.AreEqual("runtime reason", listing.Reason);
    }

    [TestMethod]
    public void IsRunnable_DownloadableRuntime_IsRunnable()
    {
        var listing = new BrowserModelListing(TestModels.WithMemory(900), Runtime(BrowserRuntimeState.Downloadable));

        Assert.IsTrue(listing.IsRunnable);
    }

    [TestMethod]
    public void IsRunnable_UnavailableRuntime_GivesTheRuntimeReasonEvenWhenTheModelDoesNotFit()
    {
        var fit = new MemoryFit(false, 2600, 2048, "too big");
        var listing = new BrowserModelListing(TestModels.WithMemory(2600), Runtime(BrowserRuntimeState.Unavailable, "no WebGPU"), fit);

        Assert.IsFalse(listing.IsRunnable);
        Assert.AreEqual("no WebGPU", listing.Reason);
    }

    [TestMethod]
    public void IsRunnable_RunnableRuntimeWithModelThatDoesNotFit_GivesTheMemoryReason()
    {
        var fit = new MemoryFit(false, 2600, 2048, "too big");
        var listing = new BrowserModelListing(TestModels.WithMemory(2600), Runtime(BrowserRuntimeState.Available), fit);

        Assert.IsFalse(listing.IsRunnable);
        Assert.AreEqual("too big", listing.Reason);
    }

    [TestMethod]
    public void IsRunnable_RunnableRuntimeWithModelThatFits_IsRunnable()
    {
        var fit = new MemoryFit(true, 900, 2048, "fits");
        var listing = new BrowserModelListing(TestModels.WithMemory(900), Runtime(BrowserRuntimeState.Available), fit);

        Assert.IsTrue(listing.IsRunnable);
        Assert.AreEqual("runtime reason", listing.Reason);
    }

    [TestMethod]
    public void IsRunnable_RuntimeStatus_FollowsTheState()
    {
        Assert.IsTrue(Runtime(BrowserRuntimeState.Available).IsRunnable);
        Assert.IsTrue(Runtime(BrowserRuntimeState.Downloadable).IsRunnable);
        Assert.IsFalse(Runtime(BrowserRuntimeState.Unavailable).IsRunnable);
    }
}
