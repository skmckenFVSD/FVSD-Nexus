using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal sealed record StudentPlanSnapshotMediaSlot(StudentPlanSnapshotMediaPage Page, double Width, double Height);

internal static class StudentPlanWritingSnapshotPrintBlock
{
    internal const string ModuleName = "Writing Snapshot";

    internal static IReadOnlyList<StudentPlanPrintGroup> WithAttachments(IReadOnlyList<StudentPlanPrintGroup> groups,
        IReadOnlyList<StudentPlanPreparedSnapshot> attachments, bool breakBefore = true) => attachments.Count == 0 ? groups :
        [..groups, new("Attachments", [new("Attachments", breakBefore,
            (section, layout) => Append(section, attachments, layout, "Writing Snapshots and attached samples.", attachments: true))])];

    internal static Table Append(Section section, IReadOnlyList<StudentPlanPreparedSnapshot> snapshots,
        StudentPlanPrintLayout layout, string description, bool attachments = false)
    {
        // Sample boundaries are mandatory, independently of the module's
        // discretionary break and Full/Compressed profile. Keep the block title
        // with the first sample rather than leaving it on the previous page.
        if (snapshots.Count > 0 && HasSample(snapshots[0])) StartSamplePage(section);
        var first = Table(section, ContentWidthFor(section));
        first.TopPadding = first.BottomPadding = layout.CellPaddingPoints;
        var title = first.AddRow();
        title.Shading.Color = Blue;
        var heading = title[0].AddParagraph();
        var icon = heading.AddImage("base64:" + Convert.ToBase64String(NexusPdfFonts.Asset("Brand.writing-snapshot-star-white.png")));
        icon.Width = icon.Height = 10;
        heading.AddText("  " + (attachments ? "Attachments" : ModuleName));
        Style(heading, 11, true, Colors.White);
        heading.Format.KeepWithNext = true;
        if (!string.IsNullOrWhiteSpace(description))
        {
            var intro = section.AddParagraph(description);
            ModuleDescription(intro, layout);
            intro.Format.SpaceBefore = layout.CellPaddingPoints;
        }
        if (snapshots.Count == 0)
            Style(section.AddParagraph("No writing snapshots are included in this export."), layout.BodyFontPoints, false, Muted);
        foreach (var (entry, entryIndex) in snapshots.Select((entry, index) => (entry, index)))
        {
            if (entryIndex > 0 && HasSample(entry)) StartSamplePage(section);
            var label = section.AddParagraph($"Attachment {entry.Number}");
            Style(label, layout.BodyFontPoints, true, Ink);
            label.Format.Shading.Color = Color.Parse("#F2F8FA");
            label.Format.SpaceBefore = 5;
            label.Format.SpaceAfter = 3;
            label.Format.KeepWithNext = true;
            var comments = StudentPlanRichText.Paragraphs(entry.Snapshot.Description);
            var shortComment = comments.Sum(runs => runs.Sum(run => run.Text.Length)) <= 1200;
            foreach (var (runs, index) in comments.Select((runs, index) => (runs, index)))
            {
                // Paragraphs remain outside fixed table rows so long saved
                // comments and lists can continue naturally over pages.
                var paragraph = section.AddParagraph();
                Style(paragraph, layout.BodyFontPoints, false, Ink);
                StudentPlanRichText.Append(paragraph, runs);
                paragraph.Format.SpaceAfter = 3;
                paragraph.Format.KeepWithNext = shortComment || index == comments.Count - 1;
            }
            var attribution = Table(section, ContentWidthFor(section) * .55, ContentWidthFor(section) * .45);
            attribution.TopPadding = attribution.BottomPadding = 3;
            var author = attribution.AddRow();
            author.Shading.Color = Color.Parse("#F2F8FA");
            var who = author[0].AddParagraph();
            Style(who, Math.Max(6.5, layout.BodyFontPoints - 2), false, Ink);
            who.AddFormattedText("Added By: ", TextFormat.Bold);
            who.AddText(string.IsNullOrWhiteSpace(entry.Snapshot.AddedBy) ? "—" : entry.Snapshot.AddedBy);
            var when = author[1].AddParagraph();
            Style(when, Math.Max(6.5, layout.BodyFontPoints - 2), false, Muted);
            when.Format.Alignment = ParagraphAlignment.Right;
            when.AddFormattedText("Evidence Date: ", TextFormat.Bold);
            when.AddText(entry.Snapshot.CommentDate?.ToString("MMMM d, yyyy", Canadian) ?? "—");

            if (entry.Pages.Count == 0)
            {
                author.KeepWith = 1;
                var file = entry.Snapshot.WritingSampleFileName;
                var statusRow = attribution.AddRow();
                statusRow[0].MergeRight = 1;
                var status = statusRow[0].AddParagraph((string.IsNullOrWhiteSpace(file) ? "" : "File: " + file + ". ") + entry.UnavailableReason);
                Style(status, layout.BodyFontPoints - 1, false, Muted);
            }
            foreach (var page in entry.Pages)
            {
                var caption = section.AddParagraph($"Attachment {entry.Number} · {page.FileName}"
                    + (page.IsPdf ? $" · Page {page.PageNumber} of {page.PageCount}" : ""));
                Style(caption, layout.BodyFontPoints - 1, false, Muted);
                caption.Format.SpaceBefore = 4;
                caption.Format.SpaceAfter = 3;
                caption.Format.KeepWithNext = true;
                var scale = Math.Min(ContentWidthFor(section) / page.Width, 600 / page.Height);
                var slot = Table(section, ContentWidthFor(section));
                slot.Tag = new StudentPlanSnapshotMediaSlot(page, page.Width * scale, page.Height * scale);
                slot.TopPadding = slot.BottomPadding = slot.LeftPadding = slot.RightPadding = 0;
                slot.Format.Font.Size = 1;
                var row = slot.AddRow();
                row.Height = page.Height * scale;
                row.HeightRule = RowHeightRule.Exactly;
            }
            var gap = section.AddParagraph();
            gap.Format.Font.Size = 1;
            gap.Format.SpaceAfter = 5;
        }
        return first;
    }

