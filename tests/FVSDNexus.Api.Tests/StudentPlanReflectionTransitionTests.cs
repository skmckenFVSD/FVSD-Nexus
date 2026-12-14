using System.Reflection;
using System.Net.Http.Json;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanReflectionTransitionTests
{
    private static StudentPlanReflectionTransitionResponse Current(Guid plan, params StudentReflectionTransition[] records) =>
        new(plan, "2026 / 2027", true, records);
    private static StudentReflectionTransition Existing(Guid plan) =>
        new(Guid.NewGuid(), plan, "IPP|RT", true, "", "", "", "", "", "", "", "W/\"1\"");

    [Fact]
    public void Create_rejects_an_existing_plan_including_inactive_and_legacy_records()
    {
        var plan = Guid.NewGuid(); var record = Existing(plan);
        Assert.Throws<AssessmentWorkspaceConflictException>(() => DataverseAssessmentWorkspaceClient.ReflectionTransitionWrite(
            "IPP", Current(plan, record), new()));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => DataverseAssessmentWorkspaceClient.ReflectionTransitionWrite(
            "IPP", Current(plan, record with { IsActive = false }), new()));
        var first = DataverseAssessmentWorkspaceClient.ReflectionTransitionWrite("IPP", Current(plan), new(AreasOfSuccess: "First"));
        var second = DataverseAssessmentWorkspaceClient.ReflectionTransitionWrite("IPP", Current(plan), new(AreasOfSuccess: "Second"));
        Assert.Equal(HttpMethod.Post, first.Method); Assert.Equal(HttpMethod.Post, second.Method);
        Assert.Equal(first.Payload["fvsd_studentippreflectionandtransitionid"], second.Payload["fvsd_studentippreflectionandtransitionid"]);
        Assert.NotEqual(DataverseAssessmentWorkspaceClient.ReflectionTransitionRecordId(plan), DataverseAssessmentWorkspaceClient.ReflectionTransitionRecordId(Guid.NewGuid()));
        Assert.Equal($"/fvsd_studentipps({plan:D})", first.Payload["fvsd_studentipp@odata.bind"]);
        Assert.Null(first.ETag);
    }

    [Fact]
    public void Edit_checks_parent_active_state_year_and_ETag_and_cannot_reassign_or_create()
    {
        var plan = Guid.NewGuid(); var record = Existing(plan);
        var current = Current(plan, record); var input = new StudentReflectionTransitionInput(Id: record.Id, ETag: record.ETag);
        var write = DataverseAssessmentWorkspaceClient.ReflectionTransitionWrite("Renamed IPP", current, input);
        Assert.Equal(HttpMethod.Patch, write.Method); Assert.Equal(record.ETag, write.ETag);
        Assert.Equal($"fvsd_studentippreflectionandtransitions({record.Id:D})", write.RelativeUri);
        Assert.Equal("Renamed IPP|RT", write.Payload["fvsd_name"]);
        Assert.DoesNotContain("fvsd_studentipp@odata.bind", write.Payload.Keys);
        Assert.DoesNotContain("fvsd_studentippreflectionandtransitionid", write.Payload.Keys);
        Assert.Throws<AssessmentWorkspaceAccessException>(() => DataverseAssessmentWorkspaceClient.ReflectionTransitionWrite("IPP", current with { CanEdit = false }, input));
        Assert.Throws<AssessmentWorkspaceAccessException>(() => DataverseAssessmentWorkspaceClient.ReflectionTransitionWrite("IPP", Current(plan, record with { IsActive = false }), input));
        Assert.Throws<AssessmentWorkspaceAccessException>(() => DataverseAssessmentWorkspaceClient.ReflectionTransitionWrite("IPP", current, input with { Id = Guid.NewGuid() }));
        Assert.Throws<AssessmentWorkspaceAccessException>(() => DataverseAssessmentWorkspaceClient.ReflectionTransitionWrite("IPP", Current(Guid.NewGuid(), record), input));
        foreach (var etag in new string?[] { null, "*", "W/\"2\"", "W/\"1\"\r\n" })
            Assert.Throws<AssessmentWorkspaceConflictException>(() => DataverseAssessmentWorkspaceClient.ReflectionTransitionWrite("IPP", current, input with { ETag = etag }));
    }

    [Fact]
    public void Payload_uses_published_columns_preserves_rich_text_and_has_no_dates_or_children()
    {
        const string html = "<p>First</p><ul><li><strong>Second</strong></li></ul>";
        var input = new StudentReflectionTransitionInput(html, "Strategies", "Ongoing support", "Issues", "Effective", "Recommendations", "Transition");
        var payload = DataverseAssessmentWorkspaceClient.ReflectionTransitionPayload("Student IPP", input);
        Assert.Equal(8, payload.Count); Assert.Equal("Student IPP|RT", payload["fvsd_name"]);
        Assert.Equal(html, payload["fvsd_areasofsuccess"]);
        Assert.Equal("Effective", payload["fvsd_behaviourstrategiesattemptedandeffective"]);
        Assert.Equal("Transition", payload["fvsd_transitionplan"]);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ReflectionTransitionPayload(" ", input));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ReflectionTransitionPayload(new string('a', 298), input));
        Assert.Equal(300, ((string)DataverseAssessmentWorkspaceClient.ReflectionTransitionPayload(new string('a', 297), input)["fvsd_name"]!).Length);
        var blank = DataverseAssessmentWorkspaceClient.ReflectionTransitionPayload("IPP", new());
        Assert.All(blank.Where(pair => pair.Key != "fvsd_name"), pair => Assert.Equal("", pair.Value));
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)]
    public void Every_rich_text_field_enforces_the_published_limit(int field)
    {
        var values = Enumerable.Repeat<string?>(null, 7).ToArray(); values[field] = new string('a', 10000);
        StudentReflectionTransitionInput Input() => new(values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
        DataverseAssessmentWorkspaceClient.ReflectionTransitionPayload("IPP", Input());
        values[field] += "a";
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ReflectionTransitionPayload("IPP", Input()));
    }

    [Fact]
    public void Reads_are_ipp_scoped_and_retain_inactive_records_to_prevent_duplicate_creation()
    {
        var plan = Guid.NewGuid(); var active = Guid.NewGuid(); var inactive = Guid.NewGuid();
        var query = DataverseAssessmentWorkspaceClient.ReflectionTransitionQuery(plan);
        Assert.Contains($"_fvsd_studentipp_value eq {plan:D}", query); Assert.DoesNotContain("statecode eq 0", query);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(new { value = new object[] {
            new Dictionary<string, object?> { ["fvsd_studentippreflectionandtransitionid"] = active, ["_fvsd_studentipp_value"] = plan, ["statecode"] = 0, ["fvsd_areasofsuccess"] = "<p>Success</p>", ["@odata.etag"] = "W/\"1\"" },
            new Dictionary<string, object?> { ["fvsd_studentippreflectionandtransitionid"] = inactive, ["_fvsd_studentipp_value"] = plan, ["statecode"] = 1 },
            new Dictionary<string, object?> { ["fvsd_studentippreflectionandtransitionid"] = Guid.NewGuid(), ["_fvsd_studentipp_value"] = Guid.NewGuid(), ["statecode"] = 0 }
        } }));
        var records = DataverseAssessmentWorkspaceClient.ParseReflectionTransition(plan, json.RootElement);
        Assert.Equal(2, records.Count); Assert.True(records[0].IsActive); Assert.False(records[1].IsActive);
        Assert.Equal("<p>Success</p>", records[0].AreasOfSuccess); Assert.Equal("W/\"1\"", records[0].ETag);
        Assert.Equal("", records[0].TransitionPlan);
    }

    [Theory]
    [InlineData(false, true, false, false, 401, 0)]
    [InlineData(true, false, false, false, 403, 0)]
    [InlineData(true, true, true, false, 403, 1)]
    [InlineData(true, true, false, true, 409, 1)]
    [InlineData(true, true, false, false, 200, 1)]
    public async Task Save_endpoint_enforces_authentication_scope_and_conflict_responses(
        bool authenticated, bool enabled, bool denied, bool conflict, int status, int calls)
    {
        var assessments = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, ReflectionProxy>();
        var proxy = (ReflectionProxy)(object)assessments;
        proxy.Saving = true; proxy.Denied = denied; proxy.Conflict = conflict;
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory()
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDataverseAccessContextClient>(new AccessContext(enabled));
                services.AddSingleton(assessments);
            }));
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"/api/class-assignments/teacher-sections/{Guid.NewGuid()}/students/{Guid.NewGuid()}/plans/{Guid.NewGuid()}/reflection-transition/changes")
        { Content = JsonContent.Create(new StudentReflectionTransitionInput(AreasOfSuccess: "Text")) };
        if (authenticated) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        using var response = await client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(calls, proxy.Calls);
        if (status == 200) Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData(false, true, false, 401, 0)]
    [InlineData(true, false, false, 403, 0)]
    [InlineData(true, true, true, 403, 1)]
    [InlineData(true, true, false, 200, 1)]
    public async Task Read_endpoint_requires_sign_in_and_existing_student_plan_scope(
        bool authenticated, bool enabled, bool denied, int status, int calls)
    {
        var assessments = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, ReflectionProxy>();
        var proxy = (ReflectionProxy)(object)assessments;
        proxy.Denied = denied;
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory()
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDataverseAccessContextClient>(new AccessContext(enabled));
                services.AddSingleton(assessments);
            }));
        using var client = factory.CreateClient();
        var planId = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"/api/class-assignments/teacher-sections/{Guid.NewGuid()}/students/{Guid.NewGuid()}/plans/{planId}/reflection-transition");
        if (authenticated) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        using var response = await client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(calls, proxy.Calls);
        if (status == 200)
        {
            Assert.True(response.Headers.CacheControl?.NoStore);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(planId, body.RootElement.GetProperty("planId").GetGuid());
            Assert.Equal(0, body.RootElement.GetProperty("records").GetArrayLength());
        }
    }

    public class ReflectionProxy : DispatchProxy
    {
        public bool Denied;
        public bool Conflict;
        public bool Saving;
        public int Calls;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Saving ? nameof(IDataverseAssessmentWorkspaceClient.SaveStudentPlanReflectionTransitionAsync)
                : nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanReflectionTransitionAsync), method?.Name);
            Calls++;
            if (Denied) throw new AssessmentWorkspaceAccessException("Outside selected student scope");
            if (Conflict) throw new AssessmentWorkspaceConflictException("The record changed");
            return Task.FromResult(new StudentPlanReflectionTransitionResponse((Guid)args![5]!, "2026 / 2027", true, []));
        }
    }

    private sealed class AccessContext(bool enabled) : IDataverseAccessContextClient
    {
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId,
            CancellationToken cancellationToken = default) => Task.FromResult(new DataverseAccessContext(
                true, Guid.NewGuid(), null, email, entraObjectId, "Teacher", "Teacher", false, enabled, false, null, null));
    }
}
