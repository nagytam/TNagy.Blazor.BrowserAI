using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Providers;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class BrowserDeviceReportTests
{
    // A Chromium desktop with a GPU, 8 GB of device memory and 8 cores.
    private static readonly BrowserHardwareProfile Gpu = new(
        Browser: "Chrome",
        Engine: "Chromium",
        Mobile: false,
        DeviceMemoryGb: 8,
        CpuCores: 8,
        GpuAdapter: true,
        ShaderF16: true,
        WebNn: false,
        WebNnDevices: [],
        PromptApiReady: true);

    private static readonly BrowserEnvironment Environment = new(
        new BrowserIdentity("Chrome", "131.0", "Chromium", "Linux", false),
        new MemoryProbe(8, 8),
        MemoryBudgetMb: 4096);

    private static readonly IReadOnlyList<BrowserRuntimeStatus> Runtimes =
    [
        new(BrowserRuntimes.PromptApi, "Chrome built-in model (Prompt API)", BrowserRuntimeState.Available, "Gemini Nano is ready."),
        new(BrowserRuntimes.WebLlm, "WebLLM (MLC, WebGPU)", BrowserRuntimeState.Available, "WebGPU is ready."),
    ];

    [TestMethod]
    public void From_ListsTheRunnableModelsByName()
    {
        var runnable = Listing("Runnable", BrowserRuntimes.WebLlm, 900, BrowserRuntimeState.Available);
        var blocked = Listing("Blocked", BrowserRuntimes.LiteRtLm, 2600, BrowserRuntimeState.Unavailable);

        var report = BrowserDeviceReport.From(Environment, Gpu, Runtimes, [runnable, blocked]);

        Assert.AreEqual("Runnable", report.RunnableModels.Single());
        Assert.AreEqual(2, report.TotalModels);
    }

    [TestMethod]
    public void From_ReportsTheCpuAndGpu()
    {
        var report = BrowserDeviceReport.From(Environment, Gpu, Runtimes, []);

        var cpu = Find(report.Processors, "CPU");
        var gpu = Find(report.Processors, "GPU");
        Assert.AreEqual("8 logical cores", cpu.Value);
        Assert.AreEqual(true, cpu.Available);
        Assert.AreEqual(true, gpu.Available);
        StringAssert.Contains(gpu.Value, "16-bit shaders");
    }

    [TestMethod]
    public void From_WithoutAGpuAdapter_ReportsTheGpuAsMissing()
    {
        var report = BrowserDeviceReport.From(Environment, Gpu with { GpuAdapter = false, ShaderF16 = false }, Runtimes, []);

        var gpu = Find(report.Processors, "GPU");
        Assert.AreEqual(false, gpu.Available);
        Assert.AreEqual(false, Find(report.Interfaces, "WebGPU").Available);
    }

    [TestMethod]
    public void From_WithoutWebNn_ReportsTheNpuAsNotReachable()
    {
        var report = BrowserDeviceReport.From(Environment, Gpu, Runtimes, []);

        var npu = Find(report.Processors, "NPU");
        Assert.AreEqual(false, npu.Available);
        StringAssert.Contains(npu.Value, "WebNN is not supported");
    }

    [TestMethod]
    public void From_WebNnWithNpu_ReportsTheNpuAsOpened()
    {
        var hardware = Gpu with { WebNn = true, WebNnDevices = ["npu", "gpu", "cpu"] };

        var report = BrowserDeviceReport.From(Environment, hardware, Runtimes, []);

        Assert.AreEqual(true, Find(report.Processors, "NPU").Available);
        Assert.AreEqual(true, Find(report.Interfaces, "WebNN").Available);
    }

    [TestMethod]
    public void From_TpuIsNeverDetected()
    {
        var report = BrowserDeviceReport.From(Environment, Gpu, Runtimes, []);

        var tpu = Find(report.Processors, "TPU");
        Assert.IsNull(tpu.Available);
        StringAssert.Contains(tpu.Value, "do not expose");
        Assert.AreEqual("Not exposed", tpu.Status);
    }

    [TestMethod]
    public void From_NoDeviceMemoryReported_SaysSo()
    {
        var environment = Environment with { Memory = new MemoryProbe(null, 4), MemoryBudgetMb = null };

        var report = BrowserDeviceReport.From(environment, Gpu with { DeviceMemoryGb = null, CpuCores = 4 }, Runtimes, []);

        StringAssert.Contains(Find(report.Memory, "Device memory").Value, "Not reported");
        StringAssert.Contains(Find(report.Memory, "Budget per model").Value, "No limit");
    }

    [TestMethod]
    public void From_ReportsThePromptApiFromItsRuntime()
    {
        var downloadable = Runtimes.Select(runtime => runtime.RuntimeId == BrowserRuntimes.PromptApi
            ? runtime with { State = BrowserRuntimeState.Downloadable }
            : runtime).ToList();

        var report = BrowserDeviceReport.From(Environment, Gpu, downloadable, []);

        var promptApi = Find(report.Interfaces, "Built-in model (Prompt API)");
        Assert.IsNull(promptApi.Available);
        StringAssert.Contains(promptApi.Value, "download");
    }

    [TestMethod]
    public void Status_ReadsAsAWordForEachState()
    {
        var report = BrowserDeviceReport.From(Environment, Gpu with { GpuAdapter = false, ShaderF16 = false }, Runtimes, []);

        Assert.AreEqual("Available", Find(report.Processors, "CPU").Status);
        Assert.AreEqual("Missing", Find(report.Processors, "GPU").Status);
        Assert.AreEqual("Missing", Find(report.Processors, "NPU").Status);
        Assert.AreEqual("", Find(report.Memory, "Device memory").Status);
    }

    [TestMethod]
    public void From_DescribesTheBrowser()
    {
        var report = BrowserDeviceReport.From(Environment, Gpu, Runtimes, []);

        Assert.AreEqual("Chrome 131.0 · Linux · desktop", report.Browser);
    }

    private static DeviceFeature Find(IEnumerable<DeviceFeature> features, string name) =>
        features.Single(feature => feature.Name == name);

    private static BrowserModelListing Listing(string name, string runtimeId, double memoryMb, BrowserRuntimeState state)
    {
        var model = TestModels.WithMemory(memoryMb) with { Id = name, Name = name, Runtime = runtimeId };
        var status = new BrowserRuntimeStatus(runtimeId, runtimeId, state, "reason");
        return new BrowserModelListing(model, status);
    }
}
