using System.Globalization;
using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Docusign;

internal static class StudentPlanEnvelopeTracking
{
    // Call only with DocuSign's confirmed send response, never a draft/create response.
    internal static StudentPlanSignatureTrackingCommand Sent(StudentPlanSignaturesResponse plan, DocusignEnvelopeStatus sent)
    {
        if (plan.Envelope?.HasIncompleteEnvelope == true)
            throw new AssessmentWorkspaceConflictException("A signature request is already in progress. Only a System Admin can correct an unfinished signature run.");
        if (!string.Equals(sent.Status, "sent", StringComparison.OrdinalIgnoreCase) || sent.EnvelopeId == Guid.Empty)
            throw new DocusignConnectionException("The envelope has not been confirmed as sent. Signature dates were not changed.");
        var requested = Date(sent.SentDateTime)
            ?? throw new DocusignConnectionException("Docusign did not return the sent date. Retain the envelope ID and retry synchronization without sending again.");
        var first = plan.Signatures.Where(signature => signature.StateCode == 0)
            .OrderBy(signature => signature.SignatoryOrder).ThenBy(signature => signature.SignatoryAddedOrder).FirstOrDefault()
            ?? throw new AssessmentWorkspaceConflictException("The IPP has no active signatories. Retain the sent envelope ID and reload Signatures.");
        return new(sent.EnvelopeId, plan.Envelope?.RunVersion, true, requested, null,
            [new(first.Id, requested, null)], Versions(plan));
    }

    internal static StudentPlanSignatureTrackingCommand Status(StudentPlanSignaturesResponse plan,
        DocusignEnvelopeStatus envelope, IReadOnlyList<DocusignRecipientStatus> recipients)
    {
        if (!Guid.TryParse(plan.Envelope?.DocuSignEnvelopeId, out var currentId) || currentId != envelope.EnvelopeId)
            throw new AssessmentWorkspaceConflictException("The signature run changed. Reload Signatures before updating dates.");
        var active = plan.Signatures.Where(signature => signature.StateCode == 0).ToArray();
        var dates = new List<StudentPlanSignatureRecipientDates>();
        var matched = new HashSet<Guid>();
        foreach (var recipient in recipients)
        {
            var candidates = active.Where(signature => signature.RecipientType == recipient.RecipientType
                && string.Equals(signature.SignatoryName.Trim(), recipient.Name.Trim(), StringComparison.OrdinalIgnoreCase)
                && (recipient.RecipientType == 2 || string.Equals(signature.SignatoryEmail.Trim(), recipient.Email?.Trim(), StringComparison.OrdinalIgnoreCase))).ToArray();
            var byId = candidates.Where(signature => signature.SignatoryAddedOrder.ToString(CultureInfo.InvariantCulture) == recipient.RecipientId).ToArray();
            // Older Power Automate envelopes may have automatically assigned IDs.
            // Permit unique identity matches, never positional or email-only guesses.
            var signature = byId.Length == 1 ? byId[0] : candidates.Length == 1 ? candidates[0] : null;
            if (signature is null || !matched.Add(signature.Id))
                throw new AssessmentWorkspaceConflictException("The envelope recipients do not match the current IPP signatories. No dates were updated.");
            dates.Add(new(signature.Id, Date(recipient.SentDateTime),
                recipient.RecipientType is 1 or 2 ? Date(recipient.SignedDateTime) : null));
        }
        if (matched.Count != active.Length || matched.Count == 0)
            throw new AssessmentWorkspaceConflictException("The envelope recipient list is incomplete or changed. No dates were updated.");
        var completed = Date(envelope.CompletedDateTime);
        if (string.Equals(envelope.Status, "completed", StringComparison.OrdinalIgnoreCase) && completed is null)
            throw new DocusignConnectionException("Docusign did not return the envelope completion date. No dates were updated.");
        var requested = Date(envelope.SentDateTime)
            ?? throw new DocusignConnectionException("Docusign did not return the envelope sent date. No dates were updated.");
        return new(envelope.EnvelopeId, plan.Envelope!.RunVersion, false, requested, completed, dates, Versions(plan));
    }

    private static Dictionary<Guid, string?> Versions(StudentPlanSignaturesResponse plan) =>
        plan.Signatures.Where(signature => signature.StateCode == 0).ToDictionary(signature => signature.Id, signature => signature.ETag);

    private static DateTimeOffset? Date(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
            throw new DocusignConnectionException("Docusign returned an invalid signature timestamp. No dates were updated.");
        return parsed;
    }
}
