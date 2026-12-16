using System.Text.Json.Serialization;

namespace FVSDNexus.Api.Dataverse;

public sealed record CompletionsReportAssessment(string Value, string Label, string Curriculum);
public sealed record CompletionsReportOptions(IReadOnlyList<CompletionsReportAssessment> Assessments);
public sealed record CompletionsReportRequest(Guid SchoolId, string SectionGroup, Guid TeacherSectionId, string SchoolYear,
    IReadOnlyList<int> Periods, IReadOnlyList<string>? Assessments, bool ObfuscateStudents = false);
public sealed record CompletionsReportCell(string Assessment, string Status);
public sealed record CompletionsReportRow(Guid StudentId, string Name, string? ObfuscatedName, int GradeValue, string Grade, IReadOnlyList<CompletionsReportCell> Cells);
public sealed record CompletionsReportPeriod(int Period, string Label, IReadOnlyList<CompletionsReportRow> Rows);
public sealed record CompletionsReportDataset(string SchoolYear, AssessmentTeacherSection Section, IReadOnlyList<AssessmentStudent> Students,
    IReadOnlyList<CompletionsReportAssessment> Assessments, IReadOnlyList<CompletionsReportPeriod> Periods, bool ObfuscateStudents);
public sealed record CompletionsReportResults(string SchoolYear, Guid TeacherSectionId, int StudentCount, int PeriodCount,
    IReadOnlyList<string> Assessments, string? ResultToken = null, [property: JsonIgnore] CompletionsReportDataset? Dataset = null);

public sealed partial class DataverseAssessmentWorkspaceClient
{
    internal static void ValidateCompletionsReport(CompletionsReportRequest request)
    {
        if (request.SchoolId == Guid.Empty || request.TeacherSectionId == Guid.Empty)
            throw new ArgumentException("Choose one teacher section before getting completion results.");
        if (!ValidReportYear(request.SchoolYear) || string.IsNullOrWhiteSpace(request.SectionGroup))
            throw new ArgumentException("A current school year and section group are required.");
        if (request.Periods is null || request.Periods.Count is < 1 or > 3 || request.Periods.Any(period => period is < 1 or > 3))
            throw new ArgumentException("Choose Fall, Winter or Spring for the report.");
        if (request.Assessments is not null && (request.Assessments.Count is < 1 or > 50 || request.Assessments.Any(string.IsNullOrWhiteSpace)))
            throw new ArgumentException("Choose at least one assessment, or All assessments.");
    }

    private async Task<(AssessmentTeacherSection Section, IReadOnlyList<AssessmentTestingRule> Rules)> CompletionsScopeAsync(
        DataverseAccessContext access, string? role, bool developer, Guid schoolId, string sectionGroup, Guid sectionId, string year, CancellationToken cancellationToken)
    {
        var sections = await GetTeacherSectionsAsync(access, role, developer, schoolId, sectionGroup, cancellationToken);
        var section = sections.SingleOrDefault(item => item.Id == sectionId)
            ?? throw new AssessmentWorkspaceAccessException("The selected teacher section is outside the permitted report scope.");
        var matrix = await GetAssessmentTestingMatrixAsync(access, role, developer, schoolId, year, cancellationToken);
        return (section, CompletionsRules(matrix.Rules, sectionGroup));
    }

