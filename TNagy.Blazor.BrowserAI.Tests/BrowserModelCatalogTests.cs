using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Providers;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class BrowserModelCatalogTests
{
    private static readonly string[] KnownRuntimes =
    [
        BrowserRuntimes.PromptApi,
        BrowserRuntimes.WebLlm,
        BrowserRuntimes.Transformers,
        BrowserRuntimes.LiteRtLm,
        BrowserRuntimes.Wllama,
        BrowserRuntimes.WebNn,
    ];

    [TestMethod]
    public void Default_HasNoEmptyOrDuplicateIds()
    {
        var ids = BrowserModelCatalog.Default.Select(model => model.Id).ToArray();

        CollectionAssert.AreEqual(ids.Distinct(StringComparer.Ordinal).ToArray(), ids);
        Assert.IsTrue(ids.All(id => !string.IsNullOrWhiteSpace(id)));
    }

    [TestMethod]
    public void Default_EveryModelRunsOnAKnownRuntime()
    {
        foreach (var model in BrowserModelCatalog.Default)
        {
            CollectionAssert.Contains(KnownRuntimes, model.Runtime, $"{model.Name} names an unknown runtime.");
        }
    }

    [TestMethod]
    public void Default_SizesArePositiveWhenDeclared()
    {
        foreach (var model in BrowserModelCatalog.Default)
        {
            if (model.MemoryMb is double memory)
            {
                Assert.IsTrue(memory > 0, $"{model.Name} declares a non-positive memory.");
            }

            if (model.ParametersBillions is double parameters)
            {
                Assert.IsTrue(parameters > 0, $"{model.Name} declares a non-positive parameter count.");
            }
        }
    }

    [TestMethod]
    public void Default_GeminiNanoLeavesMemoryToTheRuntime()
    {
        var gemini = BrowserModelCatalog.Default.Single(model => model.Runtime == BrowserRuntimes.PromptApi);

        Assert.IsNull(gemini.MemoryMb);
    }

    [TestMethod]
    public void Default_DeclaresNoVisionOrAudio_BecauseTheChatSendsTextOnly()
    {
        Assert.IsTrue(BrowserModelCatalog.Default.All(model => !model.Vision && !model.Audio));
    }
}
