using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal sealed record StudentPlanBodyPrintBlock(string Name, bool BreakBefore,
    Func<Section, StudentPlanPrintLayout, DocumentObject> Append);
internal sealed record StudentPlanPrintedBlock(string Name, IReadOnlySet<DocumentObject> Elements, string? CurriculumName = null);

internal static class StudentPlanPdfCompiler
{
    internal static StudentPlanPdfDocument RenderBuilder(StudentPlanOpeningPageModel opening, bool compressed,
        StudentPlanCodingResponse? coding, bool showCodingDetails, bool breakBeforeCoding, string description)
    {
        StudentPlanBodyPrintBlock[] blocks = coding is null ? [] : [new(StudentPlanCodingPrintBlock.ModuleName, breakBeforeCoding,
            (section, layout) => StudentPlanCodingPrintBlock.Append(section, coding, layout, showCodingDetails, description))];
        return RenderBuilder(opening, compressed, blocks);
    }

    internal static StudentPlanPdfDocument RenderBuilder(StudentPlanOpeningPageModel opening, bool compressed,
        IReadOnlyList<StudentPlanBodyPrintBlock> blocks)
        => RenderComposedBuilder(opening, compressed, blocks.Select(block => new StudentPlanPrintGroup(block.Name, [block])).ToArray());

    internal static StudentPlanPdfDocument RenderComposedBuilder(StudentPlanOpeningPageModel opening, bool compressed,
        IReadOnlyList<StudentPlanPrintGroup> groups)
    {
        opening = opening with { PreviewLabel = "Builder preview" };
        var document = BuildComposedBuilder(opening, compressed, groups, out var printed);
        return RenderDocument(document, opening, "builder-preview", printed);
    }

    internal static Document BuildBuilder(StudentPlanOpeningPageModel opening, bool compressed,
        IReadOnlyList<StudentPlanBodyPrintBlock> blocks, out IReadOnlyList<StudentPlanPrintedBlock> printedBlocks)
        => BuildComposedBuilder(opening, compressed, blocks.Select(block => new StudentPlanPrintGroup(block.Name, [block])).ToArray(), out printedBlocks);

    internal static Document BuildComposedBuilder(StudentPlanOpeningPageModel opening, bool compressed,
        IReadOnlyList<StudentPlanPrintGroup> groups, out IReadOnlyList<StudentPlanPrintedBlock> printedBlocks)
    {
        var document = StudentPlanOpeningPage.Build(opening);
        document.Info.Title = "Individual Education Plan - builder preview";
        var printed = new List<StudentPlanPrintedBlock>();
        if (groups.Any(group => group.Blocks.Count > 0))
        {
            var section = document.LastSection;
            // Reserve the continuation-header line; the rendered block positions
            // determine its label after pagination, including signature overflow.
            section.Headers.Primary.Elements.Clear();
            var header = section.Headers.Primary.AddParagraph();
            Style(header, 8, true, Blue);
            header.Format.Borders.Bottom.Width = .5;
            header.Format.Borders.Bottom.Color = Line;
            foreach (var group in groups)
            foreach (var (block, index) in group.Blocks.Select((block, index) => (block, index)))
            {
                var landscape = StudentPlanPrintLayout.UsesLandscape(block.Name);
                // Each landscape module owns a new page, including transitions
                // between two landscape modules. Returning to portrait also
                // requires a section boundary; compression cannot remove it.
                if (landscape || section.PageSetup.Orientation == Orientation.Landscape)
                    section = AddBodySection(document, opening, landscape);
                else
                    StartBodyBlock(section, firstBodyBlock: printed.Count == 0, compressed, block.BreakBefore);
                var start = section.Elements.Count;
                if (group.IsCurriculum && index == 0 && group.Name != block.Name)
                    Heading(section, group.Name, StudentPlanPrintLayout.For(compressed));
                block.Append(section, StudentPlanPrintLayout.For(compressed));
                printed.Add(new(block.Name, new HashSet<DocumentObject>(section.Elements.Cast<DocumentObject>().Skip(start), ReferenceEqualityComparer.Instance),
                    group.IsCurriculum ? group.Name : null));
            }
        }
        printedBlocks = printed;
        return document;
    }

