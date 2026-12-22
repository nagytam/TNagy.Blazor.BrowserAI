using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Providers;

namespace TNagy.Blazor.BrowserAI.Tests;

/// <summary>Builds the descriptors the tests check against.</summary>
internal static class TestModels
{
    /// <summary>A WebLLM model with the given memory need, for the memory and load tests.</summary>
    public static BrowserModelDescriptor WebLlm(string id, double memoryMb) =>
        new(id, "Model " + id, BrowserRuntimes.WebLlm, 1.0, ["English"], false, false, null, "Not documented", memoryMb);

    /// <summary>A Prompt API model. It declares no memory, because Chrome manages it.</summary>
    public static BrowserModelDescriptor PromptApi() =>
        new("gemini-nano", "Gemini Nano", BrowserRuntimes.PromptApi, null, ["English"], false, false, null, "Not documented", null);

    public static BrowserModelDescriptor WithMemory(double? memoryMb, bool vision = false, int? contextWindow = null) =>
        new(
            Id: "test-model",
            Name: "Test model",
            Runtime: BrowserRuntimes.WebLlm,
            ParametersBillions: 1,
            Languages: ["English"],
            Vision: vision,
            Audio: false,
            ContextWindowTokens: contextWindow,
            NativeToolSupport: "Not documented",
            MemoryMb: memoryMb);
}
