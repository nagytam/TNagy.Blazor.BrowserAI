using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Chat;
using TNagy.Blazor.BrowserAI.Providers;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class BrowserModelOptionsTests
{
    [TestMethod]
    public void Defaults_ListTheCatalogAndTheCurrentTimeTool()
    {
        var options = new BrowserModelOptions();

        CollectionAssert.AreEqual(BrowserModelCatalog.Default.ToArray(), options.Models.ToArray());
        Assert.AreEqual(1, options.Tools.Count);
        Assert.IsInstanceOfType<CurrentTimeTool>(options.Tools[0]);
    }

    [TestMethod]
    public void Defaults_HalfOfTheMemoryBudgetAndNoAssumedMemory()
    {
        var options = new BrowserModelOptions();

        Assert.AreEqual(0.5, options.MemoryBudgetFraction);
        Assert.IsNull(options.AssumedDeviceMemoryGb);
        Assert.AreEqual(0, options.RuntimeEnabled.Count);
    }

    [TestMethod]
    [DataRow(double.NaN)]
    [DataRow(0.0)]
    [DataRow(1.5)]
    public void AddBrowserModels_MemoryBudgetFractionOutsideZeroToOne_IsRefused(double fraction)
    {
        var services = new ServiceCollection();

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            services.AddBrowserModels(options => options.MemoryBudgetFraction = fraction));
    }

    [TestMethod]
    [DataRow(double.NaN)]
    [DataRow(0.0)]
    [DataRow(-4.0)]
    [DataRow(double.PositiveInfinity)]
    public void AddBrowserModels_AssumedMemoryNotPositiveAndFinite_IsRefused(double gb)
    {
        var services = new ServiceCollection();

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            services.AddBrowserModels(options => options.AssumedDeviceMemoryGb = gb));
    }

    [TestMethod]
    public void AddBrowserModels_ValidOptions_Registers()
    {
        var services = new ServiceCollection();

        services.AddBrowserModels(options => { options.MemoryBudgetFraction = 0.25; options.AssumedDeviceMemoryGb = 4; });

        Assert.IsTrue(services.Any(descriptor => descriptor.ServiceType == typeof(IBrowserModelService)));
    }
}
