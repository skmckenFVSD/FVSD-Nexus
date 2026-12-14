using System.Text.Json;

namespace FVSDNexus.Api.Dataverse;

public sealed partial class DataverseAssessmentWorkspaceClient
{
    private const string ExternalTeamTable = "fvsd_studentippexternalteammembers";
    private const string ExternalTeamUserExpand = "fvsd_externaluser($select=fvsd_userroleid,fvsd_name,fvsd_powerappssignin;" +
        "$expand=fvsd_systemuser($select=fullname,domainname,internalemailaddress))";
    internal static string ExternalTeamMembersQuery(Guid planId) => ExternalTeamTable + "?$select=" +
        "fvsd_studentippexternalteammemberid,fvsd_name,_fvsd_studentipp_value,_fvsd_externaluser_value," +
        "fvsd_fullname,fvsd_emailaddress,fvsd_externaluserrole,statecode&" +
        $"$filter=statecode eq 0 and _fvsd_studentipp_value eq {planId:D}&$expand={ExternalTeamUserExpand}&$top=5000";
    internal static string ExternalTeamUsersQuery() => "fvsd_userroles?$select=fvsd_userroleid,fvsd_name,fvsd_powerappssignin," +
        "fvsd_externalteammember,statecode&$filter=statecode eq 0 and fvsd_externalteammember eq true&" +
        "$expand=fvsd_systemuser($select=fullname,domainname,internalemailaddress)&$top=5000";
    internal static string ExternalTeamRolesQuery() => "EntityDefinitions(LogicalName='fvsd_studentippexternalteammember')/" +
        "Attributes(LogicalName='fvsd_externaluserrole')/Microsoft.Dynamics.CRM.PicklistAttributeMetadata?" +
        "$select=LogicalName&$expand=OptionSet($select=Options),GlobalOptionSet($select=Options)";

