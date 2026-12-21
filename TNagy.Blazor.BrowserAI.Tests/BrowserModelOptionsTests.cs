using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Chat;
using TNagy.Blazor.BrowserAI.Providers;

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
}
