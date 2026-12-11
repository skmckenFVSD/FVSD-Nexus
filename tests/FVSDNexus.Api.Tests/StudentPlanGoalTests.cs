using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanGoalTests
{
    [Fact]
    public void Titles_use_the_new_logical_columns_and_preserve_legacy_updates()
    {
        var goal = DataverseAssessmentWorkspaceClient.GoalPayload(new("Goal statement", null, null, Title: "  Literacy  "), 150);
        Assert.Equal("Literacy", goal["fvsd_goaltitle"]);
        Assert.DoesNotContain("fvsd_name", goal.Keys);
        Assert.DoesNotContain("fvsd_goaltitle", DataverseAssessmentWorkspaceClient.GoalPayload(new("Goal statement", null, null)).Keys);
        Assert.Equal("", DataverseAssessmentWorkspaceClient.GoalPayload(new("Goal statement", null, null, Title: ""))["fvsd_goaltitle"]);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.GoalPayload(new("Goal", null, null, Title: "Long title"), 5));
        var response = new StudentPlanGoalsResponse(Guid.NewGuid(), "version", [], [], [], true, ObjectiveTitleMaxLength: 120);
        var objective = DataverseAssessmentWorkspaceClient.ObjectivePayload(new("Objective statement", null, [], null, null, Title: " Read words "), response);
        Assert.Equal("Read words", objective["fvsd_objectivetitle"]);
        Assert.DoesNotContain("fvsd_objectivetitel", objective.Keys);
        Assert.DoesNotContain("fvsd_name", objective.Keys);
        Assert.DoesNotContain("fvsd_objectivetitle", DataverseAssessmentWorkspaceClient.ObjectivePayload(new("Objective", null, [], null, null), response).Keys);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ObjectivePayload(new("Objective", null, [], null, null, Title: new string('a', 121)), response));
    }

    [Fact]
    public void Reads_return_titles_without_changing_internal_names_or_order()
    {
        var goalId = Guid.NewGuid();
        using var goals = JsonDocument.Parse($$"""{"value":[{"fvsd_studentippgoalid":"{{goalId}}","fvsd_name":"INTERNAL|G03","fvsd_goaltitle":"Literacy","fvsd_goaladdedorder":3}]}""");
        using var children = JsonDocument.Parse($$"""{"value":[{"fvsd_studentippobjectiveid":"{{Guid.NewGuid()}}","_fvsd_studentippgoal_value":"{{goalId}}","fvsd_name":"INTERNAL|G03|O02","fvsd_objectivetitle":"Read words","fvsd_objectiveaddedorder":2}]}""");
        var goal = Assert.Single(DataverseAssessmentWorkspaceClient.ParseGoals(goals.RootElement, children.RootElement));
        Assert.Equal("Literacy", goal.Title);
        Assert.Equal("INTERNAL|G03", goal.Name);
        var objective = Assert.Single(goal.Objectives);
        Assert.Equal("Read words", objective.Title);
        Assert.Equal("INTERNAL|G03|O02", objective.Name);
        Assert.Contains("fvsd_goaltitle", DataverseAssessmentWorkspaceClient.GoalQuery(Guid.NewGuid()));
        Assert.Contains("fvsd_objectivetitle", DataverseAssessmentWorkspaceClient.ObjectiveQuery(Guid.NewGuid(), true));
    }
    [Fact]
    public void Names_use_immutable_added_order_and_one_plan_prefix()
    {
        Assert.Equal("2026|Student|IPP|G01", StudentPlanGoalRules.GoalName("2026|Student|IPP", 1));
        Assert.Equal("2026|Student|IPP|G01|O12", StudentPlanGoalRules.ObjectiveName("2026|Student|IPP|G01", 12));
        Assert.Throws<ArgumentException>(() => StudentPlanGoalRules.GoalName(new string('a', 300), 1));
    }

    [Fact]
    public void Inactive_rows_preserve_added_order_after_removing_the_highest_goal()
    {
        using var rows = JsonDocument.Parse("""{"value":[{"fvsd_goaladdedorder":1,"statecode":0},{"fvsd_goaladdedorder":4,"statecode":1}]}""");
        Assert.Equal(5, DataverseAssessmentWorkspaceClient.NextGoalOrder(rows.RootElement, "fvsd_goaladdedorder"));
    }

    [Fact]
    public void Order_requires_a_complete_unique_set_and_matching_versions()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        (Guid, string?)[] current = [(a, "one"), (b, "two")];
        StudentPlanGoalRules.Order([new(b, "two"), new(a, "one")], current);
        Assert.Throws<ArgumentException>(() => StudentPlanGoalRules.Order([new(a, "one")], current));
        Assert.Throws<ArgumentException>(() => StudentPlanGoalRules.Order([new(a, "one"), new(a, "one")], current));
        Assert.Throws<ArgumentException>(() => StudentPlanGoalRules.Order([new(a, "one"), new(Guid.NewGuid(), "two")], current));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanGoalRules.Order([new(a, "old"), new(b, "two")], current));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanGoalRules.Version(null, "one"));
    }

    [Fact]
    public void Goal_updates_touch_content_only_and_enforce_actual_column_limits()
    {
        var payload = DataverseAssessmentWorkspaceClient.GoalPayload(new(" Read independently ", " Practise at home ", new(2027, 6, 5)));
        Assert.Equal("Read independently", payload["fvsd_longtermgoal"]);
        Assert.Equal("2027-06-05", payload["fvsd_goaldate"]);
        Assert.DoesNotContain("fvsd_name", payload.Keys);
        Assert.DoesNotContain("fvsd_goaladdedorder", payload.Keys);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.GoalPayload(new(" ", null, null)));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.GoalPayload(new(new string('a', 2001), null, null)));
    }

    [Fact]
    public void Section_changes_validate_scope_and_leave_outcomes_and_legacy_updates_untouched()
    {
        var id = Guid.NewGuid(); var previous = Guid.NewGuid();
        StudentPlanGoalSectionOption[] options = [new(id, "Empower Reading")];
        var payload = DataverseAssessmentWorkspaceClient.GoalPayload(new("Read", null, null));
        DataverseAssessmentWorkspaceClient.ApplyGoalSection(payload, new("Read", null, null, id, true), options, null);
        Assert.Equal($"/fvsd_ippsections({id:D})", payload["fvsd_section@odata.bind"]);
        Assert.DoesNotContain("fvsd_learningoutcomes", payload.Keys);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ApplyGoalSection(payload, new("Read", null, null, Guid.NewGuid(), true), options, null));
        DataverseAssessmentWorkspaceClient.ApplyGoalSection(payload, new("Read", null, null, previous, true), options, previous);
        Assert.Equal($"/fvsd_ippsections({previous:D})", payload["fvsd_section@odata.bind"]);
        DataverseAssessmentWorkspaceClient.ApplyGoalSection(payload, new("Read", null, null, null, true), options, previous);
        Assert.Null(payload["fvsd_section@odata.bind"]);
        var legacy = DataverseAssessmentWorkspaceClient.GoalPayload(new("Read", null, null));
        DataverseAssessmentWorkspaceClient.ApplyGoalSection(legacy, new("Read", null, null), options, previous);
        Assert.DoesNotContain("fvsd_section@odata.bind", legacy.Keys);
    }

    [Fact]
    public void Goal_reads_preserve_pipe_separated_outcome_ids_as_plain_text()
    {
        var section = Guid.NewGuid(); var one = Guid.NewGuid(); var two = Guid.NewGuid();
        var outcomes = $"{one:D}|{two:D}";
        using var goals = JsonDocument.Parse($$"""{"value":[{"fvsd_studentippgoalid":"{{Guid.NewGuid()}}","_fvsd_section_value":"{{section}}","_fvsd_section_value@OData.Community.Display.V1.FormattedValue":"Empower Reading","fvsd_learningoutcomes":"{{outcomes}}"}]}""");
        using var children = JsonDocument.Parse("""{"value":[]}""");
        var result = Assert.Single(DataverseAssessmentWorkspaceClient.ParseGoals(goals.RootElement, children.RootElement));
        Assert.Equal(section, result.SectionId);
        Assert.Equal("Empower Reading", result.SectionName);
        Assert.Equal(outcomes, result.LearningOutcomes);
        Assert.Contains("fvsd_learningoutcomes", DataverseAssessmentWorkspaceClient.GoalQuery(Guid.NewGuid()));
    }

    [Fact]
    public void Objective_choices_use_governed_values_and_multiselect_storage()
    {
        var current = new StudentPlanGoalsResponse(Guid.NewGuid(), "version", [], [new(1, "Not started")], [new(2, "Rubric"), new(3, "Observation")], true);
        var payload = DataverseAssessmentWorkspaceClient.ObjectivePayload(new("Read a paragraph", "Model first", [3, 2, 3], 1, new(2026, 12, 7)), current);
        Assert.Equal("2,3", payload["fvsd_assessmentprocedures"]);
        Assert.Equal("2026-12-07", payload["fvsd_lastassessmentdate"]);
        Assert.DoesNotContain("fvsd_name", payload.Keys);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ObjectivePayload(new("Read", null, [999], 1, null), current));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ObjectivePayload(new("Read", null, [], 999, null), current));
        Assert.Null(DataverseAssessmentWorkspaceClient.ObjectivePayload(new("Read", null, [], null, null), current)["fvsd_assessmentprocedures"]);
    }

    [Fact]
    public void Query_scopes_children_through_their_goal_to_the_authorized_plan_and_retains_identity_tombstones()
    {
        var planId = Guid.NewGuid();
        Assert.Contains($"_fvsd_studentipp_value eq {planId:D}", DataverseAssessmentWorkspaceClient.GoalQuery(planId));
        Assert.Contains($"fvsd_studentippgoal/_fvsd_studentipp_value eq {planId:D}", DataverseAssessmentWorkspaceClient.ObjectiveQuery(planId, true));
        Assert.DoesNotContain("statecode eq 0", DataverseAssessmentWorkspaceClient.GoalQuery(planId));
        Assert.DoesNotContain("fvsd_objectiveaddedorder", DataverseAssessmentWorkspaceClient.ObjectiveQuery(planId, false));
    }

    [Fact]
    public void Rendered_hierarchy_filters_removed_rows_without_renumbering_stable_names()
    {
        var goal = Guid.NewGuid(); var removed = Guid.NewGuid(); var child = Guid.NewGuid();
        using var goals = JsonDocument.Parse($$"""{"value":[{"fvsd_studentippgoalid":"{{removed}}","statecode":1,"fvsd_goaladdedorder":1},{"fvsd_studentippgoalid":"{{goal}}","fvsd_name":"IPP|G03","fvsd_goaladdedorder":3,"fvsd_goalsortorder":1,"statecode":0}]}""");
        using var objectives = JsonDocument.Parse($$"""{"value":[{"fvsd_studentippobjectiveid":"{{child}}","_fvsd_studentippgoal_value":"{{goal}}","fvsd_name":"IPP|G03|O02","fvsd_objectiveaddedorder":2,"fvsd_objectivesortorder":1,"fvsd_assessmentprocedures":"1, 3","statecode":0},{"_fvsd_studentippgoal_value":"{{goal}}","statecode":1}]}""");
        var result = Assert.Single(DataverseAssessmentWorkspaceClient.ParseGoals(goals.RootElement, objectives.RootElement));
        Assert.Equal(3, result.AddedOrder);
        var objective = Assert.Single(result.Objectives);
        Assert.Equal("IPP|G03|O02", objective.Name);
        Assert.Equal([1, 3], objective.AssessmentProcedures);
    }

    [Theory]
    [InlineData(false, false, false, 401)]
    [InlineData(true, true, false, 403)]
    [InlineData(true, false, true, 409)]
    [InlineData(true, false, false, 200)]
    public async Task Changes_require_authentication_scope_and_concurrency(bool authenticated, bool denied, bool conflict, int expected)
    {
        var assessments = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, GoalsProxy>();
        var proxy = (GoalsProxy)(object)assessments; proxy.Denied = denied; proxy.Conflict = conflict;
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        { services.AddSingleton<IDataverseAccessContextClient, AccessContext>(); services.AddSingleton(assessments); }));
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/class-assignments/teacher-sections/{Guid.NewGuid()}/students/{Guid.NewGuid()}/plans/{Guid.NewGuid()}/goals/changes")
        { Content = JsonContent.Create(new StudentPlanGoalsChange("create-goal", "version", Goal: new("Read", null, null))) };
        if (authenticated) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        using var response = await client.SendAsync(request);
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal(authenticated ? 1 : 0, proxy.Calls);
        if (expected == 200) Assert.True(response.Headers.CacheControl?.NoStore);
    }
    public class GoalsProxy : DispatchProxy
    {
        public bool Denied; public bool Conflict; public int Calls;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IDataverseAssessmentWorkspaceClient.ChangeStudentPlanGoalsAsync), method?.Name); Calls++;
            Assert.Equal("version", Assert.IsType<StudentPlanGoalsChange>(args![7]).PlanETag);
            if (Denied) throw new AssessmentWorkspaceAccessException("Out of scope");
            if (Conflict) throw new AssessmentWorkspaceConflictException("Plan changed");
            return Task.FromResult(new StudentPlanGoalsResponse((Guid)args[5]!, "next", [], [], [], true));
        }
    }
    private sealed class AccessContext : IDataverseAccessContextClient
    {
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DataverseAccessContext(true, Guid.NewGuid(), null, email, entraObjectId, "Teacher", "Teacher", false, true, false, null, null));
    }
}
