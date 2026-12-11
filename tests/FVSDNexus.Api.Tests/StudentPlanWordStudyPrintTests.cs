using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanWordStudyPrintTests
{
    private static (Document Document, MigraDoc.DocumentObjectModel.Tables.Table Table) Print(StudentPlanWordStudyResponse response,
        bool compressed = false, string description = "")
    {
        var document = new Document();
        return (document, StudentPlanWordStudyPrintBlock.Append(document.AddSection(), response, StudentPlanPrintLayout.For(compressed), description));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Four_column_reference_prints_dates_readable_skill_names_and_metadata(bool compressed)
    {
        var (document, table) = Print(StudentPlanWordStudySamples.Create(), compressed, "Saved description");
        var ddl = DdlWriter.WriteToString(document);
        Assert.Equal(4, table.Columns.Count);
        Assert.Equal(5, table.Rows.Count);
        Assert.True(table.Rows[0].HeadingFormat && table.Rows[1].HeadingFormat && table.Rows[2].HeadingFormat);
        foreach (var text in new[] { "Word Study", "Start Date", "End Date", "Starting Stage and Skill", "Finishing Stage and Skill",
            "November 07, 2026", "November 21, 2026", "September 12, 2026", "November 11, 2026", "Beginning sounds",
            "Concept of word in text", "Preconsonantal nasals", "R- and L-influenced CVC words", "Stage Reference:", "Emergent",
            "Expected Grade:", "Pre-Kindergarten to Grade 1", "Letter Name - Alphabetic", "Kindergarten to Grade 2", "Saved description" })
            Assert.Contains(text, ddl);
        Assert.True(ddl.IndexOf("Beginning sounds", StringComparison.Ordinal) < ddl.IndexOf("Concept of word in text", StringComparison.Ordinal));
        Assert.DoesNotContain("Internal sample name", ddl);
        Assert.DoesNotContain("Actions", ddl);
        Assert.DoesNotContain("Edit", ddl);
    }

    [Fact]
    public void Missing_end_and_finishing_stage_do_not_imply_completion_or_repeat_starting_metadata()
    {
        var response = StudentPlanWordStudySamples.Create();
        response = response with { Records = [response.Records[0] with {
            TermEndDate = null, FinishingLevelId = null, FinishingLevelName = null,
            FinishingStageReference = null, FinishingExpectedGrade = null
        }] };
        var (document, table) = Print(response);
        Assert.Equal(3, table.Rows.Count);
        Assert.Single(table.Rows[2][3].Elements.Cast<DocumentObject>());
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains("—", ddl);
        Assert.DoesNotContain("Completed", ddl);
        Assert.DoesNotContain("Preconsonantal nasals", ddl);
        Assert.DoesNotContain("R- and L-influenced", ddl);
        Assert.DoesNotContain("Letter Name - Alphabetic", ddl);
    }

    [Fact]
    public void Optional_metadata_is_omitted_independently_and_plain_text_is_not_treated_as_markup()
    {
        var response = StudentPlanWordStudySamples.Create();
        response = response with { Records = [response.Records[0] with {
            StartingLevelName = "Literal <b>skill & spelling</b>", StartingStageReference = "  ", StartingExpectedGrade = null,
            FinishingStageReference = null, FinishingExpectedGrade = "Grade 2"
        }] };
        var (document, table) = Print(response);
        Assert.Single(table.Rows[2][2].Elements.Cast<DocumentObject>());
        Assert.Equal(2, table.Rows[2][3].Elements.Count);
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains("Literal <b>skill & spelling</b>", ddl);
        Assert.DoesNotContain("Stage Reference:", ddl);
        Assert.Contains("Grade 2", ddl);
    }

    [Fact]
    public void Records_sort_by_raw_start_date_with_undated_rows_last()
    {
        var response = StudentPlanWordStudySamples.Create();
        response = response with { Records = [response.Records[0] with { TermStartDate = null, StartingLevelName = "Undated skill" },
            response.Records[0] with { TermStartDate = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), StartingLevelName = "January skill" },
            response.Records[1] with { StartingLevelName = "November skill" }] };
        var (document, _) = Print(response);
        var ddl = DdlWriter.WriteToString(document);
        Assert.True(ddl.IndexOf("January skill", StringComparison.Ordinal) < ddl.IndexOf("November skill", StringComparison.Ordinal));
        Assert.True(ddl.IndexOf("November skill", StringComparison.Ordinal) < ddl.IndexOf("Undated skill", StringComparison.Ordinal));
    }

    [Fact]
    public void Empty_result_keeps_the_module_and_explicit_empty_message()
    {
        var (document, table) = Print(StudentPlanWordStudySamples.Create() with { Records = [] });
        Assert.Equal(3, table.Rows.Count);
        Assert.Contains("No word study records are included in this export.", DdlWriter.WriteToString(document));
    }

    [Theory]
    [InlineData(false, false, 1)]
    [InlineData(false, true, 2)]
    [InlineData(true, true, 1)]
    public void Word_study_follows_orf_in_ela_without_extra_banner_and_keeps_existing_break_rules(bool compressed, bool pageBreak, int expectedBreaks)
    {
        StudentPlanBodyPrintBlock orf = new(StudentPlanOralReadingFluencyPrintBlock.ModuleName, false,
            (section, layout) => StudentPlanOralReadingFluencyPrintBlock.Append(section, StudentPlanOralReadingFluencySamples.Reference(), layout, ""));
        StudentPlanBodyPrintBlock wordStudy = new(StudentPlanWordStudyPrintBlock.ModuleName, pageBreak,
            (section, layout) => StudentPlanWordStudyPrintBlock.Append(section, StudentPlanWordStudySamples.Create(), layout, ""));
        var document = StudentPlanPdfCompiler.BuildComposedBuilder(StudentPlanOpeningPageSamples.Create(0) with { IncludeSignatures = false }, compressed,
            [StudentPlanElaPrintBlock.Compose([orf, wordStudy])], out var printed);
        Assert.Equal(expectedBreaks, document.LastSection.Elements.Cast<DocumentObject>().OfType<PageBreak>().Count());
        Assert.Equal([orf.Name, wordStudy.Name], printed.Select(block => block.Name));
        Assert.All(printed, block => Assert.Equal(StudentPlanDocumentSections.EnglishLanguageArts, block.CurriculumName));
        var ddl = DdlWriter.WriteToString(document);
        Assert.DoesNotContain(StudentPlanDocumentSections.EnglishLanguageArts, ddl);
        Assert.True(ddl.IndexOf("WPM Change", StringComparison.Ordinal) < ddl.IndexOf("Starting Stage and Skill", StringComparison.Ordinal));
        Assert.Equal(Orientation.Portrait, document.LastSection.PageSetup.Orientation);
    }
}
