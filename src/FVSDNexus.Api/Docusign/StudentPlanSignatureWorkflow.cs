using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Docusign;

internal interface IDocusignSenderIdentity
{
    Task<string> EmailAsync(CancellationToken cancellationToken);
}
internal sealed class DocusignSenderIdentity(DocusignConnection connection) : IDocusignSenderIdentity
{
    public async Task<string> EmailAsync(CancellationToken cancellationToken)
    {
        await connection.GetAccessTokenAsync(cancellationToken);
        var status = await connection.GetStatusAsync(cancellationToken);
        return status.Connected && !string.IsNullOrWhiteSpace(status.ConnectedEmail) ? status.ConnectedEmail
            : throw new DocusignConnectionException("Connect the DocuSign sender account before requesting signatures.");
    }
}
public sealed record StudentPlanSignatureRecipientReview(string Name, string Email, string Role, string RecipientType,
    int SigningOrder, bool AllowComments, string EmailBody, string? InPersonHost);
public sealed record StudentPlanSignatureReview(Guid ReviewId, string FileName, string SenderEmail, string EmailSubject,
    string EmailBody, IReadOnlyList<StudentPlanSignatureRecipientReview> Recipients, bool CanSend, string? SendUnavailableReason);
public sealed record StudentPlanSignatureSendCommand(Guid ReviewId, bool ConfirmDocument);

