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
            Score: 50,
            Benchmarks: new ModelBenchmarks(
                "Llama-3.2-1B-Instruct model card, Benchmarks (English text), Llama 3.2 1B bf16 column; the page is gated, and NVIDIA's NIM reference reproduces the same MMLU and IFEval values",
                [
                    new BenchmarkResult("MMLU", 49.3, "macro-average accuracy", "5-shot"),
                    new BenchmarkResult("IFEval", 59.5, "average of prompt and instruction accuracy, loose and strict", "0-shot"),
                    new BenchmarkResult("GSM8K", 44.4, "exact match, majority vote", "8-shot, CoT"),
                    new BenchmarkResult("MATH", 30.6, "final exact match", "0-shot, CoT"),
                    new BenchmarkResult("ARC-Challenge", 59.4, "accuracy", "0-shot"),
                    new BenchmarkResult("GPQA", 27.2, "accuracy", "0-shot"),
                    new BenchmarkResult("HellaSwag", 41.2, "accuracy", "0-shot"),
                    new BenchmarkResult("BFCL V2", 25.7, "accuracy", "0-shot"),
                    new BenchmarkResult("MGSM", 24.5, "exact match", "0-shot, CoT"),
                ])),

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
            Score: 75,
            Benchmarks: new ModelBenchmarks(
                "google/gemma-4-E2B-it model card, Benchmark Results, Gemma 4 E2B column; the LiteRT-LM build is a conversion of this model",
                [
                    new BenchmarkResult("MMLU Pro", 60.0, "accuracy"),
                    new BenchmarkResult("GPQA Diamond", 43.4, "accuracy"),
                    new BenchmarkResult("AIME 2026 (no tools)", 37.5, "accuracy"),
                    new BenchmarkResult("LiveCodeBench v6", 44.0, "pass rate"),
                    new BenchmarkResult("Codeforces", 633, "ELO"),
                    new BenchmarkResult("Tau2 (average of 3 runs)", 24.5, "accuracy"),
                    new BenchmarkResult("BigBench Extra Hard", 21.9, "accuracy"),
                    new BenchmarkResult("MMMLU", 67.4, "accuracy"),
                    new BenchmarkResult("MMMU Pro", 44.2, "accuracy"),
                    new BenchmarkResult("MATH-Vision", 52.4, "accuracy"),
                    new BenchmarkResult("MedXPertQA MM", 23.5, "accuracy"),
                    new BenchmarkResult("OmniDocBench 1.5", 0.290, "average edit distance (lower is better)"),
                    new BenchmarkResult("CoVoST", 33.47, "score"),
                    new BenchmarkResult("FLEURS", 0.09, "error rate (lower is better)"),
                    new BenchmarkResult("MRCR v2, 8-needle, 128K", 19.1, "average"),
                ])),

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
