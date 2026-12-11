using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace FVSDNexus.Api.Docusign;

internal interface IDocusignEnvelopeSendingClient
{
    Task<Guid?> FindAsync(string transactionId, CancellationToken cancellationToken);
    Task<Guid> CreateAsync(Dictionary<string, object?> draft, string transactionId, CancellationToken cancellationToken);
    Task ValidateDraftAsync(Guid envelopeId, StudentPlanPreparedEnvelopeDocument prepared, CancellationToken cancellationToken);
    Task SendAsync(Guid envelopeId, CancellationToken cancellationToken);
}

internal sealed class DocusignEnvelopeSendingClient(IHttpClientFactory clients, IDocusignAccessTokenProvider tokens,
    IOptions<DocusignOptions> options) : IDocusignEnvelopeSendingClient
{
    public async Task<Guid?> FindAsync(string transactionId, CancellationToken cancellationToken)
    {
        using var response = await RequestAsync(HttpMethod.Get, "?transaction_ids=" + Uri.EscapeDataString(transactionId), null, cancellationToken);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        if (!json.RootElement.TryGetProperty("envelopes", out var rows))
        {
            if (json.RootElement.TryGetProperty("resultSetSize", out var count) && count.ToString() == "0") return null;
            throw new DocusignConnectionException("DocuSign did not return a valid transaction lookup. No new envelope was created.");
        }
        if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > 1)
            throw new DocusignConnectionException("The signature transaction could not be resolved uniquely. Contact a System Admin before retrying.");
        if (rows.GetArrayLength() == 0) return null;
        return EnvelopeId(rows[0]);
    }

    public async Task<Guid> CreateAsync(Dictionary<string, object?> draft, string transactionId, CancellationToken cancellationToken)
    {
        var payload = new Dictionary<string, object?>(draft) { ["status"] = "created", ["transactionId"] = transactionId };
        using var response = await RequestAsync(HttpMethod.Post, "", payload, cancellationToken);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return EnvelopeId(json.RootElement);
    }

    public async Task SendAsync(Guid envelopeId, CancellationToken cancellationToken)
    {
        using var response = await RequestAsync(HttpMethod.Put, $"/{envelopeId:D}", new { status = "sent" }, cancellationToken);
    }

    public async Task ValidateDraftAsync(Guid envelopeId, StudentPlanPreparedEnvelopeDocument prepared, CancellationToken cancellationToken)
    {
        using var response = await RequestAsync(HttpMethod.Get, $"/{envelopeId:D}/recipients?include_tabs=true", null, cancellationToken);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        ValidateDraftRecipients(json.RootElement, prepared);
    }

    internal static void ValidateDraftRecipients(JsonElement root, StudentPlanPreparedEnvelopeDocument prepared)
    {
        var expected = prepared.SignaturesAtPreparation!.Signatures.Where(signer => signer.StateCode == 0).ToArray();
        var actual = DocusignMcpClient.ParseRecipientStatuses(root);
        if (actual.Count != expected.Length) throw InvalidDraft();
        if (root.TryGetProperty("recipientCount", out var recipientCount) && recipientCount.ToString() != actual.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)) throw InvalidDraft();
        foreach (var signer in expected)
        {
            var id = signer.SignatoryAddedOrder.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var matches = actual.Where(recipient => recipient.RecipientId == id && recipient.RecipientType == signer.RecipientType).ToArray();
            if (matches.Length != 1) throw InvalidDraft();
            var row = matches[0];
            if (row is null || !string.Equals(row.Name.Trim(), signer.SignatoryName.Trim(), StringComparison.OrdinalIgnoreCase)
                || (signer.RecipientType != 2 && !string.Equals(row.Email?.Trim(), signer.SignatoryEmail.Trim(), StringComparison.OrdinalIgnoreCase))) throw InvalidDraft();
            if (signer.RecipientType is not (1 or 2)) continue;
            var group = signer.RecipientType == 2 ? "inPersonSigners" : "signers";
            var recipient = root.GetProperty(group).EnumerateArray().Single(item => item.GetProperty("recipientId").GetString() == id);
            if (signer.RecipientType == 2)
            {
                var host = expected.Single(signature => signature.DesignatedInPersonAccount);
                if (!recipient.TryGetProperty("hostEmail", out var email) || !string.Equals(email.GetString(), host.SignatoryEmail.Trim(), StringComparison.OrdinalIgnoreCase)
                    || !recipient.TryGetProperty("hostName", out var name) || name.GetString() != host.SignatoryName.Trim()) throw InvalidDraft();
            }
            if (!recipient.TryGetProperty("tabs", out var tabs)) throw InvalidDraft();
            CheckTab(tabs, "signHereTabs", "Signature", 1);
            CheckTab(tabs, "dateSignedTabs", "Date Signed", 1);
            CheckTab(tabs, "textTabs", "Any Comments", signer.AllowComments ? 1 : 0);
        }
    }

    private static void CheckTab(JsonElement tabs, string kind, string label, int count)
    {
        if (!tabs.TryGetProperty(kind, out var list)) { if (count == 0) return; throw InvalidDraft(); }
        if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() != count) throw InvalidDraft();
        foreach (var tab in list.EnumerateArray())
        {
            if (!tab.TryGetProperty("documentId", out var document) || document.GetString() != "1"
                || !tab.TryGetProperty("tabLabel", out var name) || name.GetString() != label) throw InvalidDraft();
            if (kind == "signHereTabs" && tab.TryGetProperty("optional", out var optional) && optional.ToString().Equals("true", StringComparison.OrdinalIgnoreCase)) throw InvalidDraft();
            if (kind == "textTabs" && tab.TryGetProperty("required", out var required) && required.ToString().Equals("true", StringComparison.OrdinalIgnoreCase)) throw InvalidDraft();
        }
    }
    private static DocusignConnectionException InvalidDraft() => new("The DocuSign draft recipients or resolved signature tabs do not match the reviewed request. Nothing was sent. Check the PDF and Signatures before retrying.");

    private async Task<HttpResponseMessage> RequestAsync(HttpMethod method, string suffix, object? payload, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.Enabled || !Uri.TryCreate(settings.AccountBaseUri, UriKind.Absolute, out var baseUri)
            || baseUri.Scheme != "https" || !baseUri.Host.EndsWith(".docusign.net", StringComparison.OrdinalIgnoreCase)
            || baseUri.AbsolutePath != "/" || baseUri.Query.Length != 0 || baseUri.Fragment.Length != 0 || baseUri.UserInfo.Length != 0)
            throw new DocusignConnectionException("Configure the verified DocuSign account before sending signature requests.");
        using var request = new HttpRequestMessage(method, new Uri(baseUri,
            $"restapi/v2.1/accounts/{Uri.EscapeDataString(settings.AccountId)}/envelopes{suffix}"));
        if (payload is not null) request.Content = JsonContent.Create(payload);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.GetAccessTokenAsync(cancellationToken));
        var response = await clients.CreateClient("Docusign").SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var code = (int)response.StatusCode;
            response.Dispose();
            throw new DocusignConnectionException($"DocuSign returned HTTP {code} while preparing or sending the request. Retry from the same review; an existing draft will be reused.");
        }
        return response;
    }

    private static Guid EnvelopeId(JsonElement value) => value.TryGetProperty("envelopeId", out var id)
        && Guid.TryParse(id.GetString(), out var result) && result != Guid.Empty ? result
        : throw new DocusignConnectionException("DocuSign did not return a valid envelope ID. Retry from this review to recover the transaction.");
}
