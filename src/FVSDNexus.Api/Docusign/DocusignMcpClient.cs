using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace FVSDNexus.Api.Docusign;

public sealed record DocusignMcpTool(string Name, string? Description, JsonElement? InputSchema = null);
public sealed record DocusignEnvelopeStatus(Guid EnvelopeId, string Status, string? SentDateTime,
    string? CompletedDateTime, string? StatusChangedDateTime);
public sealed record DocusignRecipientStatus(string RecipientId, int RecipientType, string Name, string? Email,
    string Status, string? SentDateTime, string? SignedDateTime);
public interface IDocusignMcpClient
{
    Task<IReadOnlyList<DocusignMcpTool>> ListToolsAsync(CancellationToken cancellationToken);
    Task<DocusignEnvelopeStatus> GetEnvelopeStatusAsync(Guid envelopeId, CancellationToken cancellationToken);
    Task<DocusignEnvelopeStatus> GetEnvelopeStatusViaApiAsync(Guid envelopeId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DocusignRecipientStatus>> GetEnvelopeRecipientsViaApiAsync(Guid envelopeId, CancellationToken cancellationToken) =>
        throw new DocusignConnectionException("Recipient status synchronization is not available on this connection.");
}

internal sealed class DocusignMcpClient(IHttpClientFactory clients, IDocusignAccessTokenProvider tokens,
    IOptions<DocusignOptions> options) : IDocusignMcpClient
{
    public async Task<IReadOnlyList<DocusignMcpTool>> ListToolsAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        var token = await tokens.GetAccessTokenAsync(timeout.Token);
        var client = clients.CreateClient("Docusign");
        var (session, version) = await InitializeAsync(token, client, timeout.Token);
        var requestId = 2;
        var tools = new List<DocusignMcpTool>();
        string? cursor = null;
        for (var page = 0; page < 20; page++)
        {
            var result = await SendAsync("tools/list", cursor is null ? new { } : (object)new { cursor },
                requestId++, token, client, session, version, timeout.Token);
            if (!result.Result.TryGetProperty("tools", out var list) || list.ValueKind != JsonValueKind.Array)
                throw new DocusignConnectionException("Docusign MCP returned an invalid tool list.");
            tools.AddRange(list.EnumerateArray().Select(tool => new DocusignMcpTool(tool.GetProperty("name").GetString()!,
                tool.TryGetProperty("description", out var description) ? description.GetString() : null,
                tool.TryGetProperty("inputSchema", out var schema) ? schema.Clone() : null)));
            cursor = result.Result.TryGetProperty("nextCursor", out var next) ? next.GetString() : null;
            if (string.IsNullOrWhiteSpace(cursor)) return tools;
        }
        throw new DocusignConnectionException("Docusign MCP returned too many tool-list pages.");
    }

