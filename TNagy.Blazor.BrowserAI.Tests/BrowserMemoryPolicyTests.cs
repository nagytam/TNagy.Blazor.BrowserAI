using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class BrowserMemoryPolicyTests
{
    [TestMethod]
    public void BudgetMb_IsTheReportedMemoryTimesTheFraction()
    {
        var budget = BrowserMemoryPolicy.BudgetMb(new MemoryProbe(8, 4), new BrowserModelOptions());

        Assert.AreEqual(4096d, budget);
    }

    [TestMethod]
    public void BudgetMb_UnknownMemoryWithoutAnAssumption_IsNull()
    {
        var budget = BrowserMemoryPolicy.BudgetMb(new MemoryProbe(null, null), new BrowserModelOptions());

        Assert.IsNull(budget);
    }

    [TestMethod]
    public void BudgetMb_UsesTheAssumedMemoryWhenTheBrowserDoesNotReportIt()
    {
        var options = new BrowserModelOptions { AssumedDeviceMemoryGb = 4 };

        var budget = BrowserMemoryPolicy.BudgetMb(null, options);

        Assert.AreEqual(2048d, budget);
    }

    [TestMethod]
    public void Check_RuntimeManagedModel_FitsByDeclaration()
    {
        var fit = BrowserMemoryPolicy.Check(TestModels.WithMemory(null), new MemoryProbe(2, 2), new BrowserModelOptions());

        Assert.IsTrue(fit.Fits);
        Assert.IsNull(fit.NeedMb);
        Assert.IsNull(fit.BudgetMb);
        Assert.AreEqual("The runtime manages this model's memory.", fit.Reason);
    }

    [TestMethod]
    public void Check_ModelWithinBudget_Fits()
    {
        var fit = BrowserMemoryPolicy.Check(TestModels.WithMemory(900), new MemoryProbe(4, 4), new BrowserModelOptions());

        Assert.IsTrue(fit.Fits);
        Assert.AreEqual(900d, fit.NeedMb);
        Assert.AreEqual(2048d, fit.BudgetMb);
    }

    [TestMethod]
    public void Check_ModelOverBudget_DoesNotFit()
    {
        var fit = BrowserMemoryPolicy.Check(TestModels.WithMemory(2600), new MemoryProbe(4, 4), new BrowserModelOptions());

        Assert.IsFalse(fit.Fits);
        Assert.AreEqual(2600d, fit.NeedMb);
        Assert.AreEqual(2048d, fit.BudgetMb);
        StringAssert.Contains(fit.Reason, "may use only 2048 MB");
    }

    [TestMethod]
    public void Check_ModelExactlyAtBudget_Fits()
    {
        var options = new BrowserModelOptions { MemoryBudgetFraction = 1 };

        var fit = BrowserMemoryPolicy.Check(TestModels.WithMemory(4096), new MemoryProbe(4, 4), options);

        Assert.IsTrue(fit.Fits);
    }

    [TestMethod]
    public void Check_UnreportedMemory_TriesTheModelWithoutABudget()
    {
        var fit = BrowserMemoryPolicy.Check(TestModels.WithMemory(2600), null, new BrowserModelOptions());

        Assert.IsTrue(fit.Fits);
        Assert.AreEqual(2600d, fit.NeedMb);
        Assert.IsNull(fit.BudgetMb);
    }
}
