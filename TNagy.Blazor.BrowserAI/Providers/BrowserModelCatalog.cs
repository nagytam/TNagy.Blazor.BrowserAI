using TNagy.Blazor.BrowserAI.Models;

namespace TNagy.Blazor.BrowserAI.Providers;

/// <summary>
/// The models the picker lists by default. Their capabilities are declarations from the models' published cards; a loaded
/// model replaces the ones its runtime can check. Vision and audio are declared false because the chat sends text only.
/// Each model's <c>Type</c> and <c>Score</c> are editorial: the score (0 to 100) ranks the models relative to each other by
/// size and family, and is not a measured benchmark. Replace a score in <c>BrowserModelOptions.Models</c> with your own.
/// </summary>
public static class BrowserModelCatalog
{
    public static IReadOnlyList<BrowserModelDescriptor> Default { get; } =
    [
        new(
            Id: "gemini-nano",
            Name: "Gemini Nano",
            Runtime: BrowserRuntimes.PromptApi,
            ParametersBillions: 3.25,
            Languages: ["English", "Japanese", "Spanish"],
            Vision: false,
            Audio: false,
            ContextWindowTokens: null,
            NativeToolSupport: "Open-loop tool use in the Prompt API; Chrome support unverified, possibly behind a flag",
            Type: BrowserModelType.Instruct,
            Score: 70),

        new(
            Id: "Qwen2.5-0.5B-Instruct-q4f16_1-MLC",
            Name: "Qwen 2.5 0.5B",
            Runtime: BrowserRuntimes.WebLlm,
            ParametersBillions: 0.5,
            Languages: ["English", "Chinese", "French", "Spanish", "Portuguese", "German", "Italian", "Russian", "Japanese", "Korean", "Vietnamese", "Thai", "Arabic"],
            Vision: false,
            Audio: false,
            ContextWindowTokens: null,
            NativeToolSupport: "Not documented",
            MemoryMb: 945,
            Type: BrowserModelType.Instruct,
            Score: 45),

        new(
            Id: "Llama-3.2-1B-Instruct-q4f16_1-MLC",
            Name: "Llama 3.2 1B",
            Runtime: BrowserRuntimes.WebLlm,
            ParametersBillions: 1.2,
            Languages: ["English", "German", "French", "Italian", "Portuguese", "Hindi", "Spanish", "Thai"],
            Vision: false,
            Audio: false,
            ContextWindowTokens: null,
            NativeToolSupport: "Preliminary tools and tool_choice",
            MemoryMb: 1130,
            Type: BrowserModelType.Instruct,
            Score: 50),

        new(
            Id: "onnx-community/Qwen3-0.6B-ONNX",
            Name: "Qwen 3 0.6B",
            Runtime: BrowserRuntimes.Transformers,
            ParametersBillions: 0.6,
            Languages: ["Chinese", "English", "and about 117 more"],
            Vision: false,
            Audio: false,
            ContextWindowTokens: null,
            NativeToolSupport: "Tools through the chat template",
            MemoryMb: 900,
            Type: BrowserModelType.Reasoning,
            Score: 55),

        new(
            Id: "hf://litert-community/gemma-4-E2B-it-litert-lm",
            Name: "Gemma 4 E2B (LiteRT-LM)",
            Runtime: BrowserRuntimes.LiteRtLm,
            ParametersBillions: null,
            Languages: ["English", "and others (declared by the model card, not verified here)"],
            Vision: false,
            Audio: false,
            ContextWindowTokens: null,
            NativeToolSupport: "Not documented by the LiteRT-LM guide",
            MemoryMb: 2600,
            Type: BrowserModelType.Instruct,
            Score: 75),

        new(
            Id: "https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF/resolve/main/qwen2.5-0.5b-instruct-q4_k_m.gguf",
            Name: "Qwen 2.5 0.5B (GGUF, wllama)",
            Runtime: BrowserRuntimes.Wllama,
            ParametersBillions: 0.5,
            Languages: ["English", "Chinese", "and others"],
            Vision: false,
            Audio: false,
            ContextWindowTokens: null,
            NativeToolSupport: "Not documented",
            MemoryMb: 700,
            Type: BrowserModelType.Instruct,
            Score: 45),

        new(
            Id: "onnx-community/Qwen2.5-0.5B-Instruct",
            Name: "Qwen 2.5 0.5B (ONNX, WebNN)",
            Runtime: BrowserRuntimes.WebNn,
            ParametersBillions: 0.5,
            Languages: ["English", "Chinese", "and others"],
            Vision: false,
            Audio: false,
            ContextWindowTokens: null,
            NativeToolSupport: "Tools through the chat template; WebNN needs a WebNN-ready config",
            MemoryMb: 900,
            Type: BrowserModelType.Instruct,
            Score: 45),
    ];
}
