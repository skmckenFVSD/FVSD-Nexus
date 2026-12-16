using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace FVSDNexus.Api.Tests;

public sealed class StudentConnectivityTests
{
    private static readonly Guid School = Guid.NewGuid(), Section = Guid.NewGuid(), Teacher = Guid.NewGuid();
    private static readonly Guid[] Students = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray();
    private static readonly Guid[] Surveys = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).ToArray();

    [Fact]
    public async Task Completion_uses_homeroom_grades_1_to_12_saved_records_and_distinct_students_only()
    {
        var handler = new Handler();
        var result = await Client(handler).GetStudentConnectivityDashboardAsync(Access(), null, false, School, null, 1, "2020 / 2021");
        Assert.Equal(6, result.RosterCount);
        Assert.Equal(3, result.EligibleCount);
        Assert.Equal(1, result.UnmappedGradeStudents);
        Assert.Equal(new[] { 1, 3 }, result.Periods.Select(period => period.Period));
        Assert.Equal(2, result.Periods[0].Completed); // the saved blank record counts; duplicates count once
        Assert.Single(result.Periods[0].Missing);
        Assert.Equal(3, result.Periods[1].Expected);
        Assert.Equal(0, result.Periods[1].Completed);
        Assert.Equal(2, result.Students.Single(row => row.Student.Id == Students[2]).Surveys.Count);
        Assert.All(result.Students, row => Assert.Equal(Section, row.Student.TeacherSection!.Id));
        Assert.Single(result.Accountability);
        Assert.Equal(67, result.Accountability[0].CompletionRate);
        Assert.Contains(handler.Queries, query => query.Contains("fvsd_sectiongrouping eq 3"));
        var completion = Assert.Single(handler.Queries, query => query.StartsWith("fvsd_studentconnectivities"));
        Assert.Contains("fvsd_schoolyear eq '2020 / 2021'", completion);
        Assert.Contains("fvsd_period eq 1 or fvsd_period eq 3", completion);
        Assert.DoesNotContain("fvsd_q", completion); // no survey answers in the dashboard request
        Assert.DoesNotContain("fvsd_connectivityreferences", string.Join(" ", handler.Queries));
    }

    [Fact]
    public async Task School_and_period_denials_happen_before_survey_reads()
    {
        var handler = new Handler();
        await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => Client(handler)
            .GetStudentConnectivityDashboardAsync(Access(), null, false, Guid.NewGuid(), null, 1, "2020 / 2021"));
        Assert.DoesNotContain(handler.Queries, query => query.StartsWith("fvsd_studentconnectivities"));
        var winter = new Handler();
        await Assert.ThrowsAsync<ArgumentException>(() => Client(winter)
            .GetStudentConnectivityDashboardAsync(Access(), null, false, School, null, 2, "2020 / 2021"));
        Assert.Empty(winter.Queries);
    }

    [Fact]
    public async Task Teacher_identity_narrows_homerooms_and_other_teacher_filter_cannot_grant_access()
    {
        var handler = new Handler();
        var client = Client(handler);
        var own = await client.GetStudentConnectivityDashboardAsync(Access("Teacher"), null, false, School, null, 1, "2020 / 2021");
        Assert.Equal(3, own.EligibleCount);
        Assert.Contains(handler.Queries, query => query.Contains("fvsd_sectiongrouping eq 3") && query.Contains("teacher@example.invalid"));
        var other = await client.GetStudentConnectivityDashboardAsync(Access("Teacher"), null, false, School, Guid.NewGuid(), 1, "2020 / 2021");
        Assert.Empty(other.Students);
        Assert.Equal(0, other.EligibleCount);
    }

    [Fact]
    public async Task Historical_view_rechecks_membership_and_homeroom_before_loading_references_or_answers()
    {
        foreach (var handler in new[] { new Handler { MissingMember = true }, new Handler { NotHomeroom = true }, new Handler { WrongTeacher = true } })
        {
            await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => Client(handler)
                .GetStudentConnectivitySurveysAsync(Access("Teacher"), null, false, Section, Students[2]));
            Assert.DoesNotContain(handler.Queries, query => query.StartsWith("fvsd_studentconnectivities") || query.StartsWith("fvsd_connectivityreferences"));
        }
    }

    [Fact]
    public async Task Historical_view_uses_only_the_authorized_student_and_preserves_saved_wording_and_text()
    {
        var handler = new Handler();
        var result = await Client(handler).GetStudentConnectivitySurveysAsync(Access(), null, false, Section, Students[2]);
        var survey = Assert.Single(result);
        Assert.Equal("2019 / 2020", survey.SchoolYear);
        Assert.Equal("Historical wording", survey.Answers[0].Question);
        Assert.Equal("First line\n<script>plain text</script>", survey.Answers[0].Answer);
        Assert.Equal(5, survey.Answers.Count); // grade at survey = 2; current student grade = 5
        Assert.Equal("Primary question 2", survey.Answers[1].Question);
        Assert.Null(survey.Answers[1].Answer);
        var read = Assert.Single(handler.Queries, query => query.StartsWith("fvsd_studentconnectivities"));
        Assert.Contains($"_fvsd_student_value eq {Students[2]:D}", read);
        Assert.DoesNotContain("fvsd_schoolyear eq", read);
    }

    [Fact]
    public async Task Foundations_can_read_surveys_but_the_server_still_limits_history_to_the_selected_student()
    {
        var handler = new Handler { Foundations = true };
        var surveys = await Client(handler).GetStudentConnectivitySurveysAsync(Access("Teacher"), null, false, Section, Students[2]);
        Assert.Single(surveys);
        Assert.Contains(handler.Queries, query => query.Contains("fvsd_sectiongrouping eq 3 or fvsd_sectiongrouping eq 5"));
        Assert.All(surveys, survey => Assert.NotNull(survey.Bes));
    }

    [Theory]
    [InlineData(0, false)][InlineData(1, true)][InlineData(3, true)][InlineData(4, true)]
    [InlineData(12, true)][InlineData(13, false)][InlineData(14, false)]
    public void Eligibility_covers_only_grades_1_to_12(int grade, bool eligible) =>
        Assert.Equal(eligible, DataverseAssessmentWorkspaceClient.ConnectivityEligible(new(Guid.NewGuid(), "Example", null, null, null, null, GradeValue: grade)));

    [Fact]
    public void Reference_ids_resolve_and_missing_grade_never_guesses_a_question_bank()
    {
        var referenceId = Guid.NewGuid();
        using var references = JsonSerializer.SerializeToDocument(new { value = new[] {
            new { fvsd_connectivityreferenceid = referenceId, fvsd_name = "Resolved question", fvsd_questionno = 1, fvsd_bank = "GR412" }
        } });
        using var row = JsonSerializer.SerializeToDocument(new { fvsd_studentconnectivityid = Surveys[0], fvsd_period = 1,
            fvsd_q1question = referenceId.ToString(), fvsd_q1value = "Saved answer" });
        var survey = DataverseAssessmentWorkspaceClient.ParseConnectivitySurvey(row.RootElement, references.RootElement);
        Assert.Equal("Resolved question", Assert.Single(survey.Answers).Question);
        using var missing = JsonSerializer.SerializeToDocument(new { fvsd_studentconnectivityid = Surveys[0], fvsd_period = 3 });
        Assert.Empty(DataverseAssessmentWorkspaceClient.ParseConnectivitySurvey(missing.RootElement, references.RootElement).Answers);
    }

    private static DataverseAccessContext Access(string role = "Executive") => new(true, Guid.NewGuid(), null,
        "teacher@example.invalid", null, role, role, false, true, false, null, null);
    private static DataverseAssessmentWorkspaceClient Client(Handler handler) => new(new HttpClient(handler),
        DispatchProxy.Create<ITokenAcquisition, PlanComposerPreferencesTests.TokenProxy>(), Options.Create(new DataverseOptions()), NullLogger<DataverseAssessmentWorkspaceClient>.Instance);

    private sealed class Handler : HttpMessageHandler
    {
        public bool MissingMember, NotHomeroom, WrongTeacher, Foundations;
        public List<string> Queries { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            var uri = request.RequestUri!;
            var path = uri.AbsolutePath.Split('/').Last();
            var query = Uri.UnescapeDataString(uri.Query);
            Queries.Add(path + query);
            object result = path switch {
                "businessunits" => new { value = new[] { new { businessunitid = School, name = "Example school" } } },
                "fvsd_teachersections" => new { value = NotHomeroom && query.Contains("fvsd_sectiongrouping eq 3") && query.Contains("fvsd_teachersectionid eq") ? [] : new[] { SectionRow() } },
                "fvsd_powerschoolsectionmappings" => new { value = Array.Empty<object>() },
                "fvsd_studentsections" => new { value = StudentRows() },
                "fvsd_connectivityreferences" => new { value = Enumerable.Range(1, 5).Select(number => new { fvsd_name = $"Primary question {number}", fvsd_questionno = number, fvsd_bank = "GR13", fvsd_sortorder = number.ToString("D2") }) },
                "fvsd_studentconnectivities" when query.Contains("fvsd_q1question") => new { value = new[] { new Dictionary<string, object> {
                    ["fvsd_studentconnectivityid"] = Surveys[0], ["_fvsd_student_value"] = Students[2], ["fvsd_period"] = 1,
                    ["fvsd_schoolyear"] = "2019 / 2020", ["fvsd_gradeatsurvey"] = 2,
                    ["fvsd_q1question"] = "Historical wording", ["fvsd_q1value"] = "First line\n<script>plain text</script>"
                }, new Dictionary<string, object> { ["fvsd_studentconnectivityid"] = Guid.NewGuid(), ["_fvsd_student_value"] = Guid.NewGuid(), ["fvsd_period"] = 1 } } },
                "fvsd_studentconnectivities" => new { value = new[] {
                    SurveyRow(Surveys[0], Students[1]), SurveyRow(Surveys[1], Students[2]), SurveyRow(Surveys[2], Students[2]),
                    SurveyRow(Guid.NewGuid(), Students[3], period: 2), SurveyRow(Guid.NewGuid(), Students[3], year: "2019 / 2020"),
                    SurveyRow(Guid.NewGuid(), Guid.NewGuid()) } },
                _ => throw new InvalidOperationException(path)
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(result) });
        }
        private Dictionary<string, object> SectionRow() => new() {
            ["fvsd_teachersectionid"] = Section, ["_fvsd_school_value"] = School, ["_fvsd_teacher_value"] = Teacher,
            ["fvsd_courseno"] = Foundations ? "FND" : "HR", ["fvsd_coursename"] = Foundations ? "Foundations" : "Homeroom", ["fvsd_sectiongrouping@OData.Community.Display.V1.FormattedValue"] = Foundations ? "Foundations" : "Homeroom",
            ["fvsd_teacher"] = new { fvsd_name = "Example teacher", fvsd_upn = WrongTeacher ? "other@example.invalid" : "teacher@example.invalid" },
            ["fvsd_studentsection_teachersection"] = new[] { new { fvsd_studentsectionid = Guid.NewGuid() } }
        };
        private object[] StudentRows() => Enumerable.Range(0, 6).Where(index => !MissingMember || index != 2).Select(index => (object)new Dictionary<string, object?> {
            ["fvsd_studentsectionid"] = Guid.NewGuid(), ["_fvsd_teachersection_value"] = Section,
            ["fvsd_student"] = new { fvsd_studentdetailid = Students[index], fvsd_name = $"Example student {index}", fvsd_grade = new int?[] { 0, 1, 5, 12, 13, null }[index] }
        }).Concat(new[] { (object)new Dictionary<string, object> {
            ["fvsd_studentsectionid"] = Guid.NewGuid(), ["_fvsd_teachersection_value"] = Guid.NewGuid(),
            ["fvsd_student"] = new { fvsd_studentdetailid = Guid.NewGuid(), fvsd_name = "Out of scope", fvsd_grade = 5 }
        } }).ToArray();
        private static object SurveyRow(Guid id, Guid student, int period = 1, string year = "2020 / 2021") => new {
            fvsd_studentconnectivityid = id, _fvsd_student_value = student, fvsd_period = period, fvsd_schoolyear = year
        };
    }
}
