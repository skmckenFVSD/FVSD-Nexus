using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Docusign;

internal sealed record StudentPlanEnvelopeEmail(string Subject, string Body)
{
    internal Dictionary<string, object?> RecipientNotification() => new()
    {
        ["emailSubject"] = Subject,
        ["emailBody"] = Body,
    };
}

// Fixed project-owner wording, shared by draft preparation and recipient review.
// This builder only prepares content; it never creates or sends an envelope.
internal static class StudentPlanEnvelopeContent
{
    internal const string IppCustomFieldName = "GUID: Student - IPP";
    private const string StudentIntroduction = "This Individual Education Plan outlines the student’s strengths, learning needs, goals, supports, and progress. It brings together assessment information, planned supports and interventions, and teacher observations to guide instruction and support the student’s learning.";

    internal static StudentPlanEnvelopeEmail Envelope(string studentFullName) => new(Subject(studentFullName),
        StudentIntroduction + "\n\nPlease review the plan and complete the requested acknowledgement or signature. The plan will continue to be reviewed and updated as the student progresses.");

    internal static StudentPlanEnvelopeEmail Recipient(string studentFullName, int signatoryRole) => new(Subject(studentFullName),
        signatoryRole switch
        {
            // Stable Dataverse choices: Parent / Guardian=1, Principal=2,
            // Teacher=3, Specialist=4. Specialist and further roles use Other.
            1 => "This Individual Education Plan outlines your child’s strengths, learning needs, goals, supports, and progress. It brings together assessment information, planned supports and interventions, and teacher observations to guide instruction and support your child’s learning.\n\nPlease review the plan and provide your signature. Where available, you may also provide comments or feedback as part of the review. The plan will continue to be reviewed and updated as your child progresses.",
            2 => StudentIntroduction + "\n\nPlease review the plan and provide your signature to confirm the school’s review of the student’s Individual Education Plan.",
            3 => StudentIntroduction + "\n\nPlease review the plan and provide your signature to confirm your participation in the development and implementation of the student’s Individual Education Plan.",
            _ => StudentIntroduction + "\n\nPlease review the plan and provide your signature to confirm your participation in the Individual Education Plan process.",
        });

    internal static Dictionary<string, object?> DraftMetadata(Guid planId, string studentFullName)
    {
        if (planId == Guid.Empty) throw new ArgumentException("The Student IPP record ID is required.", nameof(planId));
        var email = Envelope(studentFullName);
        return new()
        {
            ["status"] = "created",
            ["emailSubject"] = email.Subject,
            ["emailBlurb"] = email.Body,
            ["customFields"] = new
            {
                textCustomFields = new[] { new
                {
                    name = IppCustomFieldName,
                    value = planId.ToString("D"),
                    show = "false",
                    required = "false",
                } },
            },
        };
    }

    internal static Dictionary<string, object?> DraftWithDocument(Guid planId, string studentFullName,
        StudentPlanDocumentContent selectedDocument)
    {
        if (selectedDocument.Id == Guid.Empty) throw new ArgumentException("Select an exported plan document first.", nameof(selectedDocument));
        if (selectedDocument.Content.Length < 5 || !selectedDocument.Content.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
            throw new ArgumentException("The selected exported plan does not contain a valid PDF.", nameof(selectedDocument));
        var draft = DraftMetadata(planId, studentFullName);
        draft["documents"] = new[] { new Dictionary<string, object?>
        {
            ["documentId"] = "1",
            ["name"] = string.IsNullOrWhiteSpace(selectedDocument.FileName) ? "Document.pdf" : selectedDocument.FileName,
            ["fileExtension"] = "pdf",
            ["documentBase64"] = Convert.ToBase64String(selectedDocument.Content),
            ["transformPdfFields"] = "false",
        } };
        return draft;
    }

    private static string Subject(string studentFullName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(studentFullName);
        return $"Student Program Plan - ({studentFullName.Trim()})";
    }
}
