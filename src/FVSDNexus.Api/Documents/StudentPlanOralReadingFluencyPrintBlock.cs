using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal sealed record StudentPlanOralReadingFluencyPrintRow(StudentPlanOralReadingFluencyResult Result,
    StudentPlanOralReadingFluencyResult? Previous, long? Change, bool ReadingLevelChanged)
{
    internal string ChangeLabel => Result.AssessmentDate is null || Result.WordsPerMinute is null ? "—"
        : Change is null ? "First result"
        : (Change > 0 ? "↑ +" : Change < 0 ? "↓ " : "→ ") + Change.Value.ToString("0", Canadian) + " WPM";
}

internal static class StudentPlanOralReadingFluencyPrintBlock
{
    internal const string ModuleName = "Oral Reading Fluency (ORF)";
    internal const string ComparisonNote = "Arrows show the change in words per minute from the previous earlier-dated result with a recorded score. Reading levels may differ between assessments.";

    internal static IReadOnlyList<StudentPlanOralReadingFluencyPrintRow> Rows(IReadOnlyList<StudentPlanOralReadingFluencyResult> results)
    {
        var ordered = results.OrderByDescending(result => result.AssessmentDate?.Date)
            .ThenByDescending(result => result.CreatedOn).ThenByDescending(result => result.Id).ToArray();
        var previousByDate = new Dictionary<DateTime, StudentPlanOralReadingFluencyResult?>();
        StudentPlanOralReadingFluencyResult? previous = null;
        foreach (var group in ordered.Where(result => result.AssessmentDate is not null)
            .GroupBy(result => result.AssessmentDate!.Value.Date).OrderBy(group => group.Key))
        {
            // All records on the same assessment date use the same strictly
            // earlier baseline. Created On chooses the latest scored duplicate.
            previousByDate[group.Key] = previous;
            previous = group.FirstOrDefault(result => result.WordsPerMinute is not null) ?? previous;
        }
        return ordered.Select(result =>
        {
            var earlier = result.AssessmentDate is not null && result.WordsPerMinute is not null
                ? previousByDate[result.AssessmentDate.Value.Date] : null;
            long? change = earlier is not null ? (long)result.WordsPerMinute!.Value - earlier.WordsPerMinute!.Value : null;
            var levelChanged = earlier is not null && result.LevelOfReading is not null && earlier.LevelOfReading is not null
                && result.LevelOfReading != earlier.LevelOfReading;
            return new StudentPlanOralReadingFluencyPrintRow(result, earlier, change, levelChanged);
        }).ToArray();
    }

    internal static Table Append(Section section, StudentPlanOralReadingFluencyResponse response,
        StudentPlanPrintLayout layout, string description)
    {
        var width = ContentWidthFor(section);
        var table = Table(section, width * .27, width * .29, width * .18, width * .26);
        var bodySize = layout.BodyFontPoints - 1;
        table.TopPadding = table.BottomPadding = Math.Max(2, layout.CellPaddingPoints - 2);
        table.Format.Font.Size = bodySize;
        var title = table.AddRow();
        title[0].MergeRight = 3;
        title[0].Shading.Color = Blue;
        title.TopPadding = title.BottomPadding = layout.CellPaddingPoints;
        var heading = title[0].AddParagraph();
        var icon = heading.AddImage("base64:" + Convert.ToBase64String(NexusPdfFonts.Asset("Brand.orf-reader-white.png")));
        icon.Width = icon.Height = 10;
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
        string[] labels = ["Assessment Date", "Level of Reading", "Words per Minute", "WPM Change"];
        for (var col = 0; col < labels.Length; col++)
        {
            var text = headings[col].AddParagraph(labels[col]);
            Style(text, bodySize, true, Ink);
            if (col >= 2) text.Format.Alignment = ParagraphAlignment.Center;
        }
        var headerCount = table.Rows.Count;
        for (var i = 0; i < headerCount; i++) table.Rows[i].HeadingFormat = true;
        title.KeepWith = headerCount;

        if (response.Results.Count == 0)
        {
            var empty = table.AddRow();
            empty[0].MergeRight = 3;
            empty[0].AddParagraph("No oral reading fluency assessments are included in this export.");
            return table;
        }
        foreach (var entry in Rows(response.Results))
        {
            var row = table.AddRow();
            row.VerticalAlignment = VerticalAlignment.Center;
            row.Shading.Color = Color.Parse("#F6F9FB");
            for (var col = 0; col < 4; col++)
            {
                row[col].Borders.Bottom.Width = .5;
                row[col].Borders.Bottom.Color = Line;
            }
            Style(row[0].AddParagraph(entry.Result.AssessmentDate?.ToString("MMMM d, yyyy", Canadian) ?? "—"), bodySize, false, Ink);
            Style(row[1].AddParagraph(string.IsNullOrWhiteSpace(entry.Result.LevelOfReadingLabel) ? "—" : entry.Result.LevelOfReadingLabel), bodySize, false, Ink);
            var score = row[2].AddParagraph(entry.Result.WordsPerMinute?.ToString("0", Canadian) ?? "—");
            Style(score, bodySize + 1, true, Ink);
            score.Format.Alignment = ParagraphAlignment.Center;
            // Only the score pill is coloured. Its surrounding cell retains the
            // row fill, so neighbouring assessments never form a solid column.
            score.Format.Shading.Color = Color.Parse("#D3E7EE");
            score.Format.LeftIndent = score.Format.RightIndent = 2;
            score.Format.Borders.DistanceFromTop = score.Format.Borders.DistanceFromBottom = 2;
            var change = row[3].AddParagraph();
            Style(change, bodySize, entry.Change is not null, entry.Change is null ? Muted : Ink);
            change.Format.Alignment = ParagraphAlignment.Center;
            if (entry.Change is not null)
            {
                // The bundled body font has no arrows. Use the bundled OFL
                // symbol face for this glyph only, preserving selectable text.
                var arrow = change.AddFormattedText(entry.ChangeLabel[..1]);
                arrow.Font.Name = NexusPdfFonts.SymbolsFamily;
                arrow.Font.Bold = false;
                change.AddText(entry.ChangeLabel[1..]);
            }
            else change.AddText(entry.ChangeLabel);
            if (entry.ReadingLevelChanged)
            {
                var note = row[3].AddParagraph("Reading level changed");
                Style(note, Math.Max(6.5, layout.BodyFontPoints - 2), false, Muted);
                note.Format.Alignment = ParagraphAlignment.Center;
            }
        }
        var explanation = table.AddRow();
        explanation[0].MergeRight = 3;
        Style(explanation[0].AddParagraph(ComparisonNote), Math.Max(6.5, layout.BodyFontPoints - 2), false, Muted);
        return table;
    }
}
