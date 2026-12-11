using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.AspNetCore.DataProtection;

namespace FVSDNexus.Api.Documents;

// A protected receipt binds the browser's preview bytes to the server's trusted
// composition. Saving can reuse those exact bytes without rerendering or caching
// student PDFs on the API server. It also supplies a stable Note ID for retries.
public sealed class StudentPlanCompositionTicket(IDataProtectionProvider protection, TimeProvider clock)
{
    internal const int MaxPdfBytes = 20 * 1024 * 1024;
    private readonly IDataProtector _protector = protection.CreateProtector("FVSDNexus.PlanComposition.v1");
    private static readonly TimeZoneInfo Mountain = TimeZoneInfo.FindSystemTimeZoneById("America/Edmonton");

    public string Create(ClaimsPrincipal user, Guid teacherSectionId, Guid studentId, StudentPlanModulesResponse plan,
        StudentPlanPdfDocument document)
    {
        if (plan.DocumentIdentity is null || document.ComposedAt is null || document.Keywords is null)
            throw new InvalidOperationException("Refresh the composed PDF before saving it.");
        return _protector.Protect(JsonSerializer.Serialize(new Receipt(Guid.NewGuid(), Owner(user), teacherSectionId,
            studentId, plan.PlanId, plan.ETag, plan.DocumentIdentity.StudentName, document.ComposedAt.Value,
            document.Keywords, Convert.ToHexString(SHA256.HashData(document.Content)), clock.GetUtcNow().AddHours(2))));
    }

    public Receipt Validate(string ticket, ClaimsPrincipal user, Guid teacherSectionId, Guid studentId, Guid planId,
        string version, byte[] content)
    {
        Receipt receipt;
        try { receipt = JsonSerializer.Deserialize<Receipt>(_protector.Unprotect(ticket)) ?? throw new CryptographicException(); }
        catch (Exception exception) when (exception is CryptographicException or JsonException or ArgumentException)
        { throw new ArgumentException("This composition could not be verified. Refresh the preview before saving."); }
        if (receipt.Owner != Owner(user) || receipt.TeacherSectionId != teacherSectionId || receipt.StudentId != studentId || receipt.PlanId != planId)
            throw new AssessmentWorkspaceAccessException("This composition is not available for the signed-in user and selected plan.");
        if (receipt.ExpiresAt <= clock.GetUtcNow() || !string.Equals(receipt.PlanVersion, version, StringComparison.Ordinal))
            throw new AssessmentWorkspaceConflictException("This composition has expired or the plan has changed. Refresh the preview before saving.");
        if (content.Length is < 5 or > MaxPdfBytes || !content.AsSpan(0, 5).SequenceEqual("%PDF-"u8)
            || !string.Equals(receipt.Sha256, Convert.ToHexString(SHA256.HashData(content)), StringComparison.Ordinal))
            throw new ArgumentException("The PDF does not match the composed preview. Refresh the preview before saving.");
        return receipt;
    }

    private static string Owner(ClaimsPrincipal user) =>
        user.FindFirst("oid")?.Value ?? user.FindFirst("http://schemas.microsoft.com/identity/claims/objectidentifier")?.Value
        ?? user.FindFirst("preferred_username")?.Value ?? user.FindFirst(ClaimTypes.Email)?.Value
        ?? throw new AssessmentWorkspaceAccessException("A signed-in user is required to save this composition.");

    public sealed record Receipt(Guid NoteId, string Owner, Guid TeacherSectionId, Guid StudentId, Guid PlanId,
        string PlanVersion, string StudentName, DateTimeOffset ComposedAt, string Keywords, string Sha256, DateTimeOffset ExpiresAt)
    {
        public StudentPlanComposedDocument Note(string requestedBy, byte[] content)
        {
            var local = TimeZoneInfo.ConvertTime(ComposedAt, Mountain);
            var safeName = new string(StudentName.Where(character => !char.IsControl(character)
                && !"\\/:*?\"<>|".Contains(character)).ToArray()).Trim().TrimEnd('.');
            if (safeName.Length > 170) safeName = safeName[..170].Trim();
            if (string.IsNullOrWhiteSpace(safeName)) safeName = "Student";
            var title = $"{safeName} - IEP ({local.ToString("MMMM d, yyyy", CultureInfo.GetCultureInfo("en-CA"))})";
            var composed = local.ToString("MMMM dd, yyyy", CultureInfo.GetCultureInfo("en-CA")) + " at "
                + local.ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant() + " Mountain Time";
            return new(NoteId, title, title + ".pdf", $"Requested By: {requestedBy}\nComposed: {composed}\nModules: {Keywords}", content);
        }
    }
}
