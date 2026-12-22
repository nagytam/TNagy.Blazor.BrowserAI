using TNagy.Blazor.BrowserAI.Chat;
using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Providers;

namespace TNagy.Blazor.BrowserAI;

/// <summary>What the library offers. Set it in <c>AddBrowserModels</c>.</summary>
public sealed class BrowserModelOptions
{
    /// <summary>The models the picker lists, in order. Starts with <see cref="BrowserModelCatalog.Default"/>.</summary>
    public List<BrowserModelDescriptor> Models { get; } = [.. BrowserModelCatalog.Default];

    /// <summary>The tools the chat offers by default. A chat can be given its own list instead.</summary>
    public List<IBrowserTool> Tools { get; } = [new CurrentTimeTool()];

    /// <summary>
    /// Runtimes the app turns on or off, by runtime id (see <c>BrowserRuntimes</c>). A runtime that is not listed is on.
    /// The key <c>openai</c> turns off every OpenAI-compatible endpoint. A runtime that is off is listed as unavailable.
    /// </summary>
    public Dictionary<string, bool> RuntimeEnabled { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The share of the browser's device memory that the loaded models may use together. The rest is left for the page, the
    /// browser and the system. Must be above 0 and at most 1.
    /// </summary>
    public double MemoryBudgetFraction { get; set; } = 0.5;

    /// <summary>
    /// The device memory to assume, in GB, when the browser does not report it, so models are checked against a budget
    /// there too. Null, the default, means the memory is unknown: models are not checked and are tried as they are, which
    /// lets Safari and iOS browsers load them.
    /// </summary>
    public double? AssumedDeviceMemoryGb { get; set; }
}
