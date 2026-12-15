using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using System.Text.RegularExpressions;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;
using Document = MigraDoc.DocumentObjectModel.Document;

namespace FVSDNexus.Api.Documents;

internal static class UserGuidePdfRenderer
{
    internal sealed record Topic(string Id, string Chapter, string Title, IElement Element, string Bookmark);
    internal static byte[] Render(string html, string assetRoot)
    {
        var document = Build(html, assetRoot);
        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        using var output = new MemoryStream();
        pdf.Save(output, closeStream: false);
        return output.ToArray();
    }

    internal static Document Build(string html, string assetRoot)
    {
        var source = new HtmlParser().ParseDocument(html);
        var topics = source.QuerySelectorAll("article.topic").Select((element, index) => new Topic(element.Id ?? "",
            Clean(element.QuerySelector(".chapter-kicker")?.TextContent),
            Clean(element.GetAttribute("data-title") ?? element.QuerySelector("h2")?.TextContent), element, $"guide_topic_{index:D3}")).ToArray();
        if (topics.Length == 0 || topics.Any(topic => string.IsNullOrWhiteSpace(topic.Id)) || topics.Select(topic => topic.Id).Distinct().Count() != topics.Length)
            throw new UserGuideUnavailableException("The guide needs valid, unique topic headings before it can be printed.");
        var bookmarks = topics.ToDictionary(topic => topic.Id, topic => topic.Bookmark);
        var revised = source.QuerySelector("meta[name='nexus-guide-updated']")?.GetAttribute("content") ?? "Not recorded";
        var draft = source.QuerySelector(".draft") is not null;
        var document = new Document();
        document.Info.Title = "FVSD Nexus - Staff User Guide";
        document.Info.Author = "Fort Vermilion School Division";
        document.Info.Subject = $"Nexus staff guidance; content updated {revised}";
        document.Info.Keywords = string.Join("; ", topics.Select(topic => topic.Title));
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = NexusPdfFonts.Family; normal.Font.Size = 10; normal.Font.Color = Ink;
        normal.ParagraphFormat.SpaceAfter = 6;
        var cover = NewSection(document, "Staff User Guide", revised);
        var masthead = Table(cover, ContentWidth);
        masthead.TopPadding = masthead.BottomPadding = 14;
        var row = masthead.AddRow(); row.Shading.Color = Blue;
        Style(row[0].AddParagraph("FVSD Nexus"), 26, true, Colors.White);
        Style(row[0].AddParagraph("Staff User Guide"), 18, true, Colors.White);
        var subtitle = cover.AddParagraph(Clean(source.QuerySelector(".hero .subtitle")?.TextContent));
        subtitle.Format.SpaceBefore = 16;
        cover.AddParagraph("Content updated: " + revised);
        if (draft) { var notice = cover.AddParagraph("WORKING DRAFT - wording and screenshots are being reviewed."); Style(notice, 10, true, Blue); }
        cover.AddParagraph("Fort Vermilion School Division");
        var contents = NewSection(document, "Contents", revised);
        Style(contents.AddParagraph("Contents"), 20, true, Blue);
        foreach (var chapter in topics.GroupBy(topic => topic.Chapter))
        {
            var title = contents.AddParagraph(chapter.Key); Style(title, 12, true, GroupTeal);
            title.Format.SpaceBefore = 8; title.Format.SpaceAfter = 4; title.Format.KeepWithNext = true;
            foreach (var topic in chapter)
            {
                var entry = contents.AddParagraph();
                entry.Format.Font.Size = 9.5; entry.Format.SpaceAfter = 2;
                entry.Format.AddTabStop(Unit.FromPoint(ContentWidth), TabAlignment.Right, TabLeader.Dots);
                var link = entry.AddHyperlink(topic.Bookmark, HyperlinkType.Bookmark);
                link.AddText(topic.Title + "\t"); link.AddPageRefField(topic.Bookmark);
            }
        }
        foreach (var chapter in topics.GroupBy(topic => topic.Chapter))
        {
            var section = NewSection(document, chapter.Key, revised);
            var title = section.AddParagraph(chapter.Key); Style(title, 20, true, Blue);
            title.Format.SpaceAfter = 14; title.Format.KeepWithNext = true; title.Format.OutlineLevel = OutlineLevel.Level1;
            foreach (var topic in chapter)
            {
                var heading = section.AddParagraph(topic.Title); Style(heading, 13, true, Blue);
                heading.Format.SpaceBefore = 10; heading.Format.SpaceAfter = 8; heading.Format.KeepWithNext = true;
                heading.AddBookmark(topic.Bookmark); heading.Format.OutlineLevel = OutlineLevel.Level2;
                var intro = topic.Element.QuerySelector(".topic-head > .intro");
                if (intro is not null) Inline(section.AddParagraph(), intro, bookmarks);
                var body = topic.Element.QuerySelector(".topic-body");
                if (body is not null) foreach (var child in body.Children) Block(section, child, bookmarks, assetRoot);
            }
        }
        return document;
    }

