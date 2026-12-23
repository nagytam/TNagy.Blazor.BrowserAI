using TNagy.AIRuntime.Benchmarks;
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
    public void Default_EveryModelDeclaresItsLicence()
    {
        foreach (var model in BrowserModelCatalog.Default)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(model.License), $"{model.Name} declares no licence.");
            if (model.LicenseUrl is not null)
            {
                Assert.IsTrue(Uri.IsWellFormedUriString(model.LicenseUrl, UriKind.Absolute), $"{model.Name} has a malformed licence URL.");
            }
        }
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
    public void Default_EveryModelHasATypeAndAScoreFrom0To100()
    {
        foreach (var model in BrowserModelCatalog.Default)
        {
            Assert.IsTrue(model.Score is >= 0 and <= 100, $"{model.Name} needs a score from 0 to 100.");
            Assert.IsTrue(Enum.IsDefined(model.Type), $"{model.Name} declares an unknown type.");
        }
    }

    [TestMethod]
    public void Default_BenchmarkedScoresHaveASourceAndEstimatesDoNot()
    {
        foreach (var model in BrowserModelCatalog.Default)
        {
            if (model.ScoreIsBenchmarked)
            {
                Assert.IsNotNull(model.Score, $"{model.Name} is benchmarked but has no score.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(model.ScoreSource), $"{model.Name} is benchmarked but names no source.");
            }
            else
            {
                Assert.IsNull(model.ScoreSource, $"{model.Name} is estimated but names a source.");
            }
        }
    }

    [TestMethod]
    public void Default_DeclaresNoVisionOrAudio_BecauseTheChatSendsTextOnly()
    {
        Assert.IsTrue(BrowserModelCatalog.Default.All(model => !model.Vision && !model.Audio));
    }

    [TestMethod]
    public void Default_BenchmarkResultsComeFromTheAIRuntimePackage()
    {
        var published = PublishedResultCatalog.Load();

        var withResults = BrowserModelCatalog.Default.Where(model => model.Benchmarks is not null).ToList();

        Assert.AreEqual(published.Models.Count, withResults.Count);
        Assert.AreEqual(672, withResults.Sum(model => model.Benchmarks!.Results.Count));
        foreach (var model in withResults)
        {
            var expected = published.For(model.Id);
            Assert.IsNotNull(expected, $"{model.Id} has benchmarks but none in the package.");
            Assert.AreEqual(expected.Source, model.Benchmarks!.Source);
        }
    }
}
