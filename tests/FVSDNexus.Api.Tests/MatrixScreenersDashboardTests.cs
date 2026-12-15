using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace FVSDNexus.Api.Tests;

public sealed class MatrixScreenersDashboardTests
{
    private static readonly Guid School = Guid.NewGuid(), Teacher = Guid.NewGuid();
    private static readonly Guid[] Sections = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
    private static readonly Guid[] Students = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
    private static readonly string[] Groups = ["Literacy", "Mathematics", "Foundations"];

    [Theory]
    [InlineData("TOSREC", "Literacy")][InlineData("TOSWRF", "Literacy")][InlineData("TOWRE", "Literacy")]
    [InlineData("CTOPP", "Literacy")][InlineData("LeNS", "Literacy")][InlineData("ADLOF", "Literacy")]
    [InlineData("CELF-P", "Literacy")][InlineData("WRAT-5", "Numeracy")][InlineData("PNSA", "Numeracy")]
    public async Task Every_supported_scheduled_type_reads_its_own_results_in_the_selected_school_year(string type, string group)
    {
        var handler = new MatrixDashboardHandler();
        var result = await Read(handler, group, type);
        Assert.Equal(type, result.AssessmentType);
        Assert.True(result.TestingRequirementsConfigured);
        Assert.Equal(1, result.Periods[0].Expected);
        Assert.Equal(1, result.Periods[0].Completed); // duplicate result rows still count once
        Assert.Empty(result.Periods[0].Missing);
        var definition = DataverseAssessmentWorkspaceClient.HistoryDefinitions.Single(item => item.Type == type);
        var query = Assert.Single(handler.ResultsQueries);
        Assert.Contains(definition.EntitySet, query);
        Assert.Contains("fvsd_schoolyear eq '2020 / 2021'", query);
        Assert.Contains("statecode eq 0", query);
        Assert.DoesNotContain("exempt eq", query); // saved exemptions count as a completed result
        Assert.DoesNotContain("standardscore", query);
    }

    [Fact]
    public async Task Group_switches_preserve_all_group_choices_and_foundations_includes_both_curricula()
    {
        var handler = new MatrixDashboardHandler();
        var numeracy = await Read(handler, "Numeracy", "TOSREC");
        Assert.Equal("WRAT-5", numeracy.AssessmentType);
        Assert.Equal(["WRAT-5", "PNSA"], numeracy.AssessmentTypes!.Select(option => option.Value));
        Assert.Equal(["Literacy", "Numeracy", "Foundations"], numeracy.SectionGroups.Select(option => option.Value));
        Assert.All(numeracy.Courses, course => Assert.Equal("MAT5", course.Value));
        var foundations = await Read(new(), "Foundations", "CTOPP");
        Assert.Equal("CTOPP", foundations.AssessmentType);
        Assert.Contains(foundations.AssessmentTypes!, option => option.Value == "PNSA");
        Assert.Contains(foundations.AssessmentTypes!, option => option.Value == "ADLOF");
        Assert.DoesNotContain(foundations.AssessmentTypes!, option => option.Value == "NLM");
        Assert.Equal("Literacy", foundations.AssessmentFocus);
        Assert.All(foundations.Periods[0].Missing, student => Assert.Equal(Sections[2], student.TeacherSection!.Id));
    }

    [Fact]
    public async Task School_override_can_turn_off_a_period_without_creating_false_missing_students()
    {
        var handler = new MatrixDashboardHandler { DisableFallOverride = true };
        var result = await Read(handler, "Literacy", "TOSREC");
        Assert.True(result.TestingRequirementsConfigured);
        Assert.Equal("not-required", result.Periods[0].WindowStatus);
        Assert.Equal(0, result.Periods[0].Expected);
        Assert.Empty(result.Accountability);
        Assert.Empty(result.RecommendedActions);
    }

    [Fact]
    public async Task Missing_schedule_is_explicit_and_never_uses_legacy_grade_assumptions()
    {
        var handler = new MatrixDashboardHandler { NoMatrix = true };
        var result = await Read(handler, "Literacy", "TOSREC");
        Assert.False(result.TestingRequirementsConfigured);
        Assert.Empty(result.AssessmentTypes!);
        Assert.Contains("No active testing requirements", result.RequirementMessage);
        Assert.All(result.Periods, period => Assert.Equal("not-configured", period.WindowStatus));
        Assert.Empty(handler.ResultsQueries);
    }

