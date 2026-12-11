using System.Text.Json;

namespace FVSDNexus.Api.Dataverse;

public sealed record StudentPlanStrength(Guid Id, string Description, DateTimeOffset? Date,
    bool IncludeInExport, string AddedBy, DateTimeOffset? CreatedOn, int? State, int? Status,
    string StatusLabel, string? ETag, string? AreasForImprovement = null)
{
    public bool Editable => State == 0 && Status == 1 || State == 3 && Status == 4;
}
public sealed record StudentPlanStrengthsResponse(Guid PlanId, string SchoolYear,
    bool CanEdit, IReadOnlyList<StudentPlanStrength> Strengths);
public sealed record StudentPlanStrengthCommand(string? Description, DateOnly? Date,
    bool? IncludeInExport, string? ETag = null);

public sealed partial class DataverseAssessmentWorkspaceClient
{
    public async Task<StudentPlanStrengthsResponse> GetStudentPlanStrengthsAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        CancellationToken cancellationToken = default)
    {
        var subject = await GetPlanSubjectAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, cancellationToken);
        var year = await GetPlanSchoolYearAsync(subject.StudentId, planId, cancellationToken);
        var modules = await LoadStudentPlanModulesAsync(subject, planId, cancellationToken);
        var canEdit = year == currentSchoolYear && modules.Modules.Any(module => module.Selected && module.Name == "Strengths");
        return await LoadStudentPlanStrengthsAsync(planId, year, canEdit, cancellationToken);
    }

    public async Task<StudentPlanStrengthsResponse> SaveStudentPlanStrengthAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, Guid planId, Guid? strengthId,
        string currentSchoolYear, StudentPlanStrengthCommand command,
        CancellationToken cancellationToken = default)
    {
        var subject = await GetPlanSubjectAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, cancellationToken);
        var year = await GetPlanSchoolYearAsync(subject.StudentId, planId, cancellationToken);
        EnsureCurrentPlan(year, currentSchoolYear);
        var modules = await LoadStudentPlanModulesAsync(subject, planId, cancellationToken);
        var section = modules.Modules.SingleOrDefault(module => module.Selected && module.Name == "Strengths")
            ?? throw new AssessmentWorkspaceAccessException("Strengths must be included in this annual plan before adding or updating a strength.");
        var payload = BuildStudentPlanStrengthPayload(command);
        if (strengthId is not null)
        {
            using var existing = await GetJsonAsync(BuildStudentPlanStrengthsQuery(planId, strengthId), cancellationToken);
            var record = ParseStudentPlanStrengths(existing.RootElement).SingleOrDefault()
                ?? throw new AssessmentWorkspaceAccessException("This strength is not available for the selected annual plan.");
            ValidateStudentPlanStrengthUpdate(record, command.ETag);
            // Keep the existing activity state, completion date and unrelated activity fields.
            await SendJsonAsync(HttpMethod.Patch, $"fvsd_ippactivities({strengthId:D})", payload, command.ETag, cancellationToken);
        }
        else
        {
            var navigation = await GetIppActivitySectionNavigationPropertyAsync(cancellationToken);
            payload["regardingobjectid_fvsd_studentipp@odata.bind"] = $"/fvsd_studentipps({planId:D})";
            payload[$"{navigation}@odata.bind"] = $"/fvsd_ippsections({section.Id:D})";
            payload["statecode"] = 0;
            payload["statuscode"] = 1;
            await CreateRecordAsync("fvsd_ippactivities", payload, "activityid", cancellationToken);
        }
        return await LoadStudentPlanStrengthsAsync(planId, year, true, cancellationToken);
    }

    private async Task<StudentPlanStrengthsResponse> LoadStudentPlanStrengthsAsync(Guid planId,
        string year, bool canEdit, CancellationToken cancellationToken)
    {
        using var document = await GetJsonAsync(BuildStudentPlanStrengthsQuery(planId), cancellationToken);
        return new(planId, year, canEdit, ParseStudentPlanStrengths(document.RootElement));
    }

    internal static string BuildStudentPlanStrengthsQuery(Guid planId, Guid? strengthId = null) =>
        "fvsd_ippactivities?$select=activityid,subject,description,activityadditionalparams,actualstart,fvsd_includeinexport,statecode,statuscode,createdon,_createdby_value&" +
        $"$filter={Uri.EscapeDataString($"_regardingobjectid_value eq {planId:D} and subject eq 'Strengths'" + (strengthId is not null ? $" and activityid eq {strengthId:D}" : ""))}&" +
        "$expand=createdby($select=fullname)&$orderby=actualstart asc,createdon asc,activityid asc&$top=5000";

    internal static IReadOnlyList<StudentPlanStrength> ParseStudentPlanStrengths(JsonElement root) =>
        root.GetProperty("value").EnumerateArray().Where(row => ReadGuid(row, "activityid") is not null)
            .Select(row => new StudentPlanStrength(ReadGuid(row, "activityid")!.Value,
                ReadString(row, "description") ?? "", ReadDateTimeOffset(row, "actualstart"),
                ReadBoolean(row, "fvsd_includeinexport") ?? false,
                ReadString(row, "createdby", "fullname") ?? ReadFormattedString(row, "_createdby_value") ?? "Not recorded",
                ReadDateTimeOffset(row, "createdon"), ReadInteger(row, "statecode"), ReadInteger(row, "statuscode"),
                ReadFormattedString(row, "statuscode") ?? (ReadInteger(row, "statuscode") switch { 1 => "Open", 2 => "Completed", 3 => "Canceled", 4 => "Scheduled", _ => "Not recorded" }),
                ReadString(row, "@odata.etag"), ReadString(row, "activityadditionalparams"))).ToArray();

    internal static void ValidateStudentPlanStrengthUpdate(StudentPlanStrength strength, string? eTag)
    {
        if (!strength.Editable) throw new AssessmentWorkspaceAccessException("Only Open or Scheduled strengths can be updated.");
        if (string.IsNullOrWhiteSpace(eTag) || eTag == "*" || eTag != strength.ETag)
            throw new AssessmentWorkspaceConflictException("This strength changed. Refresh the section before saving again.");
    }

    internal static Dictionary<string, object?> BuildStudentPlanStrengthPayload(StudentPlanStrengthCommand command)
    {
        var description = command.Description?.Trim() ?? "";
        if (description.Length > 4000) throw new ArgumentException("Strength comments cannot exceed 4,000 characters.");
        if (command.IncludeInExport is null) throw new ArgumentException("Choose whether to include this strength in export.");
        return new() { ["subject"] = "Strengths", ["description"] = description,
            ["actualstart"] = command.Date is { } date ? $"{date:yyyy-MM-dd}T12:00:00Z" : null,
            ["fvsd_includeinexport"] = command.IncludeInExport.Value };
    }
}
