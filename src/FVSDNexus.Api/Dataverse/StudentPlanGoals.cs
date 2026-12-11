namespace FVSDNexus.Api.Dataverse;

public sealed record StudentPlanGoal(Guid Id, string Name, int AddedOrder, int SortOrder,
    string Description, string Responsibilities, string? GoalDate, string? ETag,
    IReadOnlyList<StudentPlanObjective> Objectives, Guid? SectionId = null, string? SectionName = null, string? LearningOutcomes = null, IReadOnlyList<StudentPlanCurriculumItem>? AssignedLearningOutcomes = null, string? Title = null)
{
    public StudentPlanGoalProgress ProgressRollup => StudentPlanProgress.Median(Objectives.Select(objective => objective.Progress));
}
public sealed record StudentPlanObjective(Guid Id, string Name, int AddedOrder, int SortOrder,
    string Description, string LearningStrategies, IReadOnlyList<int> AssessmentProcedures,
    int? Progress, string? LastAssessmentDate, string? ETag, string? KnowledgeUnderstandingAndSkills = null, IReadOnlyList<StudentPlanCurriculumItem>? AssignedKnowledge = null, string? Title = null);
public sealed record StudentPlanGoalsResponse(Guid PlanId, string PlanETag,
    IReadOnlyList<StudentPlanGoal> Goals, IReadOnlyList<StudentPlanSignatureChoiceOption> ProgressOptions,
    IReadOnlyList<StudentPlanSignatureChoiceOption> AssessmentOptions, bool ObjectiveOrderingAvailable, IReadOnlyList<StudentPlanGoalSectionOption>? SectionOptions = null, IReadOnlyList<StudentPlanSignatureChoiceOption>? CurriculumGrades = null,
    int GoalTitleMaxLength = 100, int ObjectiveTitleMaxLength = 100);
public sealed record StudentPlanGoalSectionOption(Guid Id, string Name, Guid? CurriculumId = null, string? CurriculumName = null);
public sealed record StudentPlanGoalInput(string Description, string? Responsibilities, DateOnly? GoalDate, Guid? SectionId = null, bool UpdateSection = false, IReadOnlyList<Guid>? LearningOutcomeIds = null, string? Title = null);
public sealed record StudentPlanObjectiveInput(string Description, string? LearningStrategies,
    IReadOnlyList<int>? AssessmentProcedures, int? Progress, DateOnly? LastAssessmentDate, IReadOnlyList<Guid>? KnowledgeIds = null, string? Title = null);
public sealed record StudentPlanGoalsChange(string Operation, string PlanETag, Guid? GoalId = null,
    Guid? ObjectiveId = null, string? ETag = null, StudentPlanGoalInput? Goal = null,
    StudentPlanObjectiveInput? Objective = null, IReadOnlyList<StudentPlanSignatureOrderItem>? Order = null);

internal static class StudentPlanGoalRules
{
    internal static string Title(string value, string label, int maxLength)
    {
        var text = value.Trim().ReplaceLineEndings(" ");
        if (text.Length > maxLength) throw new ArgumentException($"{label} cannot exceed {maxLength:N0} characters.");
        return text;
    }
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
