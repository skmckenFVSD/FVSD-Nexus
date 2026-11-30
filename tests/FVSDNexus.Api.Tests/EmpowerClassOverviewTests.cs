using System.Text.Json;
using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Tests;

public sealed class EmpowerClassOverviewTests
{
    private static StudentPlanEmpowerGoal MasterGoal() => new(
        Guid.NewGuid(), "Shared goal name", "GOAL", "Description", "Grade 3", "Number", null, 1,
        null, null, null, null, null, null, null, null, null, null, null, null);

    [Fact]
    public void Empower_omits_unassigned_divisions_and_levels_even_when_names_match()
    {
        var assigned = MasterGoal() with { Division = "Grade 2 to 5", FoundationLevel = "Level 1" };
        var otherLevel = MasterGoal() with { Division = "Grade 2 to 5", FoundationLevel = "Level 2" };
        var otherDivision = MasterGoal() with { Division = "Grade 6 to 9", FoundationLevel = "Level 1" };
        var columns = DataverseAssessmentWorkspaceClient.FilterClassOverviewGoalsToAssigned(
            [assigned, otherLevel, otherDivision], [assigned with { ProgressId = Guid.NewGuid() }]);
        var goal = Assert.Single(columns);
        Assert.Equal(assigned.GoalId, goal.GoalId);
        Assert.Equal("Grade 2 to 5", goal.Division);
        Assert.Equal("Level 1", goal.FoundationLevel);
    }

    [Fact]
    public void Mathematics_columns_join_master_goal_ids_to_saved_student_rows()
    {
        var assigned = MasterGoal();
        var unassignedWithSameName = MasterGoal();
        var foreign = MasterGoal() with { ProgressId = Guid.NewGuid() };
        var result = DataverseAssessmentWorkspaceClient.FilterClassOverviewGoalsToAssigned(
            [assigned, unassignedWithSameName], [assigned with { ProgressId = Guid.NewGuid() }, foreign]);
        Assert.Equal(assigned.GoalId, Assert.Single(result).GoalId);
    }

    [Fact]
    public void Assigned_goals_with_blank_achievement_fields_are_included()
    {
        var master = MasterGoal();
        var savedRow = master with { ProgressId = Guid.NewGuid() };
        Assert.Null(savedRow.CurrentLevelId);
        Assert.Null(savedRow.CurrentDate);
        Assert.Single(DataverseAssessmentWorkspaceClient.FilterClassOverviewGoalsToAssigned([master], [savedRow]));
    }

    [Fact]
    public void Assigned_goal_union_preserves_master_order_and_deduplicates_student_assignments()
    {
        var first = MasterGoal();
        var second = MasterGoal();
        var third = MasterGoal();
        var results = new[] { second with { ProgressId = Guid.NewGuid() }, first with { ProgressId = Guid.NewGuid() }, second with { ProgressId = Guid.NewGuid() } };
        var columns = DataverseAssessmentWorkspaceClient.FilterClassOverviewGoalsToAssigned([first, second, third], results);
        Assert.Equal([first.GoalId, second.GoalId], columns.Select(goal => goal.GoalId));
    }

    [Fact]
    public void No_saved_student_goal_rows_produces_no_mathematics_columns()
    {
        var master = MasterGoal();
        Assert.Empty(DataverseAssessmentWorkspaceClient.FilterClassOverviewGoalsToAssigned([master], []));
        Assert.Empty(DataverseAssessmentWorkspaceClient.FilterClassOverviewGoalsToAssigned([master], [master]));
    }

    [Fact]
    public void Mathematics_grid_maps_subsection_to_outer_heading_and_grade_to_inner_heading()
    {
        using var master = JsonDocument.Parse("""
            {"value":[{"fvsd_ippgoalid":"95500000-0000-0000-0000-000000000011",
              "fvsd_name":"Addition", "fvsd_alias":"ADD-3-01", "fvsd_sortorder":"01",
              "fvsd_subsection@OData.Community.Display.V1.FormattedValue":"Number",
              "fvsd_grade@OData.Community.Display.V1.FormattedValue":"Grade 3"}]}
            """);
        using var progress = JsonDocument.Parse("""{"value":[]}""");
        var goal = Assert.Single(DataverseAssessmentWorkspaceClient.ParseStudentPlanMathematicsGoals(master.RootElement, progress.RootElement));
        var gridGoal = DataverseAssessmentWorkspaceClient.NormalizeMathematicsClassGoal(goal);
        Assert.Equal("Number", gridGoal.Division);
        Assert.Equal("Grade 3", gridGoal.FoundationLevel);
        Assert.Equal(goal.GoalId, gridGoal.GoalId);
    }

