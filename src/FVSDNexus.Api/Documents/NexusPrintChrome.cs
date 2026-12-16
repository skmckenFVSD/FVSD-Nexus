using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

// Shared by Program Plans and student reports. Student identity belongs in the body.
internal static class NexusPrintChrome
{
    internal static void Masthead(Section section, string year, string title, string documentLabel, bool repeat = false)
    {
        var table = repeat ? section.Headers.Primary.AddTable() : section.AddTable();
        table.Rows.LeftIndent = 0; table.LeftPadding = table.RightPadding = 4;
        foreach (var width in new[] { 44d, ContentWidthFor(section) - 168, 124d }) table.AddColumn(Unit.FromPoint(width));
        table.TopPadding = table.BottomPadding = 7;
        var row = table.AddRow(); row.Height = 64; row.HeightRule = RowHeightRule.Exactly; row.VerticalAlignment = VerticalAlignment.Center;
        var image = row[0].AddImage("base64:" + Convert.ToBase64String(NexusPdfFonts.Asset("Brand.fvsd-mark-white.png")));
        image.LockAspectRatio = true; image.Height = 42;
        Style(row[1].AddParagraph("PRIVATE AND CONFIDENTIAL"), 6.5, true, Colors.White);
        var heading = row[1].AddParagraph(title); Style(heading, 17, true, Colors.White); heading.Format.SpaceBefore = 3;
        Style(row[1].AddParagraph("Fort Vermilion School Division"), 8, false, Colors.White);
        var schoolYear = row[2].AddParagraph("School Year\n" + year + "\n" + documentLabel);
        Style(schoolYear, 8.5, false, Colors.White); schoolYear.Format.Alignment = ParagraphAlignment.Right;
    }

    internal static void Footer(HeaderFooter footer, DateTimeOffset printedAt, double? contentWidth = null, int? pageNumber = null, string timestampLabel = "Last Composed")
    {
        var paragraph = footer.AddParagraph("Private and Confidential | " + timestampLabel + ": " + StudentPlanOpeningPage.CompositionTime(printedAt));
        Style(paragraph, 6.5, false, Muted); paragraph.Format.Borders.Top.Width = .5; paragraph.Format.Borders.Top.Color = Line;
        paragraph.Format.SpaceBefore = 3;
        paragraph.Format.AddTabStop(Unit.FromPoint(contentWidth ?? ContentWidth), TabAlignment.Right);
        paragraph.AddTab(); paragraph.AddText("Page ");
        if (pageNumber is null) paragraph.AddPageField(); else paragraph.AddText(pageNumber.Value.ToString(Canadian));
    }

    internal static void DrawMasthead(PdfDocument pdf, int pageIndex)
    {
        var margin = Unit.FromMillimeter(MarginMm).Point;
        var width = pdf.Pages[pageIndex].Width.Point - 2 * margin;
        using var graphics = XGraphics.FromPdfPage(pdf.Pages[pageIndex], XGraphicsPdfPageOptions.Prepend);
        var brush = new XLinearGradientBrush(new XPoint(margin, margin), new XPoint(margin + width, margin),
            XColor.FromArgb(7, 25, 64), XColor.FromArgb(40, 115, 138));
        graphics.DrawRectangle(brush, margin, margin, width, 64);
    }
}
