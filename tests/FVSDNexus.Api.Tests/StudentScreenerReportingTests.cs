using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace FVSDNexus.Api.Tests;

public sealed class StudentScreenerReportingTests
{
    private static ScreenerReportRequest Valid() => new(Guid.NewGuid(), "Literacy", Guid.NewGuid(), null, "2026 / 2027", [1, 2, 3], null, ["TOSREC"], [Guid.NewGuid()]);

    [Fact]
    public async Task Broad_or_invalid_requests_are_rejected_before_any_data_lookup()
    {
        var handler = new NoQueries();
        var client = new DataverseAssessmentWorkspaceClient(new HttpClient(handler),
            DispatchProxy.Create<ITokenAcquisition, PlanComposerPreferencesTests.TokenProxy>(), Options.Create(new DataverseOptions()),
            NullLogger<DataverseAssessmentWorkspaceClient>.Instance);
        var valid = Valid();
        var invalid = new[] { valid with { TeacherSectionId = Guid.Empty }, valid with { SchoolId = Guid.Empty },
            valid with { StudentId = Guid.Empty }, valid with { SchoolYear = "2025 / 2027" }, valid with { SectionGroup = "" },
            valid with { Periods = [] }, valid with { Periods = [4] }, valid with { Grades = [] }, valid with { Grades = [15] },
            valid with { AssessmentGroups = ["PNSA"] }, valid with { AssessmentGroups = [] }, valid with { AssessmentTypeIds = [] } };
        var access = new DataverseAccessContext(true, Guid.NewGuid(), null, "report@example.invalid", null, "Executive", "Executive", false, true, false, null, null);
        foreach (var request in invalid)
            await Assert.ThrowsAsync<ArgumentException>(() => client.PrepareScreenerReportAsync(access, null, false, request));
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("2026 / 2027", true)] [InlineData("2025/2026", true)] [InlineData("2026 / 2028", false)]
    [InlineData("all", false)] [InlineData("2026 / 2027' or true", false)] [InlineData(null, false)]
    public void School_year_must_be_one_consecutive_year_pair(string? year, bool valid) =>
        Assert.Equal(valid, DataverseAssessmentWorkspaceClient.ValidReportYear(year));

    [Fact]
    public void Reference_options_include_every_type_in_only_the_five_allowed_groups()
    {
        var rows = new[] { Type("TOSREC", "TOSREC", 1), Type("TOSWRF", "TOSWRF", 2), Type("TOWRE", "TOWRE RW", 4),
            Type("CTOPP", "Phonological Awareness (PA)", 21), Type("CTOPP", "Phonological Memory (PM)", 22),
            Type("WRAT-5", "WRAT-5", 6), Type("PNSA", "PNSA", 7), Type("Connectivity", "Connectivity", 38) };
        using var types = JsonSerializer.SerializeToDocument(new { value = rows });
        using var years = JsonSerializer.SerializeToDocument(new { value = new[] { new { fvsd_name = "2025 / 2026" }, new { fvsd_name = "2026 / 2027" }, new { fvsd_name = "Not a year" } } });
        var result = DataverseAssessmentWorkspaceClient.ParseScreenerReportOptions(types.RootElement, years.RootElement);
        Assert.Equal(["2026 / 2027", "2025 / 2026"], result.SchoolYears);
        Assert.Equal(6, result.AssessmentTypes.Count);
        Assert.Equal(2, result.AssessmentTypes.Count(type => type.Group == "CTOPP"));
        Assert.Contains(result.AssessmentTypes, type => type.Name == "TOWRE RW" && type.ReportTitle == "Report TOWRE RW");
        Assert.DoesNotContain(result.AssessmentTypes, type => type.Group is "PNSA" or "Connectivity");
    }

