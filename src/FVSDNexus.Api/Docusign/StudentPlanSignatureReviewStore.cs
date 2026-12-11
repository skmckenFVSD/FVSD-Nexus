using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace FVSDNexus.Api.Docusign;

internal sealed record StudentPlanSignatureReviewSession(Guid Id, string Owner, Guid TeacherSectionId, Guid StudentId,
    StudentPlanPreparedEnvelopeDocument Prepared, string Fingerprint, string SenderEmail);
internal sealed record StudentPlanPendingEnvelope(string Fingerprint, string TransactionId, Guid? EnvelopeId, string SenderEmail,
    DateTimeOffset CreatedAt);

// Session PDFs stay in expiring server memory. The encrypted recovery journal
// contains only a fingerprint, transaction ID and envelope ID, never PDF bytes.
internal sealed class StudentPlanSignatureReviewStore(IMemoryCache cache, IDataProtectionProvider protection,
    IOptions<DocusignOptions> options)
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> gates = new();
    private readonly IDataProtector protector = protection.CreateProtector("FVSDNexus.Docusign.PendingEnvelope.v1");
    private readonly string folder = Path.Combine(string.IsNullOrWhiteSpace(options.Value.TokenStorePath)
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FVSDNexus", "Docusign", options.Value.Environment)
        : Path.GetDirectoryName(Path.GetFullPath(options.Value.TokenStorePath))!, "pending-envelopes");

    internal SemaphoreSlim Gate(Guid planId) => gates.GetOrAdd(planId, _ => new(1, 1));
    internal void Put(StudentPlanSignatureReviewSession session) => cache.Set(("signature-review", session.Id), session, TimeSpan.FromMinutes(30));
    internal StudentPlanSignatureReviewSession Get(Guid id) => cache.Get<StudentPlanSignatureReviewSession>(("signature-review", id))
        ?? throw new FVSDNexus.Api.Dataverse.AssessmentWorkspaceConflictException("The signature review expired. Close it and open Get Signatures again.");
    internal void MarkSent(Guid reviewId, Guid envelopeId) => cache.Set(("signature-sent", reviewId), envelopeId, TimeSpan.FromMinutes(30));
    internal Guid? SentId(Guid reviewId) => cache.Get<Guid?>(("signature-sent", reviewId));
    internal static string Fingerprint(StudentPlanPreparedEnvelopeDocument document) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
    { document.PlanId, document.DocumentId, document.Draft, document.RecipientBindings,
        PreviousRun = document.SignaturesAtPreparation?.Envelope?.RunVersion })));
    internal async Task<StudentPlanPendingEnvelope?> PendingAsync(Guid planId, CancellationToken token)
    {
        var path = Path.Combine(folder, planId.ToString("N") + ".protected");
        if (!File.Exists(path)) return null;
        try { return JsonSerializer.Deserialize<StudentPlanPendingEnvelope>(protector.Unprotect(await File.ReadAllTextAsync(path, token))); }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        { throw new DocusignConnectionException("The pending signature request could not be recovered. Contact a System Admin before sending another."); }
    }
    internal async Task SavePendingAsync(Guid planId, StudentPlanPendingEnvelope pending, CancellationToken token)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, planId.ToString("N") + ".protected");
        var temporary = path + ".tmp";
        await File.WriteAllTextAsync(temporary, protector.Protect(JsonSerializer.Serialize(pending)), token);
        File.Move(temporary, path, overwrite: true);
    }
    internal void ClearPending(Guid planId) => File.Delete(Path.Combine(folder, planId.ToString("N") + ".protected"));
}