    [Fact]
    public async Task Individual_teacher_action_uses_individual_language_and_unknown_types_never_reach_result_queries()
    {
        var handler = new MatrixDashboardHandler { NoResults = true };
        var result = await Read(handler, "Literacy", "TOSREC", Teacher);
        Assert.Contains(result.RecommendedActions, action => action.Title == "The selected teacher's completion is below the 95% target");
        Assert.Contains(result.RecommendedActions, action => action.Title == "1 Fall TOSREC result remains outstanding");
        var rejected = new MatrixDashboardHandler();
        await Assert.ThrowsAsync<ArgumentException>(() => Read(rejected, "Literacy", "not-a-table"));
        Assert.Empty(rejected.ResultsQueries);
    }

    [Fact]
    public async Task Teacher_choices_follow_the_course_and_do_not_offer_an_incompatible_teacher()
    {
        var handler = new MatrixDashboardHandler { ExtraLiteracyCourse = true };
        var result = await Client(handler).GetStudentScreenersDashboardAsync(
            new(true, Guid.NewGuid(), null, "test@example.invalid", null, "Executive", "Executive", false, true, false, null, null),
            null, false, School, "Literacy", "ELA5", null, 1, "2020 / 2021", "TOSREC");
        Assert.Equal(Teacher.ToString("D"), Assert.Single(result.Teachers).Value);
        Assert.Contains(result.Courses, course => course.Value == "ELA6");
        Assert.Equal(1, result.Periods[0].Expected);
    }

    [Theory]
    [InlineData(0, "Kindergarten")][InlineData(1, "Grade 1")][InlineData(12, "Grade 12")]
    [InlineData(13, "Collegiate")][InlineData(14, "Graduated")]
    public void Matrix_grade_rules_include_published_choices_and_ignore_old_course_exclusions(int grade, string label)
    {
        var student = new CompletionStudent(Guid.NewGuid(), "Student", null, null, null, label,
            ExcludedFromTosrec: true, GradeValue: grade);
        var rule = Rule("TOSREC", School, fallGrades: grade.ToString());
        using var json = JsonSerializer.SerializeToDocument(new { value = new[] { rule } });
        var resolved = Assert.Single(DataverseAssessmentWorkspaceClient.ResolveAssessmentTestingRules(json.RootElement, School, "2020 / 2021"));
        Assert.True(DataverseAssessmentWorkspaceClient.MatrixRequiresStudent(student, resolved, 1));
        Assert.Equal(grade, DataverseAssessmentWorkspaceClient.MatrixGrade(student with { GradeValue = null }));
        Assert.False(DataverseAssessmentWorkspaceClient.MatrixRequiresStudent(student with { GradeValue = null, Grade = null }, resolved, 1));
    }

    [Fact]
    public void Window_status_uses_school_year_and_Edmonton_dates_including_summer()
    {
        Assert.Equal("upcoming", DataverseAssessmentWorkspaceClient.MatrixWindowStatus("2026 / 2027", 2, DateTimeOffset.Parse("2027-01-01T06:59:59Z")));
        Assert.Equal("current", DataverseAssessmentWorkspaceClient.MatrixWindowStatus("2026 / 2027", 2, DateTimeOffset.Parse("2027-01-01T07:00:00Z")));
        Assert.Equal("closed", DataverseAssessmentWorkspaceClient.MatrixWindowStatus("2026 / 2027", 3, DateTimeOffset.Parse("2027-07-01T06:00:00Z")));
    }

