using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanOralReadingFluencyPrintTests
{
    private static StudentPlanOralReadingFluencyResult Result(int day, int? score, int? level = 5, int createdHour = 1) =>
        new(Guid.NewGuid(), "Internal name must not print", new DateTimeOffset(2026, 9, day, 0, 0, 0, TimeSpan.Zero),
            level, level is null ? "—" : $"Grade {level}", score, null, new DateTimeOffset(2026, 10, 1, createdHour, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Comparisons_skip_blank_scores_and_same_date_and_use_latest_created_duplicate()
    {
        var earlier = Result(1, 0, 4);
        var oldDuplicate = Result(10, 10, 4);
        var newDuplicate = Result(10, 30, 4, 2);
        var missing = Result(15, null);
        var current = Result(20, 50);
        var rows = StudentPlanOralReadingFluencyPrintBlock.Rows([missing, current, oldDuplicate, earlier, newDuplicate]);
        Assert.Equal([current.Id, missing.Id, newDuplicate.Id, oldDuplicate.Id, earlier.Id], rows.Select(row => row.Result.Id));
        Assert.Equal(newDuplicate, rows[0].Previous);
        Assert.Equal("↑ +20 WPM", rows[0].ChangeLabel);
        Assert.True(rows[0].ReadingLevelChanged);
        Assert.Null(rows[1].Previous);
        Assert.Equal("—", rows[1].ChangeLabel);
        Assert.Equal(earlier, rows[2].Previous);
        Assert.Equal(earlier, rows[3].Previous);
        Assert.Equal("First result", rows[4].ChangeLabel);
    }

    [Theory]
    [InlineData(0, "↓ -30 WPM")]
    [InlineData(30, "→ 0 WPM")]
    [InlineData(45, "↑ +15 WPM")]
    public void Whole_number_directional_changes_preserve_zero(int score, string expected)
    {
        var rows = StudentPlanOralReadingFluencyPrintBlock.Rows([Result(1, 30), Result(2, score)]);
        Assert.Equal(expected, rows[0].ChangeLabel);
    }

    [Fact]
    public void Undated_rows_never_establish_baselines_and_missing_levels_do_not_report_a_level_change()
    {
        var dated = Result(1, 30, null);
        var current = Result(2, 40);
        var undated = Result(3, 100) with { AssessmentDate = null };
        var rows = StudentPlanOralReadingFluencyPrintBlock.Rows([undated, current, dated]);
        Assert.Equal(10, rows[0].Change);
        Assert.False(rows[0].ReadingLevelChanged);
        Assert.Equal("First result", rows[1].ChangeLabel);
        Assert.Equal(undated, rows[2].Result);
        Assert.Equal("—", rows[2].ChangeLabel);
    }

    [Fact]
    public void Same_calendar_day_is_excluded_even_when_imported_timestamps_differ()
    {
        var earlier = Result(1, 10);
        var first = Result(2, 20);
        var later = first with { Id = Guid.NewGuid(), AssessmentDate = first.AssessmentDate!.Value.AddHours(8), WordsPerMinute = 30 };
        var rows = StudentPlanOralReadingFluencyPrintBlock.Rows([later, earlier, first]);
        Assert.All(rows.Where(row => row.Result.AssessmentDate!.Value.Day == 2), row => Assert.Equal(earlier, row.Previous));
    }

    [Fact]
    public void Reader_preserves_incomplete_rows_and_created_order_without_inventing_zero()
    {
        using var json = JsonDocument.Parse("""
            {"value":[
              {"fvsd_studentipplevelid":"94000000-0000-0000-0000-000000000003","fvsd_currentdateachieved":"2026-09-01T00:00:00Z","createdon":"2026-10-01T01:00:00Z","fvsd_levelofreading":4,"fvsd_wordsperminute":null},
              {"fvsd_studentipplevelid":"94000000-0000-0000-0000-000000000001","fvsd_currentdateachieved":"2026-09-01T00:00:00Z","createdon":"2026-10-01T02:00:00Z","fvsd_levelofreading":null,"fvsd_wordsperminute":0},
              {"fvsd_studentipplevelid":"94000000-0000-0000-0000-000000000002","fvsd_currentdateachieved":null,"fvsd_levelofreading":null,"fvsd_wordsperminute":null},
              {"fvsd_levelofreading":4,"fvsd_wordsperminute":10}
            ]}
            """);
        var results = DataverseAssessmentWorkspaceClient.ParseStudentPlanOralReadingFluency(json.RootElement);
        Assert.Equal(3, results.Count);
        Assert.Equal(0, results[0].WordsPerMinute);
        Assert.Null(results[0].LevelOfReading);
        Assert.Equal("—", results[0].LevelOfReadingLabel);
        Assert.Null(results[1].WordsPerMinute);
        Assert.Null(results[2].AssessmentDate);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Print_has_four_columns_repeating_headings_all_records_and_no_internal_names(bool compressed)
    {
        var response = StudentPlanOralReadingFluencySamples.Create();
        var document = new Document();
        var layout = StudentPlanPrintLayout.For(compressed);
        var table = StudentPlanOralReadingFluencyPrintBlock.Append(document.AddSection(), response, layout, "Saved section description");
        var ddl = DdlWriter.WriteToString(document);
        Assert.Equal(4, table.Columns.Count);
        Assert.Equal(response.Results.Count + 4, table.Rows.Count);
        Assert.True(table.Rows[0].HeadingFormat && table.Rows[1].HeadingFormat && table.Rows[2].HeadingFormat);
        Assert.Equal(Math.Max(2, layout.CellPaddingPoints - 2), table.TopPadding.Point);
        foreach (var label in new[] { "Assessment Date", "Level of Reading", "Words per Minute", "WPM Change", "Saved section description", "Reading level changed", "First result", "0", "—" })
            Assert.Contains(label, ddl);
        Assert.Contains(StudentPlanOralReadingFluencyPrintBlock.ComparisonNote, ddl);
        Assert.Contains(NexusPdfFonts.SymbolsFamily, ddl);
        Assert.DoesNotContain("Synthetic assessment", ddl);
        Assert.DoesNotContain("Actions", ddl);
        Assert.DoesNotContain("Edit", ddl);
    }

    [Fact]
    public void Empty_result_keeps_the_section_and_an_explicit_message()
    {
        var document = new Document();
        StudentPlanOralReadingFluencyPrintBlock.Append(document.AddSection(), StudentPlanOralReadingFluencySamples.Create() with { Results = [] }, StudentPlanPrintLayout.Full, "");
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains(StudentPlanOralReadingFluencyPrintBlock.ModuleName, ddl);
        Assert.Contains("No oral reading fluency assessments are included in this export.", ddl);
        Assert.DoesNotContain(StudentPlanOralReadingFluencyPrintBlock.ComparisonNote, ddl);
    }

    [Theory]
    [InlineData(false, false, 1)]
    [InlineData(false, true, 2)]
    [InlineData(true, true, 1)]
    public void Orf_uses_existing_curriculum_composition_and_discretionary_page_break(bool compressed, bool pageBreak, int breaks)
    {
        var response = StudentPlanOralReadingFluencySamples.Create();
        StudentPlanBodyPrintBlock prior = new("Preceding section", false, (section, _) => section.AddParagraph("Preceding content"));
        StudentPlanBodyPrintBlock orf = new(StudentPlanOralReadingFluencyPrintBlock.ModuleName, pageBreak,
            (section, layout) => StudentPlanOralReadingFluencyPrintBlock.Append(section, response, layout, ""));
        var document = StudentPlanPdfCompiler.BuildComposedBuilder(StudentPlanOpeningPageSamples.Create(0) with { IncludeSignatures = false }, compressed,
            [StudentPlanElaPrintBlock.Compose([prior, orf])], out var printed);
        Assert.Equal(breaks, document.LastSection.Elements.Cast<DocumentObject>().OfType<PageBreak>().Count());
        Assert.Equal(Orientation.Portrait, document.LastSection.PageSetup.Orientation);
        Assert.Equal(StudentPlanDocumentSections.EnglishLanguageArts, printed[1].CurriculumName);
        Assert.Contains("WPM Change", DdlWriter.WriteToString(document));
        Assert.False(StudentPlanPrintLayout.UsesLandscape(orf.Name));
    }
}
