using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Docusign;

public sealed record StudentPlanEnvelopeStatusResponse(string Status, DateTimeOffset CheckedAt, string RunVersion,
    StudentPlanSignaturesResponse? Signatures = null);

internal static class StudentPlanEnvelopeStatusChecks
{
    internal static async Task<StudentPlanEnvelopeStatusResponse> SynchronizeAsync(
        Func<CancellationToken, Task<StudentPlanSignaturesResponse>> loadAuthorizedPlan,
        IDocusignMcpClient docusign,
        Func<StudentPlanSignatureTrackingCommand, CancellationToken, Task<StudentPlanSignaturesResponse>> saveDates,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var plan = await loadAuthorizedPlan(cancellationToken);
        if (plan.Envelope?.CanCheckStatus != true
            || !Guid.TryParse(plan.Envelope.DocuSignEnvelopeId, out var envelopeId) || envelopeId == Guid.Empty)
            throw new AssessmentWorkspaceConflictException("A current envelope and signature request date are required before checking status.");
        var status = await docusign.GetEnvelopeStatusViaApiAsync(envelopeId, cancellationToken);
        if (status.EnvelopeId != envelopeId)
            throw new DocusignConnectionException("Docusign returned a status for a different envelope.");
        var recipients = await docusign.GetEnvelopeRecipientsViaApiAsync(envelopeId, cancellationToken);
        var command = StudentPlanEnvelopeTracking.Status(plan, status, recipients);
        var saved = await saveDates(command, cancellationToken);
        return new(status.Status, clock.GetUtcNow(), saved.Envelope!.RunVersion!, saved);
    }

    internal static async Task<StudentPlanEnvelopeStatusResponse> CheckAsync(
        Func<CancellationToken, Task<StudentPlanSignaturesResponse>> loadAuthorizedPlan,
        Func<Guid, CancellationToken, Task<DocusignEnvelopeStatus>> checkStatus,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var plan = await loadAuthorizedPlan(cancellationToken);
        var run = plan.Envelope;
        if (run?.CanCheckStatus != true)
            throw new AssessmentWorkspaceConflictException("A current envelope and signature request date are required before checking status.");
        if (!Guid.TryParse(run.DocuSignEnvelopeId, out var envelopeId) || envelopeId == Guid.Empty)
            throw new AssessmentWorkspaceConflictException("The current signature run has an invalid envelope ID. Check the saved run details.");
        var status = await checkStatus(envelopeId, cancellationToken);
        if (status.EnvelopeId != envelopeId)
            throw new DocusignConnectionException("Docusign returned a status for a different envelope.");
        var current = await loadAuthorizedPlan(cancellationToken);
        if (current.Envelope?.RunVersion != run.RunVersion || current.Envelope?.CanCheckStatus != true)
            throw new AssessmentWorkspaceConflictException("The signature run changed while status was being checked. Reload the signatures and try again.");
        return new(status.Status, clock.GetUtcNow(), run.RunVersion!);
    }
}
