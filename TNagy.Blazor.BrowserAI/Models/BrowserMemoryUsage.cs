namespace TNagy.Blazor.BrowserAI.Models;

/// <summary>
/// The memory the loaded models use together, against the browser's budget for models.
/// <see cref="MeasuredMb"/> is the sum of the declared memory (<see cref="BrowserModelDescriptor.MemoryMb"/>) of the loaded
/// browser models that declare it. A browser model that declares none (its runtime manages its memory) adds nothing to the
/// sum and is counted in <see cref="UnmeasuredModels"/>. An endpoint model runs on a remote server, so it uses no memory
/// here and is counted only in <see cref="LoadedModels"/>.
/// </summary>
/// <param name="LoadedModels">Every loaded model, browser and endpoint.</param>
/// <param name="MeasuredMb">The declared memory of the loaded browser models together, in MB.</param>
/// <param name="UnmeasuredModels">The loaded browser models that declare no memory, so they are not in <see cref="MeasuredMb"/>.</param>
/// <param name="BudgetMb">The memory the browser may use for models together, or null when the browser does not report its memory.</param>
public sealed record BrowserMemoryUsage(int LoadedModels, double MeasuredMb, int UnmeasuredModels, double? BudgetMb)
{
    /// <summary>The budget left for more models, in MB, or null when there is no budget. Negative when the models are over it.</summary>
    public double? RemainingMb => BudgetMb is double budget ? budget - MeasuredMb : null;
}
