using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Providers;

namespace TNagy.Blazor.BrowserAI.Runtime;

/// <summary>The model the selector recommends for this device, with its rank and the reasons in words.</summary>
/// <param name="Listing">The recommended model and whether it can load here.</param>
/// <param name="Rank">The rank the selector gave the model: its score, adjusted for the hardware. Higher is better.</param>
/// <param name="Reason">A sentence on why this model ranks first, for the visitor.</param>
public sealed record BrowserModelRecommendation(BrowserModelListing Listing, double Rank, string Reason);

/// <summary>
/// Picks the best model this device can run. A runnable model ranks by its AI score, adjusted for the hardware it would run
/// on: a model that runs on the GPU or the NPU gains, one that runs on the CPU loses, and experimental WebNN models lose.
/// The adjustments are fixed, documented values, so a recommendation can be explained. Endpoint models are not ranked,
/// because they run on a remote server, not on this device.
/// </summary>
public static class BrowserModelSelector
{
    /// <summary>Added when the model's runtime runs on the GPU, the NPU or Chrome's built-in accelerator.</summary>
    public const int AcceleratedBonus = 10;

    /// <summary>Taken when the model runs on the CPU, which is slower than the accelerators.</summary>
    public const int CpuPenalty = 5;

    /// <summary>Taken from WebNN models, which are experimental and need a WebNN-ready configuration.</summary>
    public const int ExperimentalPenalty = 10;

    /// <summary>Taken from a model that would use more than three quarters of the memory budget, so it leaves little room.</summary>
    public const int TightMemoryPenalty = 3;

    /// <summary>Taken from a model over 1 billion parameters on a device with two CPU cores or fewer.</summary>
    public const int FewCoresPenalty = 5;

    /// <summary>
    /// Returns the best runnable browser model for the hardware, or null when no browser model can run here. Ties go to the
    /// smaller memory footprint, then to the model's name, so the same device always gets the same recommendation.
    /// </summary>
    public static BrowserModelRecommendation? Select(IEnumerable<BrowserModelListing> listings, BrowserHardwareProfile hardware)
    {
        BrowserModelRecommendation? best = null;
        foreach (var listing in listings)
        {
            if (listing.Model.Runtime == OpenAiRuntimes.Id || !listing.IsRunnable)
            {
                continue;
            }

            var candidate = Rate(listing, hardware);
            if (best is null || Prefer(candidate, best))
            {
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>Ranks one runnable model on the hardware, with the reasons for each adjustment.</summary>
    public static BrowserModelRecommendation Rate(BrowserModelListing listing, BrowserHardwareProfile hardware)
    {
        var model = listing.Model;
        var rank = (double)(model.Score ?? 0);
        var reasons = new List<string> { model.Score is double score ? FormattableString.Invariant($"{(model.ScoreIsBenchmarked ? "benchmarked" : "estimated")} score {score:0.##}") : "not scored" };

        var (accelerated, device) = Acceleration(model.Runtime, hardware);
        if (accelerated)
        {
            rank += AcceleratedBonus;
            reasons.Add($"runs on {device}");
        }
        else if (model.Runtime != BrowserRuntimes.PromptApi)
        {
            rank -= CpuPenalty;
            reasons.Add("runs on the CPU");
        }

        if (model.Runtime == BrowserRuntimes.WebNn)
        {
            rank -= ExperimentalPenalty;
            reasons.Add("experimental");
        }

        if (hardware.CpuCores is <= 2 && model.ParametersBillions is > 1)
        {
            rank -= FewCoresPenalty;
            reasons.Add("few CPU cores for a model this size");
        }

        if (listing.Fit is { NeedMb: double need, BudgetMb: double budget } && need > budget * 0.75)
        {
            rank -= TightMemoryPenalty;
            reasons.Add("close to the memory budget");
        }

        return new BrowserModelRecommendation(listing, rank, $"{model.Name}: {string.Join(", ", reasons)}.");
    }

    // Whether the runtime runs on an accelerator here, and which one, for the reason text. WebNN uses the NPU first, then the GPU.
    private static (bool Accelerated, string Device) Acceleration(string runtime, BrowserHardwareProfile hardware) => runtime switch
    {
        BrowserRuntimes.PromptApi => (hardware.PromptApiReady, "Chrome's built-in model accelerator"),
        BrowserRuntimes.WebLlm or BrowserRuntimes.LiteRtLm or BrowserRuntimes.Transformers => (hardware.GpuAdapter, "the GPU (WebGPU)"),
        BrowserRuntimes.WebNn when hardware.Npu => (true, "the NPU (WebNN)"),
        BrowserRuntimes.WebNn when hardware.WebNnGpu => (true, "the GPU (WebNN)"),
        _ => (false, "the CPU"),
    };

    private static bool Prefer(BrowserModelRecommendation candidate, BrowserModelRecommendation best)
    {
        if (candidate.Rank != best.Rank)
        {
            return candidate.Rank > best.Rank;
        }

        var candidateMb = candidate.Listing.Model.MemoryMb ?? 0;
        var bestMb = best.Listing.Model.MemoryMb ?? 0;
        if (candidateMb != bestMb)
        {
            return candidateMb < bestMb;
        }

        return string.CompareOrdinal(candidate.Listing.Model.Name, best.Listing.Model.Name) < 0;
    }
}
