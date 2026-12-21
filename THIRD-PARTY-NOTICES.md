# Third-party notices

TNagy.Blazor.BrowserAI is released under the MIT License (see [LICENSE](LICENSE)). It uses the third-party components listed
here. Their licence texts are in the [licenses](licenses) folder, and the package ships this file and that folder.

## How the components reach your app

- **Code loaded at run time.** The library does not bundle the JavaScript of the runtimes. The worker
  (`wwwroot/ai-browser-models-worker.js`) imports the modules listed below from `https://esm.run` when a model that needs them
  is loaded. Each module is pinned to the exact version in the table, so the code that runs is the code listed here.
- **NuGet dependency.** `Microsoft.AspNetCore.Components.Web` is installed with the package.
- **Not shipped.** The test packages (MSTest and the test SDK) are used only to build and test the library. They are not in the
  package.

## Runtime JavaScript

| Component | Version | Licence | Source | Licence file |
| --- | --- | --- | --- | --- |
| `@mlc-ai/web-llm` (WebLLM) | 0.2.89 | Apache-2.0 | https://github.com/mlc-ai/web-llm | [licenses/web-llm-LICENSE.txt](licenses/web-llm-LICENSE.txt) |
| `@huggingface/transformers` (Transformers.js) | 4.3.2 | Apache-2.0 | https://github.com/huggingface/transformers.js | [licenses/transformers-LICENSE.txt](licenses/transformers-LICENSE.txt) |
| `@litert-lm/core` (LiteRT-LM) | 0.21.0 | Apache-2.0 | https://github.com/google-ai-edge/LiteRT-LM | The npm package ships no licence file. The licence is the Apache License 2.0; the standard text is in [licenses/transformers-LICENSE.txt](licenses/transformers-LICENSE.txt). |
| `@wllama/wllama` (wllama, llama.cpp for WebAssembly) | 3.6.1 | MIT | https://github.com/ngxson/wllama | [licenses/wllama-LICENCE.txt](licenses/wllama-LICENCE.txt) |

Copyright notices:

- `@wllama/wllama`: Copyright (c) 2024 Xuan Son NGUYEN.
- The other packages state their copyright in their licence files.

## NuGet dependency

| Package | Version | Licence |
| --- | --- | --- |
| `Microsoft.AspNetCore.Components.Web` | 11.0.1 | MIT, © Microsoft Corporation |

## Models

The library does not contain model weights. A visitor who loads a model downloads it from its host, and the model's own licence
applies to that use. The table gives the licence of the upstream model that each catalog entry is built from. The catalog
conversions (MLC, ONNX, GGUF and LiteRT-LM builds) state no licence of their own, or repeat the upstream one, so check the
upstream model before you redistribute or fine-tune one.

| Catalog entry | Published by | Derived from | Licence |
| --- | --- | --- | --- |
| Gemini Nano (Prompt API) | Google, built into Chrome | Not applicable | Google's terms for Chrome's built-in model. Not distributed here. |
| Qwen 2.5 0.5B (WebLLM) | mlc-ai | Qwen/Qwen2.5-0.5B-Instruct | Apache-2.0 |
| Llama 3.2 1B (WebLLM) | mlc-ai | meta-llama/Llama-3.2-1B-Instruct | Llama 3.2 Community License (gated). Requires the "Built with Llama" notice and the licence's acceptable-use policy. |
| Qwen 3 0.6B (Transformers.js) | onnx-community | Qwen/Qwen3-0.6B | Apache-2.0 |
| Qwen 2.5 0.5B (Transformers.js, ONNX, WebNN) | onnx-community | Qwen/Qwen2.5-0.5B-Instruct | Apache-2.0 |
| Gemma 4 E2B (LiteRT-LM) | litert-community | google/gemma-4-E2B-it | Apache-2.0 (as stated on the model card) |
| Qwen 2.5 0.5B (wllama, GGUF) | Qwen | Qwen/Qwen2.5-0.5B-Instruct-GGUF | Apache-2.0 |

The Llama 3.2 licence text is available from https://www.llama.com/llama3_2/license/ and is not copied into this repository.

## Keeping this file current

When a pinned version changes in `wwwroot/ai-browser-models-worker.js`, or a model is added to
`Providers/BrowserModelCatalog.cs`:

1. Update the row in the table above, and replace the licence file in `licenses/` with the one from the new package version.
2. Check the licence of any new model and add a row to the models table.
