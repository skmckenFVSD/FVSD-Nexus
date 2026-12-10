using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using System.Text.RegularExpressions;
using MigraDoc.DocumentObjectModel;

namespace FVSDNexus.Api.Documents;

// Parse saved rich text as data only: no browsing context, scripts, CSS, images or
// external resources are loaded. Retain paragraphs, lists and basic emphasis.
internal static class StudentPlanRichText
{
    internal sealed record Run(string Text, bool Bold, bool Italic, bool Underline);
    internal static IReadOnlyList<IReadOnlyList<Run>> Paragraphs(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return [];
        if (!Regex.IsMatch(html, @"</?[a-zA-Z][^>]*>"))
            return html.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => (IReadOnlyList<Run>)new[] { new Run(line, false, false, false) }).ToArray();
        var document = new HtmlParser().ParseDocument(html);
        var result = new List<IReadOnlyList<Run>>();
        var current = new List<Run>();
        void Flush()
        {
            if (current.Any(run => !string.IsNullOrWhiteSpace(run.Text))) result.Add(current.ToArray());
            current.Clear();
        }
        void Visit(INode node, bool bold = false, bool italic = false, bool underline = false)
        {
            if (node is IText text)
            {
                var value = Regex.Replace(text.Data, @"\s+", " ");
                if (value.Length > 0) current.Add(new(value, bold, italic, underline));
                return;
            }
            if (node is not IElement element) return;
            var tag = element.LocalName;
            if (tag is "script" or "style" or "iframe" or "object" or "svg" or "img" or "head") return;
            var block = tag is "p" or "div" or "li" or "ul" or "ol" or "h1" or "h2" or "h3" or "blockquote";
            if (block || tag == "br") Flush();
            if (tag == "li") current.Add(new("• ", false, false, false));
            foreach (var child in element.ChildNodes)
                Visit(child, bold || tag is "b" or "strong", italic || tag is "i" or "em", underline || tag == "u");
            if (block) Flush();
        }
        foreach (var child in document.Body!.ChildNodes) Visit(child);
        Flush();
        return result;
    }

    internal static void Append(Paragraph paragraph, IReadOnlyList<Run> runs)
    {
        foreach (var run in runs)
        {
            var text = paragraph.AddFormattedText(run.Text);
            text.Bold = run.Bold;
            text.Italic = run.Italic;
            if (run.Underline) text.Underline = Underline.Single;
        }
    }
}