    private static Task<StudentScreenersDashboard> Read(MatrixDashboardHandler handler, string group, string type, Guid? teacher = null) => Client(handler)
        .GetStudentScreenersDashboardAsync(new(true, Guid.NewGuid(), null, "test@example.invalid", null, "Executive", "Executive", false, true, false, null, null),
            null, false, School, group, null, teacher, 1, "2020 / 2021", type);
    private static DataverseAssessmentWorkspaceClient Client(HttpMessageHandler handler) => new(new HttpClient(handler),
        DispatchProxy.Create<ITokenAcquisition, PlanComposerPreferencesTests.TokenProxy>(), Options.Create(new DataverseOptions()), NullLogger<DataverseAssessmentWorkspaceClient>.Instance);
    private static Dictionary<string, object?> Rule(string type, Guid? school, bool fall = true, string fallGrades = "5") => new()
    {
        ["fvsd_assessmenttestingmatrixid"] = Guid.NewGuid(), ["_fvsd_assessmenttype_value"] = Guid.NewGuid(), ["_fvsd_schoolyear_value"] = Guid.NewGuid(),
        ["_fvsd_schoolspecific_value"] = school, ["fvsd_schoolyear"] = new { fvsd_name = "2020 / 2021" },
        ["fvsd_assessmenttype"] = new { fvsd_name = type, fvsd_assessmentgroup = type,
            fvsd_curriculum = new { fvsd_curriculumid = Guid.NewGuid(), fvsd_name = type is "WRAT-5" or "PNSA" ? "Mathematics" : "English Language Arts and Literature" } },
        ["fvsd_fallrequired"] = fall, ["fvsd_fallrequiredgrades"] = fallGrades,
        ["fvsd_winterrequired"] = true, ["fvsd_winterrequiredgrades"] = "5", ["fvsd_springrequired"] = true, ["fvsd_springrequiredgrades"] = "5"
    };
    private sealed class MatrixDashboardHandler : HttpMessageHandler
    {
        internal bool DisableFallOverride, NoMatrix, NoResults, ExtraLiteracyCourse;
        internal List<string> ResultsQueries { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            var path = request.RequestUri!.AbsolutePath.Split('/').Last();
            object result;
            if (path == "businessunits") result = new { value = new[] { new { businessunitid = School, name = "Example school" } } };
            else if (path == "fvsd_teachersections") result = new { value = Enumerable.Range(0, 3).Select(index => new Dictionary<string, object> {
                ["fvsd_teachersectionid"] = Sections[index], ["_fvsd_school_value"] = School, ["_fvsd_teacher_value"] = Teacher,
                ["fvsd_courseno"] = index == 1 ? "MAT5" : "ELA5", ["fvsd_coursename"] = "Example course",
                ["fvsd_sectiongrouping@OData.Community.Display.V1.FormattedValue"] = Groups[index], ["fvsd_teacher"] = new { fvsd_name = "Example teacher" },
                ["fvsd_studentsection_teachersection"] = new[] { new { fvsd_studentsectionid = Guid.NewGuid() } }
            }).Concat(ExtraLiteracyCourse ? new[] { new Dictionary<string, object> {
                ["fvsd_teachersectionid"] = Guid.NewGuid(), ["_fvsd_school_value"] = School, ["_fvsd_teacher_value"] = Guid.NewGuid(),
                ["fvsd_courseno"] = "ELA6", ["fvsd_coursename"] = "Different literacy course",
                ["fvsd_sectiongrouping@OData.Community.Display.V1.FormattedValue"] = "Literacy", ["fvsd_teacher"] = new { fvsd_name = "Other teacher" },
                ["fvsd_studentsection_teachersection"] = new[] { new { fvsd_studentsectionid = Guid.NewGuid() } }
            } } : []).ToArray() };
            else if (path == "fvsd_powerschoolsectionmappings") result = new { value = Array.Empty<object>() };
            else if (path == "fvsd_assessmenttestingmatrixes")
            {
                var rows = NoMatrix ? [] : DataverseAssessmentWorkspaceClient.HistoryDefinitions.Where(definition => definition.Type != "NLM")
                    .Select(definition => Rule(definition.Type, null)).ToList();
                if (DisableFallOverride) rows.Add(Rule("TOSREC", School, fall: false));
                result = new { value = rows };
            }
            else if (path == "fvsd_studentsections") result = new { value = Enumerable.Range(0, 3).Select(index => new Dictionary<string, object> {
                ["fvsd_studentsectionid"] = Guid.NewGuid(), ["_fvsd_teachersection_value"] = Sections[index],
                ["fvsd_student"] = new { fvsd_studentdetailid = Students[index], fvsd_name = "Example student", fvsd_grade = 5 }
            }).ToArray() };
            else
            {
                Assert.Contains(path, DataverseAssessmentWorkspaceClient.HistoryDefinitions.Select(definition => definition.EntitySet));
                ResultsQueries.Add(Uri.UnescapeDataString(request.RequestUri.AbsoluteUri));
                var student = path.Contains("wrat") || path.Contains("pnsa") ? Students[1] : Students[0];
                result = new { value = NoResults ? Array.Empty<object>() : new object[] {
                    new { _fvsd_student_value = student, fvsd_period = 1 }, new { _fvsd_student_value = student, fvsd_period = 1 },
                    new { _fvsd_student_value = Guid.NewGuid(), fvsd_period = 1 } } };
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(result) });
        }
    }
}
