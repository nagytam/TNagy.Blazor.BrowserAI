using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Providers;

/// <summary>Gemini Nano through Chrome's Prompt API. The model is built into Chrome and downloaded once, from a user gesture.</summary>
public sealed class PromptApiRuntimeProvider : IBrowserRuntimeProvider
{
    public string RuntimeId => BrowserRuntimes.PromptApi;

    public string Name => "Chrome built-in model (Prompt API)";

    public BrowserRuntimeStatus GetStatus(BrowserProbeResult probe)
    {
        // The built-in model is a Chrome feature on desktop. The identity is read from the user agent, so an unidentified
        // browser is not blocked here; the feature check below still decides for it.
        var browser = probe.Browser;
        if (browser is { Mobile: true })
        {
            return Status(BrowserRuntimeState.Unavailable, $"The built-in model is not offered on mobile browsers ({browser.Name} here).");
        }

        if (browser is { Engine: not "Chromium" and not "unknown" })
        {
            return Status(BrowserRuntimeState.Unavailable, $"The built-in model is a Chrome feature, and this browser is {browser.Name}.");
        }

        var api = probe.PromptApi;
        if (!api.Supported)
        {
            return Status(BrowserRuntimeState.Unavailable, "This browser has no Prompt API. Use Chrome 138 or newer.");
        }

        // The browser reports an error when it cannot answer the availability question; that is shown, not read as "unavailable".
        if (api.Error is not null)
        {
            return Status(BrowserRuntimeState.Unavailable, $"Chrome could not say whether Gemini Nano is available: {api.Error}");
        }

        return api.Availability switch
        {
            "available" => Status(BrowserRuntimeState.Available, "Gemini Nano is ready on this device."),
            "downloadable" => Status(BrowserRuntimeState.Downloadable, "Gemini Nano must be downloaded first. Loading starts the download, so press Load from a click."),
            "downloading" => Status(BrowserRuntimeState.Downloadable, "Gemini Nano is downloading. Loading waits until the download finishes."),
            _ => Status(BrowserRuntimeState.Unavailable, $"Gemini Nano is unavailable on this device ({api.Availability}). chrome://on-device-internals shows the reason."),
        };
    }

    private BrowserRuntimeStatus Status(BrowserRuntimeState state, string reason) => new(RuntimeId, Name, state, reason);
}

/// <summary>WebLLM (MLC). Its models need WebGPU, so the runtime is unavailable without a GPU adapter.</summary>
public sealed class WebLlmRuntimeProvider : IBrowserRuntimeProvider
{
    public string RuntimeId => BrowserRuntimes.WebLlm;

    public string Name => "WebLLM (MLC, WebGPU)";

    public BrowserRuntimeStatus GetStatus(BrowserProbeResult probe)
    {
        var gpu = probe.WebGpu;
        if (!gpu.Supported)
        {
            return Status(BrowserRuntimeState.Unavailable, "This browser has no WebGPU. Use Chrome 113 or newer, and check chrome://gpu for the WebGPU status.");
        }

        if (!gpu.Adapter)
        {
            return Status(BrowserRuntimeState.Unavailable, "WebGPU is present, but no GPU adapter is usable. Check chrome://gpu; this runtime needs WebGPU.");
        }

        return Status(
            BrowserRuntimeState.Available,
            gpu.ShaderF16
                ? "WebGPU is ready, with 16-bit shaders."
                : "WebGPU is ready. Without 16-bit shader support, 16-bit models load their 32-bit builds instead.");
    }

    private BrowserRuntimeStatus Status(BrowserRuntimeState state, string reason) => new(RuntimeId, Name, state, reason);
}

/// <summary>Transformers.js. It runs on WebGPU when there is an adapter, and on the CPU through WebAssembly otherwise.</summary>
public sealed class TransformersRuntimeProvider : IBrowserRuntimeProvider
{
    public string RuntimeId => BrowserRuntimes.Transformers;

    public string Name => "Transformers.js";

    public BrowserRuntimeStatus GetStatus(BrowserProbeResult probe) =>
        probe.WebGpu.Adapter
            ? Status(BrowserRuntimeState.Available, "WebGPU is ready, so models run on the GPU.")
            : Status(BrowserRuntimeState.Available, "No WebGPU adapter: models run on the CPU (WebAssembly), which is slower.");

    private BrowserRuntimeStatus Status(BrowserRuntimeState state, string reason) => new(RuntimeId, Name, state, reason);
}

/// <summary>
/// LiteRT-LM (@litert-lm/core). The Google guide does not state the browser requirements, so this runtime is treated as
/// needing WebGPU, like the other GPU runtimes, until it is verified on a device.
/// </summary>
public sealed class LiteRtLmRuntimeProvider : IBrowserRuntimeProvider
{
    public string RuntimeId => BrowserRuntimes.LiteRtLm;

    public string Name => "LiteRT-LM (Google, WebGPU)";

    public BrowserRuntimeStatus GetStatus(BrowserProbeResult probe)
    {
        var gpu = probe.WebGpu;
        if (!gpu.Supported || !gpu.Adapter)
        {
            return Status(BrowserRuntimeState.Unavailable, "LiteRT-LM is treated as needing WebGPU, and this browser has no usable GPU adapter. Check chrome://gpu.");
        }

        return Status(BrowserRuntimeState.Available, "WebGPU is ready for LiteRT-LM models.");
    }

    private BrowserRuntimeStatus Status(BrowserRuntimeState state, string reason) => new(RuntimeId, Name, state, reason);
}

/// <summary>wllama. It runs on WebAssembly, so it needs no GPU, and runs on any browser that has WebAssembly.</summary>
public sealed class WllamaRuntimeProvider : IBrowserRuntimeProvider
{
    public string RuntimeId => BrowserRuntimes.Wllama;

    public string Name => "wllama (llama.cpp, WebAssembly)";

    public BrowserRuntimeStatus GetStatus(BrowserProbeResult probe) =>
        Status(BrowserRuntimeState.Available, "Runs on the CPU through WebAssembly. It is slower than the GPU runtimes.");

    private BrowserRuntimeStatus Status(BrowserRuntimeState state, string reason) => new(RuntimeId, Name, state, reason);
}

/// <summary>
/// Transformers.js on the WebNN device. WebNN is experimental and the browser may pick a GPU, CPU or NPU device. The
/// runtime is offered when the browser exposes navigator.ml; a model may still fail to load if its config is not WebNN-ready.
/// </summary>
public sealed class WebNnRuntimeProvider : IBrowserRuntimeProvider
{
    public string RuntimeId => BrowserRuntimes.WebNn;

    public string Name => "WebNN (experimental, via Transformers.js)";

    public BrowserRuntimeStatus GetStatus(BrowserProbeResult probe) =>
        probe.WebNn
            ? Status(BrowserRuntimeState.Available, "This browser exposes WebNN. Experimental: a model needs a WebNN-ready config, and the browser chooses the device.")
            : Status(BrowserRuntimeState.Unavailable, "This browser has no WebNN (navigator.ml). Use a Chromium-based browser with WebNN enabled.");

    private BrowserRuntimeStatus Status(BrowserRuntimeState state, string reason) => new(RuntimeId, Name, state, reason);
}
