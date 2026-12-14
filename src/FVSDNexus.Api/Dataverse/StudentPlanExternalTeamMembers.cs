namespace FVSDNexus.Api.Dataverse;

public sealed record StudentPlanExternalTeamUser(Guid Id, string FullName, string UserPrincipalName, string EmailAddress);
public sealed record StudentPlanExternalTeamMember(Guid Id, Guid PlanId, string Name, Guid? ExternalUserId,
    string FullName, string EmailAddress, string UserPrincipalName, int? Role, string RoleLabel, string? ETag);
public sealed record StudentPlanExternalTeamResponse(Guid PlanId, string SchoolYear, bool CanEdit,
    IReadOnlyList<StudentPlanExternalTeamMember> Members, IReadOnlyList<StudentPlanExternalTeamUser> Users,
    IReadOnlyList<StudentPlanOralReadingFluencyOption> Roles);
public sealed record StudentPlanExternalTeamInput(Guid? ExternalUserId, string? FullName, string? EmailAddress, int? Role);
public sealed record StudentPlanExternalTeamChange(string Operation, StudentPlanExternalTeamInput? Entry = null,
    Guid? Id = null, string? ETag = null);
