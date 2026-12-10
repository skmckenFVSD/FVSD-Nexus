using System.Text.Json;
using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanScreenerEntryTests
{
    [Theory]
    [InlineData("2026 / 2027", "Grade 5", "Foundations", true)]
    [InlineData("2025 / 2026", "Grade 5", "Foundations", false)]
    [InlineData("2026 / 2027", "Kindergarten", "Foundations", false)]
    [InlineData("2026 / 2027", "Grade 1", "Foundations", false)]
    [InlineData("2026 / 2027", "Grade 5", "Homeroom", false)]
    [InlineData("2026 / 2027", "Grade 1", "Literacy", true)]
    [InlineData("2026 / 2027", null, "Foundations", false)]
    public void Plan_entry_preserves_current_year_and_existing_tosrec_grade_section_rules(string planYear, string? grade, string section, bool allowed)
    {
        var reason = DataverseAssessmentWorkspaceClient.PlanTosrecEntryReason(planYear, "2026 / 2027", grade, section,
            DateTimeOffset.Parse("2016-01-01T00:00:00Z"), "123456789", "FOUND5");
        Assert.Equal(allowed, reason is null);
    }

    [Theory]
    [InlineData(null, "123456789", "FOUND5")]
    [InlineData("2016-01-01T00:00:00Z", "", "FOUND5")]
    [InlineData("2016-01-01T00:00:00Z", "123456789", "")]
    public void Missing_snapshot_data_explains_why_the_entry_form_cannot_be_completed(string? birth, string asn, string course)
    {
        Assert.NotNull(DataverseAssessmentWorkspaceClient.PlanTosrecEntryReason("2026 / 2027", "2026 / 2027", "Grade 5", "Foundations",
            birth is null ? null : DateTimeOffset.Parse(birth), asn, course));
    }

    [Fact]
    public void An_exempt_result_remains_a_recorded_assessment_without_a_score()
    {
        using var rows = JsonDocument.Parse("""{"value":[{"fvsd_period":1,"fvsd_exempt":true,"fvsd_exemptreason":"Recorded exemption","fvsd_assessmentdate":"2026-10-01T00:00:00Z"}]}""");
        using var empty = JsonDocument.Parse("""{"value":[]}""");
        var item = Assert.Single(DataverseAssessmentWorkspaceClient.ParseStudentPlanScreeners(rows.RootElement, empty.RootElement, empty.RootElement));
        Assert.True(item.Exempt);
        Assert.Equal("Recorded exemption", item.ExemptReason);
        Assert.Null(item.StandardScore);
        Assert.NotNull(item.AssessmentDate);
        Assert.Contains("fvsd_exemptreason", DataverseAssessmentWorkspaceClient.BuildPlanTosrecScreenersQuery(Guid.NewGuid(), "2026 / 2027"));
    }

    [Fact]
    public void Raw_scores_use_their_own_assessment_and_subscore_fields_including_zero()
    {
        using var tosrec = JsonDocument.Parse("""{"value":[{"fvsd_period":1,"fvsd_rawscore":0,"fvsd_standardscore":71}]}""");
        using var towre = JsonDocument.Parse("""{"value":[{"fvsd_period":1,"fvsd_rawscore":42,"fvsd_standardscore":70,"fvsd_rwrawscore":12,"fvsd_rwstandardscore":55,"fvsd_nwrawscore":30,"fvsd_nwstandardscore":88}]}""");
        using var wrat = JsonDocument.Parse("""{"value":[{"fvsd_period":1,"fvsd_rawscore":15,"fvsd_standardscore":75}]}""");
        using var pnsa = JsonDocument.Parse("""{"value":[{"fvsd_period":1,"fvsd_rawscore":23,"fvsd_standardscore":80}]}""");
        var results = DataverseAssessmentWorkspaceClient.ParseStudentPlanScreeners(tosrec.RootElement, towre.RootElement, wrat.RootElement, pnsa.RootElement);
        foreach (var (type, raw, standard) in new[] { ("TOSREC", 0, 71), ("TOWRE", 42, 70), ("TOWRE RW", 12, 55), ("TOWRE NW", 30, 88), ("WRAT-5", 15, 75), ("PNSA", 23, 80) })
        {
            var result = Assert.Single(results, item => item.AssessmentType == type);
            Assert.Equal(raw, result.RawScore);
            Assert.Equal(standard, result.StandardScore);
        }
    }

    [Fact]
    public void Every_screener_query_is_scoped_to_the_student_and_exact_ipp_year()
    {
        var student = Guid.NewGuid();
        foreach (var build in new Func<Guid, string, string>[] {
            DataverseAssessmentWorkspaceClient.BuildPlanTosrecScreenersQuery,
            DataverseAssessmentWorkspaceClient.BuildPlanTowreScreenersQuery,
            DataverseAssessmentWorkspaceClient.BuildPlanWratScreenersQuery,
            DataverseAssessmentWorkspaceClient.BuildPlanCtoppScreenersQuery,
            DataverseAssessmentWorkspaceClient.BuildPlanPnsaScreenersQuery })
        {
            var query = Uri.UnescapeDataString(build(student, "2026 / 2027"));
            Assert.Contains($"_fvsd_student_value eq {student:D}", query);
            Assert.Contains("fvsd_schoolyear eq '2026 / 2027'", query);
            Assert.Contains("statecode eq 0", query);
            Assert.Contains("fvsd_rawscore", query);
            Assert.Contains("$orderby=fvsd_assessmentdate desc,modifiedon desc", query);
        }
    }

    [Theory]
    [InlineData("Kindergarten", true)]
    [InlineData("Grade 1", true)]
    [InlineData("Grade 6", true)]
    [InlineData("Grade 7", false)]
    [InlineData(null, false)]
    public void Pnsa_is_included_for_k_to_six_without_inventing_a_testing_schedule(string? grade, bool includePnsa)
    {
        var types = DataverseAssessmentWorkspaceClient.PlanScreenerAssessments([], grade, false);
        Assert.Equal(includePnsa ? new[] { "PNSA" } : [], types);
    }

    [Fact]
    public void Cards_follow_recorded_results_and_entry_availability_and_group_towre_subscores()
    {
        StudentPlanScreenerResult[] results = [
            new("TOWRE RW", "Fall", 1, null, null, null, null, null),
            new("TOWRE NW", "Fall", 1, null, null, null, null, null),
            new("PNSA", "Fall", 1, null, null, null, null, null)];
        Assert.Equal(new[] { "TOWRE", "PNSA" }, DataverseAssessmentWorkspaceClient.PlanScreenerAssessments(results, "Grade 7", false));
        Assert.Equal(new[] { "TOSREC", "TOWRE", "PNSA" }, DataverseAssessmentWorkspaceClient.PlanScreenerAssessments(results, "Grade 7", true));
    }
}