    private static bool HasSample(StudentPlanPreparedSnapshot entry) => entry.Pages.Count > 0
        || entry.Snapshot.HasWritingSampleFile || entry.Snapshot.HasWritingSampleImage;

    private static void StartSamplePage(Section section)
    {
        // The compiler may have prepared an in-flow gap before this builder
        // discovers a mandatory sample boundary. Replacing that gap with the
        // break avoids keeping an empty spacer with a break on a blank page.
        while (section.Elements.Count > 0 && ReferenceEquals(section.Elements[section.Elements.Count - 1].Tag, FlowBlockGapTag))
            ((IList<DocumentObject>)section.Elements).RemoveAt(section.Elements.Count - 1);
        // A section/orientation boundary or compiler-inserted page break may
        // already have started a fresh page. Avoid adding an empty page.
        // A fresh grouping banner belongs with its first snapshot. Looking past
        // that banner reuses the compiler's mandatory group boundary.
        var previous = section.Elements.Cast<DocumentObject>().LastOrDefault(element => !ReferenceEquals(element.Tag, GroupHeadingTag));
        if (previous is not null and not PageBreak)
            section.AddPageBreak();
    }

    internal static void DrawMedia(PdfDocumentRenderer renderer, PdfDocument pdf)
    {
        for (var pageNumber = 1; pageNumber <= pdf.PageCount; pageNumber++)
        foreach (var info in renderer.DocumentRenderer.GetRenderInfoFromPage(pageNumber) ?? [])
        {
            if (info.DocumentObject.Tag is not StudentPlanSnapshotMediaSlot slot) continue;
            using var stream = new MemoryStream(slot.Page.Content, writable: false);
            using var image = slot.Page.IsPdf ? (XImage)XPdfForm.FromStream(stream) : XImage.FromStream(stream);
            if (image is XPdfForm form)
            {
                form.PageNumber = slot.Page.PageNumber;
                form.Page!.Rotate = 0;
            }
            var area = info.LayoutInfo.ContentArea;
            using var graphics = XGraphics.FromPdfPage(pdf.Pages[pageNumber - 1]);
            graphics.TranslateTransform(area.X.Point + area.Width.Point / 2, area.Y.Point + slot.Height / 2);
            graphics.RotateTransform(slot.Page.Rotation);
            var width = slot.Page.Rotation is 90 or 270 ? slot.Height : slot.Width;
            var height = slot.Page.Rotation is 90 or 270 ? slot.Width : slot.Height;
            graphics.DrawImage(image, -width / 2, -height / 2, width, height);
        }
    }
}
