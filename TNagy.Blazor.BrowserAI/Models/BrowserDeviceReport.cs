using TNagy.Blazor.BrowserAI.Providers;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Models;

/// <summary>
/// One feature of the device report: what the browser reports about it, and whether it is usable here.
/// </summary>
/// <param name="Name">The feature's name, such as "GPU".</param>
/// <param name="Value">What the browser reports, in plain words.</param>
/// <param name="Available">
/// True when the feature is usable here, false when it is missing, and null when the browser did not report it or cannot expose it.
/// </param>
/// <param name="StatusOverride">
/// A status word in place of the one <see cref="Available"/> implies, such as "Download needed". An empty string hides the status,
/// which is used for facts that are not a yes or no, such as memory.
/// </param>
public sealed record DeviceFeature(string Name, string Value, bool? Available, string? StatusOverride = null)
{
    /// <summary>The status word shown with the feature: "Available", "Missing" or "Unknown", unless overridden.</summary>
    public string Status => StatusOverride ?? Available switch
    {
        true => "Available",
        false => "Missing",
        _ => "Unknown",
    };
}

/// <summary>
/// What this browser can do on this device, arranged for display: the browser, its memory, the processors (CPU, GPU, NPU, TPU),
/// the browser interfaces (Prompt API, WebGPU, WebNN) and the models that can run here. It is built from the probe's answers and
/// holds no JavaScript, so it is tested without a browser. The picker already lists each runtime's state, so it is not repeated here.
/// </summary>
/// <param name="Browser">The browser, its version and platform, in words.</param>
/// <param name="Memory">The device memory and the budget one model may use.</param>
/// <param name="Processors">The CPU, GPU, NPU and TPU.</param>
/// <param name="Interfaces">The browser interfaces the runtimes use: the Prompt API, WebGPU and WebNN.</param>
/// <param name="RunnableModels">The names of the models that can load here, endpoint models included.</param>
/// <param name="TotalModels">How many models are listed, runnable or not.</param>
public sealed record BrowserDeviceReport(
    string Browser,
    IReadOnlyList<DeviceFeature> Memory,
    IReadOnlyList<DeviceFeature> Processors,
    IReadOnlyList<DeviceFeature> Interfaces,
    IReadOnlyList<string> RunnableModels,
    int TotalModels)
{
    /// <summary>Builds the report from what the service reported. Each argument is the service's own answer for this device.</summary>
    public static BrowserDeviceReport From(
        BrowserEnvironment environment,
        BrowserHardwareProfile hardware,
        IReadOnlyList<BrowserRuntimeStatus> runtimes,
        IReadOnlyList<BrowserModelListing> models)
    {
        var runnable = models.Where(listing => listing.IsRunnable).Select(listing => listing.Model.Name).ToList();

        return new BrowserDeviceReport(
            Browser: DescribeBrowser(environment, hardware),
            Memory:
            [
                new DeviceFeature(
                    "Device memory",
                    environment.Memory?.DeviceMemoryGb is double gb ? $"{gb:0.##} GB" : "Not reported by this browser",
                    null,
                    StatusOverride: string.Empty),
                new DeviceFeature(
                    "Budget per model",
                    environment.MemoryBudgetMb is double mb ? $"{mb:N0} MB" : "No limit, because memory is not reported",
                    null,
                    StatusOverride: string.Empty),
            ],
            Processors:
            [
                new DeviceFeature(
                    "CPU",
                    hardware.CpuCores is int cores ? $"{cores} logical cores" : "Core count not reported",
                    hardware.CpuCores is null ? null : true),
                new DeviceFeature(
                    "GPU",
                    hardware.GpuAdapter
                        ? (hardware.ShaderF16 ? "WebGPU adapter, with 16-bit shaders" : "WebGPU adapter, without 16-bit shaders")
                        : "No usable WebGPU adapter",
                    hardware.GpuAdapter),
                Npu(hardware),
                new DeviceFeature("TPU", "Browsers do not expose TPUs to web pages", null, StatusOverride: "Not exposed"),
            ],
            Interfaces:
            [
                PromptApi(runtimes),
                new DeviceFeature("WebGPU", hardware.GpuAdapter ? "Usable adapter found" : "No usable adapter", hardware.GpuAdapter),
                new DeviceFeature("WebNN", hardware.WebNn ? "Supported by this browser" : "Not supported by this browser", hardware.WebNn),
            ],
            RunnableModels: runnable,
            TotalModels: models.Count);
    }

    private static string DescribeBrowser(BrowserEnvironment environment, BrowserHardwareProfile hardware)
    {
        if (environment.Browser is not { Name: not "Unknown" } identity)
        {
            return hardware.Browser != "Unknown" ? hardware.Browser : "Unidentified browser";
        }

        var version = identity.Version is null ? string.Empty : " " + identity.Version;
        var kind = identity.Mobile ? "mobile" : "desktop";
        return $"{identity.Name}{version} · {identity.Platform} · {kind}";
    }

    private static DeviceFeature Npu(BrowserHardwareProfile hardware)
    {
        if (!hardware.WebNn)
        {
            return new DeviceFeature("NPU", "WebNN is not supported, so no NPU is reachable", false);
        }

        if (hardware.Npu)
        {
            return new DeviceFeature("NPU", "Reachable through WebNN", true);
        }

        return hardware.WebNnDevices.Count == 0
            ? new DeviceFeature("NPU", "Not checked", null)
            : new DeviceFeature("NPU", "Not found through WebNN", false);
    }

    private static DeviceFeature PromptApi(IReadOnlyList<BrowserRuntimeStatus> runtimes)
    {
        var status = runtimes.FirstOrDefault(runtime => runtime.RuntimeId == BrowserRuntimes.PromptApi);
        if (status is null)
        {
            return new DeviceFeature("Built-in model (Prompt API)", "Not checked", null);
        }

        return status.State switch
        {
            BrowserRuntimeState.Available => new DeviceFeature("Built-in model (Prompt API)", "Gemini Nano is ready", true),
            BrowserRuntimeState.Downloadable => new DeviceFeature(
                "Built-in model (Prompt API)", "Gemini Nano needs a download first", null, StatusOverride: "Download needed"),
            _ => new DeviceFeature("Built-in model (Prompt API)", "Not offered on this device", false),
        };
    }
}
