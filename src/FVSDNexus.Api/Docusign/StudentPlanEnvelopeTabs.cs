namespace FVSDNexus.Api.Docusign;

internal static class StudentPlanEnvelopeTabs
{
    internal static Dictionary<string, object?> Prepare(StudentPlanEnvelopeRecipientBinding recipient)
    {
        if (recipient.RecipientType is not (1 or 2))
            throw new ArgumentException("Only signing recipients can receive signature tabs.", nameof(recipient));
        if (string.IsNullOrWhiteSpace(recipient.RecipientId))
            throw new ArgumentException("A signing recipient ID is required.", nameof(recipient));

        var signature = Anchor(recipient.SignatureAnchor, "Signature", recipient.RecipientId);
        signature["optional"] = "false";
        // DateSigned is automatically populated by DocuSign at signing. Its API
        // model has no required flag; always include it with the required signature.
        var date = Anchor(recipient.DateAnchor, "Date Signed", recipient.RecipientId);
        var tabs = new Dictionary<string, object?>
        {
            ["signHereTabs"] = new[] { signature },
            ["dateSignedTabs"] = new[] { date },
        };
        if (recipient.CommentsAnchor is not null)
        {
            var comments = Anchor(recipient.CommentsAnchor, "Any Comments", recipient.RecipientId);
            comments["required"] = "false";
            comments["locked"] = "false";
            tabs["textTabs"] = new[] { comments };
        }
        return tabs;
    }

    private static Dictionary<string, object?> Anchor(string? placeholder, string label, string recipientId)
    {
        var anchor = placeholder?.Replace("\\", "", StringComparison.Ordinal);
        if (string.IsNullOrWhiteSpace(anchor))
            throw new ArgumentException($"The {label} placeholder is missing. Recompose the plan before requesting signatures.");
        return new()
        {
            ["documentId"] = "1",
            ["recipientId"] = recipientId,
            ["anchorString"] = anchor,
            // Saved PDFs retain the surrounding backslashes. Match their inner
            // anchor string without changing the PDF or adding coordinate offsets.
            ["anchorMatchWholeWord"] = "false",
            ["anchorIgnoreIfNotPresent"] = "false",
            ["tabLabel"] = label,
        };
    }
}
