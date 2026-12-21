using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Models;

/// <summary>
/// The browser and the hardware features the model selector reads. Browsers expose the CPU, the GPU (WebGPU) and the NPU
/// (through WebNN's "npu" device type). No browser exposes a TPU to a web page, so a TPU is not part of the profile.
/// Every field is the probe's answer; a field the page could not read is false, zero or null.
/// </summary>
/// <param name="Browser">The browser's name, or "Unknown".</param>
/// <param name="Engine">Chromium, Gecko, WebKit or unknown.</param>
/// <param name="Mobile">Whether the browser runs on a phone or tablet.</param>
/// <param name="DeviceMemoryGb">navigator.deviceMemory, the total device memory (Chromium only), or null.</param>
/// <param name="CpuCores">navigator.hardwareConcurrency, the logical CPU cores, or null.</param>
/// <param name="GpuAdapter">Whether WebGPU has a usable GPU adapter.</param>
/// <param name="ShaderF16">Whether the GPU adapter supports 16-bit shaders.</param>
/// <param name="WebNn">Whether the browser exposes WebNN (navigator.ml).</param>
/// <param name="WebNnDevices">The WebNN device types that opened here: "npu", "gpu", "cpu". Empty when unknown.</param>
/// <param name="PromptApiReady">Whether Chrome's built-in model is ready on this device.</param>
public sealed record BrowserHardwareProfile(
    string Browser,
    string Engine,
    bool Mobile,
    double? DeviceMemoryGb,
    int? CpuCores,
    bool GpuAdapter,
    bool ShaderF16,
    bool WebNn,
    IReadOnlyList<string> WebNnDevices,
    bool PromptApiReady)
{
    /// <summary>Whether WebNN opened an NPU device.</summary>
    public bool Npu => WebNnDevices.Contains("npu", StringComparer.Ordinal);

    /// <summary>Whether WebNN opened a GPU device.</summary>
    public bool WebNnGpu => WebNnDevices.Contains("gpu", StringComparer.Ordinal);

    /// <summary>Reads the profile from a probe. A probe that could not be made gives an empty profile.</summary>
    public static BrowserHardwareProfile From(BrowserProbeResult? probe) => new(
        Browser: probe?.Browser?.Name ?? "Unknown",
        Engine: probe?.Browser?.Engine ?? "unknown",
        Mobile: probe?.Browser?.Mobile ?? false,
        DeviceMemoryGb: probe?.Memory?.DeviceMemoryGb,
        CpuCores: probe?.Memory?.CpuCores,
        GpuAdapter: probe?.WebGpu.Adapter ?? false,
        ShaderF16: probe?.WebGpu.ShaderF16 ?? false,
        WebNn: probe?.WebNn ?? false,
        WebNnDevices: probe?.WebNnDevices ?? [],
        PromptApiReady: probe?.PromptApi.Availability == "available");
}
