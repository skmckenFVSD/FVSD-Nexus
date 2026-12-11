using System.Net;
using System.Text;
using System.Text.Json;
using FVSDNexus.Api.Docusign;
using Microsoft.Extensions.Options;
using static FVSDNexus.Api.Tests.DocusignConnectionTests;

namespace FVSDNexus.Api.Tests;

public sealed class DocusignMcpClientTests
{
    [Fact]
    public async Task Discovery_negotiates_session_and_protocol_then_handles_sse_and_pagination()
    {
        var initialized = Json("""{"jsonrpc":"2.0","id":1,"result":{"protocolVersion":"2025-03-26","capabilities":{"tools":{}}}}""");
        initialized.Headers.Add("Mcp-Session-Id", "shared-session");
        var sse = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("event: message\ndata: {\"jsonrpc\":\"2.0\",\"method\":\"notifications/tools/list_changed\"}\n\ndata: {\"jsonrpc\":\"2.0\",\"id\":2,\"result\":{\"tools\":[{\"name\":\"tool-one\"}],\"nextCursor\":\"next\"}}\n\n", Encoding.UTF8, "text/event-stream")
        };
        var handler = new QueueHandler(initialized, new(HttpStatusCode.Accepted), sse,
            Json("""{"jsonrpc":"2.0","id":3,"result":{"tools":[{"name":"tool-two"}]}}"""));
        var client = new DocusignMcpClient(new ClientFactory(handler), new TokenProvider(), Options.Create(Settings()));
        var tools = await client.ListToolsAsync(CancellationToken.None);
        Assert.Equal(new[] { "tool-one", "tool-two" }, tools.Select(tool => tool.Name));
        Assert.Equal("Bearer shared-token", handler.Headers[0]["Authorization"]);
        Assert.Equal("shared-session", handler.Headers[1]["Mcp-Session-Id"]);
        Assert.Equal("2025-03-26", handler.Headers[2]["MCP-Protocol-Version"]);
        Assert.Contains("notifications/initialized", handler.Bodies[1]);
        Assert.Contains("\"cursor\":\"next\"", handler.Bodies[3]);
        Assert.DoesNotContain(handler.Bodies, body => body.Contains("tools/call"));
        Assert.All(handler.ContentLengths, length => Assert.True(length is > 0));
        Assert.Equal(handler.Bodies.Select(body => (long?)Encoding.UTF8.GetByteCount(body)), handler.ContentLengths);
    }

    [Fact]
    public async Task Authorization_failure_is_reported_without_echoing_vendor_response_or_tokens()
    {
        var handler = new QueueHandler(new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("sensitive-vendor-detail") });
        var client = new DocusignMcpClient(new ClientFactory(handler), new TokenProvider(), Options.Create(Settings()));
        var exception = await Assert.ThrowsAsync<DocusignConnectionException>(() => client.ListToolsAsync(CancellationToken.None));
        Assert.DoesNotContain("sensitive-vendor-detail", exception.Message);
        Assert.DoesNotContain("shared-token", exception.Message);
    }

    private sealed class TokenProvider : IDocusignAccessTokenProvider
    {
        public Task<string> GetAccessTokenAsync(CancellationToken cancellationToken) => Task.FromResult("shared-token");
    }

    [Fact]
    public async Task Envelope_check_calls_only_getEnvelope_with_the_pinned_account_and_requested_id()
    {
        var id = Guid.NewGuid();
        var result = new { jsonrpc = "2.0", id = 2, result = new { structuredContent = new { envelopeId = id.ToString(), status = "completed", completedDateTime = "2026-12-04T16:12:57Z", emailSubject = "Private subject" } } };
        var handler = new QueueHandler(
            Json("""{"jsonrpc":"2.0","id":1,"result":{"protocolVersion":"2025-03-26"}}"""),
            new(HttpStatusCode.Accepted), Json(JsonSerializer.Serialize(result)));
        var client = new DocusignMcpClient(new ClientFactory(handler), new TokenProvider(), Options.Create(Settings()));
        var status = await client.GetEnvelopeStatusAsync(id, CancellationToken.None);
        Assert.Equal("completed", status.Status);
        using var request = JsonDocument.Parse(handler.Bodies[2]);
        Assert.Equal("getEnvelope", request.RootElement.GetProperty("params").GetProperty("name").GetString());
        Assert.Equal("account-one", request.RootElement.GetProperty("params").GetProperty("arguments").GetProperty("accountId").GetString());
        Assert.Equal(id.ToString(), request.RootElement.GetProperty("params").GetProperty("arguments").GetProperty("envelopeId").GetString());
        Assert.DoesNotContain("Private subject", JsonSerializer.Serialize(status));
    }

    [Fact]
    public void Envelope_parser_handles_text_json_and_rejects_a_different_envelope()
    {
        var id = Guid.NewGuid();
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(new { content = new[] { new { type = "text", text = JsonSerializer.Serialize(new { envelopeId = id, status = "sent" }) } } }));
        Assert.Equal("sent", DocusignMcpClient.ParseEnvelopeStatus(document.RootElement, id).Status);
        Assert.Throws<DocusignConnectionException>(() => DocusignMcpClient.ParseEnvelopeStatus(document.RootElement, Guid.NewGuid()));
    }

    [Fact]
    public void Tool_approval_error_is_distinguished_from_authentication_without_exposing_vendor_data()
    {
        using var document = JsonDocument.Parse("""{"isError":true,"content":[{"type":"text","text":"This integration is not currently approved for use with Docusign MCP. private-detail"}]}""");
        var exception = Assert.Throws<DocusignConnectionException>(() => DocusignMcpClient.ParseEnvelopeStatus(document.RootElement, Guid.NewGuid()));
        Assert.Contains("MCP-specific production approval", exception.Message);
        Assert.DoesNotContain("private-detail", exception.Message);
    }

    [Fact]
    public async Task Standard_api_status_check_is_a_get_and_returns_only_status_fields()
    {
        var id = Guid.NewGuid();
        var handler = new QueueHandler(Json(JsonSerializer.Serialize(new { envelopeId = id, status = "completed", completedDateTime = "2026-12-04T16:12:57Z", recipients = "private" })));
        var options = new DocusignOptions { AccountId = "account-one", AccountBaseUri = "https://ca.docusign.net" };
        var client = new DocusignMcpClient(new ClientFactory(handler), new TokenProvider(), Options.Create(options));
        var status = await client.GetEnvelopeStatusViaApiAsync(id, CancellationToken.None);
        Assert.Equal("completed", status.Status);
        Assert.Equal("GET", handler.Methods.Single());
        Assert.Equal($"https://ca.docusign.net/restapi/v2.1/accounts/account-one/envelopes/{id:D}", handler.Uris.Single());
        Assert.DoesNotContain("private", JsonSerializer.Serialize(status));
    }

    [Fact]
    public async Task Standard_api_check_rejects_untrusted_hosts_before_sending_a_token()
    {
        var handler = new QueueHandler();
        var client = new DocusignMcpClient(new ClientFactory(handler), new TokenProvider(),
            Options.Create(new DocusignOptions { AccountId = "account-one", AccountBaseUri = "https://attacker.example" }));
        await Assert.ThrowsAsync<DocusignConnectionException>(() => client.GetEnvelopeStatusViaApiAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.Empty(handler.Headers);
    }

    [Fact]
    public async Task Recipient_status_reads_use_the_private_account_API_and_keep_signer_and_host_identities_separate()
    {
        var id = Guid.NewGuid();
        var handler = new QueueHandler(Json("""
            {"signers":[{"recipientId":"17","name":"Teacher","email":"teacher@example.test","status":"completed","sentDateTime":"2026-12-11T18:00:00Z","signedDateTime":"2026-12-11T19:00:00Z"}],
             "inPersonSigners":[{"recipientId":"4","hostName":"Teacher","hostEmail":"teacher@example.test","signerName":"Parent","status":"sent"}],
             "carbonCopies":[{"recipientId":"8","name":"Copy","email":"copy@example.test","status":"created"}],"certifiedDeliveries":[]}
            """));
        var client = new DocusignMcpClient(new ClientFactory(handler), new TokenProvider(),
            Options.Create(new DocusignOptions { AccountId = "account-one", AccountBaseUri = "https://ca.docusign.net" }));
        var recipients = await client.GetEnvelopeRecipientsViaApiAsync(id, CancellationToken.None);
        Assert.Equal(3, recipients.Count);
        Assert.Equal("Parent", recipients.Single(recipient => recipient.RecipientType == 2).Name);
        Assert.Equal("2026-12-11T19:00:00Z", recipients[0].SignedDateTime);
        Assert.Equal("GET", handler.Methods.Single());
        Assert.Equal($"https://ca.docusign.net/restapi/v2.1/accounts/account-one/envelopes/{id:D}/recipients", handler.Uris.Single());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"signers\":[{\"errorDetails\":{\"message\":\"private\"}}]}")]
    [InlineData("{\"signers\":{}}")]
    public void Incomplete_or_failed_recipient_results_cannot_be_used_to_clear_dates(string payload)
    {
        using var json = JsonDocument.Parse(payload);
        Assert.Throws<DocusignConnectionException>(() => DocusignMcpClient.ParseRecipientStatuses(json.RootElement));
    }

    [Fact]
    public async Task Gateway_failure_reports_the_status_and_stage_without_echoing_the_response_body()
    {
        var handler = new QueueHandler(new HttpResponseMessage(HttpStatusCode.LengthRequired) { Content = new StringContent("private vendor response") });
        var client = new DocusignMcpClient(new ClientFactory(handler), new TokenProvider(), Options.Create(Settings()));
        var exception = await Assert.ThrowsAsync<DocusignConnectionException>(() => client.ListToolsAsync(CancellationToken.None));
        Assert.Contains("HTTP 411 during initialize", exception.Message);
        Assert.DoesNotContain("private vendor response", exception.Message);
    }
}
