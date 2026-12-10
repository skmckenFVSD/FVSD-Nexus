using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using System.Text.Json;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanScreenersPrintTests
{
    [Theory]
    [InlineData("#FF0000", "#FFFFFF")]
    [InlineData("F47B20", "071940")]
    [InlineData("#A1B2C3", "#123456")]
    public void Saved_term_colours_remain_exact_without_tints_or_replacing_the_font(string fill, string font)
    {
        var result = new StudentPlanScreenerResult("TOSREC", "Fall", 1, null, 71, "Term", fill, font);
        var actual = StudentPlanScreenersPrintBlock.ResultColours(result);
        Assert.Equal(Color.Parse("#" + fill.TrimStart('#')), actual.Fill);
        Assert.Equal(Color.Parse("#" + font.TrimStart('#')), actual.Font);
    }

    [Fact]
    public void Only_recorded_standardized_types_are_printed_including_ctopp_and_towre_subscores()
    {
        var response = StudentPlanScreenersSamples.Create();
        Assert.Equal(["CTOPP", "TOSREC", "TOWRE", "TOWRE RW", "TOWRE NW", "WRAT-5"], StudentPlanScreenersPrintBlock.AssessmentTypes(response.Results));
        Assert.Equal(["CTOPP"], StudentPlanScreenersPrintBlock.AssessmentTypes(response.Results.Where(result => result.AssessmentType == "CTOPP").ToArray()));
        Assert.Empty(StudentPlanScreenersPrintBlock.AssessmentTypes(response.Results.Where(result => result.AssessmentType is "PNSA" or "LeNS").ToArray()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Print_table_omits_nonstandard_results_and_stale_exempt_scores_in_both_layouts(bool compressed)
    {
        var document = new Document();
        StudentPlanScreenersPrintBlock.Append(document.AddSection(), StudentPlanScreenersSamples.Create(), StudentPlanPrintLayout.For(compressed), "");
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains("Real Word (RW)", ddl);
        Assert.Contains("Non Word (NW)", ddl);
        Assert.Contains("CTOPP", ddl);
        Assert.Contains("Recorded zero", ddl);
        Assert.Contains("Exempt", ddl);
        Assert.DoesNotContain("Stale term", ddl);
        Assert.DoesNotContain("PNSA", ddl);
        Assert.DoesNotContain("LeNS", ddl);
        Assert.DoesNotContain("1234", ddl);
        Assert.DoesNotContain("4321", ddl);
    }

    [Fact]
    public void Ctopp_uses_the_shared_score_term_and_hex_fields_and_latest_period_record()
    {
        using var empty = JsonDocument.Parse("""{"value":[]}""");
        using var ctopp = JsonDocument.Parse("""
        {"value":[
          {"fvsd_period":1,"fvsd_assessmentdate":"2026-09-20T00:00:00Z","fvsd_standardscore":85,"fvsd_rawscore":0,
           "fvsd_descriptiveterm":{"fvsd_name":"Below Average","fvsd_fillhexcode":"FFCC00","fvsd_fonthexcode":"071940"}},
          {"fvsd_period":1,"fvsd_assessmentdate":"2026-09-01T00:00:00Z","fvsd_standardscore":65}
        ]}
        """);
        var result = Assert.Single(DataverseAssessmentWorkspaceClient.ParseStudentPlanScreeners(empty.RootElement, empty.RootElement,
            empty.RootElement, ctoppRoot: ctopp.RootElement));
        Assert.Equal("CTOPP", result.AssessmentType);
        Assert.Equal(85, result.StandardScore);
        Assert.Equal(0, result.RawScore);
        Assert.Equal("#FFCC00", result.DescriptiveTermFill);
        Assert.Equal("#071940", result.DescriptiveTermFont);
    }

    [Fact]
    public void An_empty_or_nonstandard_only_result_set_has_an_explicit_empty_state()
    {
        var response = StudentPlanScreenersSamples.Create();
        var document = new Document();
        StudentPlanScreenersPrintBlock.Append(document.AddSection(), response with {
            Results = response.Results.Where(result => result.AssessmentType == "PNSA").ToArray()
        }, StudentPlanPrintLayout.Full, "");
        Assert.Contains("No standardized screener results", DdlWriter.WriteToString(document));
    }
}
