// Runs WebLLM (MLC), Transformers.js (WebGPU, CPU and WebNN), LiteRT-LM and wllama models in a dedicated worker, so inference
// never blocks the page. The page
// (ai-browser-models.js) sends { id, type: "boot" | "ask" | "stop", ... } and gets back { id, ok, result | error }, or
// { type: "progress", id, progress, text } while a model loads. An "interrupt" message has no id and no reply.
const webLlmUrl = "https://esm.run/@mlc-ai/web-llm@0.2.89";
// Every CDN module is pinned to an exact version, and the versions are the ones listed in THIRD-PARTY-NOTICES.md.
const transformersUrl = "https://esm.run/@huggingface/transformers@4.3.2";
const liteRtUrl = "https://esm.run/@litert-lm/core@0.21.0";
// wllama 3.6.1 has no package-root entry, and its wasm file is not served by esm.run, so both come from their own paths.
const wllamaUrl = "https://esm.run/@wllama/wllama@3.6.1/esm/index.js";
const wllamaWasmUrl = "https://cdn.jsdelivr.net/npm/@wllama/wllama@3.6.1/esm/wasm/wllama.wasm";
let webLlm = null;
let transformers = null;
let liteRt = null;
let wllama = null;
let active = null;

const loaders = {
    webllm: async (modelId, progress) => {
        await requireWebGpu();
        const webLlmId = await webLlmBuildFor(modelId, progress);
        progress(0, "Loading the WebLLM engine");
        webLlm ??= await import(webLlmUrl);
        const engine = await webLlm.CreateMLCEngine(webLlmId, {
            initProgressCallback: (update) => progress(update.progress, update.text),
        });
        const record = webLlm.prebuiltAppConfig?.model_list?.find((entry) => entry.model_id === webLlmId);
        return {
            facts: { vision: null, audio: null, contextWindowTokens: record?.overrides?.context_window_size ?? null, device: "gpu" },
            async generate(messages, options) {
                const reply = await engine.chat.completions.create({
                    messages,
                    max_tokens: options.maxTokens ?? 512,
                    temperature: options.temperature ?? 0.7,
                });
                return reply.choices[0].message.content ?? "";
            },
            interrupt() {
                engine.interruptGenerate();
            },
            async unload() {
                engine.interruptGenerate();
                await engine.unload();
            },
        };
    },

    // Runs on WebGPU when the browser has an adapter. Otherwise it runs on the CPU through WebAssembly, which needs no GPU
    // but is slower and uses the 8-bit file instead of the 4-bit one. Transformers.js cannot interrupt a generation.
    transformers: async (modelId, progress) => {
        progress(0, "Checking for WebGPU");
        const onGpu = (await webGpuAdapter()) !== null;
        progress(0, onGpu ? "Loading on WebGPU" : "No WebGPU adapter: loading on the CPU (WebAssembly), which is slower");
        transformers ??= await import(transformersUrl);
        const options = {
            progress_callback: (update) => {
                if (update.status === "progress") {
                    progress(update.progress / 100, update.file ?? "Loading");
                }
            },
        };
        const generator = await transformers.pipeline("text-generation", modelId, onGpu
            ? { ...options, device: "webgpu", dtype: "q4" }
            : { ...options, device: "wasm", dtype: "q8" });
        return {
            facts: { vision: null, audio: null, contextWindowTokens: null, device: onGpu ? "gpu" : "cpu" },
            async generate(messages, options) {
                const output = await generator(messages, {
                    max_new_tokens: options.maxTokens ?? 512,
                    temperature: options.temperature ?? 0.7,
                    do_sample: true,
                });
                const turns = output[0].generated_text;
                return turns[turns.length - 1].content ?? "";
            },
            interrupt() {},
            async unload() {
                await generator.dispose();
            },
        };
    },

    // Transformers.js on the WebNN device. WebNN is experimental: the model's config needs free dimension overrides, and the
    // browser picks the device. A model that lacks them fails here, and the error is shown to the visitor.
    webnn: async (modelId, progress) => {
        if (typeof navigator.ml === "undefined") {
            throw new Error("This browser has no WebNN (navigator.ml), so this model cannot run here.");
        }

        progress(0, "Loading on WebNN");
        transformers ??= await import(transformersUrl);
        const generator = await transformers.pipeline("text-generation", modelId, {
            device: "webnn",
            dtype: "q4",
            progress_callback: (update) => {
                if (update.status === "progress") {
                    progress(update.progress / 100, update.file ?? "Loading");
                }
            },
        });
        return {
            facts: { vision: null, audio: null, contextWindowTokens: null, device: "webnn" },
            async generate(messages, options) {
                const output = await generator(messages, {
                    max_new_tokens: options.maxTokens ?? 512,
                    temperature: options.temperature ?? 0.7,
                    do_sample: true,
                });
                const turns = output[0].generated_text;
                return turns[turns.length - 1].content ?? "";
            },
            interrupt() {},
            async unload() {
                await generator.dispose();
            },
        };
    },

    // LiteRT-LM (@litert-lm/core). The model is a .litertlm file, given as a URL or an hf:// URI. The browser requirements are
    // not stated by the guide, so the page treats the runtime as needing WebGPU. Each reply opens a conversation that starts
    // from the system prompt; the earlier turns are written into the prompt, as the Prompt API runtime does.
    "litert-lm": async (modelId, progress) => {
        await requireWebGpu();
        progress(0, "Loading the LiteRT-LM engine");
        liteRt ??= await import(liteRtUrl);
        const engine = await liteRt.Engine.create({
            model: modelId,
            mainExecutorSettings: { maxNumTokens: 8192 },
        });
        let conversation = null;
        return {
            facts: { vision: null, audio: null, contextWindowTokens: null, device: "gpu" },
            async generate(messages, options) {
                const { system, prompt } = promptFrom(messages);
                conversation = await engine.createConversation({
                    ...(system ? { preface: { messages: [{ role: "system", content: system }] } } : {}),
                    sessionConfig: { maxOutputTokens: options.maxTokens ?? 512 },
                });
                try {
                    const response = await conversation.sendMessage(prompt);
                    return response.content[0]?.text ?? "";
                } finally {
                    conversation = null;
                }
            },
            interrupt() {
                conversation?.cancel();
            },
            async unload() {
                conversation?.cancel();
                await engine.delete();
            },
        };
    },

    // wllama (llama.cpp in WebAssembly). The model is a GGUF file given by URL. wllama documents no unload call, so the page
    // ends the worker when the model is unloaded, which frees the model's memory with it.
    wllama: async (modelId, progress) => {
        progress(0, "Loading the wllama engine");
        const wllamaModule = await import(wllamaUrl);
        wllama = new wllamaModule.Wllama({ default: wllamaWasmUrl, "single-thread/wllama.wasm": wllamaWasmUrl });
        await wllama.loadModelFromUrl(modelId, {
            progressCallback: ({ loaded, total }) => progress(total ? loaded / total : 0, "Downloading the model"),
        });
        return {
            facts: { vision: null, audio: null, contextWindowTokens: null, device: "cpu" },
            async generate(messages, options) {
                const reply = await wllama.createChatCompletion({
                    messages,
                    max_tokens: options.maxTokens ?? 512,
                    temperature: options.temperature ?? 0.7,
                });
                return reply.choices[0]?.message?.content ?? "";
            },
            interrupt() {},
            async unload() {},
        };
    },
};

