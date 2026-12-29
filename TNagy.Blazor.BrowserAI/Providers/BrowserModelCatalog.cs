using TNagy.AIRuntime.Benchmarks;
using TNagy.AIRuntime.Catalog;
using TNagy.Blazor.BrowserAI.Models;

namespace TNagy.Blazor.BrowserAI.Providers;

/// <summary>
/// The models the picker lists by default. They are the browser models of the TNagy.AIRuntime bundled catalog, the releases
/// that carry a <see cref="AiModel.Browser"/> record. Each model's browser score is on the browser's own scale, kept apart
/// from the catalog's intelligence score. Replace a score in <c>BrowserModelOptions.Models</c> with your own.
/// </summary>
public static class BrowserModelCatalog
{
    private static readonly PublishedResultCatalog Published = PublishedResultCatalog.Load();

    private static IReadOnlyList<BrowserModelDescriptor> Curated { get; } = FromBundledCatalog();

    /// <summary>
    /// The models the picker lists by default, with the published benchmark results of each model from the
    /// TNagy.AIRuntime package (<c>PublishedResultCatalog</c>).
    /// </summary>
    public static IReadOnlyList<BrowserModelDescriptor> Default { get; } = Curated.Select(WithPublishedResults).ToList();

    private static IReadOnlyList<BrowserModelDescriptor> FromBundledCatalog() =>
        BundledModelCatalog.Load().Publishers
            .SelectMany(publisher => publisher.Models)
            .Where(model => model.Browser is not null)
            .Select(ToDescriptor)
            .ToList();

    private static BrowserModelDescriptor ToDescriptor(AiModel model)
    {
        var browser = model.Browser!;
        return new BrowserModelDescriptor(
            Id: model.Id,
            Name: model.Name,
            Runtime: browser.Runtime,
            ParametersBillions: model.Details.ParametersBillions,
            Languages: browser.Languages,
            Vision: model.Inputs.HasFlag(Modalities.Image),
            Audio: model.Inputs.HasFlag(Modalities.Audio),
            ContextWindowTokens: model.ContextWindowTokens,
            NativeToolSupport: browser.NativeToolSupport ?? "Not documented",
            MemoryMb: browser.MemoryMb,
            Type: browser.Tuning == ModelTuning.Reasoning ? BrowserModelType.Reasoning : BrowserModelType.Instruct,
            Score: browser.Score,
            ScoreIsBenchmarked: browser.ScoreIsBenchmarked,
            ScoreSource: browser.ScoreSource,
            License: browser.LicenseName,
            LicenseUrl: browser.LicenseUrl?.AbsoluteUri,
            LicenseRestricted: browser.LicenseRestricted);
    }

    private static BrowserModelDescriptor WithPublishedResults(BrowserModelDescriptor model)
    {
        var published = Published.For(model.Id);
        if (published is null)
        {
            return model;
        }
        var results = published.Results
            .Select(result => new BenchmarkResult(result.Benchmark, result.Score, result.Metric, result.Setting))
            .ToList();
        return model with { Benchmarks = new ModelBenchmarks(published.Source, results) };
    }
}
