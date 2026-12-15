using System.Globalization;
using System.Text.Json;

namespace FVSDNexus.Api.Dataverse;

public sealed record AssessmentTestingPeriodRule(int Period, string Label, bool Required,
    IReadOnlyList<int> Grades, DateOnly? CompleteByDate);

public sealed record AssessmentTestingRule(Guid Id, string Name, Guid AssessmentTypeId, string AssessmentType,
    string AssessmentName, Guid CurriculumId, string Curriculum, Guid SchoolYearId, string SchoolYear,
    Guid? SchoolSpecificId, bool ResultReaderAvailable, IReadOnlyList<AssessmentTestingPeriodRule> Periods);

public sealed record AssessmentTestingMatrixResponse(Guid SchoolId, string SchoolYear,
    IReadOnlyList<AssessmentTestingRule> Rules);

public sealed partial class DataverseAssessmentWorkspaceClient
{
    public async Task<AssessmentTestingMatrixResponse> GetAssessmentTestingMatrixAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid schoolId, string schoolYear, CancellationToken cancellationToken = default)
    {
        var policy = AssessmentAccessPolicy.Create(accessContext, developmentRole, isDeveloper);
        var schools = await GetPermittedSchoolsAsync(policy, accessContext, cancellationToken);
        if (!policy.AllowsSchool(schoolId, schools))
            throw new AssessmentWorkspaceAccessException("The selected school is outside the signed-in user's assessment scope.");

        using var data = await GetAllJsonAsync(BuildAssessmentTestingMatrixQuery(schoolId, schoolYear), cancellationToken);
        return new(schoolId, schoolYear, ResolveAssessmentTestingRules(data.RootElement, schoolId, schoolYear));
    }

    internal static string BuildAssessmentTestingMatrixQuery(Guid schoolId, string schoolYear)
    {
        var filter = "statecode eq 0 and fvsd_schoolyear/statecode eq 0 and fvsd_assessmenttype/statecode eq 0"
            + $" and fvsd_schoolyear/fvsd_name eq '{EscapeODataString(schoolYear)}'"
            + $" and (_fvsd_schoolspecific_value eq null or _fvsd_schoolspecific_value eq {schoolId:D})";
        return "fvsd_assessmenttestingmatrixes?$select=fvsd_assessmenttestingmatrixid,fvsd_name,"
            + "_fvsd_assessmenttype_value,_fvsd_schoolyear_value,_fvsd_schoolspecific_value,"
            + "fvsd_fallrequired,fvsd_fallrequiredgrades,fvsd_fallcompletebydate,"
            + "fvsd_winterrequired,fvsd_winterrequiredgrades,fvsd_wintercompletebydate,"
            + "fvsd_springrequired,fvsd_springrequiredgrades,fvsd_springcompletebydate&$filter=" + Uri.EscapeDataString(filter)
            + "&$expand=fvsd_assessmenttype($select=fvsd_name,fvsd_assessmentgroup;"
            + "$expand=fvsd_curriculum($select=fvsd_curriculumid,fvsd_name)),"
            + "fvsd_schoolyear($select=fvsd_name)&$orderby=fvsd_name asc";
    }

    internal static IReadOnlyList<AssessmentTestingRule> ResolveAssessmentTestingRules(
        JsonElement root, Guid schoolId, string schoolYear)
    {
        var candidates = new List<AssessmentTestingRule>();
        foreach (var row in root.GetProperty("value").EnumerateArray())
        {
            var scopedSchool = ReadGuid(row, "_fvsd_schoolspecific_value");
            var year = ReadString(row, "fvsd_schoolyear", "fvsd_name");
            if ((scopedSchool is not null && scopedSchool != schoolId)
                || !AssessmentGovernance.SameSchoolYear(year, schoolYear)) continue;
            var id = ReadGuid(row, "fvsd_assessmenttestingmatrixid");
            var typeId = ReadGuid(row, "_fvsd_assessmenttype_value");
            var yearId = ReadGuid(row, "_fvsd_schoolyear_value");
            if (!row.TryGetProperty("fvsd_assessmenttype", out var type) || type.ValueKind != JsonValueKind.Object
                || !type.TryGetProperty("fvsd_curriculum", out var curriculum) || curriculum.ValueKind != JsonValueKind.Object
                || id is null || typeId is null || yearId is null)
                throw new AssessmentWorkspaceConflictException("A testing matrix row is missing its assessment, curriculum or school-year relationship.");
            var group = ReadString(type, "fvsd_assessmentgroup")?.Trim();
            var curriculumId = ReadGuid(curriculum, "fvsd_curriculumid");
            var curriculumName = ReadString(curriculum, "fvsd_name");
            if (string.IsNullOrWhiteSpace(group) || curriculumId is null || string.IsNullOrWhiteSpace(curriculumName))
                throw new AssessmentWorkspaceConflictException("A testing matrix assessment needs an Assessment Group and Curriculum.");
            var knownType = HistoryDefinitions.FirstOrDefault(definition => string.Equals(definition.Type, group, StringComparison.OrdinalIgnoreCase));
            candidates.Add(new(id.Value, ReadString(row, "fvsd_name") ?? "Testing matrix rule", typeId.Value,
                knownType?.Type ?? group, ReadString(type, "fvsd_name") ?? group, curriculumId.Value, curriculumName,
                yearId.Value, year!, scopedSchool, knownType is not null,
                new[] { TestingPeriod(row, "fall", 1, "Fall"), TestingPeriod(row, "winter", 2, "Winter"), TestingPeriod(row, "spring", 3, "Spring") }));
        }

        var resolved = new List<AssessmentTestingRule>();
        foreach (var group in candidates.GroupBy(rule => rule.AssessmentType, StringComparer.OrdinalIgnoreCase))
        {
            var specific = group.Where(rule => rule.SchoolSpecificId == schoolId).ToArray();
            var division = group.Where(rule => rule.SchoolSpecificId is null).ToArray();
            // Reject ambiguous configuration rather than silently picking a row.
            if (specific.Length > 1 || division.Length > 1)
                throw new AssessmentWorkspaceConflictException($"Multiple testing matrix rows apply to {group.Key} at the same school scope and school year.");
            resolved.Add(specific.SingleOrDefault() ?? division.Single());
        }
        return resolved.OrderBy(rule => rule.Curriculum, StringComparer.OrdinalIgnoreCase)
            .ThenBy(rule => rule.AssessmentType, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static AssessmentTestingPeriodRule TestingPeriod(JsonElement row, string key, int period, string label)
    {
        var required = ReadBoolean(row, $"fvsd_{key}required") ?? false;
        var grades = new HashSet<int>();
        foreach (var value in (ReadString(row, $"fvsd_{key}requiredgrades") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var grade) || grade is < 0 or > 14)
                throw new AssessmentWorkspaceConflictException($"The {label} testing matrix grades contain an unsupported Grade choice.");
            grades.Add(grade);
        }
        if (required && grades.Count == 0)
            throw new AssessmentWorkspaceConflictException($"A required {label} testing matrix rule has no selected grades.");
        var dateText = ReadString(row, $"fvsd_{key}completebydate");
        DateOnly? date = null;
        if (!string.IsNullOrWhiteSpace(dateText))
        {
            if (!DateOnly.TryParseExact(dateText.Length >= 10 ? dateText[..10] : dateText,
                "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                throw new AssessmentWorkspaceConflictException($"The {label} testing matrix deadline is invalid.");
            date = parsed;
        }
        return new(period, label, required, grades.Order().ToArray(), date);
    }
}