    [Theory]
    [InlineData("Mathematics", "In Progress", "Met", "Not Met")]
    [InlineData("FMCS Foundations", "Developing", "Met", null)]
    [InlineData("RLNS Foundations", "Met", "Not Met", null)]
    public void Level_choices_match_canvas_section_filters(string section, string first, string second, string? third)
    {
        var query = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildIppSectionLevelsQuery(section, "Other"));
        Assert.Contains("fvsd_curriculum/fvsd_name eq 'Mathematics'", query);
        Assert.Contains($"fvsd_name eq '{first}'", query);
        Assert.Contains($"fvsd_name eq '{second}'", query);
        if (third is not null) Assert.Contains($"fvsd_name eq '{third}'", query);
        foreach (var excluded in new[] { "In Progress", "Met", "Not Met", "Developing" }.Except(new[] { first, second, third }))
            Assert.DoesNotContain($"fvsd_name eq '{excluded}'", query);
        Assert.Contains("$orderby=fvsd_sortorder asc", query);
    }

    [Fact]
    public void Default_levels_use_section_curriculum_without_restricting_rating_names()
    {
        var query = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildIppSectionLevelsQuery("Empower Reading", "English Language Arts and Literature"));
        Assert.Contains("fvsd_curriculum/fvsd_name eq 'English Language Arts and Literature'", query);
        Assert.DoesNotContain("and (fvsd_name eq", query);
    }

    [Theory]
    [InlineData("2026 / 2027", 1, true)]
    [InlineData("2026-2027", 1, true)]
    [InlineData("2025 / 2026", 1, false)]
    [InlineData("2026 / 2027", 2, false)]
    public void Grid_editability_requires_active_current_year_plan(string schoolYear, int status, bool expected)
    {
        var plan = new StudentPlanHistoryRecord(Guid.NewGuid(), "Plan", schoolYear, null, null, null, null, null, status, "Status", null);
        Assert.Equal(expected, DataverseAssessmentWorkspaceClient.CanEditClassOverviewPlan(plan, "2026 / 2027"));
        Assert.False(DataverseAssessmentWorkspaceClient.CanEditClassOverviewPlan(null, "2026 / 2027"));
    }

    [Theory]
    [InlineData("Empower Reading")]
    [InlineData("Mathematics")]
    public void Master_goals_include_all_grade_and_division_frameworks_for_selected_ipp_section(string section)
    {
        var query = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildClassOverviewGoalsQuery(section));
        Assert.Contains($"fvsd_ippsection/fvsd_name eq '{section}'", query);
        Assert.Contains("statecode eq 0", query);
        Assert.DoesNotContain("fvsd_grade eq", query);
        Assert.DoesNotContain("fvsd_div eq", query);
        Assert.DoesNotContain("fvsd_foundationlevel eq", query);
        Assert.DoesNotContain("$top", query);
        Assert.Contains("$orderby=", query);
    }

    [Fact]
    public void Unsupported_ipp_section_cannot_load_unrestricted_master_goals() =>
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BuildClassOverviewGoalsQuery("Unknown"));

    [Fact]
    public void Progress_query_follows_the_selected_ipp_section()
    {
        var id = Guid.NewGuid();
        var query = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildEmpowerClassProgressQuery([id], "Mathematics"));
        Assert.Contains($"_fvsd_studentipp_value eq {id:D}", query);
        Assert.Contains("fvsd_ippgoal/fvsd_ippsection/fvsd_name eq 'Mathematics'", query);
        Assert.DoesNotContain("Empower Reading", query);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BuildEmpowerClassProgressQuery([id], "Unknown"));
    }

    [Fact]
    public void Progress_query_is_limited_to_permitted_plans_and_empower_goals()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var query = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildEmpowerClassProgressQuery([first, second]));
        Assert.Contains($"_fvsd_studentipp_value eq {first:D}", query);
        Assert.Contains($"_fvsd_studentipp_value eq {second:D}", query);
        Assert.Contains("fvsd_ippgoal/fvsd_ippsection/fvsd_name eq 'Empower Reading'", query);
        Assert.Contains("fvsd_currentdateachieved", query);
        Assert.Contains("$orderby=modifiedon desc", query);
        Assert.DoesNotContain("$top", query);
    }

    [Fact]
    public void Empty_plan_scope_cannot_issue_an_unrestricted_progress_query() =>
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BuildEmpowerClassProgressQuery([]));

    [Fact]
    public void Master_goals_are_retained_without_any_student_progress()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        using var goals = JsonDocument.Parse(JsonSerializer.Serialize(new { value = new[] {
            new Dictionary<string, object> { ["fvsd_ippgoalid"] = first, ["fvsd_name"] = "Shared name", ["fvsd_alias"] = "first", ["fvsd_sortorder"] = 1, ["fvsd_div@OData.Community.Display.V1.FormattedValue"] = "Grade 2 to 5", ["fvsd_foundationlevel@OData.Community.Display.V1.FormattedValue"] = "Level 1" },
            new Dictionary<string, object> { ["fvsd_ippgoalid"] = second, ["fvsd_name"] = "Shared name", ["fvsd_alias"] = "second", ["fvsd_sortorder"] = 2, ["fvsd_div@OData.Community.Display.V1.FormattedValue"] = "Grade 6 to 9", ["fvsd_foundationlevel@OData.Community.Display.V1.FormattedValue"] = "Level 2" }
        }}));
        using var empty = JsonDocument.Parse("{\"value\":[]}");
        var result = DataverseAssessmentWorkspaceClient.ParseStudentPlanEmpowerGoals(goals.RootElement, empty.RootElement);
        Assert.Equal(2, result.Count);
        Assert.All(result, goal => Assert.Null(goal.CurrentLevelId));
        Assert.Contains(result, goal => goal.GoalId == first && goal.Division == "Grade 2 to 5" && goal.FoundationLevel == "Level 1");
        Assert.Contains(result, goal => goal.GoalId == second && goal.Division == "Grade 6 to 9" && goal.FoundationLevel == "Level 2");
    }
}
