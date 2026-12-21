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

## Notes

- Services are scoped: in Blazor Server each circuit has its own loaded model.
- Tool use is text-based (`<tool_call>` blocks), so it works with every runtime. `CurrentTimeTool` is included by default.
- An API key entered for an endpoint is kept in memory for the session only.

## License

MIT. See [LICENSE](LICENSE). The third-party runtimes and models that the library uses, with their licences, are listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
