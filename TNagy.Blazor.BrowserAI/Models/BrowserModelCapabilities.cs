using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Models;

/// <summary>What a loaded model can do.</summary>
/// <param name="VerifiedAtRuntime">The capabilities the runtime checked on this device. The others are the catalog's declarations.</param>
public sealed record BrowserModelCapabilities(
    bool TextGeneration,
    bool Vision,
    bool Audio,
    bool ToolCalling,
    string NativeToolSupport,
    int? ContextWindowTokens,
    string Device,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> VerifiedAtRuntime)
{
    /// <summary>
    /// Merges the catalog's declarations with what the runtime reported. A value the runtime reports wins over the declaration.
    /// Tool calls always work, because the chat runs them as text, so they do not depend on the runtime.
    /// </summary>
    public static BrowserModelCapabilities Resolve(BrowserModelDescriptor model, BrowserRuntimeFacts facts)
    {
        var verified = new List<string>();
        var vision = Pick(facts.Vision, model.Vision, "vision", verified);
        var audio = Pick(facts.Audio, model.Audio, "audio", verified);
        if (facts.ContextWindowTokens is not null)
        {
            verified.Add("context window");
        }

        return new BrowserModelCapabilities(
            TextGeneration: true,
            Vision: vision,
            Audio: audio,
            ToolCalling: true,
            NativeToolSupport: model.NativeToolSupport,
            ContextWindowTokens: facts.ContextWindowTokens ?? model.ContextWindowTokens,
            Device: facts.Device ?? "unknown",
            Languages: model.Languages,
            VerifiedAtRuntime: verified);
    }

    private static bool Pick(bool? reported, bool declared, string name, List<string> verified)
    {
        if (reported is not bool value)
        {
            return declared;
        }

        verified.Add(name);
        return value;
    }
}
