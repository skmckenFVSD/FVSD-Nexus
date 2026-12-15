using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using FVSDNexus.Api.Dataverse;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace FVSDNexus.Api.Tests;

public sealed class AssessmentGovernanceTests
{
    [Theory]
    [InlineData("Data Administrator", 1, 1, true, true)]
    [InlineData("Data Administrator", 1, 2, true, true)]
    [InlineData("Data Analyst", 2, null, true, true)]
    [InlineData("School Administrator", 1, 1, true, true)]
    [InlineData("School Administration", 1, 2, false, true)]
    [InlineData("School Administrator", 1, null, false, true)]
    [InlineData("Teacher", 1, 1, true, false)]
    [InlineData("Teacher", 1, 2, false, false)]
    [InlineData("Teacher", 1, null, false, false)]
    [InlineData("Executive", 1, 1, false, false)]
    [InlineData("Student Support", 1, 1, false, false)]
    [InlineData("Specialist Support", 1, 1, false, false)]
    public void Current_year_role_and_period_matrix(string role, int period, int? currentPeriod, bool edit, bool delete)
    {
        var policy = Policy(role);
        Assert.Equal(edit, policy.CanEditAssessment("2026/2027", "2026 / 2027", period, currentPeriod));
        Assert.Equal(delete, policy.CanDeleteAssessment("2026/2027", "2026 / 2027"));
    }

    [Theory]
    [InlineData("Data Administrator")] [InlineData("School Administrator")] [InlineData("Teacher")] [InlineData("Executive")]
    public void Previous_future_or_missing_year_is_read_only_for_every_role(string role)
    {
        foreach (var year in new[] { "2025 / 2026", "2027 / 2028", "", null })
        {
            Assert.False(Policy(role).CanEditAssessment(year, "2026 / 2027", 1, 1));
            Assert.False(Policy(role).CanDeleteAssessment(year, "2026 / 2027"));
        }
    }

    [Theory]
    [InlineData("2026-09-01", true)] [InlineData("2026-12-31", true)] [InlineData("2027-03-31", true)]
    [InlineData("2027-06-30", true)] [InlineData("2026-03-31", false)] [InlineData("2027-09-01", false)]
    [InlineData("2027-07-01", false)] [InlineData("2026-08-31", false)]
    public void Date_must_belong_to_the_operational_school_year(string date, bool expected) =>
        Assert.Equal(expected, AssessmentGovernance.DateInSchoolYear(DateOnly.Parse(date), "2026 / 2027"));

