using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Providers;

namespace TNagy.Blazor.BrowserAI.Tests;

/// <summary>Builds the descriptors the tests check against.</summary>
internal static class TestModels
{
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
