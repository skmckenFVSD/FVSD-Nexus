namespace FVSDNexus.Api.Dataverse;

public sealed record StudentPlanGoalProgress(decimal? MedianStage, int IncludedObjectives, int ExcludedObjectives);

internal static class StudentPlanProgress
{
    // Dataverse: 1 = Not Yet Started, 2..5 = Little, Some, Good, Completed.
    // The visual scale uses 0..4. Unstarted/unrecorded/unknown values are excluded.
    internal static StudentPlanGoalProgress Median(IEnumerable<int?> progress)
    {
        var all = progress.ToArray();
        var stages = all.Where(value => value is >= 2 and <= 5).Select(value => value!.Value - 1).Order().ToArray();
        decimal? median = stages.Length == 0 ? null : stages.Length % 2 == 1
            ? stages[stages.Length / 2]
            : (stages[stages.Length / 2 - 1] + (decimal)stages[stages.Length / 2]) / 2;
        return new(median, stages.Length, all.Length - stages.Length);
    }
}
