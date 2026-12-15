using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace FVSDNexus.Api.Tests;

public sealed class AssessmentTestingMatrixTests
{
    private static readonly Guid School = Guid.NewGuid(), Year = Guid.NewGuid(), Curriculum = Guid.NewGuid(), Type = Guid.NewGuid();

    [Fact]
    public void School_override_replaces_the_entire_division_rule_including_false_periods()
    {
        using var data = JsonSerializer.SerializeToDocument(new { value = new[] { Row(null, fall: true), Row(School, fall: false) } });
        var rule = Assert.Single(DataverseAssessmentWorkspaceClient.ResolveAssessmentTestingRules(data.RootElement, School, "2026 / 2027"));
        Assert.Equal(School, rule.SchoolSpecificId);
        Assert.False(rule.Periods[0].Required);
        Assert.True(rule.Periods[1].Required);
    }

    [Fact]
    public void Division_rule_is_used_when_no_school_override_exists_and_other_years_and_schools_are_ignored()
    {
        using var data = JsonSerializer.SerializeToDocument(new { value = new[] { Row(null), Row(Guid.NewGuid()), Row(null, year: "2025 / 2026") } });
        Assert.Null(Assert.Single(DataverseAssessmentWorkspaceClient.ResolveAssessmentTestingRules(data.RootElement, School, "2026 / 2027")).SchoolSpecificId);
    }

    [Fact]
    public void Grades_preserve_kindergarten_and_high_grade_choices_and_dates_do_not_shift()
    {
        using var data = JsonSerializer.SerializeToDocument(new { value = new[] { Row(null, grades: "0, 1, 13,14,0") } });
        var periods = Assert.Single(DataverseAssessmentWorkspaceClient.ResolveAssessmentTestingRules(data.RootElement, School, "2026 / 2027")).Periods;
        Assert.Equal([0, 1, 13, 14], periods[0].Grades);
        Assert.Equal(new DateOnly(2026, 9, 30), periods[0].CompleteByDate);
        Assert.Equal(new DateOnly(2027, 4, 30), periods[2].CompleteByDate);
    }

    [Theory]
    [InlineData(null)] [InlineData("1, nope")] [InlineData("-1")] [InlineData("15")]
    public void Required_periods_never_treat_missing_or_invalid_grades_as_all_grades(string? grades)
    {
        using var data = JsonSerializer.SerializeToDocument(new { value = new[] { Row(null, grades: grades) } });
        Assert.Throws<AssessmentWorkspaceConflictException>(() => DataverseAssessmentWorkspaceClient.ResolveAssessmentTestingRules(data.RootElement, School, "2026 / 2027"));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Duplicate_rules_at_the_same_scope_are_rejected(bool schoolSpecific)
    {
        using var data = JsonSerializer.SerializeToDocument(new { value = new[] { Row(schoolSpecific ? School : null), Row(schoolSpecific ? School : null) } });
        Assert.Throws<AssessmentWorkspaceConflictException>(() => DataverseAssessmentWorkspaceClient.ResolveAssessmentTestingRules(data.RootElement, School, "2026 / 2027"));
    }

    [Fact]
    public void Component_name_resolves_to_its_assessment_group_and_unknown_readers_are_explicit()
    {
        var row = Row(null);
        row["fvsd_assessmenttype"] = new { fvsd_name = "Core Language Score", fvsd_assessmentgroup = "CELF-P", fvsd_curriculum = new { fvsd_curriculumid = Curriculum, fvsd_name = "English Language Arts and Literature" } };
        using var data = JsonSerializer.SerializeToDocument(new { value = new[] { row } });
        var rule = Assert.Single(DataverseAssessmentWorkspaceClient.ResolveAssessmentTestingRules(data.RootElement, School, "2026 / 2027"));
        Assert.Equal("CELF-P", rule.AssessmentType); Assert.True(rule.ResultReaderAvailable);
        row["fvsd_assessmenttype"] = new { fvsd_name = "CC3", fvsd_assessmentgroup = "Grade 2 Research", fvsd_curriculum = new { fvsd_curriculumid = Curriculum, fvsd_name = "English Language Arts and Literature" } };
        using var unknown = JsonSerializer.SerializeToDocument(new { value = new[] { row } });
        Assert.False(Assert.Single(DataverseAssessmentWorkspaceClient.ResolveAssessmentTestingRules(unknown.RootElement, School, "2026 / 2027")).ResultReaderAvailable);
    }

    [Fact]
    public void Query_limits_year_and_school_and_expands_governed_curriculum_without_a_record_cap()
    {
        var query = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildAssessmentTestingMatrixQuery(School, "2026 / 2027"));
        Assert.StartsWith("fvsd_assessmenttestingmatrixes?", query, StringComparison.Ordinal);
        Assert.Contains("fvsd_schoolyear/fvsd_name eq '2026 / 2027'", query);
        Assert.Contains($"(_fvsd_schoolspecific_value eq null or _fvsd_schoolspecific_value eq {School:D})", query);
        Assert.Contains("$expand=fvsd_curriculum", query); Assert.DoesNotContain("$top", query);
    }

