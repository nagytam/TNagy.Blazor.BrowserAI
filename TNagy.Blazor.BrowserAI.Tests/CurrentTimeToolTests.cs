using System.Globalization;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Chat;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class CurrentTimeToolTests
{
    [TestMethod]
    public void Name_IsCurrentTime()
    {
        Assert.AreEqual("current_time", new CurrentTimeTool().Name);
    }

    [TestMethod]
    public async Task InvokeAsync_ReturnsTheCurrentTimeAsIso8601WithOffset()
    {
        using var arguments = JsonDocument.Parse("{}");
        var before = DateTimeOffset.Now;

        var result = await new CurrentTimeTool().InvokeAsync(arguments.RootElement, CancellationToken.None);

        var returned = DateTimeOffset.Parse(result, CultureInfo.InvariantCulture, DateTimeStyles.None);
        Assert.IsTrue(Math.Abs((returned - before).TotalMinutes) < 1, $"Returned {result}, expected about {before:o}.");
        StringAssert.Matches(result, new System.Text.RegularExpressions.Regex(@"[+-]\d{2}:\d{2}$"));
    }

    [TestMethod]
    public void ArgumentsSchema_IsAnObjectWithNoRequiredArguments()
    {
        using var schema = JsonDocument.Parse(new CurrentTimeTool().ArgumentsSchema);

        Assert.AreEqual("object", schema.RootElement.GetProperty("type").GetString());
        Assert.AreEqual(0, schema.RootElement.GetProperty("required").GetArrayLength());
    }
}
