using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Docusign;

// Successful-send persistence only. This service never creates or sends envelopes.
internal sealed class StudentPlanEnvelopePostSend(IDataverseAssessmentWorkspaceClient assessments)
{
    internal Task<StudentPlanSignaturesResponse> RecordAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId,
        StudentPlanPreparedEnvelopeDocument prepared, DocusignEnvelopeStatus confirmedSend,
        CancellationToken cancellationToken = default)
    {
        var snapshot = prepared.SignaturesAtPreparation
            ?? throw new ArgumentException("The prepared envelope is missing its signatory snapshot.");
        if (snapshot.PlanId != prepared.PlanId)
            throw new AssessmentWorkspaceConflictException("The prepared envelope belongs to another annual plan.");
        var command = StudentPlanEnvelopeTracking.Sent(snapshot, confirmedSend);
        return assessments.SaveStudentPlanSignatureTrackingAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, prepared.PlanId, command, cancellationToken);
    }
}
