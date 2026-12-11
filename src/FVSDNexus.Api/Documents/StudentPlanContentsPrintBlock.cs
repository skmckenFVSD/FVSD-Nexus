using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Pdf;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal sealed record StudentPlanContentsEntry(string Group, string Name, string Bookmark, DocumentObject Target);
internal sealed record StudentPlanContentsState(IReadOnlyList<StudentPlanContentsEntry> Entries, IReadOnlySet<DocumentObject> Elements, DocumentObject Heading);

internal static class StudentPlanContentsPrintBlock
{
    internal static List<StudentPlanContentsEntry> OpeningEntries(Document document, bool signatures)
    {
        var entries = new List<StudentPlanContentsEntry>();
        foreach (var name in signatures ? new[] { "Student Details", "Signatures" } : ["Student Details"])
        {
            var table = document.Sections[0].Elements.OfType<Table>().First(table =>
                table.Rows.Count > 0 && table.Rows[0][0].Elements.OfType<Paragraph>()
                    .Any(paragraph => paragraph.Elements.OfType<Text>().Any(text => text.Content == name)));
            entries.Add(CreateEntry("Student Overview", name, entries.Count, table));
        }
        return entries;
    }

    internal static StudentPlanContentsEntry CreateEntry(string? group, string name, int index, DocumentObject target)
    {
        var bookmark = $"ipp_module_{index:D4}";
        var paragraph = target switch {
            Paragraph value => value,
            Table table when table.Rows.Count > 0 => table.Rows[0][0].Elements.OfType<Paragraph>().First(),
            _ => throw new InvalidOperationException("A printed module must expose its first heading for the contents page.")
        };
        paragraph.AddBookmark(bookmark);
        return new(string.IsNullOrWhiteSpace(group) ? "Other Modules" : group.Trim(), name, bookmark, target);
    }

    internal static StudentPlanContentsState Append(Section section, IReadOnlyList<StudentPlanContentsEntry> entries, string? reportingPeriod = null)
    {
        var heading = section.AddParagraph("Contents");
        Style(heading, 18, true, Blue);
        heading.Format.SpaceAfter = 10;
        heading.Format.KeepWithNext = true;
        var description = section.AddParagraph("Select a module to go to its page.");
        Style(description, 8, false, Muted);
        description.Format.SpaceAfter = 8;
        description.Format.KeepWithNext = true;
        if (!string.IsNullOrWhiteSpace(reportingPeriod))
        {
            var period = section.AddParagraph("Reporting period: " + reportingPeriod);
            Style(period, 9, true, Ink);
            period.Format.SpaceAfter = 8;
            period.Format.KeepWithNext = true;
        }
        var width = ContentWidthFor(section);
        foreach (var group in entries.GroupBy(entry => entry.Group, StringComparer.OrdinalIgnoreCase))
        {
            var label = section.AddParagraph();
            Style(label, 11, true, GroupTeal);
            label.Format.SpaceBefore = 10;
            label.Format.SpaceAfter = 5;
            label.Format.KeepWithNext = true;
            var groupLink = label.AddHyperlink(group.First().Bookmark, HyperlinkType.Bookmark);
            groupLink.Font.Color = GroupTeal;
            groupLink.AddText(group.Key);
            foreach (var entry in group)
            {
                var item = section.AddParagraph();
                Style(item, 9, false, Ink);
                item.Format.LeftIndent = 12;
                item.Format.SpaceAfter = 5;
                item.Format.KeepTogether = true;
                item.Format.AddTabStop(Unit.FromPoint(width - 12), TabAlignment.Right, TabLeader.Dots);
                var link = item.AddHyperlink(entry.Bookmark, HyperlinkType.Bookmark);
                link.Font.Color = Ink;
                link.AddText(entry.Name + "\t");
                link.AddPageRefField(entry.Bookmark);
            }
        }
        return new(entries, new HashSet<DocumentObject>(section.Elements.Cast<DocumentObject>(), ReferenceEqualityComparer.Instance), heading);
    }

    internal static void AddOutline(PdfDocumentRenderer renderer, PdfDocument pdf, StudentPlanContentsState contents)
    {
        int PageOf(DocumentObject target)
        {
            for (var page = 1; page <= pdf.PageCount; page++)
                if (renderer.DocumentRenderer.GetRenderInfoFromPage(page)?.Any(info => ReferenceEquals(info.DocumentObject, target)) == true)
                    return page - 1;
            throw new InvalidOperationException("A contents entry has no rendered destination page.");
        }
        pdf.Outlines.Add("Contents", pdf.Pages[PageOf(contents.Heading)]);
        foreach (var group in contents.Entries.GroupBy(entry => entry.Group, StringComparer.OrdinalIgnoreCase))
        {
            var parent = pdf.Outlines.Add(group.Key, pdf.Pages[PageOf(group.First().Target)], false);
            foreach (var entry in group) parent.Outlines.Add(entry.Name, pdf.Pages[PageOf(entry.Target)]);
        }
    }
}