    [Theory]
    [InlineData("Executive", "2026 / 2027", 1, 1, 1)]
    [InlineData("Student Support", "2026 / 2027", 1, 1, 1)]
    [InlineData("Specialist Support", "2026 / 2027", 1, 1, 1)]
    [InlineData("Teacher", "2026 / 2027", 1, 2, 1)]
    [InlineData("School Administrator", "2026 / 2027", 1, 2, 1)]
    [InlineData("School Administrator", "2026 / 2027", 1, 1, 2)]
    [InlineData("Teacher", "2026 / 2027", 1, 1, 2)]
    [InlineData("Data Administrator", "2025 / 2026", 1, 1, 1)]
    [InlineData("School Administrator", "2025 / 2026", 1, 1, 1)]
    public async Task Forbidden_edits_never_reach_a_Dataverse_write(string role, string recordYear, int recordPeriod, int currentPeriod, int targetPeriod)
    {
        var handler = new Handler(recordYear, recordPeriod);
        await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => Client(handler).UpdateTosrecAssessmentAsync(
            Access(role, handler.School), null, false, handler.Section, handler.Student, handler.Assessment,
            "2026 / 2027", currentPeriod, Command(targetPeriod)));
        Assert.Empty(handler.Writes);
    }

    [Theory]
    [InlineData("Data Administrator", "2025 / 2026")]
    [InlineData("School Administrator", "2025 / 2026")]
    [InlineData("Executive", "2026 / 2027")]
    [InlineData("Teacher", "2026 / 2027")]
    public async Task Forbidden_deletion_never_reaches_a_Dataverse_write(string role, string recordYear)
    {
        var handler = new Handler(recordYear, 1);
        await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => Client(handler).DeleteTosrecAssessmentAsync(
            Access(role, handler.School), null, false, handler.Section, handler.Student, handler.Assessment, "2026 / 2027", "W/\"1\""));
        Assert.Empty(handler.Writes);
    }

    [Theory]
    [InlineData("Data Administrator", 1, 2)] [InlineData("School Administrator", 2, 2)] [InlineData("Teacher", 2, 2)]
    public async Task Authorized_edits_preserve_concurrency_checks(string role, int recordPeriod, int currentPeriod)
    {
        var handler = new Handler("2026 / 2027", recordPeriod);
        await Client(handler).UpdateTosrecAssessmentAsync(Access(role, handler.School), null, false,
            handler.Section, handler.Student, handler.Assessment, "2026 / 2027", currentPeriod, Command(recordPeriod));
        Assert.Equal([HttpMethod.Patch], handler.Writes);
    }

    [Theory]
    [InlineData("Data Administrator")] [InlineData("School Administrator")]
    public async Task Administrators_can_delete_any_period_in_current_year(string role)
    {
        var handler = new Handler("2026 / 2027", 3);
        await Client(handler).DeleteTosrecAssessmentAsync(Access(role, handler.School), null, false,
            handler.Section, handler.Student, handler.Assessment, "2026 / 2027", "W/\"1\"");
        Assert.Equal([HttpMethod.Delete], handler.Writes);
    }

    [Fact]
    public async Task Edit_cannot_move_the_date_into_another_school_year()
    {
        var handler = new Handler("2026 / 2027", 1);
        await Assert.ThrowsAsync<ArgumentException>(() => Client(handler).UpdateTosrecAssessmentAsync(
            Access("Data Administrator", handler.School), null, false, handler.Section, handler.Student, handler.Assessment,
            "2026 / 2027", 1, Command(1) with { AssessmentDate = new DateOnly(2025, 10, 15) }));
        Assert.Empty(handler.Writes);
    }

    private static TosrecAssessmentCommand Command(int period) => new(
        period == 1 ? new DateOnly(2026, 10, 15) : new DateOnly(2027, 3, 31), period, true, "Synthetic exemption", null, null, "W/\"1\"");
    private static AssessmentAccessPolicy Policy(string role) => AssessmentAccessPolicy.Create(Access(role, Guid.NewGuid()), null, false);
    private static DataverseAccessContext Access(string role, Guid school) => new(true, Guid.NewGuid(), null, "test@example.invalid",
        Guid.Parse("11111111-1111-4111-8111-111111111111"), role, role, false, true, false, new(school, "Example school"), null);
    private static DataverseAssessmentWorkspaceClient Client(HttpMessageHandler handler) => new(new HttpClient(handler),
        DispatchProxy.Create<ITokenAcquisition, PlanComposerPreferencesTests.TokenProxy>(), Options.Create(new DataverseOptions()),
        NullLogger<DataverseAssessmentWorkspaceClient>.Instance);

    private sealed class Handler(string recordYear, int recordPeriod) : HttpMessageHandler
    {
        internal readonly Guid School = Guid.NewGuid(), Section = Guid.NewGuid(), Student = Guid.NewGuid(), Assessment = Guid.NewGuid();
        internal readonly List<HttpMethod> Writes = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method != HttpMethod.Get)
            {
                Writes.Add(request.Method);
                Assert.Equal("W/\"1\"", request.Headers.GetValues("If-Match").Single());
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            }
            var path = request.RequestUri!.AbsolutePath.Split('/').Last();
            object result = path switch
            {
                "businessunits" => new { value = new[] { new { businessunitid = School, name = "Example school" } } },
                "fvsd_teachersections" => new { value = new[] { new Dictionary<string, object?> {
                    ["_fvsd_school_value"] = School, ["fvsd_sectiongrouping"] = 1,
                    ["fvsd_sectiongrouping@OData.Community.Display.V1.FormattedValue"] = "Literacy",
                    ["fvsd_courseno"] = "ELA5", ["fvsd_coursename"] = "ELA5",
                    ["fvsd_teacher"] = new { fvsd_name = "Example teacher", fvsd_azureadobjectid = "11111111-1111-4111-8111-111111111111" }
                } } },
                "fvsd_studentsections" => new { value = new[] { new { fvsd_student = new Dictionary<string, object?> {
                    ["fvsd_studentdetailid"] = Student, ["fvsd_name"] = "Example student", ["fvsd_asn"] = "000000001",
                    ["fvsd_grade"] = 5, ["fvsd_grade@OData.Community.Display.V1.FormattedValue"] = "Grade 5",
                    ["fvsd_dateofbirth"] = "2016-01-15T00:00:00Z"
                } } } },
                "fvsd_studenttosrecassessments" when Uri.UnescapeDataString(request.RequestUri.Query).Contains("fvsd_name eq", StringComparison.Ordinal) => new { value = Array.Empty<object>() },
                "fvsd_studenttosrecassessments" => new { value = new[] { new { fvsd_schoolyear = recordYear, fvsd_period = recordPeriod } } },
                _ => throw new InvalidOperationException($"Unexpected synthetic request: {path}")
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(result) });
        }
    }
}