    [Fact]
    public void Result_query_is_bounded_to_roster_ids_current_year_periods_and_selected_fields()
    {
        var request = Valid() with { Periods = [1] };
        var student = Guid.NewGuid();
        var type = new ScreenerReportAssessment(Guid.NewGuid(), "TOWRE RW", "TOWRE", "Real words", "Literacy", 4);
        var query = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildReportResultQuery("TOWRE", [student], request, [type]));
        Assert.Contains($"_fvsd_student_value eq {student:D}", query);
        Assert.Contains("fvsd_schoolyear eq '2026 / 2027'", query); Assert.Contains("fvsd_period eq 1", query);
        Assert.DoesNotContain("fvsd_period eq 2", query); Assert.DoesNotContain("fvsd_period eq 3", query);
        Assert.Contains("fvsd_rwstandardscore", query); Assert.DoesNotContain("fvsd_nwstandardscore", query);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BuildReportResultQuery("TOWRE", [], request, [type]));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BuildReportResultQuery("TOWRE", Enumerable.Range(0, 41).Select(_ => Guid.NewGuid()).ToArray(), request, [type]));
    }

    [Fact]
    public async Task Results_match_the_authorized_roster_and_selected_period_with_zero_scores_preserved()
    {
        var handler = new ResultHandler(); var client = Client(handler);
        var request = Valid() with { SchoolId = handler.School, TeacherSectionId = handler.Section, AssessmentTypeIds = [handler.Type], Periods = [1] };
        var result = await client.GetScreenerReportResultsAsync(Access(), null, false, request);
        var student = Assert.Single(result.Students);
        Assert.Equal(handler.Student, student.Id); Assert.Equal("Grade 2", student.Grade); Assert.Equal(2, student.GradeValue);
        Assert.Equal(1, student.ResultCount); Assert.Equal(1, handler.ResultQueries);
        Assert.Empty(result.UnavailableTypes);
    }

    [Fact]
    public async Task Student_outside_section_cannot_trigger_result_reads()
    {
        var handler = new ResultHandler();
        var request = Valid() with { SchoolId = handler.School, TeacherSectionId = handler.Section, StudentId = Guid.NewGuid(), AssessmentTypeIds = [handler.Type] };
        await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => Client(handler).GetScreenerReportResultsAsync(Access(), null, false, request));
        Assert.Equal(0, handler.ResultQueries);
    }

    [Fact]
    public async Task Report_options_are_authenticated_and_never_request_student_results()
    {
        var api = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, OptionsProxy>();
        var proxy = (OptionsProxy)(object)api;
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services => {
            services.AddSingleton<IDataverseAccessContextClient, AccessClient>(); services.AddSingleton(api);
        }));
        using var client = factory.CreateClient();
        var denied = await client.GetAsync("/api/class-assignments/report-options");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode); Assert.Equal(0, proxy.Calls);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/class-assignments/report-options");
        request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Equal(1, proxy.Calls);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var broad = new HttpRequestMessage(HttpMethod.Post, "/api/class-assignments/report-card/results") { Content = JsonContent.Create(Valid() with { TeacherSectionId = Guid.Empty }) };
        broad.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(broad)).StatusCode);
        using var old = new HttpRequestMessage(HttpMethod.Post, "/api/class-assignments/report-card/results") { Content = JsonContent.Create(Valid() with { SchoolYear = "2000 / 2001" }) };
        old.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(old)).StatusCode);
        Assert.True(proxy.Calls == 1, "Invalid scope and prior-year requests stop before invoking any report reader.");
    }

    private static object Type(string group, string name, int sort) => new { fvsd_assessmenttypedetailid = Guid.NewGuid(), fvsd_name = name,
        fvsd_assessmentgroup = group, fvsd_reporttitle = "Report " + name, fvsd_sortorder = sort.ToString(), fvsd_curriculum = new { fvsd_name = "Example curriculum" } };
    private static DataverseAssessmentWorkspaceClient Client(HttpMessageHandler handler) => new(new HttpClient(handler),
        DispatchProxy.Create<ITokenAcquisition, PlanComposerPreferencesTests.TokenProxy>(), Options.Create(new DataverseOptions()), NullLogger<DataverseAssessmentWorkspaceClient>.Instance);
    private static DataverseAccessContext Access() => new(true, Guid.NewGuid(), null, "report@example.invalid", null, "Executive", "Executive", false, true, false, null, null);
    private sealed class ResultHandler : HttpMessageHandler
    {
        internal readonly Guid School = Guid.NewGuid(), Section = Guid.NewGuid(), Student = Guid.NewGuid(), OtherStudent = Guid.NewGuid(), Type = Guid.NewGuid();
        internal int ResultQueries;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            var path = request.RequestUri!.AbsolutePath.Split('/').Last();
            object data = path switch {
                "businessunits" => new { value = new[] { new { businessunitid = School, name = "Example school" } } },
                "fvsd_teachersections" => new { value = new[] { new Dictionary<string, object?> {
                    ["fvsd_teachersectionid"] = Section, ["_fvsd_school_value"] = School, ["_fvsd_teacher_value"] = Guid.NewGuid(),
                    ["fvsd_courseno"] = "ELA", ["fvsd_sectiongrouping@OData.Community.Display.V1.FormattedValue"] = "Literacy",
                    ["fvsd_studentsection_teachersection"] = new[] { new { fvsd_studentsectionid = Guid.NewGuid() } } } } },
                "fvsd_studentsections" => new { value = new[] { new { fvsd_studentsectionid = Guid.NewGuid(), fvsd_student = new Dictionary<string, object?> {
                    ["fvsd_studentdetailid"] = Student, ["fvsd_name"] = "Synthetic pupil", ["fvsd_grade"] = 2,
                    ["fvsd_grade@OData.Community.Display.V1.FormattedValue"] = "Grade 2" } } } },
                "fvsd_powerschoolsectionmappings" => new { value = Array.Empty<object>() },
                "fvsd_assessmenttypedetails" => new { value = new[] { new { fvsd_assessmenttypedetailid = Type, fvsd_name = "TOSREC", fvsd_assessmentgroup = "TOSREC" } } },
                "fvsd_schoolyears" => new { value = new[] { new { fvsd_name = "2026 / 2027" } } },
                "fvsd_studenttosrecassessments" => Rows(),
                _ => throw new InvalidOperationException("Unexpected report data query: " + path)
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(data) });
        }
        private object Rows()
        {
            ResultQueries++;
            object Row(Guid id, string year, int period) => new { _fvsd_student_value = id, fvsd_schoolyear = year, fvsd_period = period, fvsd_standardscore = 0 };
            return new { value = new[] { Row(Student, "2026 / 2027", 1), Row(Student, "2025 / 2026", 1), Row(Student, "2026 / 2027", 2), Row(OtherStudent, "2026 / 2027", 1) } };
        }
    }
    private sealed class NoQueries : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        { Calls++; throw new InvalidOperationException("Invalid report requests must not query any data."); }
    }
    public class OptionsProxy : DispatchProxy
    {
        public int Calls;
        protected override object? Invoke(MethodInfo? method, object?[]? arguments)
        {
            Assert.Equal(nameof(IDataverseAssessmentWorkspaceClient.GetScreenerReportOptionsAsync), method?.Name); Calls++;
            return Task.FromResult(new ScreenerReportOptions(["2026 / 2027"], []));
        }
    }
    private sealed class AccessClient : IDataverseAccessContextClient
    {
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DataverseAccessContext(true, Guid.NewGuid(), null, email, entraObjectId, "Executive", "Executive", false, true, false, null, null));
    }
}
