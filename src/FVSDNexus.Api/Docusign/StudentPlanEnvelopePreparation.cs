using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Docusign;

internal sealed record StudentPlanPreparedEnvelopeDocument(Guid PlanId, Guid DocumentId, string FileName,
    Dictionary<string, object?> Draft, IReadOnlyList<StudentPlanEnvelopeRecipientBinding>? RecipientBindings = null,
    StudentPlanSignaturesResponse? SignaturesAtPreparation = null);

// Read-only preparation from the Note explicitly selected in the preview.
// The existing delegated readers enforce student/assignment/IPP membership.
internal sealed class StudentPlanEnvelopePreparation(IDataverseAssessmentWorkspaceClient assessments)
{
    internal async Task<StudentPlanPreparedEnvelopeDocument> PrepareDocumentAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        Guid selectedDocumentId, CancellationToken cancellationToken = default)
    {
        if (selectedDocumentId == Guid.Empty) throw new ArgumentException("Select an exported plan document first.", nameof(selectedDocumentId));
        var plan = await assessments.GetStudentPlanModulesAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, planId, cancellationToken);
        if (plan.PlanId != planId || plan.DocumentIdentity is null)
            throw new AssessmentWorkspaceAccessException("Reload the selected IPP before preparing its signature request.");
        return await ReadDocumentAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId,
            planId, selectedDocumentId, plan.DocumentIdentity.StudentName, cancellationToken);
    }

    internal async Task<StudentPlanPreparedEnvelopeDocument> PrepareEnvelopeAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        Guid selectedDocumentId, CancellationToken cancellationToken = default)
    {
        if (selectedDocumentId == Guid.Empty) throw new ArgumentException("Select an exported plan document first.", nameof(selectedDocumentId));
        var plan = await assessments.GetStudentPlanModulesAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, planId, cancellationToken);
        if (plan.PlanId != planId || plan.DocumentIdentity is null)
            throw new AssessmentWorkspaceAccessException("Reload the selected IPP before preparing its signature request.");
        var signatures = await assessments.GetStudentPlanSignaturesAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, planId, cancellationToken);
        if (signatures.PlanId != planId)
            throw new AssessmentWorkspaceAccessException("The signatories are not available for the selected IPP.");
        // All recipient/host checks run before even reading the attachment, and
        // necessarily before any future DocuSign create/send operation.
        var recipients = StudentPlanEnvelopeRecipients.Prepare(plan.DocumentIdentity.StudentName, signatures);
        var document = await ReadDocumentAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId,
            planId, selectedDocumentId, plan.DocumentIdentity.StudentName, cancellationToken);
        document.Draft["recipients"] = recipients.Payload;
        return document with { RecipientBindings = recipients.Bindings, SignaturesAtPreparation = signatures };
    }

    private async Task<StudentPlanPreparedEnvelopeDocument> ReadDocumentAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        Guid selectedDocumentId, string studentFullName, CancellationToken cancellationToken)
    {
        var document = await assessments.GetStudentPlanDocumentContentAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, planId, selectedDocumentId, cancellationToken);
        if (document.Id != selectedDocumentId)
            throw new AssessmentWorkspaceAccessException("The selected exported document is not available for this IPP.");
        return new(planId, selectedDocumentId,
            string.IsNullOrWhiteSpace(document.FileName) ? "Document.pdf" : document.FileName,
            StudentPlanEnvelopeContent.DraftWithDocument(planId, studentFullName, document));
    }
}
