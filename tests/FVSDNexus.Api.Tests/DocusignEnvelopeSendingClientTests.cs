using System.Net;
using System.Text;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Docusign;
using Microsoft.Extensions.Options;
using static FVSDNexus.Api.Tests.DocusignConnectionTests;

namespace FVSDNexus.Api.Tests;

public sealed class DocusignEnvelopeSendingClientTests
{
    [Fact]
    public async Task REST_operations_keep_the_PDF_private_create_a_draft_and_use_a_separate_send_request()
    {
        var id = Guid.NewGuid();
        var handler = new QueueHandler(Json("{\"resultSetSize\":\"0\",\"envelopes\":[]}"),
            Json(JsonSerializer.Serialize(new { envelopeId = id, status = "created" })), new(HttpStatusCode.OK));
        var client = new DocusignEnvelopeSendingClient(new ClientFactory(handler), new Token(), Settings());
        Assert.Null(await client.FindAsync("transaction-one", default));
        var draft = new Dictionary<string, object?> { ["status"] = "sent", ["documents"] = new[] { new { documentBase64 = "private-pdf" } } };
        Assert.Equal(id, await client.CreateAsync(draft, "transaction-one", default));
        await client.SendAsync(id, default);
        Assert.Equal(new[] { "GET", "POST", "PUT" }, handler.Methods);
        Assert.EndsWith("/envelopes?transaction_ids=transaction-one", handler.Uris[0]);
        using var create = JsonDocument.Parse(handler.Bodies[1]);
        Assert.Equal("created", create.RootElement.GetProperty("status").GetString());
        Assert.Equal("transaction-one", create.RootElement.GetProperty("transactionId").GetString());
        Assert.Contains("documentBase64", handler.Bodies[1]);
        Assert.DoesNotContain("remoteUrl", handler.Bodies[1]);
        Assert.Equal("{\"status\":\"sent\"}", handler.Bodies[2]);
        Assert.Equal("sent", draft["status"]); // The reviewed payload is never mutated.
    }

    [Fact]
    public async Task Untrusted_endpoints_and_invalid_transaction_results_fail_closed_without_returning_vendor_secrets()
    {
        var handler = new QueueHandler();
        var client = new DocusignEnvelopeSendingClient(new ClientFactory(handler), new Token(),
            Options.Create(new DocusignOptions { Enabled = true, AccountBaseUri = "https://attacker.example" }));
        await Assert.ThrowsAsync<DocusignConnectionException>(() => client.CreateAsync(new(), "tx", default));
        Assert.Empty(handler.Headers);
        handler = new QueueHandler(Json("{}"));
        client = new(new ClientFactory(handler), new Token(), Settings());
        await Assert.ThrowsAsync<DocusignConnectionException>(() => client.FindAsync("tx", default));
    }

    [Theory]
    [InlineData("correct")]
    [InlineData("missing-date")]
    [InlineData("optional-signature")]
    [InlineData("required-comments")]
    [InlineData("wrong-person")]
    public void Before_send_draft_validation_checks_identity_required_signature_automatic_date_and_optional_comments(string variation)
    {
        var signer = StudentPlanSignatureTrackingTests.Signer(17, 1) with { AllowComments = true };
        var prepared = new StudentPlanPreparedEnvelopeDocument(Guid.NewGuid(), Guid.NewGuid(), "Selected.pdf", new(),
            SignaturesAtPreparation: StudentPlanSignatureTrackingTests.Plan(signer));
        object Tab(string label, string flag, string value) => new Dictionary<string, string> { ["documentId"] = "1", ["tabLabel"] = label, [flag] = value };
        var tabs = new Dictionary<string, object> {
            ["signHereTabs"] = new[] { Tab("Signature", "optional", variation == "optional-signature" ? "true" : "false") },
            ["textTabs"] = new[] { Tab("Any Comments", "required", variation == "required-comments" ? "true" : "false") },
        };
        if (variation != "missing-date") tabs["dateSignedTabs"] = new[] { Tab("Date Signed", "locked", "true") };
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(new { recipientCount = "1", signers = new[] {
            new { recipientId = "17", name = variation == "wrong-person" ? "Other Person" : signer.SignatoryName,
                email = signer.SignatoryEmail, status = "created", tabs } } }));
        if (variation == "correct") DocusignEnvelopeSendingClient.ValidateDraftRecipients(json.RootElement, prepared);
        else Assert.Throws<DocusignConnectionException>(() => DocusignEnvelopeSendingClient.ValidateDraftRecipients(json.RootElement, prepared));
    }

    private static IOptions<DocusignOptions> Settings() => Options.Create(new DocusignOptions
        { Enabled = true, AccountId = "account-one", AccountBaseUri = "https://ca.docusign.net" });
    private static HttpResponseMessage Json(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
    private sealed class Token : IDocusignAccessTokenProvider
    { public Task<string> GetAccessTokenAsync(CancellationToken cancellationToken) => Task.FromResult("synthetic-token"); }
}
