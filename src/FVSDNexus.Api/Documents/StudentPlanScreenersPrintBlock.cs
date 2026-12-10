using System.Text.RegularExpressions;
using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanScreenersPrintBlock
{
    internal const string ModuleName = "Screener Results";
    private static readonly string[] Types = ["CTOPP", "TOSREC", "TOWRE", "TOWRE RW", "TOWRE NW", "WRAT-5"];
    private static readonly string[] Periods = ["Fall", "Winter", "Spring"];

    internal static string[] AssessmentTypes(IReadOnlyList<StudentPlanScreenerResult> results) =>
        Types.Where(type => results.Any(result => result.AssessmentType == type)).ToArray();

    internal static Table Append(Section section, StudentPlanScreenersResponse screeners, StudentPlanPrintLayout layout, string description)
    {
        // Three logical reporting columns with small unshaded gutters between
        // their solid-colour score cells. Dates retain a neutral background.
        var seasonWidth = (ContentWidth * .72 - 12) / 3;
        var table = Table(section, ContentWidth * .28, seasonWidth, 6, seasonWidth, 6, seasonWidth);
        table.TopPadding = table.BottomPadding = layout.CellPaddingPoints;
        table.Format.Font.Size = layout.BodyFontPoints;
        var title = table.AddRow();
        title[0].MergeRight = 5;
        title[0].Shading.Color = Blue;
        Style(title[0].AddParagraph(ModuleName), 10, true, Colors.White);
        if (!string.IsNullOrWhiteSpace(description))
        {
            var intro = table.AddRow();
            intro[0].MergeRight = 5;
            Style(intro[0].AddParagraph(description), layout.BodyFontPoints - 1, false, Muted);
        }
        var legend = table.AddRow();
        legend[0].MergeRight = 5;
        Style(legend[0].AddParagraph("Standard score · Descriptive Term · Assessment date"), Math.Max(6.5, layout.BodyFontPoints - 2), false, Muted);
        var columns = table.AddRow();
        columns.Shading.Color = Color.Parse("#F2F8FA");
        Style(columns[0].AddParagraph("Assessment"), layout.BodyFontPoints, true, Ink);
        for (var i = 0; i < Periods.Length; i++)
        {
            var paragraph = columns[1 + i * 2].AddParagraph(Periods[i]);
            Style(paragraph, layout.BodyFontPoints, true, Ink);
            paragraph.Format.Alignment = ParagraphAlignment.Center;
        }
        var headerCount = table.Rows.Count;
        for (var i = 0; i < headerCount; i++) table.Rows[i].HeadingFormat = true;
        title.KeepWith = headerCount;

        var types = AssessmentTypes(screeners.Results);
        if (types.Length == 0)
        {
            var empty = table.AddRow();
            empty[0].MergeRight = 5;
            empty[0].AddParagraph("No standardized screener results recorded for this plan year.");
        }
        foreach (var type in types)
        {
            var scores = table.AddRow();
            var dates = table.AddRow();
            scores.KeepWith = 1;
            scores[0].MergeDown = 1;
            scores[0].VerticalAlignment = VerticalAlignment.Center;
            Style(scores[0].AddParagraph(type switch { "TOWRE RW" => "Real Word (RW)", "TOWRE NW" => "Non Word (NW)", _ => type }), layout.BodyFontPoints, true, Ink);
            for (var i = 0; i < Periods.Length; i++)
            {
                var slot = 1 + i * 2;
                var result = screeners.Results.Where(result => result.AssessmentType == type && result.Period == Periods[i])
                    .OrderByDescending(result => result.AssessmentDate).FirstOrDefault();
                var (fill, font) = ResultColours(result);
                scores[slot].Shading.Color = fill;
                var score = scores[slot].AddParagraph();
                Style(score, layout.BodyFontPoints, false, font);
                score.Format.Alignment = ParagraphAlignment.Center;
                if (result?.Exempt == true) score.AddText("Exempt");
                else if (result is null) score.AddText("—");
                else
                {
                    score.AddFormattedText(result.StandardScore?.ToString(Canadian) ?? "—", TextFormat.Bold);
                    if (!string.IsNullOrWhiteSpace(result.DescriptiveTerm)) score.AddText("  " + result.DescriptiveTerm);
                }
                var date = dates[slot].AddParagraph(result?.AssessmentDate?.ToString("MMMM d, yyyy", Canadian) ?? "");
                Style(date, Math.Max(6.5, layout.BodyFontPoints - 2), false, Muted);
                date.Format.Alignment = ParagraphAlignment.Center;
                dates[slot].Borders.Bottom.Width = .5;
                dates[slot].Borders.Bottom.Color = Line;
            }
        }
        return table;
    }

    internal static (Color Fill, Color Font) ResultColours(StudentPlanScreenerResult? result)
    {
        if (result is null || result.Exempt) return (Color.Parse("#EDF3F7"), Ink);
        var fill = ValidHex(result.DescriptiveTermFill) ?? "#FFFFFF";
        var font = ValidHex(result.DescriptiveTermFont);
        if (font is null)
        {
            var colour = Color.Parse(fill);
            font = (colour.R * .299 + colour.G * .587 + colour.B * .114) < 140 ? "#FFFFFF" : "#000000";
        }
        // Exact RGB values from Descriptive Terms: no opacity, blending or tint.
        return (Color.Parse(fill), Color.Parse(font));
    }

    private static string? ValidHex(string? value)
    {
        var hex = value?.Trim().TrimStart('#');
        return hex is not null && Regex.IsMatch(hex, "^[0-9a-fA-F]{6}$") ? "#" + hex : null;
    }
}
