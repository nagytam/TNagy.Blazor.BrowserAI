using System.Text.RegularExpressions;
using TNagy.Blazor.BrowserAI.Chat;

namespace TNagy.Blazor.BrowserAI.Mcp;

/// <summary>Keeps the MCP servers in memory and lists their tools over HTTP.</summary>
/// <remarks>
/// The servers are reached from the host that runs the chat: the server in a Blazor Server app, the browser in Blazor WebAssembly,
/// where the server must allow requests from this origin (CORS). A key in the Authorization header makes the browser send a
/// preflight request, which the server must answer.
/// </remarks>
public sealed partial class McpServerRegistry(HttpClient http) : IMcpServers
{
    // Tool names are letters, digits and underscores, kept short so the tool list in the prompt stays readable.
    private const int MaxToolNameLength = 60;

    // _lock guards the list and the tool names only. It is never held across an await: a refresh works on a snapshot, so a
    // server added or removed while a listing is in flight cannot break the enumeration.
    private readonly object _lock = new();
    private readonly List<Entry> _entries = [];

    public IReadOnlyList<McpServerState> Servers => Snapshot().Select(entry => entry.State).ToList();

    public IReadOnlyList<IBrowserTool> Tools => Snapshot().SelectMany(entry => entry.State.Tools).ToList();

    public event EventHandler? Changed;

    public async Task<McpServerState> AddAsync(string name, string url, string apiKey, CancellationToken ct = default)
    {
        var address = ParseUrl(url);
        var server = new McpServer(Guid.NewGuid().ToString("N"), string.IsNullOrWhiteSpace(name) ? address.Host : name.Trim(), address.AbsoluteUri);
        var entry = new Entry(server, apiKey.Trim());
        lock (_lock)
        {
            _entries.Add(entry);
        }

        try
        {
            await ListAsync(entry, ct);
        }
        catch (OperationCanceledException)
        {
            // A cancelled add must not leave a half-connected server behind.
            Forget(entry);
            throw;
        }

        Publish();
        return entry.State;
    }

    public async Task RefreshAsync(CancellationToken ct = default)
    {
        // The servers are listed side by side, so one slow server does not hold up the others. Each listing records its own
        // result, and ListAsync does not throw for a failed server.
        await Task.WhenAll(Snapshot().Select(entry => ListAsync(entry, ct)));
        Publish();
    }

    public void Remove(string serverId)
    {
        bool removed;
        lock (_lock)
        {
            removed = _entries.RemoveAll(entry => entry.Server.Id == serverId) > 0;
        }

        if (removed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task ListAsync(Entry entry, CancellationToken ct)
    {
        var connection = new McpConnection(http, entry.Server.Url, entry.ApiKey);
        try
        {
            await connection.InitializeAsync(ct);
            var listed = await connection.ListToolsAsync(ct);
            entry.SetListed(connection, listed);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            // HttpClient raises TaskCanceledException for its own timeout, which is not a cancellation by the caller.
            entry.Fail("The server did not answer in time.");
        }
        catch (HttpRequestException exception)
        {
            entry.Fail("The server could not be reached. Check the address, and that it allows requests from this site (CORS). " + exception.Message);
        }
        catch (McpProtocolException exception)
        {
            entry.Fail(exception.Message);
        }
        catch (System.Text.Json.JsonException)
        {
            entry.Fail("The server did not answer in the MCP format.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Not expected, but the server must show as failed rather than as one with no tools.
            entry.Fail("Connecting to the server failed unexpectedly: " + exception.Message);
        }
    }

    /// <summary>
    /// Gives every listed tool a name that is unique across the servers, and builds the chat tools. Runs under the lock, so
    /// two publishes cannot give the same name to two tools.
    /// </summary>
    private void Publish()
    {
        lock (_lock)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in _entries)
            {
                entry.Bind(used);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal static string ToolName(string serverName, string toolName, ISet<string> used)
    {
        var prefix = Sanitize(serverName);
        var baseName = Truncate(prefix + "_" + Sanitize(toolName), MaxToolNameLength);
        var name = baseName;
        for (var suffix = 2; !used.Add(name); suffix++)
        {
            var tail = "_" + suffix;
            name = Truncate(baseName, MaxToolNameLength - tail.Length) + tail;
        }

        return name;
    }

    private static string Sanitize(string value)
    {
        var cleaned = NotNameCharacter().Replace(value.Trim(), "_");
        return cleaned.Length > 0 ? cleaned : "mcp";
    }

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];

    private static Uri ParseUrl(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            throw new ArgumentException("The server address must be an absolute http or https address, such as https://example.test/mcp.", nameof(url));
        }

        // A password in the address would be kept in the server list and shown in the UI. The key has its own field.
        if (uri.UserInfo.Length > 0)
        {
            throw new ArgumentException("The server address must not contain a user name or password. Enter the API key in its own field.", nameof(url));
        }

        // A query would be kept in the list and shown too, and is often where a key is put. The key has its own field.
        if (uri.Query.Length > 0 || uri.Fragment.Length > 0)
        {
            throw new ArgumentException("The server address must not contain a query or a fragment, such as ?key=... . Enter the API key in its own field.", nameof(url));
        }

        return uri;
    }

    private List<Entry> Snapshot()
    {
        lock (_lock)
        {
            return _entries.ToList();
        }
    }

    private void Forget(Entry entry)
    {
        lock (_lock)
        {
            _entries.Remove(entry);
        }
    }

    [GeneratedRegex("[^A-Za-z0-9_]")]
    private static partial Regex NotNameCharacter();

    private sealed class Entry(McpServer server, string apiKey)
    {
        // A listing writes the result while the UI and the names read it, so the result is read and written under one lock.
        private readonly object _lock = new();
        private IReadOnlyList<McpToolInfo> _listed = [];
        private McpConnection? _connection;
        private IReadOnlyList<IBrowserTool> _tools = [];
        private string? _error;

        public McpServer Server { get; } = server;

        public string ApiKey { get; } = apiKey;

        public McpServerState State
        {
            get
            {
                lock (_lock)
                {
                    return new McpServerState(Server, _tools, _error);
                }
            }
        }

        public void SetListed(McpConnection connection, IReadOnlyList<McpToolInfo> listed)
        {
            lock (_lock)
            {
                _connection = connection;
                _listed = listed;
                _error = null;
            }
        }

        public void Fail(string error)
        {
            lock (_lock)
            {
                _connection = null;
                _listed = [];
                _tools = [];
                _error = error;
            }
        }

        /// <summary>Builds the chat tools of this server, with names taken from <paramref name="used"/>.</summary>
        public void Bind(ISet<string> used)
        {
            lock (_lock)
            {
                if (_connection is null)
                {
                    return;
                }

                var tools = new List<IBrowserTool>(_listed.Count);
                foreach (var info in _listed)
                {
                    var description = string.IsNullOrWhiteSpace(info.Description)
                        ? $"A tool of the MCP server {Server.Name}."
                        : $"{info.Description.Trim()} (MCP server: {Server.Name})";
                    var name = ToolName(Server.Name, info.Name, used);
                    tools.Add(new McpToolAdapter(_connection, name, info.Name, description, info.InputSchema));
                }

                _tools = tools;
            }
        }
    }
}