    private static Section NewSection(Document document, string chapter, string revised)
    {
        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.Letter;
        section.PageSetup.SectionStart = BreakType.BreakNextPage;
        section.PageSetup.LeftMargin = section.PageSetup.RightMargin = Unit.FromMillimeter(10);
        section.PageSetup.TopMargin = section.PageSetup.BottomMargin = Unit.FromMillimeter(15);
        section.PageSetup.HeaderDistance = section.PageSetup.FooterDistance = Unit.FromMillimeter(7);
        var header = section.Headers.Primary.AddParagraph("FVSD Nexus | " + chapter); Style(header, 8, true, Blue);
        header.Format.Borders.Bottom.Width = .5; header.Format.Borders.Bottom.Color = Line;
        var footer = section.Footers.Primary.AddParagraph("Staff User Guide | Updated " + revised);
        Style(footer, 8, false, Muted);
        footer.Format.AddTabStop(Unit.FromPoint(ContentWidth), TabAlignment.Right);
        footer.AddTab(); footer.AddText("Page "); footer.AddPageField();
        return section;
    }

    private static void Block(Section section, IElement node, IReadOnlyDictionary<string, string> bookmarks, string assetRoot, int depth = 0)
    {
        if (node.LocalName is "script" or "style" or "svg" or "iframe" or "object" or "form" or "button") return;
        if (node.LocalName is "h3" or "h4" or "h5" or "h6")
        {
            var heading = section.AddParagraph(Clean(node.TextContent)); Style(heading, 11, true, Blue);
            heading.Format.KeepWithNext = true; heading.Format.SpaceBefore = 8;
        }
        else if (node.LocalName == "p") Inline(section.AddParagraph(), node, bookmarks);
        else if (node.LocalName is "ul" or "ol")
        {
            var number = int.TryParse(node.GetAttribute("start"), out var start) && start > 0 ? start : 1;
            foreach (var item in node.Children.Where(child => child.LocalName == "li"))
            {
                var paragraph = section.AddParagraph(node.LocalName == "ol" ? $"{number++}. " : "• ");
                paragraph.Format.LeftIndent = 12 * (depth + 1); paragraph.Format.FirstLineIndent = -12;
                foreach (var child in item.ChildNodes.Where(child => child is not IElement element || element.LocalName is not ("ul" or "ol"))) Inline(paragraph, child, bookmarks);
                foreach (var child in item.Children.Where(child => child.LocalName is "ul" or "ol")) Block(section, child, bookmarks, assetRoot, depth + 1);
            }
        }
        else if (node.LocalName == "table")
        {
            var rows = node.QuerySelectorAll("tr").ToArray();
            var columns = rows.Select(row => row.Children.Count(child => child.LocalName is "th" or "td")).DefaultIfEmpty(0).Max();
            if (columns == 0) return;
            var table = Table(section, Enumerable.Repeat(ContentWidth / columns, columns).ToArray());
            table.TopPadding = table.BottomPadding = 5; table.Borders.Width = .5; table.Borders.Color = Line;
            foreach (var sourceRow in rows)
            {
                var row = table.AddRow(); var cells = sourceRow.Children.Where(cell => cell.LocalName is "th" or "td").ToArray();
                row.HeadingFormat = cells.Any(cell => cell.LocalName == "th");
                if (row.HeadingFormat) { row.Shading.Color = Color.Parse("#EAF3F7"); row.Format.Font.Bold = true; }
                for (var col = 0; col < cells.Length; col++) { var paragraph = row[col].AddParagraph(); paragraph.Format.Font.Size = 9; Inline(paragraph, cells[col], bookmarks); }
            }
            section.AddParagraph().Format.Font.Size = 3;
        }
        else if (node.LocalName == "figure")
        {
            var image = node.QuerySelector("img");
            var caption = Clean(node.QuerySelector("figcaption")?.TextContent ?? image?.GetAttribute("alt"));
            var path = ResolveImage(assetRoot, image?.GetAttribute("src"));
            var shown = false;
            if (path is not null)
            {
                try
                {
                    using var size = XImage.FromFile(path);
                    var scale = Math.Min(ContentWidth / size.PixelWidth, 570d / size.PixelHeight);
                    var picture = section.AddImage(path); picture.LockAspectRatio = true;
                    picture.Width = Unit.FromPoint(size.PixelWidth * scale); picture.Height = Unit.FromPoint(size.PixelHeight * scale);
                    shown = true;
                }
                catch (Exception exception) when (exception is IOException or InvalidOperationException or ArgumentException or NotSupportedException) { }
            }
            if (!shown) section.AddParagraph("Screenshot to be added: " + caption);
            else { var text = section.AddParagraph(caption); Style(text, 8, false, Muted); }
            var markers = node.QuerySelector(".marker-key");
            if (markers is not null) Block(section, markers, bookmarks, assetRoot);
        }
        else if (node.LocalName == "pre")
        {
            var paragraph = section.AddParagraph(node.TextContent); paragraph.Format.Font.Size = 8;
            paragraph.Format.Shading.Color = Color.Parse("#F2F6F8");
        }
        else
        {
            if (node.ClassList.Contains("callout"))
            {
                var label = node.QuerySelector(".label");
                if (label is not null) { var text = section.AddParagraph(Clean(label.TextContent)); Style(text, 10, true, Blue); text.Format.KeepWithNext = true; }
            }
            foreach (var child in node.Children.Where(child => !child.ClassList.Contains("label"))) Block(section, child, bookmarks, assetRoot, depth);
        }
    }

