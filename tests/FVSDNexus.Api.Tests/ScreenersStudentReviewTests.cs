using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using FVSDNexus.Api.Dataverse;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace FVSDNexus.Api.Tests;

public sealed class ScreenersStudentReviewTests
{
    private static readonly Guid School = Guid.NewGuid(), Section = Guid.NewGuid(), OtherSection = Guid.NewGuid(),
        Teacher = Guid.NewGuid(), OtherTeacher = Guid.NewGuid(), Student = Guid.NewGuid(), OtherStudent = Guid.NewGuid();

    [Fact]
    public async Task Review_context_comes_only_from_the_authorized_filtered_section_membership()
    {
        var handler = new DashboardHandler();
        var dashboard = await Client(handler).GetStudentScreenersDashboardAsync(Access(), null, false,
            School, "Literacy", "ELA5", Teacher, 1, "2026 / 2027");
        var missing = Assert.Single(dashboard.Periods[0].Missing);
        Assert.Equal(Student, missing.Id);
        Assert.NotNull(missing.TeacherSection);
        Assert.Equal(Section, missing.TeacherSection.Id);
        Assert.Equal(School, missing.TeacherSection.SchoolId);
        Assert.Equal(Teacher, missing.TeacherSection.TeacherId);
        Assert.Equal("ELA5", missing.TeacherSection.CourseNumber);
        Assert.DoesNotContain(dashboard.Periods.SelectMany(period => period.Missing), row => row.Id == OtherStudent);
        Assert.All(handler.Requests, request => Assert.Equal(HttpMethod.Get, request.Method));
    }

    [Fact]
    public async Task Foreign_school_is_denied_before_any_section_or_roster_can_be_returned()
    {
        var handler = new DashboardHandler();
        await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => Client(handler).GetStudentScreenersDashboardAsync(
            Access(), null, false, Guid.NewGuid(), "Literacy", null, null, 1, "2026 / 2027"));
        Assert.Single(handler.Requests);
        Assert.EndsWith("/businessunits", handler.Requests[0].RequestUri!.AbsolutePath, StringComparison.Ordinal);
    }

    private static DataverseAccessContext Access() => new(true, Guid.NewGuid(), null, "test@example.invalid", null,
        "Executive", "Executive", false, true, false, null, null);
    private static DataverseAssessmentWorkspaceClient Client(HttpMessageHandler handler) => new(new HttpClient(handler),
        DispatchProxy.Create<ITokenAcquisition, PlanComposerPreferencesTests.TokenProxy>(), Options.Create(new DataverseOptions()),
        NullLogger<DataverseAssessmentWorkspaceClient>.Instance);

    private sealed class DashboardHandler : HttpMessageHandler
    {
        internal List<HttpRequestMessage> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            object result = request.RequestUri!.AbsolutePath.Split('/').Last() switch
            {
                "businessunits" => new { value = new[] { new { businessunitid = School, name = "Example school" } } },
                "fvsd_teachersections" => new { value = new[] { SectionRow(Section, Teacher, "ELA5"), SectionRow(OtherSection, OtherTeacher, "ELA6") } },
                "fvsd_powerschoolsectionmappings" => new { value = Array.Empty<object>() },
                "fvsd_assessmenttestingmatrixes" => new { value = new[] { new Dictionary<string, object> {
                    ["fvsd_assessmenttestingmatrixid"] = Guid.NewGuid(), ["_fvsd_assessmenttype_value"] = Guid.NewGuid(),
                    ["_fvsd_schoolyear_value"] = Guid.NewGuid(), ["fvsd_schoolyear"] = new { fvsd_name = "2026 / 2027" },
                    ["fvsd_assessmenttype"] = new { fvsd_name = "TOSREC", fvsd_assessmentgroup = "TOSREC", fvsd_curriculum = new { fvsd_curriculumid = Guid.NewGuid(), fvsd_name = "Literacy" } },
                    ["fvsd_fallrequired"] = true, ["fvsd_fallrequiredgrades"] = "5", ["fvsd_winterrequired"] = true,
                    ["fvsd_winterrequiredgrades"] = "5", ["fvsd_springrequired"] = true, ["fvsd_springrequiredgrades"] = "5"
                } } },
                // An unrelated membership must never acquire the selected section's review context.
                "fvsd_studentsections" => new { value = new[] { StudentRow(Student, Section), StudentRow(OtherStudent, OtherSection) } },
                "fvsd_studenttosrecassessments" => new { value = Array.Empty<object>() },
                _ => throw new InvalidOperationException(request.RequestUri.AbsoluteUri)
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(result) });
        }
        private static Dictionary<string, object> SectionRow(Guid section, Guid teacher, string course) => new()
        {
            ["fvsd_teachersectionid"] = section, ["_fvsd_school_value"] = School, ["_fvsd_teacher_value"] = teacher,
            ["_fvsd_school_value@OData.Community.Display.V1.FormattedValue"] = "Example school",
            ["fvsd_courseno"] = course, ["fvsd_coursename"] = "Example course",
            ["fvsd_sectiongrouping@OData.Community.Display.V1.FormattedValue"] = "Literacy",
            ["fvsd_teacher"] = new { fvsd_name = "Example teacher" },
            ["fvsd_studentsection_teachersection"] = new[] { new { fvsd_studentsectionid = Guid.NewGuid() } }
        };
        private static Dictionary<string, object> StudentRow(Guid student, Guid section) => new()
        {
            ["fvsd_studentsectionid"] = Guid.NewGuid(), ["_fvsd_teachersection_value"] = section,
            ["fvsd_student"] = new Dictionary<string, object> { ["fvsd_studentdetailid"] = student, ["fvsd_name"] = "Example student",
                ["fvsd_grade@OData.Community.Display.V1.FormattedValue"] = "Grade 5" }
        };
    }
}
