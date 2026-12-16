using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

public sealed record StudentPlanOpeningPageModel(StudentPlanDocumentIdentity Identity, StudentPlanDetails Details,
    IReadOnlyList<StudentPlanSignature> Signatures, bool IncludeSignatures, DateTimeOffset PrintedAt,
    string DetailsDescription = "", string SignaturesDescription = "", bool IsLayoutPreview = true,
    string PreviewLabel = "Opening-page preview", IReadOnlyList<string>? PrintedModuleNames = null, string? ReportingPeriod = null);

public static class StudentPlanOpeningPage
{
    private static readonly TimeZoneInfo Mountain = TimeZoneInfo.FindSystemTimeZoneById("America/Edmonton");

    public static StudentPlanPdfDocument Render(StudentPlanOpeningPageModel model, bool compressed)
    {
        // Opening-page geometry never uses the variable body profile.
        return StudentPlanPdfCompiler.RenderDocument(Build(model), model, "opening-page");
    }

    public static Document Build(StudentPlanOpeningPageModel model)
    {
        var document = new Document();
        StudentPlanDocumentProperties.Apply(document, model);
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
        Footer(section.Footers.FirstPage, model.PrintedAt);
        Footer(section.Footers.Primary, model.PrintedAt);

        NexusPrintChrome.Masthead(section, model.Details.SchoolYear, "Individual Education Plan", "Annual IEP");
        var intro = section.AddParagraph("This Individual Education Plan outlines your child's strengths, learning needs, goals, supports, and progress. The plan is reviewed and updated as your child progresses.");
        Style(intro, 8, false, Muted);
        intro.Format.SpaceBefore = 8;
        intro.Format.SpaceAfter = 8;
        StudentPlanDetailsPrintBlock.Append(section, model.Identity, model.Details, model.DetailsDescription);
        if (model.IncludeSignatures)
            StudentPlanSignaturesPrintBlock.Append(section, model.Signatures, model.SignaturesDescription);
        return document;
    }

    internal static void Footer(HeaderFooter footer, DateTimeOffset printedAt, double? contentWidth = null)
        => NexusPrintChrome.Footer(footer, printedAt, contentWidth);

    internal static string CompositionTime(DateTimeOffset composedAt) => TimeZoneInfo.ConvertTime(composedAt, Mountain)
        .ToString("MMMM d, yyyy 'at' h:mm tt", Canadian) + " ABT";


}
