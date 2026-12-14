using System.Reflection;
using System.Net.Http.Json;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanBehaviourPlanTests
{
    [Fact]
    public void Hierarchy_keeps_only_active_plans_and_their_own_ordered_crisis_items()
    {
        var plan = Guid.NewGuid(); var parent = Guid.NewGuid(); var other = Guid.NewGuid();
        var first = Guid.NewGuid(); var second = Guid.NewGuid();
        using var parents = JsonDocument.Parse($$"""
            {"value":[
              {"fvsd_studentbehaviourplanid":"{{parent}}","_fvsd_studentipp_value":"{{plan}}","statecode":0,
               "fvsd_name":"Behaviour plan","fvsd_keyunderstandings":"Line one\nLine two",
               "fvsd_startdate":"2026-09-01T00:00:00Z","@odata.etag":"W/\"123\""},
              {"fvsd_studentbehaviourplanid":"{{other}}","_fvsd_studentipp_value":"{{plan}}","statecode":1},
              {"fvsd_studentbehaviourplanid":"{{Guid.NewGuid()}}","_fvsd_studentipp_value":"{{Guid.NewGuid()}}","statecode":0}
            ]}
            """);
        using var children = JsonDocument.Parse($$"""
            {"value":[
              {"fvsd_studentcrisismanagementplanid":"{{second}}","_fvsd_studentbehaviourplan_value":"{{parent}}",
               "statecode":0,"fvsd_addedorder":1,"fvsd_sortorder":2},
              {"fvsd_studentcrisismanagementplanid":"{{first}}","_fvsd_studentbehaviourplan_value":"{{parent}}",
               "statecode":0,"fvsd_addedorder":4,"fvsd_sortorder":1,"fvsd_behavior":"Observed behaviour",
               "fvsd_trigger":"Trigger","fvsd_effectivestrategy":"Strategy","fvsd_effectiveconsequences":"Response",
               "@odata.etag":"W/\"456\""},
              {"fvsd_studentcrisismanagementplanid":"{{Guid.NewGuid()}}","_fvsd_studentbehaviourplan_value":"{{parent}}","statecode":1},
              {"fvsd_studentcrisismanagementplanid":"{{Guid.NewGuid()}}","_fvsd_studentbehaviourplan_value":"{{other}}","statecode":0}
            ]}
            """);
        var result = Assert.Single(DataverseAssessmentWorkspaceClient.ParseBehaviourPlans(plan, parents.RootElement, children.RootElement));
        Assert.Equal(plan, result.PlanId);
        Assert.Equal("Line one\nLine two", result.KeyUnderstandings);
        Assert.Equal("2026-09-01", result.StartDate);
        Assert.Null(result.EndDate);
        Assert.Equal("", result.WarningSigns);
        Assert.Equal("W/\"123\"", result.ETag);
        Assert.Equal(new[] { first, second }, result.CrisisManagementPlans.Select(row => row.Id));
        var crisis = result.CrisisManagementPlans[0];
        Assert.Equal(4, crisis.AddedOrder);
        Assert.Equal("Observed behaviour", crisis.Behaviour);
        Assert.Equal("Trigger", crisis.Trigger);
        Assert.Equal("Strategy", crisis.EffectiveStrategy);
        Assert.Equal("Response", crisis.EffectiveConsequences);
        Assert.Equal("W/\"456\"", crisis.ETag);
    }

    [Fact]
    public void Queries_filter_both_levels_to_the_selected_ipp_in_dataverse()
    {
        var id = Guid.NewGuid();
        Assert.Contains($"_fvsd_studentipp_value eq {id:D}", DataverseAssessmentWorkspaceClient.BehaviourPlansQuery(id));
        var query = DataverseAssessmentWorkspaceClient.CrisisManagementPlansQuery(id);
        Assert.Contains($"fvsd_studentbehaviourplan/_fvsd_studentipp_value eq {id:D}", query);
        Assert.Contains("fvsd_studentbehaviourplan/statecode eq 0", query);
        Assert.Contains("$orderby=fvsd_sortorder asc,fvsd_addedorder asc", query);
        Assert.Contains("fvsd_behavior", query); // The published column uses the US spelling.
    }

    [Fact]
    public void Names_follow_the_ipp_name_and_start_date_on_every_save()
    {
        var input = new StudentBehaviourPlanInput(new(2026, 12, 14), null,
            "<p><strong>Strengths</strong></p>", null, null, null, null, null, null);
        var first = DataverseAssessmentWorkspaceClient.BehaviourPlanPayload("2026|Student|IPP", input);
        Assert.Equal("2026|Student|IPP|BP|12142026", first["fvsd_name"]);
        Assert.Equal("<p><strong>Strengths</strong></p>", first["fvsd_keyunderstandings"]);
        Assert.Null(first["fvsd_enddate"]);
        var edit = DataverseAssessmentWorkspaceClient.BehaviourPlanPayload("2026|Student|IPP",
            input with { StartDate = new(2027, 1, 5), Id = Guid.NewGuid() });
        Assert.Equal("2026|Student|IPP|BP|01052027", edit["fvsd_name"]);
        Assert.DoesNotContain("fvsd_studentipp@odata.bind", edit.Keys);
        Assert.DoesNotContain("fvsd_studentbehaviourplanid", edit.Keys);
        Assert.Equal(10, edit.Count); // Dates, generated name and the seven editable content fields only.
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BehaviourPlanName("IPP", DateOnly.MinValue));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BehaviourPlanName(new string('a', 300), new(2026, 12, 14)));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BehaviourPlanPayload("IPP", input with { EndDate = new(2026, 12, 13) }));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BehaviourPlanPayload("IPP", input with { WarningSigns = new string('a', 10001) }));
    }

    [Theory]
    [InlineData(2026, 12, 14, "2026-12-14")]
    [InlineData(2027, 6, 5, "2027-06-05")]
    public void Both_date_only_columns_preserve_the_calendar_date_in_winter_and_summer(int year, int month, int day, string stored)
    {
        var end = new DateOnly(year, month, day);
        var payload = DataverseAssessmentWorkspaceClient.BehaviourPlanPayload("IPP",
            new(end, end, null, null, null, null, null, null, null));
        Assert.Equal(stored, payload["fvsd_startdate"]);
        Assert.Equal(stored, payload["fvsd_enddate"]);
        Assert.Equal(stored, DataverseAssessmentWorkspaceClient.BehaviourPlanDate(stored));
        Assert.Equal(stored, DataverseAssessmentWorkspaceClient.BehaviourPlanDate(stored + "T00:00:00Z"));
        Assert.Equal($"IPP|BP|{end:MMddyyyy}", payload["fvsd_name"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid")]
    public void Blank_or_invalid_dates_remain_unrecorded(string? value) =>
        Assert.Null(DataverseAssessmentWorkspaceClient.BehaviourPlanDate(value));

    [Theory]
    [InlineData(false, true, false, false, 401, 0)]
    [InlineData(true, false, false, false, 403, 0)]
    [InlineData(true, true, true, false, 403, 1)]
    [InlineData(true, true, false, true, 409, 1)]
    [InlineData(true, true, false, false, 200, 1)]
    public async Task Save_endpoint_enforces_authentication_scope_and_conflict_responses(
        bool authenticated, bool enabled, bool denied, bool conflict, int status, int calls)
    {
        var assessments = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, BehaviourProxy>();
        var proxy = (BehaviourProxy)(object)assessments;
        proxy.Saving = true; proxy.Denied = denied; proxy.Conflict = conflict;
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory()
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDataverseAccessContextClient>(new AccessContext(enabled));
                services.AddSingleton(assessments);
            }));
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"/api/class-assignments/teacher-sections/{Guid.NewGuid()}/students/{Guid.NewGuid()}/plans/{Guid.NewGuid()}/behaviour-plans/changes")
        { Content = JsonContent.Create(new StudentBehaviourPlanInput(new(2026, 12, 14), null, "Text", null, null, null, null, null, null)) };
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
        var assessments = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, BehaviourProxy>();
        var proxy = (BehaviourProxy)(object)assessments;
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
            $"/api/class-assignments/teacher-sections/{Guid.NewGuid()}/students/{Guid.NewGuid()}/plans/{planId}/behaviour-plans");
        if (authenticated) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        using var response = await client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(calls, proxy.Calls);
        if (status == 200)
        {
            Assert.True(response.Headers.CacheControl?.NoStore);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(planId, body.RootElement.GetProperty("planId").GetGuid());
            Assert.Equal(0, body.RootElement.GetProperty("behaviourPlans").GetArrayLength());
        }
    }

    public class BehaviourProxy : DispatchProxy
    {
        public bool Denied;
        public bool Conflict;
        public bool Saving;
        public int Calls;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Saving ? nameof(IDataverseAssessmentWorkspaceClient.SaveStudentPlanBehaviourPlanAsync)
                : nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanBehaviourPlansAsync), method?.Name);
            Calls++;
            if (Denied) throw new AssessmentWorkspaceAccessException("Outside selected student scope");
            if (Conflict) throw new AssessmentWorkspaceConflictException("The record changed");
            return Task.FromResult(new StudentPlanBehaviourPlansResponse((Guid)args![5]!, []));
        }
    }

    private sealed class AccessContext(bool enabled) : IDataverseAccessContextClient
    {
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId,
            CancellationToken cancellationToken = default) => Task.FromResult(new DataverseAccessContext(
                true, Guid.NewGuid(), null, email, entraObjectId, "Teacher", "Teacher", false, enabled, false, null, null));
    }
}
