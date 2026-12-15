using System.Text.Json;

namespace FVSDNexus.Api.Dataverse;

internal sealed record AssessmentHistoryDefinition(string Type, string EntitySet, string IdColumn,
    string ContextLabel, string ScoreLabel, string ScoreField, string[] FocusAreas, bool DateOrder = false);

public sealed partial class DataverseAssessmentWorkspaceClient
{
    // Display and routing rules from the supplied Power Apps assessment grid.
    // Entity sets and fields verified against published metadata, December 15.
    internal static readonly AssessmentHistoryDefinition[] HistoryDefinitions = [
        new("TOSREC", "fvsd_studenttosrecassessments", "fvsd_studenttosrecassessmentid", "Period", "Standard score", "standardScore", ["Literacy", "Foundations"]),
        new("TOSWRF", "fvsd_studenttoswrfassessments", "fvsd_studenttoswrfassessmentid", "Period", "Standard score", "standardScore", ["Literacy", "Foundations"]),
        new("TOWRE", "fvsd_studenttowreassessments", "fvsd_studenttowreassessmentid", "Period", "Standard score", "standardScore", ["Literacy", "Foundations"]),
        new("CTOPP", "fvsd_studentctoppassessments", "fvsd_studentctoppassessmentid", "Period", "Composite score", "standardScore", ["Literacy"]),
        new("LeNS", "fvsd_studentlensassessments", "fvsd_studentlensassessmentid", "Period", "Total performance", "standardScore", ["Literacy", "Foundations"]),
        new("ADLOF", "fvsd_studentadlofassessments", "fvsd_studentadlofassessmentid", "Month", "Raw score", "standardScore", ["Literacy"], true),
        new("NLM", "fvsd_studentnlmassessments", "fvsd_studentnlmassessmentid", "Form", "Standard score", "standardScore", ["Literacy"], true),
        new("CELF-P", "fvsd_studentcelpassessments", "fvsd_studentcelpassessmentid", "Period", "Standard score", "standardScore", ["Literacy"]),
        new("WRAT-5", "fvsd_studentwratassessments", "fvsd_studentwratassessmentid", "Period", "Standard score", "standardScore", ["Numeracy", "Foundations"]),
        new("PNSA", "fvsd_studentpnsaassessments", "fvsd_studentpnsaassessmentid", "Period", "Weighted score", "standardScore", ["Numeracy", "Foundations"])
    ];

    internal static AssessmentHistoryDefinition[] HistoryForFocus(string focusArea)
    {
        var focus = focusArea.Trim();
        if (string.Equals(focus, "Mathematics", StringComparison.OrdinalIgnoreCase)) focus = "Numeracy";
        if (!new[] { "Literacy", "Numeracy", "Foundations" }.Contains(focus, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("Choose Literacy, Numeracy or Foundations for assessment history.");
        return HistoryDefinitions.Where(definition => definition.FocusAreas.Contains(focus, StringComparer.OrdinalIgnoreCase)).ToArray();
    }

    public async Task<StudentAssessmentHistoryResponse> GetAssessmentHistoryAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, string focusArea, CancellationToken cancellationToken = default)
    {
        var definitions = HistoryForFocus(focusArea);
        var students = await GetStudentsAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, cancellationToken);
        if (!students.Any(student => student.Id == studentId))
            throw new AssessmentWorkspaceAccessException("The selected student is outside the signed-in user's teacher-section scope.");
        var groups = await Task.WhenAll(definitions.Select(async definition => {
            using var document = await GetAllJsonAsync(BuildAssessmentHistoryQuery(definition, studentId), cancellationToken);
            return new AssessmentHistoryGroup(definition.Type, definition.ContextLabel, definition.ScoreLabel,
                definition.ScoreField, ParseAssessmentHistory(document.RootElement, definition));
        }));
        return new(groups);
    }