    public async Task<StudentPlanExternalTeamResponse> GetStudentPlanExternalTeamAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        CancellationToken cancellationToken = default)
    {
        var subject = await GetPlanSubjectAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId, cancellationToken);
        var year = await GetPlanSchoolYearAsync(subject.StudentId, planId, cancellationToken);
        return await LoadExternalTeamAsync(planId, year, currentSchoolYear, cancellationToken);
    }

    private async Task<StudentPlanExternalTeamResponse> LoadExternalTeamAsync(Guid planId, string year, string currentSchoolYear,
        CancellationToken cancellationToken)
    {
        var membersTask = GetAllJsonAsync(ExternalTeamMembersQuery(planId), cancellationToken);
        var usersTask = GetAllJsonAsync(ExternalTeamUsersQuery(), cancellationToken);
        var rolesTask = GetJsonAsync(ExternalTeamRolesQuery(), cancellationToken);
        await Task.WhenAll(membersTask, usersTask, rolesTask);
        using var members = await membersTask; using var users = await usersTask; using var roles = await rolesTask;
        return new(planId, year, string.Equals(year, currentSchoolYear, StringComparison.Ordinal),
            ParseExternalTeamMembers(planId, members.RootElement), ParseExternalTeamUsers(users.RootElement),
            ParseStudentPlanOralReadingFluencyOptions(roles.RootElement));
    }

    public async Task<StudentPlanExternalTeamResponse> ChangeStudentPlanExternalTeamAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        StudentPlanExternalTeamChange command, CancellationToken cancellationToken = default)
    {
        var subject = await GetPlanSubjectAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId, cancellationToken);
        using var plan = await GetJsonAsync(BuildStudentPlanValidationQuery(subject.StudentId, planId), cancellationToken);
        var rows = plan.RootElement.GetProperty("value");
        if (rows.GetArrayLength() != 1) throw new AssessmentWorkspaceAccessException("The selected IPP is not available for this student.");
        var year = ReadString(rows[0], "fvsd_schoolyear") ?? "";
        EnsureCurrentPlan(year, currentSchoolYear);
        var current = await LoadExternalTeamAsync(planId, year, currentSchoolYear, cancellationToken);
        var writes = ExternalTeamWrites(ReadString(rows[0], "fvsd_name") ?? "", current, command);
        await SendSignatureChangeSetAsync(writes, cancellationToken);
        return await LoadExternalTeamAsync(planId, year, currentSchoolYear, cancellationToken);
    }

    private static StudentPlanExternalTeamUser ReadExternalTeamUser(JsonElement row)
    {
        var upn = (ReadString(row, "fvsd_powerappssignin") ?? ReadString(row, "fvsd_systemuser", "domainname")
            ?? ReadString(row, "fvsd_name") ?? "").Trim().ToLowerInvariant();
        var name = ReadString(row, "fvsd_systemuser", "fullname") ?? ReadString(row, "fvsd_name") ?? upn;
        var email = ReadString(row, "fvsd_systemuser", "internalemailaddress") ?? upn;
        return new(ReadGuid(row, "fvsd_userroleid") ?? Guid.Empty, name, upn, email.Trim().ToLowerInvariant());
    }

    internal static IReadOnlyList<StudentPlanExternalTeamUser> ParseExternalTeamUsers(JsonElement root) => root.GetProperty("value")
        .EnumerateArray().Where(row => ReadInteger(row, "statecode") is null or 0 && ReadBoolean(row, "fvsd_externalteammember") == true)
        .Select(ReadExternalTeamUser).Where(user => user.Id != Guid.Empty)
        .OrderBy(user => user.FullName, StringComparer.OrdinalIgnoreCase).ThenBy(user => user.UserPrincipalName).ToArray();

    internal static IReadOnlyList<StudentPlanExternalTeamMember> ParseExternalTeamMembers(Guid planId, JsonElement root) => root.GetProperty("value")
        .EnumerateArray().Where(row => ReadGuid(row, "_fvsd_studentipp_value") == planId && ReadInteger(row, "statecode") is null or 0)
        .Select(row => {
            var userId = ReadGuid(row, "_fvsd_externaluser_value");
            var user = userId is not null && row.TryGetProperty("fvsd_externaluser", out var expanded) && expanded.ValueKind == JsonValueKind.Object
                ? ReadExternalTeamUser(expanded) : null;
            return new StudentPlanExternalTeamMember(ReadGuid(row, "fvsd_studentippexternalteammemberid") ?? Guid.Empty,
                planId, ReadString(row, "fvsd_name") ?? "", userId,
                user?.FullName ?? ReadString(row, "fvsd_fullname") ?? "Unavailable external user",
                user?.EmailAddress ?? ReadString(row, "fvsd_emailaddress") ?? "",
                user?.UserPrincipalName ?? ReadString(row, "fvsd_emailaddress")?.Trim().ToLowerInvariant() ?? "",
                ReadInteger(row, "fvsd_externaluserrole"), ReadFormattedString(row, "fvsd_externaluserrole") ?? "Role not recorded",
                ReadString(row, "@odata.etag"));
        }).Where(member => member.Id != Guid.Empty).OrderBy(member => member.FullName, StringComparer.OrdinalIgnoreCase).ToArray();

    internal static Dictionary<string, object?> ExternalTeamPayload(string planName, StudentPlanExternalTeamInput? input,
        IReadOnlyList<StudentPlanExternalTeamUser> users, IReadOnlyList<StudentPlanOralReadingFluencyOption> roles,
        StudentPlanExternalTeamMember? existing = null)
    {
        if (input is null) throw new ArgumentException("External team member details are required.");
        if (string.IsNullOrWhiteSpace(planName)) throw new ArgumentException("The Student IPP must have a name before adding team members.");
        if (input.Role is null || !roles.Any(role => role.Value == input.Role)) throw new ArgumentException("Select an External User Role.");
        StudentPlanExternalTeamUser? user = null;
        if (input.ExternalUserId is {} userId)
        {
            user = users.FirstOrDefault(candidate => candidate.Id == userId);
            // A previously assigned user can be retained when their eligibility changes.
            if (user is null && existing?.ExternalUserId == userId)
                user = new(userId, existing.FullName, existing.UserPrincipalName, existing.EmailAddress);
            if (user is null) throw new ArgumentException("Select a User Role marked External Team Member = Yes, or enter Full Name and Email Address.");
        }
        var fullName = (user?.FullName ?? input.FullName ?? "").Trim();
        var email = (user?.UserPrincipalName ?? input.EmailAddress ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 300) throw new ArgumentException("Full Name is required and must be at most 300 characters.");
        if (email.Length > 300 || !ParentOrGuardianEmailRegex().IsMatch(email))
            throw new ArgumentException(user is null ? "Enter a valid Email Address." : "The selected User Role needs a valid sign-in UPN.");
        var name = $"{planName}|{email}";
        if (name.Length > 400) throw new ArgumentException("The generated team member name exceeds 400 characters.");
        return new() {
            ["fvsd_name"] = name, ["fvsd_externaluserrole"] = input.Role,
            ["fvsd_fullname"] = user is null ? fullName : null, ["fvsd_emailaddress"] = user is null ? email : null,
            ["fvsd_externaluser@odata.bind"] = user is null ? null : $"/fvsd_userroles({user.Id:D})"
        };
    }

    internal static IReadOnlyList<SignatureWrite> ExternalTeamWrites(string planName, StudentPlanExternalTeamResponse current,
        StudentPlanExternalTeamChange command)
    {
        if (!current.CanEdit) throw new AssessmentWorkspaceAccessException("Previous-year external team members are read-only.");
        var entry = command.Id is {} id ? current.Members.FirstOrDefault(member => member.Id == id && member.PlanId == current.PlanId)
            ?? throw new AssessmentWorkspaceAccessException("The team member does not belong to this IPP.") : null;
        if (command.Operation is "update" or "remove")
        {
            if (entry is null) throw new ArgumentException("Select the external team member to change.");
            if (string.IsNullOrWhiteSpace(command.ETag) || command.ETag != entry.ETag || !command.ETag.StartsWith("W/\"", StringComparison.Ordinal)
                || !command.ETag.EndsWith('"') || command.ETag.IndexOfAny(['\r', '\n']) >= 0)
                throw new AssessmentWorkspaceConflictException("The team member changed. Reload before saving again.");
            if (command.Operation == "remove") return [new(HttpMethod.Patch, $"{ExternalTeamTable}({entry.Id:D})",
                new Dictionary<string, object?> { ["statecode"] = 1, ["statuscode"] = 2 }, command.ETag)];
        }
        else if (command.Operation != "create" || command.Id is not null) throw new ArgumentException("Choose a valid external team member operation.");
        var payload = ExternalTeamPayload(planName, command.Entry, current.Users, current.Roles, entry);
        if (current.Members.Any(member => member.Id != entry?.Id && string.Equals(member.Name, (string)payload["fvsd_name"]!, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("This person is already an external team member on the IPP.");
        if (entry is not null) return [new(HttpMethod.Patch, $"{ExternalTeamTable}({entry.Id:D})", payload, command.ETag)];
        payload["fvsd_studentipp@odata.bind"] = $"/fvsd_studentipps({current.PlanId:D})";
        return [new(HttpMethod.Post, ExternalTeamTable, payload, null)];
    }
}