    public async Task<DocusignEnvelopeStatus> GetEnvelopeStatusAsync(Guid envelopeId, CancellationToken cancellationToken)
    {
        if (envelopeId == Guid.Empty) throw new ArgumentException("Enter a valid envelope ID.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        var token = await tokens.GetAccessTokenAsync(timeout.Token);
        var client = clients.CreateClient("Docusign");
        var (session, version) = await InitializeAsync(token, client, timeout.Token);
        // Only this named read operation is supported; callers cannot invoke arbitrary tools.
        var response = await SendAsync("tools/call", new { name = "getEnvelope",
            arguments = new { accountId = options.Value.AccountId, envelopeId = envelopeId.ToString("D") } },
            2, token, client, session, version, timeout.Token);
        return ParseEnvelopeStatus(response.Result, envelopeId);
    }

    public async Task<DocusignEnvelopeStatus> GetEnvelopeStatusViaApiAsync(Guid envelopeId, CancellationToken cancellationToken)
    {
        if (envelopeId == Guid.Empty) throw new ArgumentException("Enter a valid envelope ID.");
        if (!Uri.TryCreate(options.Value.AccountBaseUri, UriKind.Absolute, out var baseUri)
            || baseUri.Scheme != "https" || !baseUri.Host.EndsWith(".docusign.net", StringComparison.OrdinalIgnoreCase)
            || baseUri.AbsolutePath != "/" || baseUri.Query.Length != 0 || baseUri.UserInfo.Length != 0)
            throw new DocusignConnectionException("Configure the verified Docusign account base URI before checking envelope status through the API.");
        var token = await tokens.GetAccessTokenAsync(cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri,
            $"restapi/v2.1/accounts/{Uri.EscapeDataString(options.Value.AccountId)}/envelopes/{envelopeId:D}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await clients.CreateClient("Docusign").SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new DocusignConnectionException($"Docusign's envelope-status API returned HTTP {(int)response.StatusCode}. The envelope may not be accessible to the designated account.");
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return FindEnvelope(document.RootElement, envelopeId, 0)
            ?? throw new DocusignConnectionException("Docusign returned no status for the requested envelope.");
    }

    public async Task<IReadOnlyList<DocusignRecipientStatus>> GetEnvelopeRecipientsViaApiAsync(Guid envelopeId, CancellationToken cancellationToken)
    {
        if (envelopeId == Guid.Empty) throw new ArgumentException("Enter a valid envelope ID.");
        if (!Uri.TryCreate(options.Value.AccountBaseUri, UriKind.Absolute, out var baseUri)
            || baseUri.Scheme != "https" || !baseUri.Host.EndsWith(".docusign.net", StringComparison.OrdinalIgnoreCase)
            || baseUri.AbsolutePath != "/" || baseUri.Query.Length != 0 || baseUri.UserInfo.Length != 0)
            throw new DocusignConnectionException("Configure the verified Docusign account base URI before synchronizing recipient dates.");
        var token = await tokens.GetAccessTokenAsync(cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri,
            $"restapi/v2.1/accounts/{Uri.EscapeDataString(options.Value.AccountId)}/envelopes/{envelopeId:D}/recipients"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await clients.CreateClient("Docusign").SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new DocusignConnectionException($"Docusign's recipient-status API returned HTTP {(int)response.StatusCode}. No signature dates were updated.");
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return ParseRecipientStatuses(document.RootElement);
    }

    internal static IReadOnlyList<DocusignRecipientStatus> ParseRecipientStatuses(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || root.TryGetProperty("errorDetails", out _))
            throw new DocusignConnectionException("Docusign returned invalid recipient status details.");
        var recipients = new List<DocusignRecipientStatus>();
        foreach (var (group, type) in new[] { ("signers", 1), ("inPersonSigners", 2), ("carbonCopies", 3), ("certifiedDeliveries", 4) })
        {
            if (!root.TryGetProperty(group, out var values)) continue;
            if (values.ValueKind != JsonValueKind.Array) throw new DocusignConnectionException("Docusign returned invalid recipient status details.");
            foreach (var value in values.EnumerateArray())
            {
                if (value.ValueKind != JsonValueKind.Object || value.TryGetProperty("errorDetails", out _))
                    throw new DocusignConnectionException("Docusign could not retrieve every recipient's status. No dates were updated.");
                recipients.Add(new(ReadText(value, "recipientId") ?? "", type,
                    ReadText(value, type == 2 ? "signerName" : "name") ?? "", ReadText(value, "email"),
                    ReadText(value, "status") ?? "", ReadText(value, "sentDateTime"), ReadText(value, "signedDateTime")));
            }
        }
        if (recipients.Count == 0) throw new DocusignConnectionException("Docusign returned no recipients. No signature dates were updated.");
        return recipients;
    }

    private async Task<(string? Session, string Version)> InitializeAsync(string token, HttpClient client, CancellationToken cancellationToken)
    {
        var initialized = await SendAsync("initialize", new
        {
            protocolVersion = "2025-03-26", capabilities = new { }, clientInfo = new { name = "FVSD Nexus", version = "1.0.0" }
        }, 1, token, client, null, null, cancellationToken);
        if (!initialized.Result.TryGetProperty("protocolVersion", out var protocol)
            || protocol.GetString() is not ("2025-03-26" or "2025-06-18" or "2025-11-25"))
            throw new DocusignConnectionException("Docusign MCP negotiated an unsupported protocol version.");
        var version = protocol.GetString()!;
        await SendAsync("notifications/initialized", null, null, token, client, initialized.Session, version, cancellationToken);
        return (initialized.Session, version);
    }

    internal static DocusignEnvelopeStatus ParseEnvelopeStatus(JsonElement toolResult, Guid envelopeId)
    {
        if (toolResult.TryGetProperty("isError", out var error) && error.ValueKind == JsonValueKind.True)
            throw new DocusignConnectionException(DescribeEnvelopeError(toolResult));
        return FindEnvelope(toolResult, envelopeId, 0)
            ?? throw new DocusignConnectionException("Docusign returned no status for the requested envelope.");
    }

    private static DocusignEnvelopeStatus? FindEnvelope(JsonElement value, Guid envelopeId, int depth)
    {
        if (depth > 10) return null;
        if (value.ValueKind == JsonValueKind.Object)
        {
            if (value.TryGetProperty("envelopeId", out var id) && id.ValueKind == JsonValueKind.String
                && Guid.TryParse(id.GetString(), out var returnedId) && returnedId == envelopeId
                && value.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String)
                return new(envelopeId, status.GetString()!, ReadText(value, "sentDateTime"),
                    ReadText(value, "completedDateTime"), ReadText(value, "statusChangedDateTime"));
            foreach (var property in value.EnumerateObject())
                if (FindEnvelope(property.Value, envelopeId, depth + 1) is { } found) return found;
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
                if (FindEnvelope(item, envelopeId, depth + 1) is { } found) return found;
        }
        else if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString()?.Trim();
            if (text is { Length: > 0 } && text[0] is '{' or '[')
            {
                try { using var document = JsonDocument.Parse(text); return FindEnvelope(document.RootElement, envelopeId, depth + 1); }
                catch (JsonException) { }
            }
        }
        return null;
    }

    private static string? ReadText(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    internal static string DescribeEnvelopeError(JsonElement result)
    {
        // Classify known vendor failures without returning raw envelope metadata or error bodies.
        var text = result.GetRawText();
        if (text.Contains("not currently approved", StringComparison.OrdinalIgnoreCase)
            || text.Contains("not approved", StringComparison.OrdinalIgnoreCase)
            || text.Contains("allowlist", StringComparison.OrdinalIgnoreCase))
            return "Docusign accepted the connection, but this Integration Key still needs MCP-specific production approval. API go-live approval is separate.";
        if (text.Contains("ENVELOPE_DOES_NOT_EXIST", StringComparison.OrdinalIgnoreCase)
            || text.Contains("ENVELOPE_NOT_FOUND", StringComparison.OrdinalIgnoreCase)
            || text.Contains("not found", StringComparison.OrdinalIgnoreCase))
            return "Docusign could not find this envelope in the designated account, or the designated user cannot access it.";
        if (text.Contains("USER_LACKS_PERMISSIONS", StringComparison.OrdinalIgnoreCase)
            || text.Contains("permission", StringComparison.OrdinalIgnoreCase))
            return "Docusign denied the designated user's permission to read this envelope.";
        if (text.Contains("expired", StringComparison.OrdinalIgnoreCase) || text.Contains("invalid_token", StringComparison.OrdinalIgnoreCase))
            return "Docusign rejected the access token. Reauthorize the designated account.";
        return "Docusign getEnvelope returned a tool error. The connection works, but the envelope status could not be retrieved.";
    }

    private async Task<(JsonElement Result, string? Session)> SendAsync(string method, object? parameters, int? id,
        string accessToken, HttpClient client, string? session, string? version, CancellationToken cancellationToken)
    {
        var payload = new Dictionary<string, object?> { ["jsonrpc"] = "2.0", ["method"] = method };
        if (id.HasValue) payload["id"] = id.Value;
        if (parameters is not null) payload["params"] = parameters;
        // Docusign's gateway rejects chunked request bodies with HTTP 411.
        // Buffer the small JSON-RPC payload so HttpClient sends Content-Length.
        using var request = new HttpRequestMessage(HttpMethod.Post, options.Value.McpEndpoint)
        { Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(payload)) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.ParseAdd("application/json, text/event-stream");
        if (session is not null) request.Headers.Add("Mcp-Session-Id", session);
        if (version is not null) request.Headers.Add("MCP-Protocol-Version", version);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new DocusignConnectionException(response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden
                ? "Docusign MCP denied access. Check consent, account MCP enablement, and production Integration Key approval."
                : $"Docusign MCP returned HTTP {(int)response.StatusCode} during {method}. Try the connection test again.");
        var responseSession = response.Headers.TryGetValues("Mcp-Session-Id", out var sessions) ? sessions.FirstOrDefault() : session;
        if (!id.HasValue) return (default, responseSession);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
        {
            using var reader = new StreamReader(stream);
            var data = new StringBuilder();
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                if (line.StartsWith("data:", StringComparison.Ordinal))
                {
                    var value = line[5..];
                    data.Append(value.StartsWith(' ') ? value[1..] : value).Append('\n');
                }
                else if (line.Length == 0 && data.Length > 0)
                {
                    using var document = JsonDocument.Parse(data.ToString());
                    if (TryReadResult(document.RootElement, id.Value, out var result)) return (result, responseSession);
                    data.Clear();
                }
                if (data.Length > 4_000_000) throw new DocusignConnectionException("The Docusign MCP response exceeded the supported size.");
            }
            throw new DocusignConnectionException("Docusign MCP closed the stream before returning the requested result.");
        }
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (!TryReadResult(json.RootElement, id.Value, out var parsed))
            throw new DocusignConnectionException("Docusign MCP returned a response for a different request.");
        return (parsed, responseSession);
    }

    internal static bool TryReadResult(JsonElement message, int expectedId, out JsonElement result)
    {
        result = default;
        if (!message.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.Number || !id.TryGetInt32(out var actual) || actual != expectedId) return false;
        if (message.TryGetProperty("error", out _)) throw new DocusignConnectionException("Docusign MCP could not complete the connection test.");
        if (!message.TryGetProperty("result", out var value)) throw new DocusignConnectionException("Docusign MCP returned an incomplete response.");
        result = value.Clone();
        return true;
    }
}
