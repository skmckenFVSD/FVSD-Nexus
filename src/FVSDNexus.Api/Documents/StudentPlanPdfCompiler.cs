using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal sealed record StudentPlanBodyPrintBlock(string Name, bool BreakBefore,
    Func<Section, StudentPlanPrintLayout, DocumentObject> Append, string? ModuleGrouping = null);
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
        var document = BuildComposedBuilder(opening, compressed, groups, out var printed, includeContents: true);
        return RenderDocument(document, opening, "builder-preview", printed);
    }

    internal static Document BuildBuilder(StudentPlanOpeningPageModel opening, bool compressed,
        IReadOnlyList<StudentPlanBodyPrintBlock> blocks, out IReadOnlyList<StudentPlanPrintedBlock> printedBlocks)
        => BuildComposedBuilder(opening, compressed, blocks.Select(block => new StudentPlanPrintGroup(block.Name, [block])).ToArray(), out printedBlocks);

    internal static Document BuildComposedBuilder(StudentPlanOpeningPageModel opening, bool compressed,
        IReadOnlyList<StudentPlanPrintGroup> groups, out IReadOnlyList<StudentPlanPrintedBlock> printedBlocks, bool includeContents = false)
    {
        var document = StudentPlanOpeningPage.Build(opening);
        StudentPlanDocumentProperties.Apply(document, opening, groups.SelectMany(group => group.Blocks).Select(block => block.Name));
        var printed = new List<StudentPlanPrintedBlock>();
        var behaviourIncluded = groups.SelectMany(group => group.Blocks).Any(block => block.Name == "Behaviour Plan");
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
            var contentsEntries = includeContents ? StudentPlanContentsPrintBlock.OpeningEntries(document, opening.IncludeSignatures) : [];
            var contentsSection = includeContents ? AddBodySection(document, opening, false) : null;
            if (contentsSection is not null) section = contentsSection;
            string? previousGrouping = null;
            foreach (var group in groups)
            foreach (var block in group.Blocks)
            {
                var grouping = block.ModuleGrouping?.Trim();
                var groupStarts = !string.IsNullOrWhiteSpace(grouping)
                    && !string.Equals(grouping, previousGrouping, StringComparison.OrdinalIgnoreCase);
                var showGroupHeading = groupStarts && !string.Equals(grouping, "Student Overview", StringComparison.OrdinalIgnoreCase);
                previousGrouping = grouping;
                var landscape = StudentPlanPrintLayout.UsesLandscape(block.Name);
                // Each landscape module owns a new page, including transitions
                // between two landscape modules. Returning to portrait also
                // requires a section boundary; compression cannot remove it.
                if (landscape || section.PageSetup.Orientation == Orientation.Landscape || includeContents && printed.Count == 0)
                    section = AddBodySection(document, opening, landscape);
                else
                    StartBodyBlock(section, firstBodyBlock: printed.Count == 0, compressed, block.BreakBefore, showGroupHeading,
                        requiredBreak: StudentPlanPrintLayout.RequiresPageBreak(block.Name, behaviourIncluded));
                var start = section.Elements.Count;
                if (showGroupHeading) GroupHeading(section, grouping!);
                var target = block.Append(section, StudentPlanPrintLayout.For(compressed));
                if (includeContents) contentsEntries.Add(StudentPlanContentsPrintBlock.CreateEntry(
                    grouping ?? (block.Name == "Attachments" ? "Attachments" : null),
                    block.Name == "Attachments" ? StudentPlanWritingSnapshotPrintBlock.ModuleName : block.Name, contentsEntries.Count, target));
                printed.Add(new(block.Name, new HashSet<DocumentObject>(section.Elements.Cast<DocumentObject>().Skip(start), ReferenceEqualityComparer.Instance),
                    group.IsCurriculum ? group.Name : null));
            }
            if (contentsSection is not null) document.Tag = StudentPlanContentsPrintBlock.Append(contentsSection, contentsEntries, opening.ReportingPeriod);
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
        StudentPlanOpeningPage.Footer(section.Footers.Primary, opening.PrintedAt, ContentWidthFor(section));
        return section;
    }

    internal static void StartBodyBlock(Section section, bool firstBodyBlock, bool compressed, bool requestedBreak, bool groupStarts = false, bool requiredBreak = false)
    {
        // The opening Student Details/Signatures block always ends its page,
        // including signature continuation pages. Compression only overrides
        // discretionary breaks between subsequent body modules.
        if (firstBodyBlock || groupStarts || requiredBreak || (!compressed && requestedBreak)) section.AddPageBreak();
        // Place the previous block's ending space only when another block
        // follows in flow, avoiding a trailing spacer-only page at document end.
        else FlowBlockGap(section, StudentPlanPrintLayout.For(compressed));
    }

    internal static StudentPlanPdfDocument RenderDocument(Document document, StudentPlanOpeningPageModel opening,
        string scope, IReadOnlyList<StudentPlanPrintedBlock>? blocks = null)
    {
        StudentPlanCurriculumRichColumns.Prepare(document);
        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        var contents = document.Tag as StudentPlanContentsState;
        if (contents is not null) StudentPlanContentsPrintBlock.AddOutline(renderer, pdf, contents);
        StudentPlanWritingSnapshotPrintBlock.DrawMedia(renderer, pdf);
        StudentPlanGoalsPrintBlock.DrawProgress(renderer, pdf);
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
                var label = contents is not null && pageObjects.Any(info => contents.Elements.Contains(info.DocumentObject)) ? "Contents"
                    : names.Length > 0 ? string.Join(" / ", names) : opening.IncludeSignatures ? "Signatures (continued)" : "Student Details (continued)";
                using var graphics = XGraphics.FromPdfPage(pdf.Pages[page - 1]);
                var headerText = "Individual Education Plan | " + label;
                var available = pdf.Pages[page - 1].Width.Point - 2 * margin;
                var measured = graphics.MeasureString(headerText, font).Width;
                var headerFont = measured > available ? new XFont(NexusPdfFonts.Family, Math.Max(6, 8 * available / measured), XFontStyleEx.Bold) : font;
                if (graphics.MeasureString(headerText, headerFont).Width > available)
                {
                    while (headerText.Length > 1 && graphics.MeasureString(headerText + "…", headerFont).Width > available)
                    {
                        var space = headerText.LastIndexOf(' ');
                        headerText = space > 0 ? headerText[..space] : headerText[..^1];
                    }
                    headerText += "…";
                }
                graphics.DrawString(headerText, headerFont, new XSolidBrush(XColor.FromArgb(30, 82, 121)),
                    new XPoint(margin, Unit.FromMillimeter(6).Point + 8));
            }
        }
        using var output = new MemoryStream();
        pdf.Save(output, closeStream: false);
        return new(output.ToArray(), scope, opening.IncludeSignatures ? StudentPlanSignatureAnchors.Assign(opening.Signatures) : [],
            opening.PrintedAt, document.Info.Keywords);
    }
}
