using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using FVSDNexus.Api.Dataverse;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace FVSDNexus.Api.Tests;

public sealed class CompletionsReportReaderTests
{
    [Fact]
    public async Task Whole_roster_uses_school_override_presence_exemption_and_ignores_outside_rows()
    {
        var handler = new Handler(); var data = await Client(handler).GetCompletionsReportAsync(Access(), null, false, Request(handler));
        Assert.Equal(3, data.StudentCount); Assert.Equal(2, handler.ResultReads);
        var dataset = Assert.IsType<CompletionsReportDataset>(data.Dataset);
        Assert.Equal(new[] { "PNSA", "LeNS" }.Order(), data.Assessments.Order());
        var fall = dataset.Periods.Single(period => period.Period == 1);
        string Status(int student, string assessment) => fall.Rows.Single(row => row.StudentId == handler.Students[student]).Cells.Single(cell => cell.Assessment == assessment).Status;
        Assert.Equal("submitted", Status(0, "PNSA")); // A saved record with no score is enough.
        Assert.Equal("not-applicable", Status(1, "PNSA")); // Saved exemption overrides presence.
        Assert.Equal("not-submitted", Status(2, "PNSA")); // Wrong-year/period and outside-student records never count.
        Assert.All(fall.Rows, row => Assert.Equal("not-applicable", row.Cells.Single(cell => cell.Assessment == "LeNS").Status));
        Assert.All(dataset.Periods.Single(period => period.Period == 3).Rows, row => Assert.Equal("not-submitted", row.Cells.Single(cell => cell.Assessment == "LeNS").Status));
        var optionsHandler = new Handler();
        var options = await Client(optionsHandler).GetCompletionsReportOptionsAsync(Access(), null, false, optionsHandler.School, "Foundations", optionsHandler.Section, "2026 / 2027");
        Assert.Equal(2, options.Assessments.Count); Assert.DoesNotContain(options.Assessments, item => item.Value is "CELF-P" or "NLM"); Assert.Equal(0, optionsHandler.ResultReads);
    }
    [Fact]
    public async Task Unknown_grade_or_empty_configuration_fails_before_any_assessment_read()
    {
        var missingGrade = new Handler { MissingGrade = true };
        await Assert.ThrowsAsync<AssessmentWorkspaceConflictException>(() => Client(missingGrade).GetCompletionsReportAsync(Access(), null, false, Request(missingGrade)));
        Assert.Equal(0, missingGrade.ResultReads);
        var missingMatrix = new Handler { MissingMatrix = true };
        await Assert.ThrowsAsync<AssessmentWorkspaceConflictException>(() => Client(missingMatrix).GetCompletionsReportAsync(Access(), null, false, Request(missingMatrix)));
        Assert.Equal(0, missingMatrix.ResultReads);
    }
    private static CompletionsReportRequest Request(Handler handler) => new(handler.School, "Foundations", handler.Section, "2026 / 2027", [1, 3], null);
    private static DataverseAccessContext Access() => new(true, Guid.NewGuid(), null, "example@example.invalid", null, "Executive", "Executive", false, true, false, null, null);
    private static DataverseAssessmentWorkspaceClient Client(Handler handler) => new(new HttpClient(handler), DispatchProxy.Create<ITokenAcquisition, PlanComposerPreferencesTests.TokenProxy>(),
        Options.Create(new DataverseOptions()), NullLogger<DataverseAssessmentWorkspaceClient>.Instance);
    private sealed class Handler : HttpMessageHandler
    {
        internal Guid School = Guid.NewGuid(), Section = Guid.NewGuid(), Pnsa = Guid.NewGuid(), Lens = Guid.NewGuid();
        internal Guid[] Students = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        internal int ResultReads; internal bool MissingGrade, MissingMatrix;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            var path = request.RequestUri!.AbsolutePath.Split('/').Last();
            object data = path switch {
                "businessunits" => new { value = new[] { new { businessunitid = School, name = "Synthetic school" } } },
                "fvsd_teachersections" => new { value = new[] { new Dictionary<string, object?> {
                    ["fvsd_teachersectionid"] = Section, ["_fvsd_school_value"] = School, ["_fvsd_teacher_value"] = Guid.NewGuid(), ["fvsd_courseno"] = "FND",
                    ["fvsd_sectiongrouping@OData.Community.Display.V1.FormattedValue"] = "Foundations",
                    ["fvsd_studentsection_teachersection"] = new[] { new { fvsd_studentsectionid = Guid.NewGuid() } } } } },
                "fvsd_studentsections" => new { value = Students.Select((id, index) => new { fvsd_studentsectionid = Guid.NewGuid(), fvsd_student = new Dictionary<string, object?> {
                    ["fvsd_studentdetailid"] = id, ["fvsd_name"] = "Synthetic learner " + index, ["fvsd_grade"] = MissingGrade ? (int?)null : 2,
                    ["fvsd_grade@OData.Community.Display.V1.FormattedValue"] = MissingGrade ? null : "Grade 2" } }).ToArray() },
                "fvsd_powerschoolsectionmappings" => new { value = Array.Empty<object>() },
                "fvsd_assessmenttestingmatrixes" => new { value = MissingMatrix ? [] : new[] {
                    Matrix(Pnsa, "PNSA", null, "3", true), Matrix(Pnsa, "PNSA", School, "2", true), Matrix(Lens, "LeNS", null, "2", false) } },
                "fvsd_studentpnsaassessments" => Rows(true), "fvsd_studentlensassessments" => Rows(false),
                _ => throw new InvalidOperationException("Unexpected completion query " + path)
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(data) });
        }
        private object Rows(bool pnsa)
        {
            ResultReads++;
            object Row(Guid id, int period, string year, bool exempt = false) => new { _fvsd_student_value = id, fvsd_period = period, fvsd_schoolyear = year, fvsd_exempt = exempt };
            return new { value = pnsa ? new[] { Row(Students[0], 1, "2026/2027"), Row(Students[1], 1, "2026 / 2027", true),
                Row(Students[2], 1, "2025 / 2026"), Row(Students[2], 2, "2026 / 2027"), Row(Guid.NewGuid(), 1, "2026 / 2027") } : Array.Empty<object>() };
        }
        private Dictionary<string, object?> Matrix(Guid type, string name, Guid? school, string grades, bool fall) => new() {
            ["fvsd_assessmenttestingmatrixid"] = Guid.NewGuid(), ["fvsd_name"] = name, ["_fvsd_assessmenttype_value"] = type,
            ["_fvsd_schoolyear_value"] = Guid.NewGuid(), ["_fvsd_schoolspecific_value"] = school,
            ["fvsd_schoolyear"] = new { fvsd_name = "2026 / 2027" }, ["fvsd_assessmenttype"] = new { fvsd_name = name, fvsd_assessmentgroup = name,
                fvsd_curriculum = new { fvsd_curriculumid = Guid.NewGuid(), fvsd_name = name == "PNSA" ? "Mathematics" : "English Language Arts and Literature" } },
            ["fvsd_fallrequired"] = fall, ["fvsd_fallrequiredgrades"] = grades, ["fvsd_springrequired"] = true, ["fvsd_springrequiredgrades"] = "2",
        };
    }
}
