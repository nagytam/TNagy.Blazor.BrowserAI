using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Chat;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class ThreadSafetyTests
{
    [TestMethod]
    public async Task RefreshSurvivesAnEndpointBeingRemovedWhileItRuns()
    {
        // The endpoint is removed while the refresh is in flight. Before the registry worked on a snapshot, the refresh's
        // enumeration of the list threw InvalidOperationException ("collection was modified").
        OpenAiEndpointRegistry? registry = null;
        string? removeId = null;
        var refreshing = false;
        var http = new HttpClient(new StubHandler(_ =>
        {
            if (refreshing && removeId is not null)
            {
                registry!.Remove(removeId);
                removeId = null;
            }

            return Json("{\"data\":[{\"id\":\"model-1\"}]}");
        }));

        registry = new OpenAiEndpointRegistry(http);
        await registry.AddAsync("one", "https://one.test/v1", string.Empty);
        var two = await registry.AddAsync("two", "https://two.test/v1", string.Empty);

        removeId = two.Endpoint.Id;
        refreshing = true;
        await registry.RefreshAsync();

        Assert.AreEqual(1, registry.Endpoints.Count, "the removed endpoint is gone and the other one is kept");
        Assert.AreEqual("one", registry.Endpoints[0].Endpoint.Name);
    }

    [TestMethod]
    public async Task ReadingEndpointsDuringAListingSeesAWholeResult()
    {
        // A listing and a read happen at the same time. The read must see either the old or the new state, never an error.
        OpenAiEndpointRegistry? registry = null;
        var seenDuringListing = new List<int>();
        var http = new HttpClient(new StubHandler(_ =>
        {
            seenDuringListing.Add(registry!.Endpoints.Count);
            return Json("{\"data\":[{\"id\":\"a\"},{\"id\":\"b\"}]}");
        }));

        registry = new OpenAiEndpointRegistry(http);
        await registry.AddAsync("one", "https://one.test/v1", string.Empty);

        Assert.AreEqual(1, seenDuringListing.Count, "the read ran while the listing was in progress");
        Assert.AreEqual(1, seenDuringListing[0]);
        Assert.AreEqual(2, registry.Endpoints[0].ModelIds.Count);
        Assert.IsNull(registry.Endpoints[0].Error);
    }

    [TestMethod]
    public void ToolNamesMustBeUnique()
    {
        var error = Assert.ThrowsExactly<ArgumentException>(() =>
            new BrowserChatSession(null!, [new CurrentTimeTool(), new CurrentTimeTool()]));

        StringAssert.Contains(error.Message, "current_time");
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
