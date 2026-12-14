using System.Text.Json;
using System.Globalization;

namespace FVSDNexus.Api.Dataverse;

public sealed partial class DataverseAssessmentWorkspaceClient
{
    public async Task<StudentPlanBehaviourPlansResponse> GetStudentPlanBehaviourPlansAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        CancellationToken cancellationToken = default)
    {
        var subject = await GetPlanSubjectAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, cancellationToken);
        var year = await GetPlanSchoolYearAsync(subject.StudentId, planId, cancellationToken);
        return await LoadBehaviourPlansAsync(planId, year, currentSchoolYear, cancellationToken);
    }

    private async Task<StudentPlanBehaviourPlansResponse> LoadBehaviourPlansAsync(Guid planId,
        string schoolYear, string currentSchoolYear, CancellationToken cancellationToken)
    {
        var canEdit = string.Equals(schoolYear, currentSchoolYear, StringComparison.Ordinal);
        using var parents = await GetAllJsonAsync(BehaviourPlansQuery(planId), cancellationToken);
        if (parents.RootElement.GetProperty("value").GetArrayLength() == 0)
            return new(planId, [], schoolYear, canEdit);
        using var children = await GetAllJsonAsync(CrisisManagementPlansQuery(planId), cancellationToken);
        return new(planId, ParseBehaviourPlans(planId, parents.RootElement, children.RootElement), schoolYear, canEdit);
    }

    public async Task<StudentPlanBehaviourPlansResponse> SaveStudentPlanBehaviourPlanAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        StudentBehaviourPlanInput command, CancellationToken cancellationToken = default)
    {
        var subject = await GetPlanSubjectAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, cancellationToken);
        using var planDocument = await GetJsonAsync(BuildStudentPlanValidationQuery(subject.StudentId, planId), cancellationToken);
        var rows = planDocument.RootElement.GetProperty("value");
        if (rows.GetArrayLength() != 1)
            throw new AssessmentWorkspaceAccessException("The selected IEP / IPP is not available for this student.");
        var year = ReadString(rows[0], "fvsd_schoolyear") ?? "";
        EnsureCurrentPlan(year, currentSchoolYear);
        var planName = ReadString(rows[0], "fvsd_name");
        if (string.IsNullOrWhiteSpace(planName))
            throw new ArgumentException("The Student IPP must have a name before a Behaviour Plan can be saved.");
        var payload = BehaviourPlanPayload(planName, command);
        if (command.Id is {} id)
        {
            if (string.IsNullOrWhiteSpace(command.ETag) || !command.ETag.StartsWith("W/\"", StringComparison.Ordinal)
                || !command.ETag.EndsWith('"') || command.ETag.Contains('\r') || command.ETag.Contains('\n'))
                throw new ArgumentException("Reload the Behaviour Plan before saving your changes.");
            using var current = await GetAllJsonAsync(BehaviourPlansQuery(planId), cancellationToken);
            var parent = current.RootElement.GetProperty("value").EnumerateArray()
                .FirstOrDefault(row => ReadGuid(row, "fvsd_studentbehaviourplanid") == id);
            if (parent.ValueKind == JsonValueKind.Undefined)
                throw new AssessmentWorkspaceAccessException("The selected Behaviour Plan is not available for this IPP.");
            ValidateCrisisVersion(command.ETag, ReadString(parent, "@odata.etag"));
            var writes = new List<SignatureWrite> { new(HttpMethod.Patch, $"fvsd_studentbehaviourplans({id:D})", payload, command.ETag) };
            // Keep generated child names aligned if the Behaviour Plan's start date changes.
            if (!string.Equals(ReadString(parent, "fvsd_name"), (string)payload["fvsd_name"]!, StringComparison.Ordinal))
            {
                using var children = await GetAllJsonAsync(CrisisManagementHistoryQuery(id), cancellationToken);
                foreach (var child in children.RootElement.GetProperty("value").EnumerateArray())
                {
                    var childId = ReadGuid(child, "fvsd_studentcrisismanagementplanid");
                    var added = ReadInteger(child, "fvsd_addedorder");
                    if (childId is null || added is null or < 1)
                        throw new ArgumentException("A crisis entry is missing its ID or Added Order. Correct it before changing Date Started.");
                    var childName = CrisisManagementName((string)payload["fvsd_name"]!, added.Value);
                    var childETag = ReadString(child, "@odata.etag");
                    ValidateCrisisVersion(childETag, childETag);
                    writes.Add(new(HttpMethod.Patch, $"fvsd_studentcrisismanagementplans({childId:D})",
                        new Dictionary<string, object?> { ["fvsd_name"] = childName }, childETag));
                }
            }
            await SendSignatureChangeSetAsync(writes, cancellationToken);
        }
        else
        {
            payload["fvsd_studentipp@odata.bind"] = $"/fvsd_studentipps({planId:D})";
            await SendJsonAsync(HttpMethod.Post, "fvsd_studentbehaviourplans", payload, null, cancellationToken);
        }
        return await LoadBehaviourPlansAsync(planId, year, currentSchoolYear, cancellationToken);
    }

    internal static string BehaviourPlanName(string planName, DateOnly startDate)
    {
        if (startDate == DateOnly.MinValue) throw new ArgumentException("Date Started is required.");
        var name = $"{planName}|BP|{startDate.ToString("MMddyyyy", CultureInfo.InvariantCulture)}";
        return name.Length <= 300 ? name : throw new ArgumentException("The generated Behaviour Plan name exceeds 300 characters.");
    }

    internal static string? BehaviourPlanDate(string? value)
    {
        // Dataverse can return DateOnly values with a midnight timestamp suffix.
        // Keep the stored calendar date without interpreting it as a time-zone instant.
        var calendarDate = value is { Length: >= 10 } ? value[..10] : value;
        return DateOnly.TryParseExact(calendarDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
    }

    private static string? BehaviourPlanStoredDate(DateOnly? value) =>
        value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal static Dictionary<string, object?> BehaviourPlanPayload(string planName, StudentBehaviourPlanInput input)
    {
        if (input.EndDate is {} end && end < input.StartDate)
            throw new ArgumentException("Date Finished cannot be before Date Started.");
        string Text(string? value, string label)
        {
            var content = value ?? "";
            if (content.Length > 10000) throw new ArgumentException($"{label} cannot exceed 10,000 characters, including formatting.");
            return content;
        }
        // Both published columns use DateOnly behaviour; no time-zone conversion applies.
        return new()
        {
            ["fvsd_name"] = BehaviourPlanName(planName, input.StartDate),
            ["fvsd_startdate"] = BehaviourPlanStoredDate(input.StartDate),
            ["fvsd_enddate"] = BehaviourPlanStoredDate(input.EndDate),
            ["fvsd_keyunderstandings"] = Text(input.KeyUnderstandings, "Key Understandings"),
            ["fvsd_antecedentevents"] = Text(input.AntecedentEvents, "Antecedent Events"),
            ["fvsd_warningsigns"] = Text(input.WarningSigns, "Warning Signs"),
            ["fvsd_encouragementofappropriatestrategies"] = Text(input.EncouragementOfAppropriateStrategies, "Encouragement of Appropriate Strategies"),
            ["fvsd_helppeerslearn"] = Text(input.HelpPeersLearn, "Help Peers Learn"),
            ["fvsd_additionalsupports"] = Text(input.AdditionalSupports, "Additional Supports"),
            ["fvsd_planforinvolvingparents"] = Text(input.PlanForInvolvingParents, "Plan for Involving Parents")
        };
    }

    internal static string BehaviourPlansQuery(Guid planId) =>
        "fvsd_studentbehaviourplans?$select=fvsd_studentbehaviourplanid,fvsd_name,_fvsd_studentipp_value," +
        "fvsd_startdate,fvsd_enddate,fvsd_keyunderstandings,fvsd_antecedentevents,fvsd_warningsigns," +
        "fvsd_encouragementofappropriatestrategies,fvsd_helppeerslearn,fvsd_additionalsupports," +
        "fvsd_planforinvolvingparents,statecode,createdon&" +
        $"$filter=statecode eq 0 and _fvsd_studentipp_value eq {planId:D}&" +
        "$orderby=fvsd_startdate desc,createdon desc,fvsd_studentbehaviourplanid asc&$top=5000";

    internal static string CrisisManagementPlansQuery(Guid planId) =>
        "fvsd_studentcrisismanagementplans?$select=fvsd_studentcrisismanagementplanid,fvsd_name," +
        "_fvsd_studentbehaviourplan_value,fvsd_addedorder,fvsd_sortorder,fvsd_behavior,fvsd_trigger," +
        "fvsd_effectivestrategy,fvsd_effectiveconsequences,statecode&" +
        $"$filter=statecode eq 0 and fvsd_studentbehaviourplan/statecode eq 0 and fvsd_studentbehaviourplan/_fvsd_studentipp_value eq {planId:D}&" +
        "$orderby=fvsd_sortorder asc,fvsd_addedorder asc,fvsd_studentcrisismanagementplanid asc&$top=5000";

    internal static IReadOnlyList<StudentBehaviourPlan> ParseBehaviourPlans(Guid planId,
        JsonElement parents, JsonElement children)
    {
        var childRows = children.GetProperty("value").EnumerateArray()
            .Where(row => ReadInteger(row, "statecode") == 0
                && ReadGuid(row, "fvsd_studentcrisismanagementplanid") is not null
                && ReadGuid(row, "_fvsd_studentbehaviourplan_value") is not null)
            .Select(row => new StudentCrisisManagementPlan(
                ReadGuid(row, "fvsd_studentcrisismanagementplanid")!.Value,
                ReadString(row, "fvsd_name") ?? "",
                ReadGuid(row, "_fvsd_studentbehaviourplan_value")!.Value,
                ReadInteger(row, "fvsd_addedorder") ?? 0, ReadInteger(row, "fvsd_sortorder") ?? 0,
                ReadString(row, "fvsd_behavior") ?? "", ReadString(row, "fvsd_trigger") ?? "",
                ReadString(row, "fvsd_effectivestrategy") ?? "", ReadString(row, "fvsd_effectiveconsequences") ?? "",
                ReadString(row, "@odata.etag")))
            .OrderBy(row => row.SortOrder).ThenBy(row => row.AddedOrder).ThenBy(row => row.Id)
            .ToLookup(row => row.BehaviourPlanId);
        return parents.GetProperty("value").EnumerateArray()
            .Where(row => ReadInteger(row, "statecode") == 0
                && ReadGuid(row, "_fvsd_studentipp_value") == planId
                && ReadGuid(row, "fvsd_studentbehaviourplanid") is not null)
            .Select(row => new StudentBehaviourPlan(
                ReadGuid(row, "fvsd_studentbehaviourplanid")!.Value, ReadString(row, "fvsd_name") ?? "", planId,
                BehaviourPlanDate(ReadString(row, "fvsd_startdate")), BehaviourPlanDate(ReadString(row, "fvsd_enddate")),
                ReadString(row, "fvsd_keyunderstandings") ?? "", ReadString(row, "fvsd_antecedentevents") ?? "",
                ReadString(row, "fvsd_warningsigns") ?? "", ReadString(row, "fvsd_encouragementofappropriatestrategies") ?? "",
                ReadString(row, "fvsd_helppeerslearn") ?? "", ReadString(row, "fvsd_additionalsupports") ?? "",
                ReadString(row, "fvsd_planforinvolvingparents") ?? "", ReadString(row, "@odata.etag"),
                childRows[ReadGuid(row, "fvsd_studentbehaviourplanid")!.Value].ToArray()))
            .ToArray();
    }
}
