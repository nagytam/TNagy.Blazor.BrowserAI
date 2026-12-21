namespace TNagy.Blazor.BrowserAI.Models;

/// <summary>
/// A model the library can load. The fields are what the catalog declares; loading the model can replace some of them with
/// what the runtime reports (see <see cref="BrowserModelCapabilities"/>).
/// </summary>
/// <param name="Id">The model's id in its runtime: a Gemini Nano id, a WebLLM model id or a Hugging Face model id.</param>
/// <param name="Name">The name shown to the visitor.</param>
/// <param name="Runtime">The id of the runtime that runs the model, such as <c>webllm</c>.</param>
/// <param name="NativeToolSupport">What the model's runtime documents about its own tool API. The chat does not depend on it.</param>
/// <param name="MemoryMb">
/// The memory the loaded model needs, in MB: an estimate from the model's size, to be checked against the browser's budget.
/// Null when the runtime manages the memory itself (Gemini Nano, which Chrome checks before it offers the model).
/// </param>
/// <param name="Type">What the model is tuned for. See <see cref="BrowserModelType"/>.</param>
/// <param name="Score">
/// The model's score, 0 to 100. When <see cref="ScoreIsBenchmarked"/> is true it is a published benchmark result for the model;
/// otherwise it is an estimate fitted to the same scale. Null when the model is not scored; the selector then ranks it as 0.
/// </param>
/// <param name="Benchmarks">
/// The public benchmark results the model's publisher reports, with their source. Null when none are published for this
/// model. They are information for the visitor and do not change the score or the ranking.
/// </param>
/// <param name="ScoreIsBenchmarked">True when <see cref="Score"/> is a published benchmark result (benchmarked); false when it is an estimate.</param>
/// <param name="ScoreSource">Where a benchmarked score comes from. Null for an estimate.</param>
/// <param name="License">
/// The licence of the model's weights, as the upstream publisher states it: an SPDX identifier (such as <c>Apache-2.0</c>) or
/// the licence's name (such as <c>Llama 3.2 Community License</c>). Null when the entry does not declare one. For a conversion,
/// this is the licence of the model it is built from.
/// </param>
/// <param name="LicenseUrl">The licence text or the model card that states it. Null when none is given.</param>
/// <param name="LicenseRestricted">
/// True when the licence adds use conditions beyond permissive terms, such as an acceptable-use policy, a notice requirement,
/// a non-commercial or research-only limit, or an acceptance step before download. False for permissive licences.
/// </param>
public sealed record BrowserModelDescriptor(
    string Id,
    string Name,
    string Runtime,
    double? ParametersBillions,
    IReadOnlyList<string> Languages,
    bool Vision,
    bool Audio,
    int? ContextWindowTokens,
    string NativeToolSupport,
    double? MemoryMb = null,
    BrowserModelType Type = BrowserModelType.Instruct,
    double? Score = null,
    ModelBenchmarks? Benchmarks = null,
    bool ScoreIsBenchmarked = false,
    string? ScoreSource = null,
    string? License = null,
    string? LicenseUrl = null,
    bool LicenseRestricted = false);

/// <summary>The published benchmark results of one model, and where they were published.</summary>
/// <param name="Source">The page the results come from, such as the model card.</param>
/// <param name="Results">The results, in the order the source lists them.</param>
public sealed record ModelBenchmarks(string Source, IReadOnlyList<BenchmarkResult> Results);

/// <summary>
/// One published benchmark result. <see cref="Score"/> is in <see cref="Metric"/>, as the source reports it. <see cref="Setting"/>
/// is the evaluation setting the source gives (for example the number of shots), or null when it gives none.
/// </summary>
public sealed record BenchmarkResult(string Benchmark, double Score, string Metric, string? Setting = null);

/// <summary>
/// Whether a model fits the memory the browser may use. <see cref="BudgetMb"/> is null when the browser does not report its
/// memory, in which case <see cref="Fits"/> is true and the model is tried without a check. <see cref="NeedMb"/> and
/// <see cref="BudgetMb"/> are both null when the runtime manages the memory.
/// </summary>
public sealed record MemoryFit(bool Fits, double? NeedMb, double? BudgetMb, string Reason);

/// <summary>Whether a runtime can run on this device right now.</summary>
public enum BrowserRuntimeState
{
    /// <summary>The runtime runs here and its models can be loaded now.</summary>
    Available,

    /// <summary>The runtime runs here, but the model must be downloaded first. The download starts from a user gesture.</summary>
    Downloadable,

    /// <summary>The runtime cannot run here.</summary>
    Unavailable,
}

/// <summary>The status of one runtime on this device, with the reason in words.</summary>
public sealed record BrowserRuntimeStatus(string RuntimeId, string Name, BrowserRuntimeState State, string Reason)
{
    /// <summary>True when the runtime's models can be loaded, possibly after a download.</summary>
    public bool IsRunnable => State != BrowserRuntimeState.Unavailable;
}

/// <summary>
/// One entry of the combined model list: a model, the status of the runtime that runs it, and whether the model fits the
/// browser's memory. <see cref="Fit"/> is null for endpoint models, which run on a remote server.
/// </summary>
public sealed record BrowserModelListing(BrowserModelDescriptor Model, BrowserRuntimeStatus Runtime, MemoryFit? Fit = null)
{
    /// <summary>True when the model can be loaded on this device: its runtime runs here and the model fits the memory.</summary>
    public bool IsRunnable => Runtime.IsRunnable && (Fit?.Fits ?? true);

    /// <summary>
    /// Why the model cannot load. An unavailable runtime is the first reason, because it applies whatever the memory is.
    /// A runnable runtime with a model that does not fit gives the memory reason.
    /// </summary>
    public string Reason => Runtime.IsRunnable && Fit is { Fits: false } blocked ? blocked.Reason : Runtime.Reason;
}
