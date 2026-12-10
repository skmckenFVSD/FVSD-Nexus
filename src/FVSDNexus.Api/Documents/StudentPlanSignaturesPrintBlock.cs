using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanSignaturesPrintBlock
{
    public static void Append(Section section, IReadOnlyList<StudentPlanSignature> signatures, string descriptionText)
    {
        Heading(section, "Signatures");
        var explanation = section.AddParagraph(string.IsNullOrWhiteSpace(descriptionText)
            ? "Your signature confirms that you have reviewed and participated in your child's Individual Education Plan (IEP). Please provide any comments, questions, or concerns below. The IEP will be reviewed and updated as needed."
            : descriptionText);
        Style(explanation, 8, false, Muted);
        explanation.Format.SpaceAfter = 7;
        explanation.Format.KeepWithNext = true;
        SignatureTable(section, signatures);
    }

    private static void SignatureTable(Section section, IReadOnlyList<StudentPlanSignature> signatures)
    {
        if (signatures.Count == 0)
        {
            section.AddParagraph("No signatories are currently assigned.");
            return;
        }
        var ordered = signatures.OrderBy(signer => signer.SignatoryOrder).ThenBy(signer => signer.SignatoryAddedOrder).ToArray();
        var anchors = StudentPlanSignatureAnchors.Assign(ordered).ToDictionary(item => item.SignatureId);
        // Two signatory columns separated by a narrow, non-content gutter.
        var table = Table(section, (ContentWidth - 12) / 2, 12, (ContentWidth - 12) / 2);
        table.LeftPadding = table.RightPadding = 8;
        for (var index = 0; index < ordered.Length; index += 2)
        {
            var start = table.Rows.Count;
            var pair = ordered.Skip(index).Take(2).ToArray();
            var names = table.AddRow();
            for (var col = 0; col < pair.Length; col++)
            {
                names[col * 2].Shading.Color = Color.Parse("#EEF5F9");
                Style(names[col * 2].AddParagraph(pair[col].SignatoryRoleLabel + ": " + pair[col].SignatoryName), 8, true, Ink);
            }
            if (pair.Any(signer => signer.AllowComments))
            {
                var commentLabels = table.AddRow();
                var comments = table.AddRow();
                comments.Height = StudentPlanPrintLayout.CommentHeightPoints;
                comments.HeightRule = RowHeightRule.AtLeast;
                for (var col = 0; col < pair.Length; col++)
                {
                    if (!pair[col].AllowComments) continue;
                    var slot = col * 2;
                    Style(commentLabels[slot].AddParagraph("Comments"), 7, true, Muted);
                    Anchor(comments[slot].AddParagraph(), anchors[pair[col].Id].Comments!);
                }
            }
            var signLabels = table.AddRow();
            var signing = table.AddRow();
            signing.Height = StudentPlanPrintLayout.SignatureHeightPoints;
            signing.HeightRule = RowHeightRule.AtLeast;
            var dates = table.AddRow();
            for (var col = 0; col < pair.Length; col++)
            {
                var signer = pair[col];
                var slot = col * 2;
                Style(signLabels[slot].AddParagraph("Signature"), 7, true, Muted);
                var signingParagraph = signing[slot].AddParagraph();
                Anchor(signingParagraph, anchors[signer.Id].Signature);
                // The writing line follows the same inner cell edges as its title,
                // independent of outer table borders and the adjacent column.
                signingParagraph.Format.SpaceAfter = StudentPlanPrintLayout.SignatureHeightPoints - 10;
                var line = signing[slot].AddParagraph();
                line.Format.Font.Size = 1;
                line.Format.Borders.Bottom.Width = .6;
                line.Format.Borders.Bottom.Color = Color.Parse("#7F94A4");
                var date = dates[slot].AddParagraph("Date signed: ");
                Style(date, 7, false, Muted);
                var placeholder = date.AddFormattedText(anchors[signer.Id].Date);
                placeholder.Font.Size = 1;
                placeholder.Font.Color = Colors.White;
                if (!string.IsNullOrWhiteSpace(signer.DateSigned))
                    date.AddText(CalendarDate(signer.DateSigned));
            }
            names.KeepWith = table.Rows.Count - start - 1;
            var gap = table.AddRow();
            gap.Height = 7;
            gap.HeightRule = RowHeightRule.Exactly;
        }
    }

    private static void Anchor(Paragraph paragraph, string value)
    {
        paragraph.Format.Font.Size = 1;
        paragraph.Format.Font.Color = Colors.White;
        paragraph.Format.LineSpacingRule = LineSpacingRule.Exactly;
        paragraph.Format.LineSpacing = 2;
        paragraph.AddText(value);
    }

}