// The system prompt and the prompt text for one generation. The earlier turns are written into the prompt as text.
function promptFrom(messages) {
    const system = messages.filter((message) => message.role === "system").map((message) => message.content).join("\n\n");
    const turns = messages.filter((message) => message.role !== "system");
    const latest = turns[turns.length - 1]?.content ?? "";
    const earlier = turns.slice(0, -1).map((message) => `${message.role === "user" ? "User" : "Assistant"}: ${message.content}`);
    const prompt = earlier.length === 0
        ? latest
        : `Earlier in this conversation:\n${earlier.join("\n")}\n\nThe latest message:\n${latest}`;
    return { system, prompt };
}

// A q4f16_1 build keeps its shaders in 16-bit floats, which needs the shader-f16 WebGPU feature. Without it the shaders fail
// to compile, so the model falls back to its q4f32_1 build: the same weights in 32-bit floats, which uses more GPU memory.
async function webLlmBuildFor(modelId, progress) {
    if (!modelId.includes("q4f16_1")) {
        return modelId;
    }

    const adapter = await webGpuAdapter();
    if (adapter?.features.has("shader-f16")) {
        return modelId;
    }

    progress(0, "This GPU lacks shader-f16, so loading the 32-bit build of the model");
    return modelId.replace("q4f16_1", "q4f32_1");
}

async function webGpuAdapter() {
    if (!navigator.gpu) {
        return null;
    }

    try {
        return await navigator.gpu.requestAdapter();
    } catch {
        return null;
    }
}

async function requireWebGpu() {
    if (!navigator.gpu) {
        throw new Error("This browser has no WebGPU. Use Chrome 113 or newer, and check chrome://gpu for the WebGPU status.");
    }

    if ((await webGpuAdapter()) === null) {
        throw new Error("WebGPU is present, but no GPU adapter is usable. Check chrome://gpu for the WebGPU and Vulkan status. This model needs WebGPU.");
    }
}

async function stopActive() {
    if (!active) {
        return false;
    }

    const stopped = active;
    active = null;
    await stopped.unload();
    return true;
}

self.onmessage = async (event) => {
    const { id, type } = event.data;
    if (type === "interrupt") {
        active?.interrupt();
        return;
    }

    const progress = (value, text) => self.postMessage({ type: "progress", id, progress: value, text });
    try {
        let result;
        if (type === "boot") {
            const load = loaders[event.data.runtime];
            if (!load) {
                throw new Error(`Unknown browser runtime: ${event.data.runtime}`);
            }

            await stopActive();
            active = await load(event.data.modelId, progress);
            result = active.facts;
        } else if (type === "ask") {
            if (!active) {
                throw new Error("No model is loaded.");
            }

            result = await active.generate(event.data.messages, event.data.options ?? {});
        } else if (type === "stop") {
            result = await stopActive();
        } else {
            throw new Error(`Unknown worker message: ${type}`);
        }

        self.postMessage({ id, ok: true, result });
    } catch (error) {
        self.postMessage({ id, ok: false, error: String(error?.message ?? error) });
    }
};
