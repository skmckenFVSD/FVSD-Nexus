using System.Globalization;
using System.Text.RegularExpressions;
using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

public static class ScreenerReportPdf
{
    public const string Title = "Student Screener Assessment Results";
    internal static string StudentName(ScreenerReportDataset data, AssessmentStudent student) =>
        data.ObfuscateStudents ? student.ObfuscatedName ?? "Student (masked)" : student.Name;
    internal static bool IsPa(ScreenerReportAssessment type) => type.Group == "CTOPP" && type.Name.EndsWith("(PA)", StringComparison.OrdinalIgnoreCase);
    internal static bool IsSub(ScreenerReportAssessment type) => type.Group == "TOWRE" && type.Name != "TOWRE" || type.Group == "CTOPP" && type.Name != "CTOPP";
    internal static string AssessmentTitle(ScreenerReportAssessment type)
    {
        var title = Plain(type.ReportTitle);
        if (type.Group != "CTOPP" || type.Name == "CTOPP") return title;
        title = Regex.Replace(title, @"\s*\((?:Sub Test|Composite)\)", "", RegexOptions.IgnoreCase).Trim();
        return title + (IsPa(type) ? " (Composite)" : " (Sub Test)");
    }
    internal static string Plain(string? value) => Regex.Replace(string.Join(" ", StudentPlanRichText.Paragraphs(value).SelectMany(line => line).Select(run => run.Text)), @"\s+", " ").Trim();
    internal static IReadOnlyList<ScreenerReportAssessment> OrderedTypes(ScreenerReportDataset data, IReadOnlyList<ScreenerReportEntry> entries) =>
        data.Types.Where(type => entries.Any(entry => entry.AssessmentTypeId == type.Id))
            .OrderBy(type => type.Group == "WRAT-5" ? 1 : 0)
            .ThenBy(type => data.Types.Where(item => item.Group == type.Group).Min(item => item.SortOrder))
            .ThenBy(type => IsPa(type) ? int.MaxValue : type.SortOrder).ToArray();

