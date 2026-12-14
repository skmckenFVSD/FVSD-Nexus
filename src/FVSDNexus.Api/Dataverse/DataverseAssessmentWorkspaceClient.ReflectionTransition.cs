using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace FVSDNexus.Api.Dataverse;

public sealed partial class DataverseAssessmentWorkspaceClient
{
    private const string ReflectionTable = "fvsd_studentippreflectionandtransitions";
    private const string ReflectionId = "fvsd_studentippreflectionandtransitionid";

    internal static string ReflectionTransitionQuery(Guid planId) => ReflectionTable + "?$select=" +
        ReflectionId + ",fvsd_name,_fvsd_studentipp_value,statecode,fvsd_areasofsuccess," +
        "fvsd_strategiesthatworkedwell,fvsd_goalsandobjectivesrequiringongoingsupport,fvsd_behaviourissues," +
        "fvsd_behaviourstrategiesattemptedandeffective,fvsd_recommendations,fvsd_transitionplan&" +
        $"$filter=_fvsd_studentipp_value eq {planId:D}&$orderby=createdon asc,{ReflectionId} asc&$top=5000";

    public async Task<StudentPlanReflectionTransitionResponse> GetStudentPlanReflectionTransitionAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper, Guid teacherSectionId,
        Guid studentId, Guid planId, string currentSchoolYear, CancellationToken cancellationToken = default)
    {
        var subject = await GetPlanSubjectAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId, cancellationToken);
        var year = await GetPlanSchoolYearAsync(subject.StudentId, planId, cancellationToken);
        return await LoadReflectionTransitionAsync(planId, year, currentSchoolYear, cancellationToken);
    }

    private async Task<StudentPlanReflectionTransitionResponse> LoadReflectionTransitionAsync(Guid planId,
        string year, string currentSchoolYear, CancellationToken cancellationToken)
    {
        using var data = await GetAllJsonAsync(ReflectionTransitionQuery(planId), cancellationToken);
        return new(planId, year, string.Equals(year, currentSchoolYear, StringComparison.Ordinal),
            ParseReflectionTransition(planId, data.RootElement));
    }

    public async Task<StudentPlanReflectionTransitionResponse> SaveStudentPlanReflectionTransitionAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper, Guid teacherSectionId,
        Guid studentId, Guid planId, string currentSchoolYear, StudentReflectionTransitionInput command,
        CancellationToken cancellationToken = default)
    {
        var subject = await GetPlanSubjectAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId, cancellationToken);
        using var plan = await GetJsonAsync(BuildStudentPlanValidationQuery(subject.StudentId, planId), cancellationToken);
        var rows = plan.RootElement.GetProperty("value");
        if (rows.GetArrayLength() != 1) throw new AssessmentWorkspaceAccessException("The selected IPP is not available for this student.");
        var year = ReadString(rows[0], "fvsd_schoolyear") ?? "";
        EnsureCurrentPlan(year, currentSchoolYear);
        var current = await LoadReflectionTransitionAsync(planId, year, currentSchoolYear, cancellationToken);
        var write = ReflectionTransitionWrite(ReadString(rows[0], "fvsd_name") ?? "", current, command);
        try { await SendJsonAsync(write.Method, write.RelativeUri, write.Payload, write.ETag, cancellationToken); }
        catch (HttpRequestException exception) when (command.Id is null &&
            exception.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict)
        {
            var refreshed = await LoadReflectionTransitionAsync(planId, year, currentSchoolYear, cancellationToken);
            if (refreshed.Records.Count > 0)
                throw new AssessmentWorkspaceConflictException("A Reflection and Transition Plan already exists for this IPP. Refresh this section.");
            throw;
        }
        return await LoadReflectionTransitionAsync(planId, year, currentSchoolYear, cancellationToken);
    }

    // A stable primary key makes simultaneous app creates collide instead of creating duplicates.
    // POST is deliberate: an existing record must never be overwritten by a create retry.
    internal static Guid ReflectionTransitionRecordId(Guid planId) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"FVSD-Nexus|reflection-transition|{planId:D}"))[..16]);

    internal static SignatureWrite ReflectionTransitionWrite(string planName, StudentPlanReflectionTransitionResponse current,
        StudentReflectionTransitionInput input)
    {
        if (!current.CanEdit) throw new AssessmentWorkspaceAccessException("Previous school-year plans are read-only.");
        var payload = ReflectionTransitionPayload(planName, input);
        if (input.Id is {} id)
        {
            var record = current.Records.FirstOrDefault(row => row.Id == id && row.PlanId == current.PlanId)
                ?? throw new AssessmentWorkspaceAccessException("The Reflection and Transition Plan does not belong to this IPP.");
            if (!record.IsActive) throw new AssessmentWorkspaceAccessException("Inactive Reflection and Transition Plans are read-only.");
            if (string.IsNullOrWhiteSpace(input.ETag) || input.ETag != record.ETag
                || !input.ETag.StartsWith("W/\"", StringComparison.Ordinal) || !input.ETag.EndsWith('"')
                || input.ETag.IndexOfAny(['\r', '\n']) >= 0)
                throw new AssessmentWorkspaceConflictException("The Reflection and Transition Plan changed. Reload before saving again.");
            return new(HttpMethod.Patch, $"{ReflectionTable}({id:D})", payload, input.ETag);
        }
        if (current.Records.Count != 0)
            throw new AssessmentWorkspaceConflictException("A Reflection and Transition Plan already exists for this IPP. Refresh this section.");
        payload[ReflectionId] = ReflectionTransitionRecordId(current.PlanId);
        payload["fvsd_studentipp@odata.bind"] = $"/fvsd_studentipps({current.PlanId:D})";
        return new(HttpMethod.Post, ReflectionTable, payload, null);
    }

    internal static Dictionary<string, object?> ReflectionTransitionPayload(string planName, StudentReflectionTransitionInput input)
    {
        if (string.IsNullOrWhiteSpace(planName)) throw new ArgumentException("The Student IPP must have a name before saving Reflection and Transition.");
        var name = $"{planName}|RT";
        if (name.Length > 300) throw new ArgumentException("The generated Reflection and Transition name exceeds 300 characters.");
        string Text(string? value, string label)
        {
            if (value?.Length > 10000) throw new ArgumentException($"{label} cannot exceed 10,000 characters, including formatting.");
            return value ?? "";
        }
        return new()
        {
            ["fvsd_name"] = name,
            ["fvsd_areasofsuccess"] = Text(input.AreasOfSuccess, "Areas of success"),
            ["fvsd_strategiesthatworkedwell"] = Text(input.StrategiesThatWorkedWell, "Strategies that worked well"),
            ["fvsd_goalsandobjectivesrequiringongoingsupport"] = Text(input.GoalsAndObjectivesRequiringOngoingSupport, "Goals and objectives requiring ongoing support"),
            ["fvsd_behaviourissues"] = Text(input.BehaviourIssues, "Behaviour issues"),
            ["fvsd_behaviourstrategiesattemptedandeffective"] = Text(input.BehaviourStrategiesAttemptedAndEffective, "Behaviour strategies attempted and effective"),
            ["fvsd_recommendations"] = Text(input.Recommendations, "Recommendations"),
            ["fvsd_transitionplan"] = Text(input.TransitionPlan, "Transition plan")
        };
    }

    internal static IReadOnlyList<StudentReflectionTransition> ParseReflectionTransition(Guid planId, JsonElement data) =>
        data.GetProperty("value").EnumerateArray()
            .Where(row => ReadGuid(row, "_fvsd_studentipp_value") == planId && ReadGuid(row, ReflectionId) is not null)
            .Select(row => new StudentReflectionTransition(ReadGuid(row, ReflectionId)!.Value, planId,
                ReadString(row, "fvsd_name") ?? "", ReadInteger(row, "statecode") == 0,
                ReadString(row, "fvsd_areasofsuccess") ?? "", ReadString(row, "fvsd_strategiesthatworkedwell") ?? "",
                ReadString(row, "fvsd_goalsandobjectivesrequiringongoingsupport") ?? "", ReadString(row, "fvsd_behaviourissues") ?? "",
                ReadString(row, "fvsd_behaviourstrategiesattemptedandeffective") ?? "", ReadString(row, "fvsd_recommendations") ?? "",
                ReadString(row, "fvsd_transitionplan") ?? "", ReadString(row, "@odata.etag"))).ToArray();
}
