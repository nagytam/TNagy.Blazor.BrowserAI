using TNagy.Blazor.BrowserAI.Models;

namespace TNagy.Blazor.BrowserAI.Runtime;

/// <summary>
/// Decides whether a model fits the memory this browser may use. The browser reports only its total device memory, so the
/// budget is a fraction of that total (<see cref="BrowserModelOptions.MemoryBudgetFraction"/>), not the memory free now.
/// The budget is shared: the models loaded together must fit it together (see <c>BrowserModelService</c>).
/// </summary>
public static class BrowserMemoryPolicy
{
    private const double MbPerGb = 1024;

    /// <summary>The memory a model may use, in MB, or null when the device memory is unknown (no budget to check against).</summary>
    public static double? BudgetMb(MemoryProbe? memory, BrowserModelOptions options)
    {
        var gb = DeviceMemoryGb(memory, options);
        return gb is null ? null : gb.Value * MbPerGb * options.MemoryBudgetFraction;
    }

    /// <summary>
    /// Checks one browser model against the budget. A model whose runtime manages its memory fits by declaration. When the
    /// browser does not report its memory (Safari and iOS browsers, which have no navigator.deviceMemory), there is no budget
    /// to check against, so the model is not blocked: it is tried, and the runtime reports the failure if the device cannot
    /// hold it. Setting AssumedDeviceMemoryGb applies a budget in that case.
    /// </summary>
    public static MemoryFit Check(BrowserModelDescriptor model, MemoryProbe? memory, BrowserModelOptions options)
    {
        if (model.MemoryMb is not double need)
        {
            return new MemoryFit(true, null, null, "The runtime manages this model's memory.");
        }

        var gb = DeviceMemoryGb(memory, options);
        if (gb is null)
        {
            return new MemoryFit(
                true,
                need,
                null,
                FormattableString.Invariant($"This browser does not report its memory, so {model.Name} (about {need:0} MB) is not checked against a budget. It is tried, and the browser reports if it cannot run."));
        }

        var budget = gb.Value * MbPerGb * options.MemoryBudgetFraction;
        return need <= budget
            ? new MemoryFit(true, need, budget, FormattableString.Invariant($"Needs about {need:0} MB; this browser may use {budget:0} MB of its {gb.Value:0.##} GB."))
            : new MemoryFit(false, need, budget, FormattableString.Invariant($"Needs about {need:0} MB, but this browser may use only {budget:0} MB of its {gb.Value:0.##} GB of memory."));
    }

    private static double? DeviceMemoryGb(MemoryProbe? memory, BrowserModelOptions options) =>
        memory?.DeviceMemoryGb ?? options.AssumedDeviceMemoryGb;
}