    public static byte[] Render(ScreenerReportDataset data, IReadOnlyList<Guid> studentIds, DateTimeOffset printedAt, CancellationToken cancellationToken = default)
    {
        if (studentIds.Count == 0 || studentIds.Distinct().Count() != studentIds.Count
            || studentIds.Any(id => !data.Students.Any(student => student.Id == id) || !data.Entries.Any(entry => entry.StudentId == id)))
            throw new ArgumentException("Choose students from the loaded report results.");
        using var combined = new PdfDocument();
        combined.Info.Title = Title; combined.Info.Author = "Fort Vermilion School Division";
        combined.Info.Subject = "Report Card | " + data.SchoolYear;
        var pageNumber = 0;
        foreach (var student in data.Students.Where(student => studentIds.Contains(student.Id)).OrderBy(student => StudentName(data, student), StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested(); pageNumber++;
            byte[]? content = null;
            // All entries and descriptions are preserved in every profile. A profile
            // changes only type size/padding; it never removes or truncates a row.
            foreach (var size in new[] { 9d, 8.5, 8, 7.5 })
            {
                cancellationToken.ThrowIfCancellationRequested();
                var renderer = new PdfDocumentRenderer { Document = BuildStudent(data, student, printedAt, pageNumber, size) };
                renderer.RenderDocument();
                using var rendered = renderer.PdfDocument;
                if (rendered.PageCount != 1) continue;
                NexusPrintChrome.DrawMasthead(rendered, 0);
                using var bytes = new MemoryStream(); rendered.Save(bytes, closeStream: false); content = bytes.ToArray(); break;
            }
            if (content is null) throw new ArgumentException("A student's results exceed the one-page report layout. Narrow the period or assessment selection; no results have been omitted.");
            using var input = new MemoryStream(content);
            using var imported = PdfReader.Open(input, PdfDocumentOpenMode.Import);
            var page = combined.AddPage(imported.Pages[0]);
            combined.Outlines.Add(StudentName(data, student), page, false);
        }
        using var output = new MemoryStream(); combined.Save(output, closeStream: false); return output.ToArray();
    }

    internal static Document BuildStudent(ScreenerReportDataset data, AssessmentStudent student, DateTimeOffset printedAt, int pageNumber, double size = 9)
    {
        var entries = data.Entries.Where(entry => entry.StudentId == student.Id).ToArray();
        var types = OrderedTypes(data, entries);
        // Keep the annual grid stable even when the query returns one period.
        int[] periods = [1, 2, 3];
        var document = new Document(); document.Info.Title = Title; document.Info.Author = "Fort Vermilion School Division";
        var normal = document.Styles[StyleNames.Normal]!; normal.Font.Name = NexusPdfFonts.Family; normal.Font.Size = size; normal.Font.Color = Ink;
        normal.ParagraphFormat.SpaceAfter = 0;
        foreach (var heading in new[] { StyleNames.Heading1, StyleNames.Heading2, StyleNames.Heading3 })
        { var style = document.Styles[heading]!; style.Font.Name = NexusPdfFonts.Family; style.Font.Color = Ink; style.ParagraphFormat.SpaceBefore = 0; style.ParagraphFormat.SpaceAfter = 0; }
        var section = document.AddSection(); section.PageSetup.PageFormat = PageFormat.Letter; section.PageSetup.Orientation = Orientation.Portrait;
        section.PageSetup.LeftMargin = section.PageSetup.RightMargin = Unit.FromMillimeter(MarginMm);
        section.PageSetup.TopMargin = section.PageSetup.BottomMargin = Unit.FromMillimeter(MarginMm);
        section.PageSetup.HeaderDistance = section.PageSetup.FooterDistance = Unit.FromMillimeter(6);
        NexusPrintChrome.Footer(section.Footers.Primary, printedAt, pageNumber: pageNumber, timestampLabel: "Generated");
        NexusPrintChrome.Masthead(section, data.SchoolYear, Title, "Report Card");
        var name = section.AddParagraph(StudentName(data, student), StyleNames.Heading1); Style(name, 16, true, Ink); name.Format.SpaceBefore = 8; name.Format.SpaceAfter = 5;
        var details = Table(section, ContentWidth * .15, ContentWidth * .35, ContentWidth * .15, ContentWidth * .35);
        details.Format.Font.Size = Math.Max(7, size - 1); details.TopPadding = details.BottomPadding = 3;
        var schools = string.Join("; ", entries.Select(entry => entry.School).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct());
        var grades = string.Join("; ", entries.Select(entry => entry.Grade).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct());
        DetailRow(details, "School year", data.SchoolYear, "School", string.IsNullOrWhiteSpace(schools) ? data.Section.SchoolName : schools);
        DetailRow(details, "Grade at assessment", string.IsNullOrWhiteSpace(grades) ? "Not recorded" : grades, "Current section", data.Section.CourseName);
        var legend = section.AddParagraph("Score and descriptive term · Teacher at assessment shown below each result");
        Style(legend, 7, false, Muted); legend.Format.SpaceBefore = 5; legend.Format.SpaceAfter = 4;

        foreach (var curriculum in new[] { "Literacy", "Numeracy" })
        {
            var curriculumTypes = types.Where(type => (type.Group == "WRAT-5" ? "Numeracy" : "Literacy") == curriculum).ToArray();
            if (curriculumTypes.Length == 0) continue;
            var heading = Table(section, Widths(periods.Length)); heading.TopPadding = heading.BottomPadding = 4;
            heading.Format.KeepWithNext = true;
            var row = heading.AddRow(); row.Shading.Color = Blue;
            var caption = row[0].AddParagraph(curriculum); caption.Style = StyleNames.Heading2; Style(caption, 11, true, Colors.White);
            for (var i = 0; i < periods.Length; i++) { var period = row[1 + i * 2].AddParagraph(Period(periods[i])); Style(period, 8, true, Colors.White); period.Format.Alignment = ParagraphAlignment.Center; }
            string? previousGroup = null;
            foreach (var type in curriculumTypes)
            {
                if (type.Group != previousGroup && IsSub(type))
                { var parent = section.AddParagraph(type.Group, StyleNames.Heading3); Style(parent, size + 1, true, Blue); parent.Format.SpaceBefore = 4; parent.Format.KeepWithNext = true; }
                previousGroup = type.Group;
                Assessment(section, type, entries.Where(entry => entry.AssessmentTypeId == type.Id).ToArray(), periods, size);
            }
        }
        if (data.UnavailableTypes.Count > 0)
        {
            var warning = section.AddParagraph("Selected assessment types not connected to this report: " + string.Join("; ", data.UnavailableTypes) + ".");
            Style(warning, 7, false, Muted); warning.Format.SpaceBefore = 5;
        }
        return document;
    }

    private static double[] Widths(int periods)
    {
        var widths = new List<double> { ContentWidth * .40 };
        for (var i = 0; i < periods; i++) { widths.Add((ContentWidth * .60 - 5 * (periods - 1)) / periods); if (i < periods - 1) widths.Add(5); }
        return widths.ToArray();
    }
    private static string Period(int value) => value switch { 1 => "Fall", 2 => "Winter", 3 => "Spring", _ => "Period not recorded" };
    private static void Assessment(Section section, ScreenerReportAssessment type, IReadOnlyList<ScreenerReportEntry> entries, int[] periods, double size)
    {
        var table = Table(section, Widths(periods.Length)); table.TopPadding = table.BottomPadding = size >= 9 ? 3 : size >= 8 ? 2 : 1;
        var byPeriod = periods.Select(period => entries.Where(entry => entry.Period == period).OrderBy(entry => entry.AssessmentDate).ThenBy(entry => entry.RecordId).ToArray()).ToArray();
        var rows = Math.Max(1, byPeriod.Max(items => items.Length));
        for (var number = 0; number < rows; number++)
        {
            var scores = table.AddRow(); var teachers = table.AddRow(); scores.KeepWith = 1;
            if (number == 0)
            {
                scores[0].MergeDown = rows * 2 - 1; scores.KeepWith = rows * 2 - 1;
                var title = scores[0].AddParagraph(AssessmentTitle(type)); title.Style = StyleNames.Heading3; Style(title, size + .5, true, Blue);
                title.Format.LeftIndent = IsSub(type) ? 12 : 0;
                var description = Plain(type.Description);
                if (description.Length > 0) { var paragraph = scores[0].AddParagraph(description); Style(paragraph, Math.Max(7, size - 1), false, Muted); paragraph.Format.SpaceBefore = 2; paragraph.Format.LeftIndent = IsSub(type) ? 12 : 0; }
            }
            for (var i = 0; i < periods.Length; i++)
            {
                var column = 1 + i * 2; var entry = byPeriod[i].ElementAtOrDefault(number);
                if (entry is null)
                { scores[column].Shading.Color = Color.Parse("#EDF3F7"); var empty = scores[column].AddParagraph("—"); Style(empty, size, false, Muted); empty.Format.Alignment = ParagraphAlignment.Center; continue; }
                var colours = StudentPlanScreenersPrintBlock.ResultColours(new(type.Group, Period(entry.Period), entry.Period, entry.AssessmentDate, entry.Score,
                    entry.DescriptiveTerm, entry.Fill, entry.Font, entry.Exempt));
                scores[column].Shading.Color = colours.Fill;
                var score = scores[column].AddParagraph(); Style(score, size, true, colours.Font); score.Format.Alignment = ParagraphAlignment.Center;
                score.AddText(entry.Exempt ? "Exempt" : entry.Score?.ToString(CultureInfo.InvariantCulture) ?? (entry.RawScore is null ? "—" : entry.RawScore + " raw"));
                if (!entry.Exempt) { var term = scores[column].AddParagraph(entry.DescriptiveTerm); Style(term, Math.Max(7, size - 1), false, colours.Font); term.Format.Alignment = ParagraphAlignment.Center; }
                var teacher = teachers[column].AddParagraph("Teacher: " + Recorded(entry.Teacher) + (rows > 1 && entry.AssessmentDate is not null ? " · " + entry.AssessmentDate.Value.ToString("MMM d", Canadian) : ""));
                Style(teacher, Math.Max(6.5, size - 1.5), false, Muted); teacher.Format.Alignment = ParagraphAlignment.Center;
            }
        }
        var gap = section.AddParagraph(); gap.Format.Font.Size = 1; gap.Format.SpaceAfter = size >= 9 ? 4 : size >= 8 ? 2 : 0;
    }
}
