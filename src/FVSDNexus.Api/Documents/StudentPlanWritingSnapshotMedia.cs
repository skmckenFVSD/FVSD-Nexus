using FVSDNexus.Api.Dataverse;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace FVSDNexus.Api.Documents;

internal sealed record StudentPlanSnapshotMediaPage(byte[] Content, string FileName, bool IsPdf, int PageNumber,
    int PageCount, double Width, double Height, int Rotation = 0);
internal sealed record StudentPlanPreparedSnapshot(StudentPlanWritingSnapshotRecord Snapshot, int Number,
    IReadOnlyList<StudentPlanSnapshotMediaPage> Pages, string? UnavailableReason, bool AtEnd);

internal static class StudentPlanWritingSnapshotMedia
{
    internal static bool IsWordDocument(string? fileName, string? contentType = null) =>
        new[] { ".doc", ".docx", ".docm", ".dot", ".dotx", ".dotm" }
            .Contains(Path.GetExtension(fileName ?? ""), StringComparer.OrdinalIgnoreCase)
        || contentType?.Split(';')[0].Trim().ToLowerInvariant() is "application/msword"
            or "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
            or "application/vnd.openxmlformats-officedocument.wordprocessingml.template"
            or "application/vnd.ms-word.document.macroenabled.12"
            or "application/vnd.ms-word.template.macroenabled.12";

    internal static (IReadOnlyList<StudentPlanSnapshotMediaPage> Pages, string? Reason) Inspect(StudentPlanWritingSnapshotContent file)
    {
        if (file.Content.Length is 0 or > 20 * 1024 * 1024) return ([], "The attached file is empty or too large to display inline.");
        var pdf = System.Text.Encoding.ASCII.GetString(file.Content.AsSpan(0, Math.Min(1024, file.Content.Length))).Contains("%PDF-", StringComparison.Ordinal);
        var png = file.Content.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var jpeg = file.Content.AsSpan().StartsWith(new byte[] { 255, 216, 255 });
        if (!pdf && !png && !jpeg) return ([], "The attached file format cannot be displayed inline.");
        try
        {
            using var stream = new MemoryStream(file.Content, writable: false);
            using var image = pdf ? (XImage)XPdfForm.FromStream(stream) : XImage.FromStream(stream);
            using var proof = new PdfDocument();
            var pages = new List<StudentPlanSnapshotMediaPage>();
            var count = image is XPdfForm form ? form.PageCount : 1;
            if (count is < 1 or > 100) return ([], "The attached PDF has no pages or too many pages to display inline.");
            for (var page = 1; page <= count; page++)
            {
                var rotation = 0;
                if (image is XPdfForm pageForm)
                {
                    pageForm.PageNumber = page;
                    // Form XObjects preserve page content, but do not flatten
                    // interactive annotations. Do not silently drop that evidence.
                    if (pageForm.Page?.Annotations.Count > 0)
                        return ([], "The attached PDF contains annotations or form fields that cannot be displayed inline.");
                    rotation = ((pageForm.Page!.Rotate % 360) + 360) % 360;
                    if (rotation % 90 != 0) return ([], "The attached PDF has an unsupported page rotation.");
                    // Normalize only this in-memory imported page. The slot
                    // painter applies the original rotation about its centre.
                    pageForm.Page.Rotate = 0;
                }
                var width = pdf ? image.PointWidth : image.PixelWidth;
                var height = pdf ? image.PointHeight : image.PixelHeight;
                if (rotation is 90 or 270) (width, height) = (height, width);
                if (!double.IsFinite(width) || !double.IsFinite(height) || width <= 0 || height <= 0
                    || (!pdf && width * height > 40_000_000))
                    return ([], "The attached sample has invalid or unsupported dimensions.");
                // Exercise the actual import path now, so unreadable content
                // becomes an Attachments entry rather than failing compilation.
                var proofPage = proof.AddPage();
                using (var graphics = XGraphics.FromPdfPage(proofPage)) graphics.DrawImage(image, 0, 0, 100, 100);
                pages.Add(new(file.Content, file.FileName, pdf, page, count, width, height, rotation));
            }
            using var output = new MemoryStream();
            proof.Save(output, closeStream: false);
            return (pages, null);
        }
        catch (Exception exception) when (exception is not (OperationCanceledException or OutOfMemoryException))
        {
            return ([], "The attached file could not be displayed inline. Review the original sample in the app.");
        }
    }

    internal static async Task<IReadOnlyList<StudentPlanPreparedSnapshot>> PrepareAsync(
        IReadOnlyList<StudentPlanWritingSnapshotRecord> snapshots, bool atEnd,
        Func<StudentPlanWritingSnapshotRecord, bool, CancellationToken, Task<StudentPlanWritingSnapshotContent>> load,
        CancellationToken cancellationToken,
        Func<StudentPlanWritingSnapshotContent, (IReadOnlyList<StudentPlanSnapshotMediaPage> Pages, string? Reason)>? inspect = null,
        bool wordOnlyAtEnd = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var prepared = new List<StudentPlanPreparedSnapshot>();
        // Apply export eligibility before numbering, loading files or placement.
        // The app reader still returns every activity for editing.
        foreach (var snapshot in snapshots.Where(snapshot => snapshot.IncludeInExport
                && string.Equals(snapshot.Subject.Trim(), "Writing Snapshot", StringComparison.OrdinalIgnoreCase))
            .OrderBy(snapshot => snapshot.CommentDate).ThenBy(snapshot => snapshot.CreatedOn).ThenBy(snapshot => snapshot.Id))
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<StudentPlanSnapshotMediaPage> pages = [];
            var word = snapshot.HasWritingSampleFile && IsWordDocument(snapshot.WritingSampleFileName);
            string? reason = "No sample file is attached.";
            foreach (var image in new[] { false, true })
            {
                if (image ? !snapshot.HasWritingSampleImage : !snapshot.HasWritingSampleFile) continue;
                try
                {
                    var file = await load(snapshot, image, cancellationToken);
                    if (!image) word |= IsWordDocument(file.FileName, file.ContentType);
                    if (image && file.FileName.StartsWith($"writing-sample-{snapshot.Id:D}", StringComparison.OrdinalIgnoreCase))
                        file = file with { FileName = "Writing sample image" };
                    (pages, reason) = (inspect ?? Inspect)(file);
                    if (pages.Count > 0) break;
                }
                catch (HttpRequestException exception) when (exception.StatusCode is not
                    (System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden))
                {
                    reason = "The attached file could not be loaded. Review the original sample in the app.";
                }
                // Authorization, delegated-sign-in and cancellation failures must
                // still abort the request; they are never attachment fallbacks.
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (word && pages.Count == 0)
                reason = "Word documents cannot be displayed within the plan. Attach the original document separately when exporting.";
            // Word-only placement leaves every other snapshot in its section,
            // retaining explicit missing/unreadable status instead of hiding it.
            prepared.Add(new(snapshot, prepared.Count + 1, pages, reason, atEnd || (wordOnlyAtEnd ? word : pages.Count == 0)));
        }
        return prepared;
    }
}
