using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Providers;

/// <summary>The runtime ids. A catalog model names one of them in <see cref="BrowserModelDescriptor.Runtime"/>.</summary>
public static class BrowserRuntimes
{
    /// <summary>Chrome's built-in model, Gemini Nano, through the Prompt API (window.LanguageModel).</summary>
    public const string PromptApi = "prompt-api";

    /// <summary>MLC's WebLLM engine, which runs prebuilt models on WebGPU.</summary>
    public const string WebLlm = "webllm";

    /// <summary>Hugging Face's Transformers.js, which runs ONNX models on WebGPU, or on the CPU when there is no GPU adapter.</summary>
    public const string Transformers = "transformers";

    /// <summary>Google's LiteRT-LM engine (@litert-lm/core), which runs .litertlm models such as Gemma.</summary>
    public const string LiteRtLm = "litert-lm";

    /// <summary>wllama, llama.cpp compiled to WebAssembly. It runs GGUF models on the CPU.</summary>
    public const string Wllama = "wllama";

    /// <summary>Transformers.js on the WebNN device, which runs ONNX models through the browser's Web Neural Network API.</summary>
    public const string WebNn = "webnn";
}

/// <summary>
/// Decides whether one runtime can run on this device. Register an implementation with the DI container to add a runtime;
/// the runtime's models are then added to the catalog through <c>BrowserModelOptions.Models</c>.
/// </summary>
public interface IBrowserRuntimeProvider
{
    string RuntimeId { get; }

    string Name { get; }

    BrowserRuntimeStatus GetStatus(BrowserProbeResult probe);
}
