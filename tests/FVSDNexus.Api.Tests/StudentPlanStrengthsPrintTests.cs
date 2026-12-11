using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanStrengthsPrintTests
{
    private static Document Build(StudentPlanStrengthsResponse response, bool compressed, bool details, bool requestedBreak = false)
        => StudentPlanPdfCompiler.BuildBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, [
            new("Previous module", false, (section, _) => section.AddParagraph("Previous content")),
            new(StudentPlanStrengthsPrintBlock.ModuleName, requestedBreak, (section, layout) =>
                StudentPlanStrengthsPrintBlock.Append(section, response, layout, details, "Saved Strengths introduction"))
        ], out _);

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Details_only_hides_improvement_and_keeps_strengths_metadata_order_and_export_selection(bool compressed, bool details)
    {
        var sample = StudentPlanStrengthsPrintSamples.Create();
        var doc = Build(sample, compressed, details);
        var ddl = DdlWriter.WriteToString(doc);
        Assert.Contains("Identified Strengths", ddl);
        Assert.Contains("NEWER STRENGTH", ddl);
        Assert.Contains("OLDER STRENGTH", ddl);
        Assert.DoesNotContain("EXCLUDED STRENGTH", ddl);
        Assert.DoesNotContain("EXCLUDED IMPROVEMENT", ddl);
        Assert.Equal(details, ddl.Contains("Areas for Improvement", StringComparison.Ordinal));
        Assert.Equal(details, ddl.Contains("NEWER IMPROVEMENT", StringComparison.Ordinal));
        Assert.True(ddl.IndexOf("NEWER STRENGTH", StringComparison.Ordinal) < ddl.IndexOf("OLDER STRENGTH", StringComparison.Ordinal));
        Assert.Contains("Added By:", ddl);
        Assert.Contains("Evidence Date:", ddl);
        Assert.Contains("September 15, 2026", ddl);
        Assert.Contains("December 01, 2026", ddl);
        Assert.Contains("Synthetic Teacher", ddl);
        Assert.Contains("Saved Strengths introduction", ddl);
        Assert.Contains("Bold = true", ddl);
        Assert.Contains("Italic = true", ddl);
        Assert.DoesNotContain("Completed", ddl); // Activity status is operational only.
    }

    [Theory]
    [InlineData(false, false, 1)]
    [InlineData(false, true, 2)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 1)]
    public void Strengths_uses_existing_module_page_break_and_compression_rules(bool compressed, bool requestedBreak, int count)
    {
        var doc = Build(StudentPlanStrengthsPrintSamples.Create(), compressed, true, requestedBreak);
        Assert.Equal(count, doc.LastSection.Elements.OfType<PageBreak>().Count());
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("excluded")]
    public void No_exported_entries_has_an_accurate_empty_message(string variant)
    {
        var ddl = DdlWriter.WriteToString(Build(StudentPlanStrengthsPrintSamples.Create(variant), true, true));
        Assert.Contains("No strengths entries are included in this export.", ddl);
        Assert.DoesNotContain("Added By:", ddl);
    }

    [Fact]
    public void Blank_rich_fields_are_omitted_and_areas_can_print_without_identified_strengths()
    {
        var blank = DdlWriter.WriteToString(Build(StudentPlanStrengthsPrintSamples.Create("blank"), false, true));
        Assert.DoesNotContain("Identified Strengths", blank);
        Assert.DoesNotContain("Areas for Improvement", blank);
        Assert.Contains("Added By:", blank);
        Assert.Contains("Evidence Date:", blank);
        var areas = DdlWriter.WriteToString(Build(StudentPlanStrengthsPrintSamples.Create("areas-only"), true, true));
        Assert.DoesNotContain("Identified Strengths", areas);
        Assert.Contains("OLDER IMPROVEMENT", areas);
    }

    [Fact]
    public void Long_fields_remain_flowing_paragraphs_and_source_markup_is_not_executed()
    {
        var sample = StudentPlanStrengthsPrintSamples.Create("long");
        var doc = Build(sample, true, true);
        var ddl = DdlWriter.WriteToString(doc);
        Assert.Contains("STRENGTH 099", ddl);
        Assert.Contains("IMPROVEMENT 079", ddl);
        Assert.True(doc.LastSection.Elements.OfType<Paragraph>().Count() > 100);
        var record = sample.Strengths[0] with { Description = "<p>Retain <strong>evidence</strong>.</p><script>DROP SCRIPT</script><img src='https://example.invalid/sample'>" };
        ddl = DdlWriter.WriteToString(Build(sample with { Strengths = [record] }, false, false));
        Assert.Contains("Retain", ddl);
        Assert.DoesNotContain("DROP SCRIPT", ddl);
        Assert.DoesNotContain("example.invalid", ddl);
    }

    [Fact]
    public void Reader_preserves_additional_parameters_without_adding_them_to_the_edit_payload()
    {
        using var json = JsonDocument.Parse($$"""{"value":[{"activityid":"{{Guid.NewGuid()}}","description":"<p>Strength</p>","activityadditionalparams":"<p>Growth area</p>","fvsd_includeinexport":true}]}""");
        var record = Assert.Single(DataverseAssessmentWorkspaceClient.ParseStudentPlanStrengths(json.RootElement));
        Assert.Equal("<p>Growth area</p>", record.AreasForImprovement);
        Assert.Contains("activityadditionalparams", DataverseAssessmentWorkspaceClient.BuildStudentPlanStrengthsQuery(Guid.NewGuid()));
        Assert.DoesNotContain("activityadditionalparams", DataverseAssessmentWorkspaceClient.BuildStudentPlanStrengthPayload(new("Strength", null, true)).Keys);
    }
}
