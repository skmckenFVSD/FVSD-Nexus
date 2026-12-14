using System.Text.RegularExpressions;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace FVSDNexus.Api.Documents;

internal sealed record StudentPlanCurriculumColumnFlow(IReadOnlyList<string?> Sources, double FontSize);
internal sealed record StudentPlanCurriculumLine(IReadOnlyList<StudentPlanRichText.Run> Runs, double Indent = 0);

internal static class StudentPlanCurriculumRichColumns
{
    // Each column wraps independently. A shared line-height grid provides
    // native table pagination without aligning unrelated source paragraphs.
    internal static IReadOnlyList<StudentPlanCurriculumLine> Lines(string? source, double width,
        Func<IReadOnlyList<StudentPlanRichText.Run>, double> measure)
    {
        var paragraphs = StudentPlanRichText.Paragraphs(source).ToList();
        for (var i = 0; i + 1 < paragraphs.Count; i++)
        {
            // Dataverse RTF can wrap a list item's contents in a paragraph/div.
            if (string.Concat(paragraphs[i].Select(run => run.Text)).Trim() != "•") continue;
            paragraphs[i] = new[] { new StudentPlanRichText.Run("• ", false, false, false) }.Concat(paragraphs[i + 1]).ToArray();
            paragraphs.RemoveAt(i + 1);
        }
        var lines = new List<StudentPlanCurriculumLine>();
        for (var p = 0; p < paragraphs.Count; p++)
        {
            var current = new List<StudentPlanRichText.Run>();
            var bullet = string.Concat(paragraphs[p].Select(run => run.Text)).TrimStart().StartsWith("• ", StringComparison.Ordinal);
            var indent = 0d;
            var space = false;
            void Flush()
            {
                if (current.Count == 0) return;
                lines.Add(new(current.ToArray(), indent));
                current.Clear();
                indent = bullet ? 8 : 0;
                space = false;
            }
            foreach (var run in paragraphs[p])
            foreach (Match token in Regex.Matches(run.Text, @"\s+|\S+"))
            {
                if (string.IsNullOrWhiteSpace(token.Value)) { space = current.Count > 0; continue; }
                var word = token.Value;
                while (word.Length > 0)
                {
                    var candidate = run with { Text = (space ? " " : "") + word };
                    if (measure(current.Append(candidate).ToArray()) <= width - indent)
                    {
                        current.Add(candidate); space = false; break;
                    }
                    if (current.Count > 0) { Flush(); continue; }
                    // Unusually long unbroken words still retain all characters.
                    var low = 1; var high = word.Length; var take = 0;
                    while (low <= high)
                    {
                        var middle = low + (high - low) / 2;
                        var length = middle < word.Length && char.IsHighSurrogate(word[middle - 1]) ? middle - 1 : middle;
                        if (length == 0 || measure([run with { Text = word[..length] }]) <= width - indent)
                        { take = Math.Max(take, length); low = middle + 1; }
                        else high = middle - 1;
                    }
                    if (take == 0) take = Math.Min(2, word.Length);
                    current.Add(run with { Text = word[..take] });
                    word = word[take..];
                    if (word.Length > 0) Flush();
                }
            }
            Flush();
            var nextBullet = p + 1 < paragraphs.Count && string.Concat(paragraphs[p + 1].Select(run => run.Text)).TrimStart().StartsWith("• ", StringComparison.Ordinal);
            if (p + 1 < paragraphs.Count && (!bullet || !nextBullet)) lines.Add(new([]));
        }
        return lines.Count > 0 ? lines : [new([new("Not recorded", false, false, false)])];
    }

    internal static void Prepare(Document document)
    {
        var tables = document.Sections.Cast<Section>().SelectMany(section => section.Elements.OfType<Table>())
            .Where(table => table.Tag is StudentPlanCurriculumColumnFlow).ToArray();
        if (tables.Length == 0) return;
        using var proof = new PdfDocument();
        using var graphics = XGraphics.FromPdfPage(proof.AddPage());
        var fonts = new Dictionary<(double, bool, bool), XFont>();
        var cache = new Dictionary<(string?, double, double), IReadOnlyList<StudentPlanCurriculumLine>>();
        foreach (var table in tables)
        {
            var flow = (StudentPlanCurriculumColumnFlow)table.Tag!;
            double Measure(IReadOnlyList<StudentPlanRichText.Run> runs)
            {
                // Use the same embedded face and emphasis as native paragraphs.
                var width = 0d;
                foreach (var run in runs)
                {
                    var key = (flow.FontSize, run.Bold, run.Italic);
                    if (!fonts.TryGetValue(key, out var font)) fonts[key] = font = new(NexusPdfFonts.Family, flow.FontSize,
                        (run.Bold ? XFontStyleEx.Bold : XFontStyleEx.Regular) | (run.Italic ? XFontStyleEx.Italic : XFontStyleEx.Regular));
                    width += graphics.MeasureString(run.Text, font).Width;
                }
                return width;
            }
            var columns = flow.Sources.Select((source, col) => {
                var width = table.Columns[col].Width.Point - table.LeftPadding.Point - table.RightPadding.Point - 2;
                var key = (source, flow.FontSize, width);
                if (!cache.TryGetValue(key, out var lines)) cache[key] = lines = Lines(source, width, Measure);
                return lines;
            }).ToArray();
            Populate(table, columns, flow.FontSize);
        }
    }

    internal static void Populate(Table table, IReadOnlyList<IReadOnlyList<StudentPlanCurriculumLine>> columns, double fontSize)
    {
        while (table.Rows.Count > 2) table.Rows.RemoveObjectAt(table.Rows.Count - 1);
        var height = fontSize * 1.5;
        var count = columns.Max(column => column.Count);
        for (var line = 0; line < count; line++)
        {
            var row = table.AddRow();
            row.Height = height;
            row.HeightRule = RowHeightRule.Exactly;
            row.TopPadding = row.BottomPadding = 0;
            for (var col = 0; col < table.Columns.Count; col++)
            {
                row[col].Borders.Top.Width = 0;
                row[col].Borders.Bottom.Width = line == count - 1 ? .5 : 0;
                row[col].Borders.Left.Width = row[col].Borders.Right.Width = .5;
                row[col].Borders.Color = StudentPlanPrintStyles.Line;
                var paragraph = row[col].AddParagraph();
                StudentPlanPrintStyles.Style(paragraph, fontSize, false, StudentPlanPrintStyles.Ink);
                paragraph.Format.LineSpacingRule = LineSpacingRule.Exactly;
                paragraph.Format.LineSpacing = height;
                paragraph.Format.SpaceBefore = paragraph.Format.SpaceAfter = 0;
                if (line >= columns[col].Count) continue;
                paragraph.Format.LeftIndent = columns[col][line].Indent;
                StudentPlanRichText.Append(paragraph, columns[col][line].Runs);
            }
        }
    }
}