    private static void Inline(Paragraph paragraph, INode node, IReadOnlyDictionary<string, string> bookmarks, bool bold = false, bool italic = false)
    {
        if (node is IText text)
        {
            var run = paragraph.AddFormattedText(Regex.Replace(text.Data, @"\s+", " "));
            if (bold) run.Bold = true;
            if (italic) run.Italic = true;
            return;
        }
        if (node is not IElement element || element.LocalName is "script" or "style" or "svg" or "iframe" or "object" or "img") return;
        if (element.LocalName == "br") { paragraph.AddLineBreak(); return; }
        var href = element.LocalName == "a" ? element.GetAttribute("href") : null;
        if (href?.StartsWith('#') == true && bookmarks.TryGetValue(href[1..], out var bookmark))
        { paragraph.AddHyperlink(bookmark, HyperlinkType.Bookmark).AddText(Clean(element.TextContent)); return; }
        if (href is not null && Uri.TryCreate(href, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http" or "mailto")
        { paragraph.AddHyperlink(href, HyperlinkType.Web).AddText(Clean(element.TextContent)); return; }
        foreach (var child in element.ChildNodes) Inline(paragraph, child, bookmarks,
            bold || element.LocalName is "b" or "strong", italic || element.LocalName is "i" or "em");
    }

    internal static string? ResolveImage(string root, string? source)
    {
        if (string.IsNullOrWhiteSpace(source) || Uri.TryCreate(source, UriKind.Absolute, out _)) return null;
        try
        {
            var relative = Uri.UnescapeDataString(source.Split('?', '#')[0]).Replace('/', Path.DirectorySeparatorChar);
            var fullRoot = Path.GetFullPath(root);
            var path = Path.GetFullPath(Path.Combine(fullRoot, relative));
            if (!path.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".bmp") || !File.Exists(path)) return null;
            return new FileInfo(path).Length <= 20 * 1024 * 1024 ? path : null;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
    }
    private static string Clean(string? text) => Regex.Replace(text ?? "", @"\s+", " ").Trim();
}
