using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

public sealed record StudentPlanOpeningPageModel(StudentPlanDocumentIdentity Identity, StudentPlanDetails Details,
    IReadOnlyList<StudentPlanSignature> Signatures, bool IncludeSignatures, DateTimeOffset PrintedAt,
    string DetailsDescription = "", string SignaturesDescription = "", bool IsLayoutPreview = true,
    string PreviewLabel = "Opening-page preview");

public static class StudentPlanOpeningPage
{
    private static readonly TimeZoneInfo Mountain = TimeZoneInfo.FindSystemTimeZoneById("America/Edmonton");
    private const double MastheadHeight = 64;

    public static StudentPlanPdfDocument Render(StudentPlanOpeningPageModel model, bool compressed)
    {
        // Opening-page geometry never uses the variable body profile.
        return StudentPlanPdfCompiler.RenderDocument(Build(model), model, "opening-page");
    }

    public static Document Build(StudentPlanOpeningPageModel model)
    {
        var document = new Document();
        document.Info.Title = "Individual Education Plan - opening page preview";
        document.Info.Author = "Fort Vermilion School Division";
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = NexusPdfFonts.Family;
        normal.Font.Size = StudentPlanPrintLayout.OpeningPage.BodyFontPoints;
        normal.Font.Color = Ink;
        normal.ParagraphFormat.SpaceAfter = 0;
        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.Letter;
        section.PageSetup.Orientation = Orientation.Portrait;
        section.PageSetup.LeftMargin = section.PageSetup.RightMargin = Unit.FromMillimeter(MarginMm);
        section.PageSetup.TopMargin = section.PageSetup.BottomMargin = Unit.FromMillimeter(MarginMm);
        section.PageSetup.HeaderDistance = section.PageSetup.FooterDistance = Unit.FromMillimeter(6);
        section.PageSetup.DifferentFirstPageHeaderFooter = true;
        section.Headers.FirstPage.AddParagraph();
        var continuation = section.Headers.Primary.AddParagraph("Individual Education Plan | Signatures (continued)");
        Style(continuation, 8, true, Blue);
        continuation.Format.Borders.Bottom.Width = .5;
        continuation.Format.Borders.Bottom.Color = Line;
        Footer(section.Footers.FirstPage, model.PrintedAt, model.IsLayoutPreview ? model.PreviewLabel : null);
        Footer(section.Footers.Primary, model.PrintedAt, model.IsLayoutPreview ? model.PreviewLabel : null);

        Masthead(section, model.Details.SchoolYear);
        var intro = section.AddParagraph("This Individual Education Plan outlines your child's strengths, learning needs, goals, supports, and progress. The plan is reviewed and updated as your child progresses.");
        Style(intro, 8, false, Muted);
        intro.Format.SpaceBefore = 8;
        intro.Format.SpaceAfter = 8;
        StudentPlanDetailsPrintBlock.Append(section, model.Identity, model.Details, model.DetailsDescription);
        if (model.IncludeSignatures)
            StudentPlanSignaturesPrintBlock.Append(section, model.Signatures, model.SignaturesDescription);
        return document;
    }

    private static void Masthead(Section section, string year)
    {
        var table = Table(section, 44, ContentWidth - 168, 124);
        table.TopPadding = table.BottomPadding = 7;
        var row = table.AddRow();
        row.Height = MastheadHeight;
        row.HeightRule = RowHeightRule.Exactly;
        row.VerticalAlignment = VerticalAlignment.Center;
        var image = row[0].AddImage("base64:" + Convert.ToBase64String(NexusPdfFonts.Asset("Brand.fvsd-mark-white.png")));
        image.LockAspectRatio = true;
        image.Height = 42;
        Style(row[1].AddParagraph("PRIVATE AND CONFIDENTIAL"), 6.5, true, Colors.White);
        var title = row[1].AddParagraph("Individual Education Plan");
        Style(title, 17, true, Colors.White);
        title.Format.SpaceBefore = 3;
        Style(row[1].AddParagraph("Fort Vermilion School Division"), 8, false, Colors.White);
        var schoolYear = row[2].AddParagraph("School Year\n" + year + "\nAnnual IEP");
        Style(schoolYear, 8.5, false, Colors.White);
        schoolYear.Format.Alignment = ParagraphAlignment.Right;
    }

    internal static void Footer(HeaderFooter footer, DateTimeOffset printedAt, string? previewLabel, double? contentWidth = null)
    {
        var local = TimeZoneInfo.ConvertTime(printedAt, Mountain);
        var paragraph = footer.AddParagraph((previewLabel is not null ? previewLabel + " | " : "") + "Private and Confidential | Last printed: "
            + local.ToString("MMMM d, yyyy 'at' h:mm tt", Canadian) + (Mountain.IsDaylightSavingTime(local) ? " MDT" : " MST"));
        Style(paragraph, 6.5, false, Muted);
        paragraph.Format.Borders.Top.Width = .5;
        paragraph.Format.Borders.Top.Color = Line;
        paragraph.Format.SpaceBefore = 3;
        paragraph.Format.AddTabStop(Unit.FromPoint(contentWidth ?? ContentWidth), TabAlignment.Right);
        paragraph.AddTab();
        paragraph.AddText("Page ");
        paragraph.AddPageField();
    }


}
