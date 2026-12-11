using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;

namespace FVSDNexus.Api.Documents;

// Shared print vocabulary. Section builders append native document elements;
// only the document compiler owns page setup, mastheads, footers and PDF rendering.
internal static class StudentPlanPrintStyles
{
    internal static readonly Color Ink = Color.Parse("#173B56");
    internal static readonly Color Muted = Color.Parse("#53697A");
    internal static readonly Color Blue = Color.Parse("#1E5279");
    internal static readonly Color GroupTeal = Color.Parse("#176F7A");
    internal static readonly object GroupHeadingTag = new();
    internal static readonly object FlowBlockGapTag = new();
    internal static readonly Color Line = Color.Parse("#D6E2EA");
    internal static readonly CultureInfo Canadian = CultureInfo.GetCultureInfo("en-CA");
    internal const double MarginMm = 10;
    internal static double ContentWidth => Unit.FromInch(8.5).Point - 2 * Unit.FromMillimeter(MarginMm).Point;
    internal static double ContentWidthFor(Section section) =>
        Unit.FromInch(section.PageSetup.Orientation == Orientation.Landscape ? 11 : 8.5).Point - 2 * Unit.FromMillimeter(MarginMm).Point;

    internal static Table Table(Section section, params double[] widths)
    {
        var table = section.AddTable();
        table.Rows.LeftIndent = 0;
        table.TopPadding = table.BottomPadding = StudentPlanPrintLayout.OpeningPage.CellPaddingPoints;
        table.LeftPadding = table.RightPadding = 4;
        foreach (var width in widths) table.AddColumn(Unit.FromPoint(width));
        return table;
    }

    internal static void DetailRow(Table table, string firstLabel, string? firstValue, string secondLabel, string? secondValue)
    {
        var row = table.AddRow();
        Style(row[0].AddParagraph(firstLabel), 7.5, true, Muted);
        row[1].AddParagraph(Recorded(firstValue));
        Style(row[2].AddParagraph(secondLabel), 7.5, true, Muted);
        row[3].AddParagraph(Recorded(secondValue));
        for (var col = 0; col < 4; col++) { row[col].Borders.Bottom.Width = .5; row[col].Borders.Bottom.Color = Line; }
    }

    internal static Table Heading(Section section, string text, StudentPlanPrintLayout? layout = null)
    {
        var table = Table(section, ContentWidthFor(section));
        var compressed = layout?.BreakBeforeModules == false;
        if (compressed) table.TopPadding = table.BottomPadding = 1;
        var row = table.AddRow();
        row.Shading.Color = Blue;
        row.KeepWith = 0;
        var paragraph = row[0].AddParagraph(text);
        Style(paragraph, compressed ? 9 : 10, true, Colors.White);
        paragraph.Format.KeepWithNext = true;
        var gap = section.AddParagraph();
        gap.Format.Font.Size = 1;
        gap.Format.SpaceAfter = compressed ? 1 : 4;
        gap.Format.KeepWithNext = true;
        return table;
    }

    internal static void SmallHeading(Section section, string text)
    {
        var paragraph = section.AddParagraph(text);
        Style(paragraph, 8, true, Blue);
        paragraph.Format.Shading.Color = Color.Parse("#F2F8FA");
        paragraph.Format.SpaceBefore = 4;
        paragraph.Format.SpaceAfter = 2;
        paragraph.Format.KeepWithNext = true;
    }

    internal static Table GroupHeading(Section section, string text)
    {
        var table = Table(section, ContentWidthFor(section));
        table.Tag = GroupHeadingTag;
        table.TopPadding = table.BottomPadding = 6;
        table.Format.KeepWithNext = true;
        var row = table.AddRow();
        row.Shading.Color = GroupTeal;
        Style(row[0].AddParagraph(text), 13, true, Colors.White);
        var gap = section.AddParagraph();
        gap.Tag = GroupHeadingTag;
        gap.Format.Font.Size = 1;
        gap.Format.LineSpacingRule = LineSpacingRule.Exactly;
        gap.Format.LineSpacing = 9;
        gap.Format.KeepWithNext = true;
        return table;
    }

    internal static void ModuleDescription(Paragraph paragraph, StudentPlanPrintLayout layout, double? size = null)
    {
        Style(paragraph, size ?? layout.BodyFontPoints - 1, false, Muted);
        paragraph.Format.SpaceAfter = layout.BodyFontPoints;
        paragraph.Format.KeepWithNext = true;
    }

    internal static void FlowBlockGap(Section section, StudentPlanPrintLayout layout)
    {
        var gap = section.AddParagraph();
        gap.Tag = FlowBlockGapTag;
        gap.Format.Font.Size = 1;
        gap.Format.LineSpacingRule = LineSpacingRule.Exactly;
        gap.Format.LineSpacing = 2 * layout.BodyFontPoints;
        gap.Format.SpaceBefore = gap.Format.SpaceAfter = 0;
        gap.Format.KeepWithNext = true;
    }

    internal static void Style(Paragraph paragraph, double size, bool bold, Color color)
    { paragraph.Format.Font.Size = size; paragraph.Format.Font.Bold = bold; paragraph.Format.Font.Color = color; }
    internal static string Recorded(string? value) => string.IsNullOrWhiteSpace(value) ? "Not recorded" : value;
    internal static string CalendarDate(string? value) => value?.Length >= 10 && DateOnly.TryParseExact(value[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        ? date.ToString("MMMM d, yyyy", Canadian) : "Not recorded";
}
