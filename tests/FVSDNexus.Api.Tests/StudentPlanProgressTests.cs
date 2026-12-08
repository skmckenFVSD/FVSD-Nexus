using System.Text.Json;
using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanProgressTests
{
    [Fact]
    public void Median_excludes_not_started_unrecorded_and_unknown_values()
    {
        var result = StudentPlanProgress.Median([1, null, 0, 99, 2, 3, 5]);
        Assert.Equal(2m, result.MedianStage);
        Assert.Equal(3, result.IncludedObjectives);
        Assert.Equal(4, result.ExcludedObjectives);
    }
    [Fact]
    public void Each_objective_has_equal_weight_and_median_is_not_the_mean()
    {
        Assert.Equal(1m, StudentPlanProgress.Median([2, 2, 5]).MedianStage);
        Assert.Equal(3m, StudentPlanProgress.Median([5, 4, 2]).MedianStage);
    }
    [Fact]
    public void Even_counts_keep_the_midpoint_between_the_two_central_stages()
    {
        Assert.Equal(2.5m, StudentPlanProgress.Median([2, 5]).MedianStage);
        Assert.Equal(1.5m, StudentPlanProgress.Median([5, 2, 2, 3]).MedianStage);
        Assert.Equal(3m, StudentPlanProgress.Median([4, 4]).MedianStage);
    }
    [Fact]
    public void No_eligible_objectives_is_unassessed_instead_of_zero_or_completed()
    {
        Assert.Null(StudentPlanProgress.Median([]).MedianStage);
        var result = StudentPlanProgress.Median([1, null]);
        Assert.Null(result.MedianStage);
        Assert.Equal(0, result.IncludedObjectives);
        Assert.Equal(2, result.ExcludedObjectives);
    }
    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    [InlineData(5, 4)]
    public void Dataverse_choices_map_to_the_five_stage_visual_scale(int progress, int stage) =>
        Assert.Equal((decimal)stage, StudentPlanProgress.Median([progress]).MedianStage);

    [Fact]
    public void Goal_response_rollup_tracks_objectives_without_a_stored_goal_progress_field()
    {
        StudentPlanObjective Objective(int? value) => new(Guid.NewGuid(), "Objective", 1, 1, "", "", [], value, null, null);
        var goal = new StudentPlanGoal(Guid.NewGuid(), "Goal", 1, 1, "", "", null, null, [Objective(2), Objective(5), Objective(1)]);
        Assert.Equal(2.5m, goal.ProgressRollup.MedianStage);
        Assert.Equal(2, goal.ProgressRollup.IncludedObjectives);
        Assert.Equal(4m, (goal with { Objectives = [Objective(5)] }).ProgressRollup.MedianStage);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(goal));
        Assert.Equal(2.5m, json.RootElement.GetProperty("ProgressRollup").GetProperty("MedianStage").GetDecimal());
    }
}
