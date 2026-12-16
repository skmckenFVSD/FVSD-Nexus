using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

public interface ICompletionsReportPdfRenderer
{
    byte[]? Render(CompletionsReportDataset dataset, CancellationToken cancellationToken);
}
public sealed class PdfSharpCompletionsReportRenderer(PdfSharpRuntime runtime, TimeProvider clock) : ICompletionsReportPdfRenderer
{
    public byte[]? Render(CompletionsReportDataset dataset, CancellationToken cancellationToken) =>
        runtime.Licensed ? CompletionsReportPdf.Render(dataset, clock.GetUtcNow(), cancellationToken) : null;
}
public static class CompletionsReportPdf
{
    public const string Title = "Assessment Completions";
    public static byte[] Render(CompletionsReportDataset data, DateTimeOffset printedAt, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var renderer = new PdfDocumentRenderer { Document = Build(data, printedAt) };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        for (var page = 0; page < pdf.PageCount; page++)
        { cancellationToken.ThrowIfCancellationRequested(); NexusPrintChrome.DrawMasthead(pdf, page); }
        using var output = new MemoryStream(); pdf.Save(output, closeStream: false); return output.ToArray();
    }
    internal static Document Build(CompletionsReportDataset data, DateTimeOffset printedAt)
    {
        if (data.Periods.Count == 0 || data.Assessments.Count == 0 || data.Students.Count == 0)
            throw new ArgumentException("Choose a section with students and configured assessments.");
        var document = new Document(); document.Info.Title = Title; document.Info.Author = "Fort Vermilion School Division";
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = NexusPdfFonts.Family; normal.Font.Size = 9; normal.Font.Color = Ink; normal.ParagraphFormat.SpaceAfter = 0;
        foreach (var period in data.Periods.OrderBy(period => period.Period))
        {
            var section = document.AddSection();
            section.PageSetup.PageFormat = PageFormat.Letter; section.PageSetup.Orientation = Orientation.Landscape;
            section.PageSetup.SectionStart = BreakType.BreakNextPage;
            section.PageSetup.LeftMargin = section.PageSetup.RightMargin = Unit.FromMillimeter(MarginMm);
            section.PageSetup.TopMargin = Unit.FromMillimeter(MarginMm).Point + 76;
            section.PageSetup.BottomMargin = Unit.FromMillimeter(12);
            section.PageSetup.HeaderDistance = Unit.FromMillimeter(MarginMm); section.PageSetup.FooterDistance = Unit.FromMillimeter(6);
            NexusPrintChrome.Masthead(section, data.SchoolYear, Title, period.Label + " · Completions Report", repeat: true);
            NexusPrintChrome.Footer(section.Footers.Primary, printedAt, ContentWidthFor(section), timestampLabel: "Generated");
            var heading = section.AddParagraph(period.Label, StyleNames.Heading2); Style(heading, 14, true, Ink);
            heading.Format.SpaceAfter = 4; heading.Format.KeepWithNext = true;
            var scope = section.AddParagraph(data.Section.SchoolName + " · " + data.Section.CourseName + " · " + data.Section.TeacherName);
            Style(scope, 9, false, Muted); scope.Format.SpaceAfter = 4; scope.Format.KeepWithNext = true;
            var legend = section.AddParagraph();
            var yes = legend.AddFormattedText("✓"); yes.Font.Name = NexusPdfFonts.SymbolsFamily; yes.Color = Color.Parse("#13733A");
            legend.AddText(" Submitted     ");
            var no = legend.AddFormattedText("×"); no.Font.Name = NexusPdfFonts.SymbolsFamily; no.Color = Color.Parse("#BD1823");
            legend.AddText(" Not submitted     N/A Not required in this period or exempt");
            Style(legend, 8, false, Muted); legend.Format.SpaceAfter = 6; legend.Format.KeepWithNext = true;
            foreach (var grade in period.Rows.GroupBy(row => row.GradeValue).OrderBy(group => group.Key))
            {
                var width = ContentWidthFor(section); var nameWidth = 244d;
                var table = Table(section, new[] { nameWidth }.Concat(Enumerable.Repeat((width - nameWidth) / data.Assessments.Count, data.Assessments.Count)).ToArray());
                table.TopPadding = table.BottomPadding = 2; table.Borders.Width = .4; table.Borders.Color = Line;
                var gradeRow = table.AddRow(); gradeRow.HeadingFormat = true; gradeRow.KeepWith = 1;
                gradeRow.Shading.Color = Blue; gradeRow[0].MergeRight = data.Assessments.Count;
                var gradeTitle = gradeRow[0].AddParagraph(grade.First().Grade); gradeTitle.Style = StyleNames.Heading2; Style(gradeTitle, 11, true, Colors.White);
                var columns = table.AddRow(); columns.HeadingFormat = true; columns.KeepWith = 0; columns.Shading.Color = Color.Parse("#EDF4F9");
                Style(columns[0].AddParagraph("Student"), 8, true, Ink);
                for (var index = 0; index < data.Assessments.Count; index++)
                { var label = columns[index + 1].AddParagraph(data.Assessments[index].Label); Style(label, 8, true, Ink); label.Format.Alignment = ParagraphAlignment.Center; }
                var rowIndex = 0;
                foreach (var student in grade.OrderBy(row => data.ObfuscateStudents ? row.ObfuscatedName ?? "Student (masked)" : row.Name, StringComparer.Create(Canadian, true)))
                {
                    var row = table.AddRow(); row.VerticalAlignment = VerticalAlignment.Center; row.Height = 14; row.HeightRule = RowHeightRule.AtLeast;
                    if (rowIndex++ % 2 == 1) row.Shading.Color = Color.Parse("#F6F9FB");
                    row[0].AddParagraph(data.ObfuscateStudents ? student.ObfuscatedName ?? "Student (masked)" : student.Name);
                    for (var index = 0; index < data.Assessments.Count; index++)
                    {
                        var status = student.Cells.Single(cell => cell.Assessment == data.Assessments[index].Value).Status;
                        var value = row[index + 1].AddParagraph(); value.Format.Alignment = ParagraphAlignment.Center;
                        value.Format.LineSpacingRule = LineSpacingRule.Exactly; value.Format.LineSpacing = 11;
                        var symbol = value.AddFormattedText(status == "submitted" ? "✓" : status == "not-submitted" ? "×" : "N/A");
                        symbol.Font.Name = status == "not-applicable" ? NexusPdfFonts.Family : NexusPdfFonts.SymbolsFamily;
                        symbol.Font.Size = status == "not-applicable" ? 8 : 11;
                        symbol.Font.Color = Color.Parse(status == "submitted" ? "#13733A" : status == "not-submitted" ? "#BD1823" : "#53697A");
                    }
                }
                var gap = section.AddParagraph(); gap.Format.Font.Size = 1; gap.Format.SpaceAfter = 7;
            }
        }
        return document;
    }
}
