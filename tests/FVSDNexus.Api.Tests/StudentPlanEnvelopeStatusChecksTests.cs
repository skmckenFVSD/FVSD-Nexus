using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Docusign;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanEnvelopeStatusChecksTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("a566ba61-82fe-8e23-82fa-41724a6c3421", false)]
    [InlineData(null, true)]
    public async Task Both_envelope_and_request_date_are_required(string? id, bool requested)
    {
        var run = new StudentPlanSignatureEnvelope(id, requested ? new DateOnly(2026, 12, 7) : null, null);
        Assert.False(run.CanCheckStatus);
        await Assert.ThrowsAsync<AssessmentWorkspaceConflictException>(() => StudentPlanEnvelopeStatusChecks.CheckAsync(
            _ => Task.FromResult(Plan(run)), (_, _) => throw new InvalidOperationException("Must not contact Docusign"), TimeProvider.System, CancellationToken.None));
    }

    [Fact]
    public async Task Status_is_bound_to_the_authorized_plan_and_does_not_disclose_its_envelope_id()
    {
        var id = Guid.NewGuid();
        var run = Run(id);
        var reads = 0;
        var result = await StudentPlanEnvelopeStatusChecks.CheckAsync(
            _ => { reads++; return Task.FromResult(Plan(run)); },
            (requestedId, _) => { Assert.Equal(id, requestedId); return Task.FromResult(new DocusignEnvelopeStatus(id, "completed", null, null, null)); },
            TimeProvider.System, CancellationToken.None);
        Assert.Equal(2, reads);
        Assert.Equal("completed", result.Status);
        Assert.Equal(run.RunVersion, result.RunVersion);
        Assert.DoesNotContain(id.ToString(), JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task Access_denial_prevents_any_shared_account_lookup()
    {
        await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => StudentPlanEnvelopeStatusChecks.CheckAsync(
            _ => throw new AssessmentWorkspaceAccessException("Out of scope"),
            (_, _) => throw new InvalidOperationException("Must not contact Docusign"), TimeProvider.System, CancellationToken.None));
    }

    [Fact]
    public async Task A_changed_or_cleared_run_rejects_a_stale_status()
    {
        var id = Guid.NewGuid();
        var reads = 0;
        await Assert.ThrowsAsync<AssessmentWorkspaceConflictException>(() => StudentPlanEnvelopeStatusChecks.CheckAsync(
            _ => Task.FromResult(Plan(reads++ == 0 ? Run(id) : new(null, null, null))),
            (_, _) => Task.FromResult(new DocusignEnvelopeStatus(id, "completed", null, null, null)),
            TimeProvider.System, CancellationToken.None));
    }

    [Fact]
    public async Task A_status_for_another_envelope_is_rejected()
    {
        await Assert.ThrowsAsync<DocusignConnectionException>(() => StudentPlanEnvelopeStatusChecks.CheckAsync(
            _ => Task.FromResult(Plan(Run(Guid.NewGuid()))),
            (_, _) => Task.FromResult(new DocusignEnvelopeStatus(Guid.NewGuid(), "sent", null, null, null)),
            TimeProvider.System, CancellationToken.None));
    }

    [Fact]
    public void Run_version_changes_for_a_new_envelope_even_on_the_same_request_date()
    {
        var run = Run(Guid.NewGuid());
        Assert.True(run.CanCheckStatus);
        Assert.NotEqual(run.RunVersion, Run(Guid.NewGuid()).RunVersion);
        Assert.Null(new StudentPlanSignatureEnvelope(null, null, null).RunVersion);
    }

    private static StudentPlanSignatureEnvelope Run(Guid id) => new(id.ToString(), new DateOnly(2026, 12, 7), null);
    private static StudentPlanSignaturesResponse Plan(StudentPlanSignatureEnvelope run) => new(Guid.NewGuid(), "2026 / 2027", [], Envelope: run);
}
