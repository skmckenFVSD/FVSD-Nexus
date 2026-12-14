namespace FVSDNexus.Api.Dataverse;

public sealed record StudentPlanBehaviourPlansResponse(Guid PlanId,
    IReadOnlyList<StudentBehaviourPlan> BehaviourPlans, string SchoolYear = "", bool CanEdit = false);

public sealed record StudentBehaviourPlanInput(DateOnly StartDate, DateOnly? EndDate,
    string? KeyUnderstandings, string? AntecedentEvents, string? WarningSigns,
    string? EncouragementOfAppropriateStrategies, string? HelpPeersLearn,
    string? AdditionalSupports, string? PlanForInvolvingParents,
    Guid? Id = null, string? ETag = null);

public sealed record StudentBehaviourPlan(Guid Id, string Name, Guid PlanId,
    string? StartDate, string? EndDate, string KeyUnderstandings, string AntecedentEvents,
    string WarningSigns, string EncouragementOfAppropriateStrategies, string HelpPeersLearn,
    string AdditionalSupports, string PlanForInvolvingParents, string? ETag,
    IReadOnlyList<StudentCrisisManagementPlan> CrisisManagementPlans);

public sealed record StudentCrisisManagementPlan(Guid Id, string Name, Guid BehaviourPlanId,
    int AddedOrder, int SortOrder, string Behaviour, string Trigger, string EffectiveStrategy,
    string EffectiveConsequences, string? ETag);

public sealed record StudentCrisisManagementPlanInput(string? Behaviour, string? Trigger,
    string? EffectiveStrategy, string? EffectiveConsequences);

public sealed record StudentCrisisManagementPlanChange(string Operation, Guid BehaviourPlanId,
    string BehaviourPlanETag, Guid? Id = null, string? ETag = null,
    StudentCrisisManagementPlanInput? Entry = null, IReadOnlyList<StudentPlanSignatureOrderItem>? Order = null);
