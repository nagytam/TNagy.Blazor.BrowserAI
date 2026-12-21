using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Chat;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class BrowserChatSessionTests
{
    [TestMethod]
    public async Task SendAsync_PlainReply_ReturnsItAndKeepsTheConversation()
    {
        var session = new BrowserChatSession(new ScriptedModel("Hello."), []);

        var reply = await session.SendAsync("Hi");

        Assert.AreEqual(ChatRole.Assistant, reply.Role);
        Assert.AreEqual("Hello.", reply.Text);
        Assert.AreEqual(2, session.Messages.Count);
        Assert.AreEqual("Hi", session.Messages[0].Text);
    }

    [TestMethod]
    public async Task SendAsync_ToolCall_RunsTheToolAndAsksAgainWithItsResult()
    {
        var model = new ScriptedModel(
            "<tool_call>{\"name\":\"echo\",\"arguments\":{\"text\":\"hi\"}}</tool_call>",
            "It said hi.");
        var echo = new DelegateTool("echo", args => Task.FromResult("echoed: " + args.GetProperty("text").GetString()));
        var session = new BrowserChatSession(model, [echo]);

        var reply = await session.SendAsync("say hi");

        Assert.AreEqual("It said hi.", reply.Text);
        Assert.AreEqual(2, model.Prompts.Count, "the model is asked again after the tool ran");
        var secondPrompt = string.Join("\n", model.Prompts[1].Select(message => message.Content));
        StringAssert.Contains(secondPrompt, "<tool_result name=\"echo\">\nechoed: hi\n</tool_result>");

        var toolMessage = session.Messages[1];
        var invocation = toolMessage.ToolCalls!.Single();
        Assert.AreEqual("echo", invocation.Name);
        Assert.AreEqual("echoed: hi", invocation.Result);
        Assert.IsFalse(invocation.IsError);
    }

    [TestMethod]
    public async Task SendAsync_UnknownTool_ReportsTheErrorToTheModel()
    {
        var model = new ScriptedModel("<tool_call>{\"name\":\"missing\"}</tool_call>", "Sorry.");
        var session = new BrowserChatSession(model, [new CurrentTimeTool()]);

        await session.SendAsync("go");

        var invocation = session.Messages[1].ToolCalls!.Single();
        Assert.IsTrue(invocation.IsError);
        StringAssert.Contains(invocation.Result, "Unknown tool: missing. Available tools: current_time.");
    }

    [TestMethod]
    public async Task SendAsync_ToolThatThrows_ReportsItsMessageAndContinues()
    {
        var model = new ScriptedModel("<tool_call>{\"name\":\"broken\"}</tool_call>", "The tool failed.");
        var broken = new DelegateTool("broken", _ => throw new InvalidOperationException("boom"));
        var session = new BrowserChatSession(model, [broken]);

        var reply = await session.SendAsync("try it");

        Assert.AreEqual("The tool failed.", reply.Text);
        var invocation = session.Messages[1].ToolCalls!.Single();
        Assert.IsTrue(invocation.IsError);
        Assert.AreEqual("boom", invocation.Result);
    }

    [TestMethod]
    public async Task SendAsync_ModelAsksForToolsForever_StopsAfterTheLimit()
    {
        var model = new ScriptedModel();
        for (var i = 0; i < 3; i++)
        {
            model.Enqueue("<tool_call>{\"name\":\"echo\"}</tool_call>");
        }

        var echo = new DelegateTool("echo", _ => Task.FromResult("ok"));
        var session = new BrowserChatSession(model, [echo], maxToolSteps: 2);

        var reply = await session.SendAsync("loop");

        Assert.IsTrue(reply.IsError);
        StringAssert.Contains(reply.Text, "after 2 rounds");
        Assert.AreEqual(3, model.Prompts.Count, "two tool rounds, then the model is asked once more and the send stops");
    }

    [TestMethod]
    public async Task SendAsync_ErrorMessagesAreNotSentBackToTheModel()
    {
        // With no tool rounds allowed, the first reply is refused as an error message, which the next prompt must leave out.
        var model = new ScriptedModel("<tool_call>{\"name\":\"echo\"}</tool_call>", "Next.");
        var echo = new DelegateTool("echo", _ => Task.FromResult("ok"));
        var session = new BrowserChatSession(model, [echo], maxToolSteps: 0);

        var stopped = await session.SendAsync("first");
        Assert.IsTrue(stopped.IsError);

        await session.SendAsync("second");

        var prompt = string.Join("\n", model.Prompts[1].Select(message => message.Content));
        StringAssert.Contains(prompt, "second");
        Assert.IsFalse(prompt.Contains("after 0 rounds", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task SendAsync_SystemPrompt_IsSentFirstWithTheToolInstructions()
    {
        var model = new ScriptedModel("ok");
        var session = new BrowserChatSession(model, [new CurrentTimeTool()], systemPrompt: "Be brief.");

        await session.SendAsync("hi");

        var system = model.Prompts[0][0];
        Assert.AreEqual("system", system.Role);
        StringAssert.StartsWith(system.Content, "Be brief.");
        StringAssert.Contains(system.Content, "- current_time:");
    }

    [TestMethod]
    public async Task Constructor_ToolListChangedAfterwards_DoesNotChangeTheSession()
    {
        var model = new ScriptedModel("ok");
        var tools = new List<IBrowserTool> { new CurrentTimeTool() };
        var session = new BrowserChatSession(model, tools);

        tools.Add(new DelegateTool("late", _ => Task.FromResult("late")));
        await session.SendAsync("hi");

        var system = model.Prompts[0][0].Content;
        StringAssert.Contains(system, "current_time");
        Assert.IsFalse(system.Contains("late", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Constructor_NullTools_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new BrowserChatSession(new ScriptedModel(), null!));
    }

    [TestMethod]
    public void Constructor_NegativeToolSteps_ThrowsArgumentOutOfRange()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BrowserChatSession(new ScriptedModel(), [], maxToolSteps: -1));
    }

    [TestMethod]
    public async Task SendAsync_ModelFails_ThrowsAndTheSessionStaysUsable()
    {
        var model = new ScriptedModel();
        var session = new BrowserChatSession(model, []);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => session.SendAsync("first"));

        model.Enqueue("Recovered.");
        var reply = await session.SendAsync("second");
        Assert.AreEqual("Recovered.", reply.Text);
    }

    [TestMethod]
    public async Task Clear_EmptiesTheConversationAndRaisesChanged()
    {
        var session = new BrowserChatSession(new ScriptedModel("one"), []);
        await session.SendAsync("hi");
        var changes = 0;
        session.Changed += (_, _) => changes++;

        session.Clear();

        Assert.AreEqual(0, session.Messages.Count);
        Assert.AreEqual(1, changes);
    }

    [TestMethod]
    public async Task Messages_ReturnsASnapshot()
    {
        var session = new BrowserChatSession(new ScriptedModel("one"), []);
        var before = session.Messages;

        await session.SendAsync("hi");

        Assert.AreEqual(0, before.Count);
        Assert.AreEqual(2, session.Messages.Count);
    }
}
