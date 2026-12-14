namespace FVSDNexus.Api.Dataverse;

public sealed record StudentPlanReflectionTransitionResponse(Guid PlanId, string SchoolYear, bool CanEdit,
    IReadOnlyList<StudentReflectionTransition> Records);

public sealed record StudentReflectionTransition(Guid Id, Guid PlanId, string Name, bool IsActive,
    string AreasOfSuccess, string StrategiesThatWorkedWell, string GoalsAndObjectivesRequiringOngoingSupport,
    string BehaviourIssues, string BehaviourStrategiesAttemptedAndEffective, string Recommendations,
    string TransitionPlan, string? ETag);

public sealed record StudentReflectionTransitionInput(string? AreasOfSuccess = null, string? StrategiesThatWorkedWell = null,
    string? GoalsAndObjectivesRequiringOngoingSupport = null, string? BehaviourIssues = null,
    string? BehaviourStrategiesAttemptedAndEffective = null, string? Recommendations = null,
    string? TransitionPlan = null, Guid? Id = null, string? ETag = null);
