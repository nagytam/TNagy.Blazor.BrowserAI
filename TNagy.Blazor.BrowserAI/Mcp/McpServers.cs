using TNagy.Blazor.BrowserAI.Chat;

namespace TNagy.Blazor.BrowserAI.Mcp;

/// <summary>An MCP server the visitor added. The API key is not part of this record.</summary>
/// <param name="Url">The address of the server's Streamable HTTP endpoint, such as https://example.test/mcp.</param>
public sealed record McpServer(string Id, string Name, string Url);

/// <param name="Tools">The tools the server listed, as chat tools. Empty when the connection failed.</param>
/// <param name="Error">Why the connection failed, or null when it worked.</param>
public sealed record McpServerState(McpServer Server, IReadOnlyList<IBrowserTool> Tools, string? Error);

/// <summary>The MCP servers of this session, and the tools each one offers to the chat.</summary>
public interface IMcpServers
{
    IReadOnlyList<McpServerState> Servers { get; }

    /// <summary>The tools of every connected server, in the order the servers were added. Tool names are unique.</summary>
    IReadOnlyList<IBrowserTool> Tools { get; }

    /// <summary>Raised when a server is added or removed, or when the tools are listed again.</summary>
    event EventHandler? Changed;

    /// <summary>
    /// Connects to a server and lists its tools. The key is kept in memory for this session only. Throws ArgumentException for an
    /// address that is not http or https, or that carries a user name, a password, a query or a fragment. A failed connection is
    /// kept in the state's Error rather than thrown.
    /// </summary>
    Task<McpServerState> AddAsync(string name, string url, string apiKey, CancellationToken ct = default);

    /// <summary>Connects to every server and lists its tools again.</summary>
    Task RefreshAsync(CancellationToken ct = default);

    void Remove(string serverId);
}
