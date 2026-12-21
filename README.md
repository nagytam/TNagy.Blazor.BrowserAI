# TNagy.Blazor.BrowserAI

Razor components and services that list, load and chat with small language models that run **in the browser**, for Blazor
Server and Blazor WebAssembly apps.

Supported runtimes:

| Runtime | Models | Needs |
| --- | --- | --- |
| Chrome built-in model (Prompt API) | Gemini Nano | Chrome 138+ desktop |
| WebLLM (MLC) | Qwen, Llama builds | WebGPU |
| Transformers.js | ONNX models | WebGPU, or CPU fallback |
| LiteRT-LM | `.litertlm` models (Gemma) | WebGPU |
| wllama (llama.cpp) | GGUF models | WebAssembly |
| WebNN (experimental) | ONNX models | `navigator.ml` |
| OpenAI-compatible endpoints | Any model the endpoint lists | CORS on the endpoint |

## Install

```bash
dotnet add package TNagy.Blazor.BrowserAI
```

## Register

```csharp
builder.Services.AddBrowserModels(options =>
{
    options.MemoryBudgetFraction = 0.5;
});
```

Add the component to a page:

```razor
<BrowserAiPanel SystemPrompt="You are a helpful assistant." />
```

The library's JavaScript is served from `_content/TNagy.Blazor.BrowserAI/`; the page must allow it to load the runtimes from
`esm.run` (WebLLM, Transformers.js, LiteRT-LM and wllama) when those runtimes are used.

## Choosing a model

Each catalog model has a `Type` (`Instruct` or `Reasoning`) and a `Score` (0 to 100). The scores are editorial estimates that
rank the models by size and family; they are not measured benchmarks, so replace them in `BrowserModelOptions.Models` if you
have your own.

`GetRecommendationAsync` (on `IBrowserModelService`) picks the best model this device can run. It starts from the score and
adjusts it for the hardware: +10 when the runtime uses the GPU (WebGPU), the NPU (WebNN) or Chrome's built-in accelerator;
-5 when it runs on the CPU; -10 for experimental WebNN; -3 when the model needs more than three quarters of the memory budget; -5 for a model over
1 B parameters on two CPU cores or fewer. Endpoint models are not ranked. `GetHardwareAsync` returns the profile it reads:
CPU cores, memory, WebGPU, the WebNN devices (`npu`, `gpu`, `cpu`) and the browser. Browsers do not expose a TPU to web pages, so
a TPU is not detected.

`BrowserBestModel` shows the recommended model by name, with a button to load it. `BrowserDeviceCapabilities` shows what this
device can do: the browser, memory, CPU, GPU, NPU and TPU, the browser interfaces (Prompt API, WebGPU, WebNN) and the models that
can run here. Both are sections of `BrowserAiPanel`, and they can also be used on their own. Colours come from `--bm-*` CSS
custom properties, which a host can override, and the panel follows the visitor's dark-mode setting.

## Notes

- Services are scoped: in Blazor Server each circuit has its own loaded model.
- Tool use is text-based (`<tool_call>` blocks), so it works with every runtime. `CurrentTimeTool` is included by default.
- An API key entered for an endpoint is kept in memory for the session only.

## License

MIT. See [LICENSE](LICENSE). The third-party runtimes and models that the library uses, with their licences, are listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
