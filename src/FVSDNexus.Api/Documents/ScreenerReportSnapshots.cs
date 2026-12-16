using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.DevelopmentRoles;
using Microsoft.Extensions.Caching.Memory;

namespace FVSDNexus.Api.Documents;

// Short-lived, server-only query results. A PDF refinement never re-queries assessments.
public sealed class ScreenerReportSnapshots(IMemoryCache cache, TimeProvider clock)
{
    private sealed record Snapshot(string Owner, ScreenerReportDataset Dataset, DateTimeOffset ExpiresAt);
    public string Create(string owner, ScreenerReportDataset dataset)
    {
        var token = Guid.NewGuid().ToString("N");
        cache.Set("screener-report:" + token, new Snapshot(owner, dataset, clock.GetUtcNow().AddMinutes(15)), TimeSpan.FromMinutes(15));
        return token;
    }
    public ScreenerReportDataset Get(string token, string owner)
    {
        if (!Guid.TryParseExact(token, "N", out _) || !cache.TryGetValue<Snapshot>("screener-report:" + token, out var snapshot)
            || snapshot is null || snapshot.ExpiresAt <= clock.GetUtcNow())
            throw new AssessmentWorkspaceConflictException("Report results have expired. Select Get Results again.");
        if (snapshot.Owner != owner) throw new AssessmentWorkspaceAccessException("These report results are not available for the signed-in user and role.");
        return snapshot.Dataset;
    }
    public static string Owner(ClaimsPrincipal user, DataverseAccessContext access, DevelopmentRoleContext role)
    {
        var actor = user.FindFirst("oid")?.Value ?? user.FindFirst("http://schemas.microsoft.com/identity/claims/objectidentifier")?.Value
            ?? user.FindFirst(ClaimTypes.Email)?.Value ?? user.Identity?.Name;
        if (string.IsNullOrWhiteSpace(actor)) throw new AssessmentWorkspaceAccessException("A signed-in user is required to preview this report.");
        var scope = JsonSerializer.Serialize(new { actor, access.Email, access.UserRoleId, access.EffectiveRole, role.ActiveRole, role.ActiveUserEmail,
            role.RlsIdentity, role.IsDeveloper, SchoolOne = access.PrimarySchool?.Id, SchoolTwo = access.AlternativeSchool?.Id });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(scope)));
    }
}

public sealed record ScreenerReportPdfRequest(string ResultToken, IReadOnlyList<Guid> StudentIds);
public interface IScreenerReportPdfRenderer
{
    byte[]? Render(ScreenerReportDataset dataset, IReadOnlyList<Guid> studentIds, CancellationToken cancellationToken);
}
public sealed class PdfSharpScreenerReportRenderer(PdfSharpRuntime runtime, TimeProvider clock) : IScreenerReportPdfRenderer
{
    public byte[]? Render(ScreenerReportDataset dataset, IReadOnlyList<Guid> studentIds, CancellationToken cancellationToken) =>
        runtime.Licensed ? ScreenerReportPdf.Render(dataset, studentIds, clock.GetUtcNow(), cancellationToken) : null;
}