internal sealed class StudentPlanSignatureWorkflow(StudentPlanEnvelopePreparation preparation,
    IDataverseAssessmentWorkspaceClient assessments, StudentPlanEnvelopePostSend postSend,
    StudentPlanSignatureReviewStore store, IDocusignEnvelopeSendingClient sending,
    IDocusignMcpClient statusClient, IDocusignSenderIdentity sender, TimeProvider clock)
{
    internal async Task<StudentPlanSignatureReview> ReviewAsync(DataverseAccessContext access, string? role, bool developer,
        string owner, Guid teacher, Guid student, Guid plan, Guid document, CancellationToken token)
    {
        var prepared = await preparation.PrepareEnvelopeAsync(access, role, developer, teacher, student, plan, document, token);
        var senderEmail = await sender.EmailAsync(token);
        var fingerprint = StudentPlanSignatureReviewStore.Fingerprint(prepared);
        var pending = await store.PendingAsync(plan, token);
        if (pending?.EnvelopeId is { } previous && previous.ToString("D") == prepared.SignaturesAtPreparation!.Envelope?.DocuSignEnvelopeId)
        { store.ClearPending(plan); pending = null; }
        if (pending is not null && (pending.Fingerprint != fingerprint || !string.Equals(pending.SenderEmail, senderEmail, StringComparison.OrdinalIgnoreCase)))
            throw new AssessmentWorkspaceConflictException("An earlier signature request is pending recovery. Open the same saved PDF and retry, or contact a System Admin before starting another.");
        var session = new StudentPlanSignatureReviewSession(Guid.NewGuid(), owner, teacher, student, prepared, fingerprint, senderEmail);
        store.Put(session);
        var signatures = prepared.SignaturesAtPreparation!.Signatures.Where(signature => signature.StateCode == 0)
            .OrderBy(signature => signature.SignatoryOrder).ThenBy(signature => signature.SignatoryAddedOrder).ToArray();
        var host = signatures.SingleOrDefault(signature => signature.DesignatedInPersonAccount);
        var studentName = ((string)prepared.Draft["emailSubject"]!)["Student Program Plan - (".Length..^1];
        var canSend = string.Equals(owner, senderEmail, StringComparison.OrdinalIgnoreCase);
        return new(session.Id, prepared.FileName, senderEmail, (string)prepared.Draft["emailSubject"]!, (string)prepared.Draft["emailBlurb"]!,
            signatures.Select(signature => new StudentPlanSignatureRecipientReview(signature.SignatoryName, signature.SignatoryEmail,
                signature.SignatoryRoleLabel, signature.RecipientTypeLabel, signature.SignatoryOrder,
                signature.AllowComments && signature.RecipientType is 1 or 2,
                StudentPlanEnvelopeContent.Recipient(studentName, signature.SignatoryRole).Body,
                signature.RecipientType == 2 ? $"{host!.SignatoryName} ({host.SignatoryEmail})" : null)).ToArray(), canSend,
            canSend ? null : "The connected DocuSign sender differs from your signed-in account. Individual sender and Principal fallback mappings must be configured before you can send.");
    }

    internal async Task<StudentPlanSignaturesResponse> SendAsync(DataverseAccessContext access, string? role, bool developer,
        string owner, Guid teacher, Guid student, Guid plan, StudentPlanSignatureSendCommand command, CancellationToken token)
    {
        var session = store.Get(command.ReviewId);
        if (session.Owner != owner || session.TeacherSectionId != teacher || session.StudentId != student || session.Prepared.PlanId != plan)
            throw new AssessmentWorkspaceAccessException("This signature review is not available for your selected IPP.");
        if (!command.ConfirmDocument) throw new ArgumentException("Check that the selected PDF matches the reviewed recipients before sending.");
        var senderEmail = await sender.EmailAsync(token);
        if (!string.Equals(senderEmail, owner, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(senderEmail, session.SenderEmail, StringComparison.OrdinalIgnoreCase))
            throw new AssessmentWorkspaceAccessException("The connected DocuSign sender must match the initiating user. No envelope was sent.");
        var gate = store.Gate(plan);
        await gate.WaitAsync(token);
        try
        {
            var current = await assessments.GetStudentPlanSignaturesAsync(access, role, developer, teacher, student, plan, token);
            var pending = await store.PendingAsync(plan, token);
            // A lost response after successful persistence is a success, not a new send.
            if (Guid.TryParse(current.Envelope?.DocuSignEnvelopeId, out var tracked)
                && (store.SentId(session.Id) == tracked
                    || (pending?.EnvelopeId == tracked && pending.Fingerprint == session.Fingerprint
                        && string.Equals(pending.SenderEmail, senderEmail, StringComparison.OrdinalIgnoreCase))))
            { store.MarkSent(session.Id, tracked); store.ClearPending(plan); return current; }
            var fresh = await preparation.PrepareEnvelopeAsync(access, role, developer, teacher, student, plan, session.Prepared.DocumentId, token);
            if (StudentPlanSignatureReviewStore.Fingerprint(fresh) != session.Fingerprint)
                throw new AssessmentWorkspaceConflictException("The PDF or signatories changed after review. Close this review and open Get Signatures again.");
            if (pending is not null && (pending.Fingerprint != session.Fingerprint || !string.Equals(pending.SenderEmail, senderEmail, StringComparison.OrdinalIgnoreCase)))
                throw new AssessmentWorkspaceConflictException("Another signature request needs recovery. Contact a System Admin before starting another.");
            pending ??= new(session.Fingerprint, Guid.NewGuid().ToString("N"), null, senderEmail, clock.GetUtcNow());
            if (pending.EnvelopeId is null && pending.CreatedAt < clock.GetUtcNow().AddDays(-6))
                throw new AssessmentWorkspaceConflictException("This unresolved signature transaction is too old to retry automatically. Contact a System Admin to check DocuSign before creating another.");
            await store.SavePendingAsync(plan, pending, token);
            var envelope = pending.EnvelopeId ?? await sending.FindAsync(pending.TransactionId, token)
                ?? await sending.CreateAsync(fresh.Draft, pending.TransactionId, token);
            pending = pending with { EnvelopeId = envelope };
            await store.SavePendingAsync(plan, pending, token);
            var status = await statusClient.GetEnvelopeStatusViaApiAsync(envelope, token);
            if (status.EnvelopeId != envelope) throw new DocusignConnectionException("DocuSign returned a different envelope. Nothing further was changed.");
            if (status.Status.Equals("created", StringComparison.OrdinalIgnoreCase))
            {
                await sending.ValidateDraftAsync(envelope, fresh, token);
                // Recheck the delegated run immediately before the external send.
                var beforeSend = await assessments.GetStudentPlanSignaturesAsync(access, role, developer, teacher, student, plan, token);
                if (beforeSend.Envelope?.HasIncompleteEnvelope == true || beforeSend.Envelope?.RunVersion != fresh.SignaturesAtPreparation!.Envelope?.RunVersion
                    || !beforeSend.Signatures.SequenceEqual(fresh.SignaturesAtPreparation.Signatures))
                    throw new AssessmentWorkspaceConflictException("The signature run changed during preparation. The draft was retained without sending.");
                await sending.SendAsync(envelope, token);
                status = await statusClient.GetEnvelopeStatusViaApiAsync(envelope, token);
            }
            if (status.EnvelopeId != envelope || status.Status.ToLowerInvariant() is not ("sent" or "delivered" or "signed" or "completed"))
                throw new DocusignConnectionException("The signature request is not confirmed as sent. Retry this review to check the retained envelope.");
            var saved = await postSend.RecordAsync(access, role, developer, teacher, student, fresh, status with { Status = "sent", CompletedDateTime = null }, token);
            store.MarkSent(session.Id, envelope);
            // Keep the resolved journal for idempotent retries; the next review
            // removes it once the parent already tracks that exact envelope.
            return saved;
        }
        finally { gate.Release(); }
    }
}
