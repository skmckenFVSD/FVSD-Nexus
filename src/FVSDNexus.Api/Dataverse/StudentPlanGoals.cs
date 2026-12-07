namespace FVSDNexus.Api.Dataverse;

public sealed record StudentPlanGoal(Guid Id, string Name, int AddedOrder, int SortOrder,
    string Description, string Responsibilities, string? GoalDate, string? ETag,
    IReadOnlyList<StudentPlanObjective> Objectives);
public sealed record StudentPlanObjective(Guid Id, string Name, int AddedOrder, int SortOrder,
    string Description, string LearningStrategies, IReadOnlyList<int> AssessmentProcedures,
    int? Progress, string? LastAssessmentDate, string? ETag);
public sealed record StudentPlanGoalsResponse(Guid PlanId, string PlanETag,
    IReadOnlyList<StudentPlanGoal> Goals, IReadOnlyList<StudentPlanSignatureChoiceOption> ProgressOptions,
    IReadOnlyList<StudentPlanSignatureChoiceOption> AssessmentOptions, bool ObjectiveOrderingAvailable);
public sealed record StudentPlanGoalInput(string Description, string? Responsibilities, DateOnly? GoalDate);
public sealed record StudentPlanObjectiveInput(string Description, string? LearningStrategies,
    IReadOnlyList<int>? AssessmentProcedures, int? Progress, DateOnly? LastAssessmentDate);
public sealed record StudentPlanGoalsChange(string Operation, string PlanETag, Guid? GoalId = null,
    Guid? ObjectiveId = null, string? ETag = null, StudentPlanGoalInput? Goal = null,
    StudentPlanObjectiveInput? Objective = null, IReadOnlyList<StudentPlanSignatureOrderItem>? Order = null);

internal static class StudentPlanGoalRules
{
    internal static string GoalName(string planName, int addedOrder) => Name($"{planName}|G{addedOrder:00}");
    // Goal names already contain the annual plan name; do not duplicate that prefix.
    internal static string ObjectiveName(string goalName, int addedOrder) => Name($"{goalName}|O{addedOrder:00}");
    private static string Name(string value) => value.Length <= 300 ? value
        : throw new ArgumentException("The generated record name exceeds 300 characters.");
    internal static string Text(string? value, string label, bool required = false)
    {
        var text = value?.Trim() ?? "";
        if (required && text.Length == 0) throw new ArgumentException($"{label} is required.");
        if (text.Length > 2000) throw new ArgumentException($"{label} cannot exceed 2,000 characters.");
        return text;
    }
    internal static void Version(string? requested, string? current)
    {
        if (string.IsNullOrWhiteSpace(requested) || requested != current)
            throw new AssessmentWorkspaceConflictException("Goals or objectives changed. Reload this section before saving again.");
    }
    internal static void Order(IReadOnlyList<StudentPlanSignatureOrderItem>? requested, IEnumerable<(Guid Id, string? ETag)> current)
    {
        var rows = current.ToDictionary(row => row.Id, row => row.ETag);
        if (requested is null || requested.Count != rows.Count || requested.Select(row => row.Id).Distinct().Count() != rows.Count
            || requested.Any(row => !rows.ContainsKey(row.Id)))
            throw new ArgumentException("The new order must contain every record exactly once.");
        foreach (var row in requested) Version(row.ETag, rows[row.Id]);
    }
}
