using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanStrengthsPrintBlock
{
    internal const string ModuleName = "Strengths";

    internal static IReadOnlyList<StudentPlanStrength> Entries(StudentPlanStrengthsResponse response) => response.Strengths
        .Where(entry => entry.IncludeInExport).OrderByDescending(entry => entry.CreatedOn).ThenBy(entry => entry.Id).ToArray();

    internal static Table Append(Section section, StudentPlanStrengthsResponse response, StudentPlanPrintLayout layout,
        bool details, string description)
    {
        var width = ContentWidthFor(section);
        var bodySize = layout.BodyFontPoints - 1;
        var first = Table(section, width);
        first.TopPadding = first.BottomPadding = layout.CellPaddingPoints;
        first.Format.KeepWithNext = true;
        var title = first.AddRow();
        title.Shading.Color = Blue;
        var heading = title[0].AddParagraph();
        var icon = heading.AddImage("base64:" + Convert.ToBase64String(NexusPdfFonts.Asset("Brand.writing-snapshot-star-white.png")));
        icon.Width = icon.Height = 10;
        heading.AddText("  " + ModuleName);
        Style(heading, 11, true, Colors.White);
        if (!string.IsNullOrWhiteSpace(description))
        {
            var intro = section.AddParagraph(description);
            ModuleDescription(intro, layout);
            intro.Format.SpaceBefore = layout.CellPaddingPoints;
        }
        var entries = Entries(response);
        if (entries.Count == 0) Style(section.AddParagraph("No strengths entries are included in this export."), bodySize, false, Muted);
        foreach (var entry in entries)
        {
            var fields = new[] {
                (Label: "Identified Strengths", Paragraphs: StudentPlanRichText.Paragraphs(entry.Description)),
                (Label: "Areas for Improvement", Paragraphs: details ? StudentPlanRichText.Paragraphs(entry.AreasForImprovement) : [])
            }.Where(field => field.Paragraphs.Count > 0).ToArray();
            var shortEntry = fields.Sum(field => field.Paragraphs.Sum(paragraph => paragraph.Sum(run => run.Text.Length))) <= 1200
                && fields.Sum(field => field.Paragraphs.Count) <= 12;
            foreach (var (field, index) in fields.Select((field, index) => (field, index)))
            {
                var label = section.AddParagraph(field.Label);
                Style(label, bodySize, true, Ink);
                label.Format.SpaceBefore = layout.CellPaddingPoints;
                label.Format.SpaceAfter = 3;
                label.Format.LeftIndent = label.Format.RightIndent = 4;
                label.Format.KeepWithNext = true;
                if (index == 0)
                {
                    label.Format.Borders.Top.Width = .8;
                    label.Format.Borders.Top.Color = Color.Parse("#0097BC");
                    label.Format.Borders.DistanceFromTop = 3;
                }
                foreach (var (runs, paragraphIndex) in field.Paragraphs.Select((runs, paragraphIndex) => (runs, paragraphIndex)))
                {
                    // Native paragraphs flow over pages; do not place long rich
                    // comments inside a fixed-height or unsplittable table row.
                    var paragraph = section.AddParagraph();
                    Style(paragraph, bodySize, false, Ink);
                    StudentPlanRichText.Append(paragraph, runs);
                    paragraph.Format.LeftIndent = paragraph.Format.RightIndent = 4;
                    paragraph.Format.SpaceAfter = 3;
                    paragraph.Format.KeepTogether = false;
                    paragraph.Format.KeepWithNext = shortEntry
                        || index == fields.Length - 1 && paragraphIndex == field.Paragraphs.Count - 1;
                }
            }
            var attribution = Table(section, width * .55, width * .45);
            attribution.TopPadding = attribution.BottomPadding = 3;
            var author = attribution.AddRow();
            author.Shading.Color = Color.Parse("#F2F8FA");
            if (fields.Length == 0) { author.Borders.Top.Width = .8; author.Borders.Top.Color = Color.Parse("#0097BC"); }
            var who = author[0].AddParagraph();
            Style(who, Math.Max(6, bodySize - 1), false, Ink);
            who.AddFormattedText("Added By: ", TextFormat.Bold);
            who.AddText(string.IsNullOrWhiteSpace(entry.AddedBy) ? "—" : entry.AddedBy);
            var when = author[1].AddParagraph();
            Style(when, Math.Max(6, bodySize - 1), false, Muted);
            when.Format.Alignment = ParagraphAlignment.Right;
            when.AddFormattedText("Evidence Date: ", TextFormat.Bold);
            when.AddText(entry.Date?.ToString("MMMM dd, yyyy", Canadian) ?? "—");
            var gap = section.AddParagraph();
            gap.Format.Font.Size = 1;
            gap.Format.SpaceAfter = layout.CellPaddingPoints;
        }
        return first;
    }
}