    internal static IReadOnlyList<AssessmentTestingRule> CompletionsRules(IReadOnlyList<AssessmentTestingRule> rules, string sectionGroup)
    {
        var focus = sectionGroup.Equals("Mathematics", StringComparison.OrdinalIgnoreCase) ? "Numeracy" : sectionGroup;
        var all = focus.Equals("Foundations", StringComparison.OrdinalIgnoreCase) || focus.Equals("Homeroom", StringComparison.OrdinalIgnoreCase);
        if (!all && !focus.Equals("Literacy", StringComparison.OrdinalIgnoreCase) && !focus.Equals("Numeracy", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose Literacy, Numeracy, Foundations or Homeroom for a completions report.");
        return rules.Where(rule => rule.Periods.Any(period => period.Required && period.Grades.Count > 0))
            .Where(rule => all || HistoryDefinitions.Any(definition => definition.Type == rule.AssessmentType
            && definition.FocusAreas.Contains(focus, StringComparer.OrdinalIgnoreCase)))
            .OrderBy(rule => rule.Curriculum, StringComparer.OrdinalIgnoreCase)
            .ThenBy(rule => Array.FindIndex(HistoryDefinitions, definition => definition.Type == rule.AssessmentType))
            .ThenBy(rule => rule.AssessmentType, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public async Task<CompletionsReportOptions> GetCompletionsReportOptionsAsync(DataverseAccessContext access, string? role, bool developer,
        Guid schoolId, string sectionGroup, Guid teacherSectionId, string schoolYear, CancellationToken cancellationToken = default)
    {
        ValidateCompletionsReport(new(schoolId, sectionGroup, teacherSectionId, schoolYear, [1], null));
        var scope = await CompletionsScopeAsync(access, role, developer, schoolId, sectionGroup, teacherSectionId, schoolYear, cancellationToken);
        return new(scope.Rules.Select(rule => new CompletionsReportAssessment(rule.AssessmentType, rule.AssessmentType, rule.Curriculum)).ToArray());
    }

    internal static string BuildCompletionsReportQuery(AssessmentHistoryDefinition definition, Guid[] students, string schoolYear, IReadOnlyList<int> periods)
    {
        if (students.Length is < 1 or > 40) throw new ArgumentException("Completion reads require a bounded student batch.");
        var canonical = string.Join(" / ", schoolYear.Split('/').Select(part => part.Trim()));
        var filter = "statecode eq 0 and (" + string.Join(" or ", students.Select(id => $"_fvsd_student_value eq {id:D}")) + ")"
            + $" and (fvsd_schoolyear eq '{EscapeODataString(canonical)}' or fvsd_schoolyear eq '{EscapeODataString(canonical.Replace(" ", ""))}')"
            + " and (" + string.Join(" or ", periods.Distinct().Select(period => $"fvsd_period eq {period}")) + ")";
        return definition.EntitySet + "?$select=_fvsd_student_value,fvsd_schoolyear,fvsd_period,fvsd_exempt&$filter=" + Uri.EscapeDataString(filter);
    }

    internal static string CompletionCellStatus(AssessmentTestingRule rule, int grade, int period, bool submitted, bool exempt)
    {
        var required = rule.Periods.Any(window => window.Period == period && window.Required && window.Grades.Contains(grade));
        return !required || exempt ? "not-applicable" : submitted ? "submitted" : "not-submitted";
    }

    public async Task<CompletionsReportResults> GetCompletionsReportAsync(DataverseAccessContext access, string? role, bool developer,
        CompletionsReportRequest request, CancellationToken cancellationToken = default)
    {
        ValidateCompletionsReport(request);
        var scope = await CompletionsScopeAsync(access, role, developer, request.SchoolId, request.SectionGroup, request.TeacherSectionId, request.SchoolYear, cancellationToken);
        if (scope.Rules.Count == 0) throw new AssessmentWorkspaceConflictException("No testing requirements are configured for this section and school year.");
        if (request.Assessments is not null && request.Assessments.Any(value => !scope.Rules.Any(rule => rule.AssessmentType.Equals(value, StringComparison.OrdinalIgnoreCase))))
            throw new ArgumentException("Choose assessments from this section's Testing Matrix.");
        var selected = scope.Rules.Where(rule => request.Assessments is null || request.Assessments.Contains(rule.AssessmentType, StringComparer.OrdinalIgnoreCase)).ToArray();
        var students = (await GetStudentsAsync(access, role, developer, scope.Section.Id, cancellationToken)).DistinctBy(student => student.Id).ToArray();
        var grades = students.ToDictionary(student => student.Id, student => MatrixGrade(new(student.Id, student.Name, student.ObfuscatedName,
            student.Asn, student.ObfuscatedAsn, student.Grade, GradeValue: student.GradeValue)));
        if (grades.Values.Any(grade => grade is null))
            throw new AssessmentWorkspaceConflictException("A student in this section has no valid grade. Update the student grade before generating the completions report.");
        var submitted = new HashSet<(Guid Student, string Assessment, int Period)>();
        var exemptions = new HashSet<(Guid Student, string Assessment, int Period)>();
        foreach (var rule in selected)
        {
            var needed = students.Where(student => request.Periods.Any(period => rule.Periods.Any(window => window.Period == period
                && window.Required && window.Grades.Contains(grades[student.Id]!.Value)))).Select(student => student.Id).ToArray();
            if (needed.Length == 0) continue;
            var definition = HistoryDefinitions.SingleOrDefault(definition => definition.Type == rule.AssessmentType)
                ?? throw new AssessmentWorkspaceConflictException($"Completion records for {rule.AssessmentType} are not connected yet.");
            foreach (var batch in needed.Chunk(40))
            {
                using var rows = await GetAllJsonAsync(BuildCompletionsReportQuery(definition, batch, request.SchoolYear, request.Periods), cancellationToken);
                foreach (var row in rows.RootElement.GetProperty("value").EnumerateArray())
                {
                    var studentId = ReadGuid(row, "_fvsd_student_value"); var period = ReadInteger(row, "fvsd_period");
                    if (studentId is null || !batch.Contains(studentId.Value) || period is null || !request.Periods.Contains(period.Value)
                        || !AssessmentGovernance.SameSchoolYear(ReadString(row, "fvsd_schoolyear"), request.SchoolYear)) continue;
                    var key = (studentId.Value, rule.AssessmentType, period.Value); submitted.Add(key);
                    if (ReadBoolean(row, "fvsd_exempt") == true) exemptions.Add(key);
                }
            }
        }
        var periods = request.Periods.Distinct().Order().Select(period => new CompletionsReportPeriod(period, GetPeriodLabel(period)!,
            students.OrderBy(student => grades[student.Id]).ThenBy(student => request.ObfuscateStudents ? student.ObfuscatedName ?? "Student (masked)" : student.Name, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("en-CA"), true))
                .Select(student => new CompletionsReportRow(student.Id, student.Name, student.ObfuscatedName, grades[student.Id]!.Value,
                    student.Grade ?? (grades[student.Id] == 0 ? "Kindergarten" : "Grade " + grades[student.Id]), selected.Select(rule => new CompletionsReportCell(rule.AssessmentType,
                        CompletionCellStatus(rule, grades[student.Id]!.Value, period, submitted.Contains((student.Id, rule.AssessmentType, period)), exemptions.Contains((student.Id, rule.AssessmentType, period))))).ToArray())).ToArray())).ToArray();
        var assessments = selected.Select(rule => new CompletionsReportAssessment(rule.AssessmentType, rule.AssessmentType, rule.Curriculum)).ToArray();
        return new(request.SchoolYear, scope.Section.Id, students.Length, periods.Length, assessments.Select(item => item.Value).ToArray(),
            Dataset: new(request.SchoolYear, scope.Section, students, assessments, periods, request.ObfuscateStudents));
    }
}
