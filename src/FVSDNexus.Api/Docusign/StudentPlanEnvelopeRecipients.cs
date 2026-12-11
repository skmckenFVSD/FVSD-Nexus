using System.Globalization;
using System.Net.Mail;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;

namespace FVSDNexus.Api.Docusign;

internal sealed record StudentPlanEnvelopeRecipientBinding(Guid SignatureId, string RecipientId, int RecipientType,
    int AddedOrder, int SigningOrder, string? SignatureAnchor, string? DateAnchor, string? CommentsAnchor);

internal sealed record StudentPlanPreparedRecipients(Dictionary<string, object?> Payload,
    IReadOnlyList<StudentPlanEnvelopeRecipientBinding> Bindings);

internal static class StudentPlanEnvelopeRecipients
{
    internal static StudentPlanPreparedRecipients Prepare(string studentFullName, StudentPlanSignaturesResponse response)
    {
        if (response.Envelope?.HasIncompleteEnvelope == true)
            throw new AssessmentWorkspaceConflictException("A signature request is already in progress. Check its status or contact a System Admin if the saved envelope is incorrect.");
        var issues = StudentPlanSignatureDesignation.ReadinessIssues(response.Signatures);
        if (issues.Count > 0) throw new ArgumentException(string.Join(" ", issues));

        var active = response.Signatures.Where(signature => signature.StateCode == 0)
            .OrderBy(signature => signature.SignatoryOrder).ThenBy(signature => signature.SignatoryAddedOrder).ToArray();
        if (active.Length == 0) throw new ArgumentException("Add at least one active recipient in Signatures before requesting signatures.");
        if (active.Any(signature => signature.Id == Guid.Empty) || active.Select(signature => signature.Id).Distinct().Count() != active.Length)
            throw new ArgumentException("The signature records have missing or duplicate IDs. Reload Signatures before proceeding.");
        if (active.Any(signature => signature.StatusCode != 1))
            throw new ArgumentException("Recipients must be Assigned before starting a new signature request. Review Signatures first.");

        var anchors = StudentPlanSignatureAnchors.Assign(active).ToDictionary(anchor => anchor.SignatureId);
        StudentPlanSignature? host = null;
        if (active.Any(signature => signature.RecipientType == 2))
        {
            host = active.SingleOrDefault(signature => signature.DesignatedInPersonAccount)
                ?? throw new ArgumentException("In-person signers need a designated Teacher or Principal account before sending for signature.");
            RequireName(host.SignatoryName, "The designated in-person account needs a host name.");
            RequireEmail(host.SignatoryEmail, "The designated in-person account needs a valid host email address.");
        }

        var groups = new Dictionary<string, List<Dictionary<string, object?>>>();
        var bindings = new List<StudentPlanEnvelopeRecipientBinding>();
        foreach (var signature in active)
        {
            var group = signature.RecipientType switch
            {
                1 => "signers",
                2 => "inPersonSigners",
                3 => "carbonCopies",
                4 => "certifiedDeliveries",
                _ => throw new ArgumentException("An unsupported recipient type is selected. Review Signatures before proceeding."),
            };
            if (signature.SignatoryOrder < 1) throw new ArgumentException("Each recipient needs a positive signing order.");
            RequireName(signature.SignatoryName, "Each recipient needs a name.");
            var id = signature.SignatoryAddedOrder.ToString(CultureInfo.InvariantCulture);
            var recipient = new Dictionary<string, object?>
            {
                ["recipientId"] = id,
                ["routingOrder"] = signature.SignatoryOrder.ToString(CultureInfo.InvariantCulture),
                ["roleName"] = string.IsNullOrWhiteSpace(signature.SignatoryRoleLabel) ? signature.SignatoryRole switch
                { 1 => "Parent / Guardian", 2 => "Principal", 3 => "Teacher", 4 => "Specialist", _ => "Other" } : signature.SignatoryRoleLabel,
                ["emailNotification"] = StudentPlanEnvelopeContent.Recipient(studentFullName, signature.SignatoryRole).RecipientNotification(),
            };
            if (signature.RecipientType == 2)
            {
                recipient["hostName"] = host!.SignatoryName.Trim();
                recipient["hostEmail"] = host.SignatoryEmail.Trim();
                recipient["signerName"] = signature.SignatoryName.Trim();
                recipient["inPersonSigningType"] = "inPersonSigner";
            }
            else
            {
                RequireEmail(signature.SignatoryEmail, "Each email recipient needs a valid email address.");
                recipient["name"] = signature.SignatoryName.Trim();
                recipient["email"] = signature.SignatoryEmail.Trim();
            }
            var anchor = anchors[signature.Id];
            var signs = signature.RecipientType is 1 or 2;
            var binding = new StudentPlanEnvelopeRecipientBinding(signature.Id, id, signature.RecipientType,
                signature.SignatoryAddedOrder, signature.SignatoryOrder,
                signs ? anchor.Signature : null, signs ? anchor.Date : null, signs ? anchor.Comments : null);
            if (signs) recipient["tabs"] = StudentPlanEnvelopeTabs.Prepare(binding);
            if (!groups.TryGetValue(group, out var recipients)) groups[group] = recipients = [];
            recipients.Add(recipient);
            bindings.Add(binding);
        }
        return new(groups.ToDictionary(pair => pair.Key, pair => (object?)pair.Value), bindings);
    }

    private static void RequireName(string name, string message)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException(message);
    }

    private static void RequireEmail(string email, string message)
    {
        if (string.IsNullOrWhiteSpace(email) || email.IndexOfAny(['\r', '\n']) >= 0
            || !MailAddress.TryCreate(email.Trim(), out var parsed)
            || !string.Equals(parsed.Address, email.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(message);
    }
}
