using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Providers;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class BrowserModelSelectorTests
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
        PromptApiReady: false);

    private static readonly BrowserHardwareProfile CpuOnly = Gpu with { GpuAdapter = false, ShaderF16 = false };

    [TestMethod]
    public void Select_NoRunnableModel_ReturnsNull()
    {
        var listing = Listing("a", BrowserRuntimes.WebLlm, 900, 60, BrowserRuntimeState.Unavailable);

        Assert.IsNull(BrowserModelSelector.Select([listing], Gpu));
    }

    [TestMethod]
    public void Select_NoModels_ReturnsNull()
    {
        Assert.IsNull(BrowserModelSelector.Select([], Gpu));
    }

    [TestMethod]
    public void Select_BothOnTheGpu_PrefersTheHigherScore()
    {
        var low = Listing("low", BrowserRuntimes.WebLlm, 900, 50);
        var high = Listing("high", BrowserRuntimes.WebLlm, 900, 60);

        var pick = BrowserModelSelector.Select([low, high], Gpu);

        Assert.AreEqual("high", pick?.Listing.Model.Id);
    }

    [TestMethod]
    public void Select_AcceleratedModel_BeatsCpuModelWithAHigherScore()
    {
        var gpuModel = Listing("gpu", BrowserRuntimes.Transformers, 900, 60);
        var cpuModel = Listing("cpu", BrowserRuntimes.Wllama, 700, 70);

        var pick = BrowserModelSelector.Select([gpuModel, cpuModel], Gpu);

        Assert.AreEqual("gpu", pick?.Listing.Model.Id);
    }

    [TestMethod]
    public void Select_WithoutAGpu_PicksTheCpuModelThatRuns()
    {
        var gpuOnly = Listing("gpu", BrowserRuntimes.LiteRtLm, 2600, 75, BrowserRuntimeState.Unavailable);
        var cpuModel = Listing("cpu", BrowserRuntimes.Transformers, 900, 55);

        var pick = BrowserModelSelector.Select([gpuOnly, cpuModel], CpuOnly);

        Assert.AreEqual("cpu", pick?.Listing.Model.Id);
        StringAssert.Contains(pick!.Reason, "CPU");
    }

    [TestMethod]
    public void Select_ExperimentalWebNn_LosesToAStableRuntimeWithTheSameScore()
    {
        var hardware = Gpu with { WebNn = true, WebNnDevices = ["npu", "gpu", "cpu"] };
        var webNn = Listing("webnn", BrowserRuntimes.WebNn, 900, 55);
        var stable = Listing("stable", BrowserRuntimes.Transformers, 900, 55);

        var pick = BrowserModelSelector.Select([webNn, stable], hardware);

        Assert.AreEqual("stable", pick?.Listing.Model.Id);
    }

    [TestMethod]
    public void Rate_WebNnOnTheNpu_IsAcceleratedAndExperimental()
    {
        var hardware = Gpu with { WebNn = true, WebNnDevices = ["npu"] };
        var rated = BrowserModelSelector.Rate(Listing("webnn", BrowserRuntimes.WebNn, 900, 55), hardware);

        Assert.AreEqual(55 + BrowserModelSelector.AcceleratedBonus - BrowserModelSelector.ExperimentalPenalty, rated.Rank);
        StringAssert.Contains(rated.Reason, "NPU");
    }

    [TestMethod]
    public void Select_EndpointModels_AreNotRecommended()
    {
        var endpoint = new BrowserModelListing(
            Model("remote", OpenAiRuntimes.Id, 500, 99),
            new BrowserRuntimeStatus("openai:x", "Endpoint", BrowserRuntimeState.Available, "reachable"));
        var local = Listing("local", BrowserRuntimes.WebLlm, 900, 40);

        var pick = BrowserModelSelector.Select([endpoint, local], Gpu);

        Assert.AreEqual("local", pick?.Listing.Model.Id);
    }

    [TestMethod]
    public void Select_TieOnRank_PrefersTheSmallerMemoryFootprint()
    {
        var larger = Listing("larger", BrowserRuntimes.WebLlm, 1130, 50);
        var smaller = Listing("smaller", BrowserRuntimes.WebLlm, 945, 50);

        var pick = BrowserModelSelector.Select([larger, smaller], Gpu);

        Assert.AreEqual("smaller", pick?.Listing.Model.Id);
    }

    [TestMethod]
    public void Select_ModelCloseToTheBudget_RanksBelowRoomierModelWithTheSameScore()
    {
        // 8 GB with the default 0.5 budget is 4096 MB, so three quarters of it is 3072 MB.
        var tight = Listing("tight", BrowserRuntimes.WebLlm, 3500, 60, fit: new MemoryFit(true, 3500, 4096, "fits"));
        var roomy = Listing("roomy", BrowserRuntimes.WebLlm, 945, 60, fit: new MemoryFit(true, 945, 4096, "fits"));

        var pick = BrowserModelSelector.Select([tight, roomy], Gpu);

        Assert.AreEqual("roomy", pick?.Listing.Model.Id);
    }

    [TestMethod]
    public void Hardware_NullProbe_IsAnEmptyProfile()
    {
        var profile = BrowserHardwareProfile.From(null);

        Assert.AreEqual("Unknown", profile.Browser);
        Assert.IsFalse(profile.GpuAdapter);
        Assert.IsFalse(profile.Npu);
        Assert.IsNull(profile.CpuCores);
        Assert.AreEqual(0, profile.WebNnDevices.Count);
    }

    [TestMethod]
    public void Hardware_ReadsTheNpuFromTheWebNnDevices()
    {
        var probe = new BrowserProbeResult(
            new PromptApiProbe(false, "unavailable", null),
            new WebGpuProbe(true, true, false),
            WebNn: true,
            Memory: new MemoryProbe(8, 4),
            WebNnDevices: ["npu", "cpu"]);

        var profile = BrowserHardwareProfile.From(probe);

        Assert.IsTrue(profile.Npu);
        Assert.IsFalse(profile.WebNnGpu);
        Assert.AreEqual(4, profile.CpuCores);
    }

    [TestMethod]
    public void Hardware_PromptApiReadyOnlyWhenAvailable()
    {
        var probe = new BrowserProbeResult(new PromptApiProbe(true, "available", null), new WebGpuProbe(false, false, false));

        Assert.IsTrue(BrowserHardwareProfile.From(probe).PromptApiReady);
        Assert.IsFalse(BrowserHardwareProfile.From(probe with { PromptApi = new PromptApiProbe(true, "downloadable", null) }).PromptApiReady);
    }

    private static BrowserModelDescriptor Model(string id, string runtime, double? memoryMb, int? score) =>
        new(
            Id: id,
            Name: id,
            Runtime: runtime,
            ParametersBillions: 1,
            Languages: ["English"],
            Vision: false,
            Audio: false,
            ContextWindowTokens: null,
            NativeToolSupport: "Not documented",
            MemoryMb: memoryMb,
            Type: BrowserModelType.Instruct,
            Score: score);

    private static BrowserModelListing Listing(
        string id,
        string runtime,
        double? memoryMb,
        int? score,
        BrowserRuntimeState state = BrowserRuntimeState.Available,
        MemoryFit? fit = null) =>
        new(Model(id, runtime, memoryMb, score), new BrowserRuntimeStatus(runtime, runtime, state, "test"), fit);
}
