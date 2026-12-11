using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanWordStudyPrintBlock
{
    internal const string ModuleName = "Word Study";

    internal static Table Append(Section section, StudentPlanWordStudyResponse response, StudentPlanPrintLayout layout, string description)
    {
        var width = ContentWidthFor(section);
        var table = Table(section, width * .19, width * .19, width * .31, width * .31);
        var bodySize = layout.BodyFontPoints - 1;
        table.TopPadding = table.BottomPadding = Math.Max(2, layout.CellPaddingPoints - 2);
        table.Format.Font.Size = bodySize;
        var title = table.AddRow();
        title[0].MergeRight = 3;
        title[0].Shading.Color = Blue;
        title.TopPadding = title.BottomPadding = layout.CellPaddingPoints;
        var heading = title[0].AddParagraph();
        var icon = heading.AddImage("base64:" + Convert.ToBase64String(NexusPdfFonts.Asset("Brand.word-study-book-white.png")));
        icon.Height = 10;
        icon.LockAspectRatio = true;
        heading.AddText("  " + ModuleName);
        Style(heading, 11, true, Colors.White);
        if (!string.IsNullOrWhiteSpace(description))
        {
            var intro = table.AddRow();
            intro[0].MergeRight = 3;
            intro.TopPadding = intro.BottomPadding = layout.CellPaddingPoints;
            ModuleDescription(intro[0].AddParagraph(description), layout);
        }
        var headings = table.AddRow();
        headings.Shading.Color = Color.Parse("#F2F8FA");
        string[] labels = ["Start Date", "End Date", "Starting Stage and Skill", "Finishing Stage and Skill"];
        for (var col = 0; col < labels.Length; col++)
            Style(headings[col].AddParagraph(labels[col]), bodySize, true, Ink);
        var headerCount = table.Rows.Count;
        for (var i = 0; i < headerCount; i++) table.Rows[i].HeadingFormat = true;
        title.KeepWith = headerCount;

        if (response.Records.Count == 0)
        {
            var empty = table.AddRow();
            empty[0].MergeRight = 3;
            empty[0].AddParagraph("No word study records are included in this export.");
        }
        foreach (var record in response.Records.OrderByDescending(record => record.TermStartDate))
        {
            var row = table.AddRow();
            row.VerticalAlignment = VerticalAlignment.Top;
            row.Shading.Color = Color.Parse("#F6F9FB");
            for (var col = 0; col < 4; col++)
            {
                row[col].Borders.Bottom.Width = .5;
                row[col].Borders.Bottom.Color = Line;
            }
            Style(row[0].AddParagraph(Date(record.TermStartDate)), bodySize, false, Ink);
            Style(row[1].AddParagraph(Date(record.TermEndDate)), bodySize, false, Ink);
            Stage(row[2], record.StartingLevelName, record.StartingStageReference, record.StartingExpectedGrade, bodySize);
            Stage(row[3], record.FinishingLevelName, record.FinishingStageReference, record.FinishingExpectedGrade, bodySize);
        }
        return table;
    }

    private static string Date(DateTimeOffset? value) => value?.ToString("MMMM dd, yyyy", Canadian) ?? "—";

    private static void Stage(Cell cell, string? skill, string? reference, string? grade, double bodySize)
    {
        // Stage names and metadata are plain Dataverse text, not saved HTML.
        Style(cell.AddParagraph(string.IsNullOrWhiteSpace(skill) ? "—" : skill), bodySize, true, Ink);
        void Metadata(string label, string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var text = cell.AddParagraph();
            Style(text, Math.Max(6.5, bodySize - 1), false, Muted);
            text.Format.SpaceBefore = 1;
            text.AddFormattedText(label + ": ", TextFormat.Bold);
            text.AddText(value);
        }
        Metadata("Stage Reference", reference);
        Metadata("Expected Grade", grade);
    }
}
