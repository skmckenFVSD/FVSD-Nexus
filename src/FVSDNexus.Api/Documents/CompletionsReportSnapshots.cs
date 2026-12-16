using FVSDNexus.Api.Dataverse;
using Microsoft.Extensions.Caching.Memory;

namespace FVSDNexus.Api.Documents;

public sealed record CompletionsReportPdfRequest(string ResultToken);
public sealed class CompletionsReportSnapshots(IMemoryCache cache, TimeProvider clock)
{
    private sealed record Snapshot(string Owner, CompletionsReportDataset Dataset, DateTimeOffset ExpiresAt);
    public string Create(string owner, CompletionsReportDataset dataset)
    {
        var token = Guid.NewGuid().ToString("N");
        cache.Set("completions-report:" + token, new Snapshot(owner, dataset, clock.GetUtcNow().AddMinutes(15)), TimeSpan.FromMinutes(15));
        return token;
    }
    public CompletionsReportDataset Get(string token, string owner)
    {
        if (!Guid.TryParseExact(token, "N", out _) || !cache.TryGetValue<Snapshot>("completions-report:" + token, out var snapshot)
            || snapshot is null || snapshot.ExpiresAt <= clock.GetUtcNow())
            throw new AssessmentWorkspaceConflictException("Report results have expired. Select Get Results again.");
        if (snapshot.Owner != owner) throw new AssessmentWorkspaceAccessException("These report results are not available for the signed-in user and role.");
        return snapshot.Dataset;
    }
}
