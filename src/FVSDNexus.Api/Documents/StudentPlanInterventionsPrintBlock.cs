using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanInterventionsPrintBlock
{
    internal const string ModuleName = "Intervention Focus";

    internal static Table Append(Section section, StudentPlanInterventionsResponse response, StudentPlanPrintLayout layout,
        bool details, string description)
    {
        var table = Table(section, ContentWidth * .28, ContentWidth * .24, ContentWidth * .16, ContentWidth * .16, ContentWidth * .16);
        table.TopPadding = table.BottomPadding = layout.CellPaddingPoints;
        table.Format.Font.Size = layout.BodyFontPoints;
        var title = table.AddRow();
        title[0].MergeRight = 4;
        title[0].Shading.Color = Blue;
        Style(title[0].AddParagraph(ModuleName), 10, true, Colors.White);
        if (!string.IsNullOrWhiteSpace(description))
        {
            var introduction = table.AddRow();
            introduction[0].MergeRight = 4;
            Style(introduction[0].AddParagraph(description), layout.BodyFontPoints - 1, false, Muted);
        }
        var headings = table.AddRow();
        headings.Shading.Color = Color.Parse("#F2F8FA");
        string[] labels = ["Intervention Type", "Interventionist", "Date Started", "Date Withdrawn", "Withdrawal Reason"];
        for (var col = 0; col < labels.Length; col++)
            Style(headings[col].AddParagraph(labels[col]), layout.BodyFontPoints - 1, true, Ink);
        var headerCount = table.Rows.Count;
        for (var row = 0; row < headerCount; row++) table.Rows[row].HeadingFormat = true;
        title.KeepWith = headerCount;

        if (response.Interventions.Count == 0)
        {
            var empty = table.AddRow();
            empty[0].MergeRight = 4;
            empty[0].AddParagraph("No interventions recorded for this plan year.");
        }
        foreach (var intervention in response.Interventions.OrderByDescending(item => item.DateStarted))
        {
            var summary = table.AddRow();
            summary.Shading.Color = Color.Parse("#F6F9FB");
            string[] values = [Display(intervention.InterventionType), Interventionist(intervention), Date(intervention.DateStarted),
                Date(intervention.DateWithdrawn), Display(intervention.WithdrawnReason)];
            for (var col = 0; col < values.Length; col++)
                Style(summary[col].AddParagraph(values[col]), col is 2 or 3 ? layout.BodyFontPoints - 1 : layout.BodyFontPoints, col == 0, Ink);

            var metadata = Metadata(intervention);
            var paragraphs = details ? AdditionalParagraphs(intervention.AdditionalInformation) : [];
            if (metadata.Count > 0)
            {
                summary.KeepWith = 1;
                var context = table.AddRow();
                context[0].MergeRight = 4;
                context[0].Shading.Color = Color.Parse("#F6F9FB");
                var text = context[0].AddParagraph();
                Style(text, Math.Max(6.5, layout.BodyFontPoints - 1.5), false, Muted);
                for (var i = 0; i < metadata.Count; i++)
                {
                    if (i > 0) text.AddText("   ·   ");
                    text.AddFormattedText(metadata[i].Label + ": ", TextFormat.Bold);
                    text.AddText(metadata[i].Value);
                }
                if (paragraphs.Count > 0) context.KeepWith = 2;
            }
            else if (paragraphs.Count > 0) summary.KeepWith = 2;
            if (paragraphs.Count > 0)
            {
                var label = table.AddRow();
                label[0].MergeRight = 4;
                label.KeepWith = 1;
                Style(label[0].AddParagraph("Additional Information"), layout.BodyFontPoints - 1, true, Muted);
                foreach (var value in paragraphs)
                {
                    var row = table.AddRow();
                    row[0].MergeRight = 4;
                    // This Dataverse field is plain text, not saved HTML.
                    row[0].AddParagraph(value);
                }
            }
            var separator = table.AddRow();
            separator[0].MergeRight = 4;
            separator.Height = 1;
            separator.HeightRule = RowHeightRule.Exactly;
            separator.Borders.Bottom.Width = .5;
            separator.Borders.Bottom.Color = Line;
        }
        return table;
    }

    internal static string Interventionist(StudentPlanIntervention intervention) =>
        !string.IsNullOrWhiteSpace(intervention.Interventionist) ? intervention.Interventionist.Trim() : Display(intervention.Teacher);

    internal static IReadOnlyList<(string Label, string Value)> Metadata(StudentPlanIntervention intervention)
    {
        var values = new List<(string, string)>();
        void Add(string label, string? value) { if (!string.IsNullOrWhiteSpace(value)) values.Add((label, value.Trim())); }
        Add("School", intervention.School);
        Add("Grade", intervention.Grade);
        Add("Curriculum", intervention.Curriculum);
        if (!string.Equals(intervention.Teacher?.Trim(), Interventionist(intervention), StringComparison.OrdinalIgnoreCase))
            Add("Teacher", intervention.Teacher);
        return values;
    }

    internal static IReadOnlyList<string> AdditionalParagraphs(string? information)
    {
        var paragraphs = new List<string>();
        foreach (var line in (information ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var remaining = line;
            // Bound each table row so long saved prose can continue over pages.
            while (remaining.Length > 1500)
            {
                var end = remaining.LastIndexOf(' ', 1500);
                if (end < 1) end = 1500;
                paragraphs.Add(remaining[..end]);
                remaining = remaining[end..].TrimStart();
            }
            if (!string.IsNullOrWhiteSpace(remaining)) paragraphs.Add(remaining);
        }
        return paragraphs;
    }
    private static string Display(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
    private static string Date(DateTimeOffset? value) => value?.ToString("MMMM d, yyyy", Canadian) ?? "—";
}