    private static Section AddBodySection(Document document, StudentPlanOpeningPageModel opening, bool landscape)
    {
        var section = document.AddSection();
        section.PageSetup = document.Sections[0].PageSetup.Clone();
        section.PageSetup.ResetPageSize();
        section.PageSetup.PageFormat = PageFormat.Letter;
        section.PageSetup.Orientation = landscape ? Orientation.Landscape : Orientation.Portrait;
        section.PageSetup.SectionStart = BreakType.BreakNextPage;
        section.PageSetup.DifferentFirstPageHeaderFooter = false;
        var header = section.Headers.Primary.AddParagraph();
        Style(header, 8, true, Blue);
        header.Format.Borders.Bottom.Width = .5;
        header.Format.Borders.Bottom.Color = Line;
        StudentPlanOpeningPage.Footer(section.Footers.Primary, opening.PrintedAt,
            opening.IsLayoutPreview ? opening.PreviewLabel : null, ContentWidthFor(section));
        return section;
    }

    internal static void StartBodyBlock(Section section, bool firstBodyBlock, bool compressed, bool requestedBreak)
    {
        // The opening Student Details/Signatures block always ends its page,
        // including signature continuation pages. Compression only overrides
        // discretionary breaks between subsequent body modules.
        if (firstBodyBlock || (!compressed && requestedBreak)) section.AddPageBreak();
    }

    internal static StudentPlanPdfDocument RenderDocument(Document document, StudentPlanOpeningPageModel opening,
        string scope, IReadOnlyList<StudentPlanPrintedBlock>? blocks = null)
    {
        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        var margin = Unit.FromMillimeter(MarginMm).Point;
        using (var graphics = XGraphics.FromPdfPage(pdf.Pages[0], XGraphicsPdfPageOptions.Prepend))
        {
            var brush = new XLinearGradientBrush(new XPoint(margin, margin), new XPoint(margin + ContentWidth, margin),
                XColor.FromArgb(7, 25, 64), XColor.FromArgb(40, 115, 138));
            graphics.DrawRectangle(brush, margin, margin, ContentWidth, 64);
        }
        if (blocks?.Count > 0)
        {
            var font = new XFont(NexusPdfFonts.Family, 8, XFontStyleEx.Bold);
            for (var page = 2; page <= pdf.PageCount; page++)
            {
                var pageObjects = renderer.DocumentRenderer.GetRenderInfoFromPage(page) ?? [];
                var names = blocks.Where(block => pageObjects.Any(info => block.Elements.Contains(info.DocumentObject)))
                    .GroupBy(block => block.CurriculumName ?? block.Name)
                    .Select(group => {
                        var children = group.Where(block => block.CurriculumName is not null && block.Name != group.Key)
                            .Select(block => block.Name).Distinct().ToArray();
                        return group.Key + (children.Length > 0 ? " - " + string.Join(" / ", children) : "");
                    }).ToArray();
                var label = names.Length > 0 ? string.Join(" / ", names) : opening.IncludeSignatures ? "Signatures (continued)" : "Student Details (continued)";
                using var graphics = XGraphics.FromPdfPage(pdf.Pages[page - 1]);
                graphics.DrawString("Individual Education Plan | " + label, font, new XSolidBrush(XColor.FromArgb(30, 82, 121)),
                    new XPoint(margin, Unit.FromMillimeter(6).Point + 8));
            }
        }
        using var output = new MemoryStream();
        pdf.Save(output, closeStream: false);
        return new(output.ToArray(), scope, opening.IncludeSignatures ? StudentPlanSignatureAnchors.Assign(opening.Signatures) : []);
    }
}
