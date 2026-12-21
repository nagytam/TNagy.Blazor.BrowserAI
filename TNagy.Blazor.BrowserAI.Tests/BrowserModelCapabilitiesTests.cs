using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class BrowserModelCapabilitiesTests
{
    [TestMethod]
    public void Resolve_WithoutRuntimeFacts_KeepsTheCatalogDeclarations()
    {
        var model = TestModels.WithMemory(900, vision: true, contextWindow: 4096);

        var capabilities = BrowserModelCapabilities.Resolve(model, new BrowserRuntimeFacts(null, null, null, null));

        Assert.IsTrue(capabilities.Vision);
        Assert.IsFalse(capabilities.Audio);
        Assert.AreEqual(4096, capabilities.ContextWindowTokens);
        Assert.AreEqual("unknown", capabilities.Device);
        Assert.AreEqual(0, capabilities.VerifiedAtRuntime.Count);
    }

    [TestMethod]
    public void Resolve_RuntimeReportedValue_WinsOverTheDeclarationAndIsMarkedVerified()
    {
        var model = TestModels.WithMemory(900, vision: true);

        var capabilities = BrowserModelCapabilities.Resolve(model, new BrowserRuntimeFacts(Vision: false, Audio: true, ContextWindowTokens: null, Device: "gpu"));

        Assert.IsFalse(capabilities.Vision);
        Assert.IsTrue(capabilities.Audio);
        Assert.AreEqual("gpu", capabilities.Device);
        CollectionAssert.AreEqual(new[] { "vision", "audio" }, capabilities.VerifiedAtRuntime.ToArray());
    }

    [TestMethod]
    public void Resolve_RuntimeContextWindow_WinsOverTheDeclarationAndIsMarkedVerified()
    {
        var model = TestModels.WithMemory(900, contextWindow: 4096);

        var capabilities = BrowserModelCapabilities.Resolve(model, new BrowserRuntimeFacts(null, null, 8192, null));

        Assert.AreEqual(8192, capabilities.ContextWindowTokens);
        CollectionAssert.Contains(capabilities.VerifiedAtRuntime.ToArray(), "context window");
    }

    [TestMethod]
    public void Resolve_AlwaysEnablesToolCallingAndTextGeneration()
    {
        var capabilities = BrowserModelCapabilities.Resolve(TestModels.WithMemory(null), new BrowserRuntimeFacts(null, null, null, null));

        Assert.IsTrue(capabilities.TextGeneration);
        Assert.IsTrue(capabilities.ToolCalling);
    }
}