    [Fact]
    public async Task A_school_outside_scope_never_queries_matrix_data()
    {
        var handler = new MatrixHandler();
        await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => Client(handler).GetAssessmentTestingMatrixAsync(Access(), null, false, Guid.NewGuid(), "2026 / 2027"));
        Assert.Equal(0, handler.MatrixRequests);
    }

    [Fact]
    public async Task Authorized_connection_follows_all_matrix_pages()
    {
        var handler = new MatrixHandler();
        var response = await Client(handler).GetAssessmentTestingMatrixAsync(Access(), null, false, School, "2026 / 2027");
        Assert.Equal(2, handler.MatrixRequests);
        Assert.Equal(School, Assert.Single(response.Rules).SchoolSpecificId);
    }

    private static Dictionary<string, object?> Row(Guid? school, bool fall = true, string? grades = "2,3", string year = "2026 / 2027") => new()
    {
        ["fvsd_assessmenttestingmatrixid"] = Guid.NewGuid(), ["fvsd_name"] = "Synthetic matrix",
        ["_fvsd_assessmenttype_value"] = Type, ["_fvsd_schoolyear_value"] = Year, ["_fvsd_schoolspecific_value"] = school,
        ["fvsd_schoolyear"] = new { fvsd_name = year },
        ["fvsd_assessmenttype"] = new { fvsd_name = "TOSREC", fvsd_assessmentgroup = "TOSREC", fvsd_curriculum = new { fvsd_curriculumid = Curriculum, fvsd_name = "English Language Arts and Literature" } },
        ["fvsd_fallrequired"] = fall, ["fvsd_fallrequiredgrades"] = grades, ["fvsd_fallcompletebydate"] = "2026-09-30",
        ["fvsd_winterrequired"] = true, ["fvsd_winterrequiredgrades"] = "1,2,3", ["fvsd_wintercompletebydate"] = "2027-01-31",
        ["fvsd_springrequired"] = true, ["fvsd_springrequiredgrades"] = "1,2,3", ["fvsd_springcompletebydate"] = "2027-04-30T06:00:00Z"
    };
    private static DataverseAccessContext Access() => new(true, Guid.NewGuid(), null, "test@example.invalid", null, "Executive", "Executive", false, true, false, null, null);
    private static DataverseAssessmentWorkspaceClient Client(HttpMessageHandler handler) => new(new HttpClient(handler),
        DispatchProxy.Create<ITokenAcquisition, PlanComposerPreferencesTests.TokenProxy>(), Options.Create(new DataverseOptions()), NullLogger<DataverseAssessmentWorkspaceClient>.Instance);
    private sealed class MatrixHandler : HttpMessageHandler
    {
        internal int MatrixRequests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            object result;
            if (request.RequestUri!.AbsolutePath.EndsWith("/businessunits")) result = new { value = new[] { new { businessunitid = School, name = "Example school" } } };
            else
            {
                Assert.EndsWith("/fvsd_assessmenttestingmatrixes", request.RequestUri.AbsolutePath, StringComparison.Ordinal);
                MatrixRequests++;
                result = MatrixRequests == 1 ? new Dictionary<string, object?> { ["value"] = new[] { Row(null) },
                    ["@odata.nextLink"] = "https://fvsdef.crm3.dynamics.com/api/data/v9.2/fvsd_assessmenttestingmatrixes?$skiptoken=page2" }
                    : new { value = new[] { Row(School) } };
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(result) });
        }
    }
}
