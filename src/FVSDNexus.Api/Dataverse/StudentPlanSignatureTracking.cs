using System.Globalization;

namespace FVSDNexus.Api.Dataverse;

public sealed record StudentPlanSignatureRecipientDates(Guid SignatureId, DateTimeOffset? RequestedAt, DateTimeOffset? SignedAt);
public sealed record StudentPlanSignatureTrackingCommand(Guid EnvelopeId, string? ExpectedRunVersion, bool NewRun,
    DateTimeOffset? RequestedAt, DateTimeOffset? CompletedAt, IReadOnlyList<StudentPlanSignatureRecipientDates> Recipients,
    IReadOnlyDictionary<Guid, string?>? ExpectedSignatureVersions = null);

public sealed partial class DataverseAssessmentWorkspaceClient
{
    public async Task<StudentPlanSignaturesResponse> SaveStudentPlanSignatureTrackingAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        StudentPlanSignatureTrackingCommand command, CancellationToken cancellationToken = default)
    {
        var current = await GetStudentPlanSignaturesAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, planId, cancellationToken);
        using var parent = await GetJsonAsync(BuildStudentPlanSignatureEnvelopeQuery(planId), cancellationToken);
        current = await LoadStudentPlanSignaturesAsync(planId, current.SchoolYear, cancellationToken);
        var latestRun = ParseStudentPlanSignatureEnvelope(parent.RootElement);
        if (current.Envelope?.RunVersion != latestRun.RunVersion || command.ExpectedRunVersion != latestRun.RunVersion)
            throw new AssessmentWorkspaceConflictException("The signature run changed. Reload Signatures before updating its dates.");
        var writes = StudentPlanSignatureTracking.BuildWrites(planId,
            ReadString(parent.RootElement, "@odata.etag"), current, command);
        await SendSignatureChangeSetAsync(writes, cancellationToken);
        return await LoadStudentPlanSignaturesAsync(planId, current.SchoolYear, cancellationToken);
    }
}

internal static class StudentPlanSignatureTracking
{
    private static readonly TimeZoneInfo Alberta = TimeZoneInfo.FindSystemTimeZoneById("America/Edmonton");
    internal static string LocalDate(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTime(value, Alberta).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal static IReadOnlyList<SignatureWrite> BuildWrites(Guid planId, string? planETag,
        StudentPlanSignaturesResponse current, StudentPlanSignatureTrackingCommand command)
    {
        if (planId == Guid.Empty || current.PlanId != planId || command.EnvelopeId == Guid.Empty)
            throw new ArgumentException("A valid annual plan and envelope are required.");
        if (string.IsNullOrWhiteSpace(planETag))
            throw new AssessmentWorkspaceConflictException("Reload the annual plan before updating signature dates.");
        if (command.ExpectedRunVersion != current.Envelope?.RunVersion
            || (!command.NewRun && current.Envelope?.DocuSignEnvelopeId != command.EnvelopeId.ToString("D")))
            throw new AssessmentWorkspaceConflictException("The signature run changed. Reload Signatures before updating its dates.");
        if (command.NewRun && (command.RequestedAt is null || command.CompletedAt is not null))
            throw new ArgumentException("Only a successfully sent envelope can start a new signature run.");
        if (command.NewRun && current.Envelope?.HasIncompleteEnvelope == true)
            throw new AssessmentWorkspaceConflictException("A signature request is already in progress. Only a System Admin can correct an unfinished signature run.");
        var active = current.Signatures.Where(signature => signature.StateCode == 0).ToArray();
        if (command.ExpectedSignatureVersions is not { } versions || versions.Count != active.Length
            || active.Any(signature => !versions.TryGetValue(signature.Id, out var version) || version != signature.ETag))
            throw new AssessmentWorkspaceConflictException("The signatories changed while DocuSign was being contacted. Reload Signatures before updating dates.");
        if (command.NewRun && (command.Recipients.Count != 1 || command.Recipients[0].SignatureId != active
            .OrderBy(signature => signature.SignatoryOrder).ThenBy(signature => signature.SignatoryAddedOrder).FirstOrDefault()?.Id))
            throw new ArgumentException("A newly sent envelope must update only the first active signatory.");
        var plan = new Dictionary<string, object?> { ["fvsd_docusignenvelopeid"] = command.EnvelopeId.ToString("D") };
        if (command.RequestedAt is { } requested) plan["fvsd_signaturerequestdate"] = LocalDate(requested);
        plan["fvsd_signaturecompleteddate"] = command.CompletedAt is { } completed ? LocalDate(completed) : null;
        var writes = new List<SignatureWrite> { new(HttpMethod.Patch, $"fvsd_studentipps({planId:D})", plan, planETag) };
        if (command.Recipients.Select(recipient => recipient.SignatureId).Distinct().Count() != command.Recipients.Count)
            throw new ArgumentException("Duplicate signature date updates are not allowed.");
        foreach (var dates in command.Recipients)
        {
            var signature = current.Signatures.SingleOrDefault(signature => signature.Id == dates.SignatureId && signature.StateCode == 0)
                ?? throw new AssessmentWorkspaceConflictException("A recipient changed. Reload Signatures before updating dates.");
            if (string.IsNullOrWhiteSpace(signature.ETag))
                throw new AssessmentWorkspaceConflictException("Reload the signatures before updating dates.");
            var payload = new Dictionary<string, object?>();
            payload["fvsd_daterequested"] = dates.RequestedAt is { } dateRequested ? dateRequested.ToUniversalTime().ToString("O") : null;
            payload["fvsd_datesigned"] = dates.SignedAt is { } signed ? LocalDate(signed) : null;
            if (payload.Count > 0) writes.Add(new(HttpMethod.Patch, $"fvsd_studentippsignatures({signature.Id:D})", payload, signature.ETag));
        }
        return writes;
    }
}