    internal static string BuildAssessmentHistoryQuery(AssessmentHistoryDefinition definition, Guid studentId)
    {
        var specific = definition.Type == "TOSREC" ? ",fvsd_totalcorrect,fvsd_totalerror" : definition.ContextLabel == "Form" ? ",fvsd_form" : "";
        return definition.EntitySet + "?$select=" + definition.IdColumn + ",fvsd_name,fvsd_schoolyear,fvsd_period,fvsd_assessmentdate," +
            "fvsd_gradeatassessment,fvsd_chronologicalage,fvsd_curriculum,fvsd_schoolatassessment,fvsd_courseno,fvsd_coursename," +
            "fvsd_teacheratassessment,fvsd_sectionno,fvsd_rawscore,fvsd_standardscore,fvsd_percentilerank,fvsd_exempt,fvsd_exemptreason" + specific +
            "&$filter=" + Uri.EscapeDataString($"statecode eq 0 and _fvsd_student_value eq {studentId:D}") +
            "&$expand=fvsd_descriptiveterm($select=fvsd_name,fvsd_fillhexcode,fvsd_fonthexcode)" +
            "&$orderby=fvsd_schoolyear desc,fvsd_assessmentdate desc";
    }

    internal static IReadOnlyList<AssessmentHistoryRecord> ParseAssessmentHistory(JsonElement root, AssessmentHistoryDefinition definition)
    {
        var records = new List<AssessmentHistoryRecord>();
        foreach (var row in root.GetProperty("value").EnumerateArray())
        {
            var id = ReadGuid(row, definition.IdColumn);
            if (id is null) continue;
            var period = ReadFormattedString(row, "fvsd_period") ?? GetPeriodLabel(ReadInteger(row, "fvsd_period"));
            var term = row.TryGetProperty("fvsd_descriptiveterm", out var value) && value.ValueKind == JsonValueKind.Object ? value : default;
            var exempt = ReadBoolean(row, "fvsd_exempt") ?? false;
            records.Add(new(id.Value, definition.Type, ReadString(row, "fvsd_name") ?? definition.Type,
                ReadString(row, "fvsd_schoolyear") ?? "School year not recorded", period ?? "Period not recorded", GetPeriodSortOrder(period),
                ReadDateTimeOffset(row, "fvsd_assessmentdate"), ReadFormattedString(row, "fvsd_gradeatassessment"),
                ReadString(row, "fvsd_chronologicalage"), ReadString(row, "fvsd_curriculum"), ReadString(row, "fvsd_schoolatassessment"),
                ReadString(row, "fvsd_courseno"), ReadString(row, "fvsd_coursename"), ReadString(row, "fvsd_teacheratassessment"), ReadString(row, "fvsd_sectionno"),
                ReadInteger(row, "fvsd_totalcorrect"), ReadInteger(row, "fvsd_totalerror"), ReadInteger(row, "fvsd_rawscore"), ReadInteger(row, "fvsd_standardscore"),
                ReadString(row, "fvsd_percentilerank"), exempt ? "Exempt" : term.ValueKind == JsonValueKind.Object ? ReadString(term, "fvsd_name") ?? "Unassigned" : "Unassigned",
                exempt ? "#ffffff" : term.ValueKind == JsonValueKind.Object ? NormalizeHexColour(ReadString(term, "fvsd_fillhexcode")) : null,
                exempt ? "#071940" : term.ValueKind == JsonValueKind.Object ? NormalizeHexColour(ReadString(term, "fvsd_fonthexcode")) : null,
                exempt, ReadString(row, "fvsd_exemptreason"), ReadString(row, "@odata.etag"), ReadFormattedString(row, "fvsd_form")));
        }
        var years = records.OrderByDescending(record => GetSchoolYearStart(record.SchoolYear));
        return definition.DateOrder ? years.ThenBy(record => record.AssessmentDate).ThenBy(record => record.Id).ToArray()
            : years.ThenByDescending(record => record.PeriodSortOrder).ThenByDescending(record => record.AssessmentDate).ThenBy(record => record.Id).ToArray();
    }
}
