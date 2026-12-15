using System.Text.Json;
using System.Text.RegularExpressions;

namespace FVSDNexus.Api.Dataverse;

public sealed partial class DataverseAssessmentWorkspaceClient
{
    public async Task<StudentScreenersDashboard> GetStudentScreenersDashboardAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid? schoolId, string? sectionGroup, string? courseNumber, Guid? teacherId,
        int period, string schoolYear, string? assessmentType = null, CancellationToken cancellationToken = default)
    {
        if (period is < 1 or > 3) throw new ArgumentException("The selected Assessment Period is not supported.");
        var focus = NormalizeDashboardFocus(sectionGroup);
        var requested = string.IsNullOrWhiteSpace(assessmentType) ? null
            : HistoryDefinitions.FirstOrDefault(definition => string.Equals(definition.Type, assessmentType.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(assessmentType) && requested is null)
            throw new ArgumentException("Choose a supported Assessment Type.");
        var policy = AssessmentAccessPolicy.Create(accessContext, developmentRole, isDeveloper);
        if (schoolId is null && policy.Role is "Executive" or "Data Administrator")
            throw new ArgumentException("Select a permitted school before loading the Student Screeners dashboard.");
        var schools = await GetPermittedSchoolsAsync(policy, accessContext, cancellationToken);
        if (schoolId is not null && !policy.AllowsSchool(schoolId.Value, schools))
            throw new AssessmentWorkspaceAccessException("The selected school is outside the signed-in user's assessment scope.");
        var scopedSchools = schools.Where(school => schoolId is null || school.Id == schoolId).ToArray();
        var identity = GetScopedTeacherIdentity(policy, accessContext);
        var allSections = Array.Empty<AssessmentTeacherSection>();
        if (scopedSchools.Length > 0 && (!policy.TeacherLockedToSignedInUser || identity.IsAvailable))
        {
            // Discover all authorized groups first so switching group never removes the other choices.
            using var sections = await GetAllJsonAsync(BuildScreenersDashboardSectionsQuery(scopedSchools.Select(school => school.Id),
                null, identity.Upn, identity.EntraObjectId), cancellationToken);
            using var mappings = await GetJsonAsync(BuildSectionMappingsQuery(), cancellationToken);
            allSections = ParseTeacherSections(sections.RootElement, ParseMappings(mappings.RootElement))
                .Where(section => scopedSchools.Any(school => school.Id == section.SchoolId)
                    && new[] { "Literacy", "Numeracy", "Mathematics", "Foundations" }.Contains(section.SectionGroup, StringComparer.OrdinalIgnoreCase))
                .Select(section => section with { SectionGroup = NormalizeDashboardFocus(section.SectionGroup)! }).ToArray();
        }
        var matrixBySchool = new Dictionary<Guid, IReadOnlyList<AssessmentTestingRule>>();
        foreach (var school in scopedSchools)
        {
            using var matrix = await GetAllJsonAsync(BuildAssessmentTestingMatrixQuery(school.Id, schoolYear), cancellationToken);
            matrixBySchool[school.Id] = ResolveAssessmentTestingRules(matrix.RootElement, school.Id, schoolYear);
        }
        var rules = matrixBySchool.Values.SelectMany(value => value).ToArray();
        var definitions = HistoryDefinitions.Where(definition => (focus is null || focus == "Foundations" || definition.FocusAreas.Contains(focus))
            && rules.Any(rule => rule.AssessmentType == definition.Type && rule.Periods.Any(window => window.Required))).ToArray();
        var selectedDefinition = definitions.FirstOrDefault(definition => definition.Type == requested?.Type) ?? definitions.FirstOrDefault();
        var selectedType = selectedDefinition?.Type ?? "";
        var selectedRules = matrixBySchool.ToDictionary(pair => pair.Key,
            pair => pair.Value.FirstOrDefault(rule => rule.AssessmentType == selectedType));
        var configured = selectedDefinition is not null && scopedSchools.Length > 0 && selectedRules.Values.All(rule => rule is not null);
        var requirementMessage = configured ? null : selectedDefinition is null
            ? $"No active testing requirements are configured for {focus ?? "these sections"} in {schoolYear}."
            : $"Testing requirements for {selectedType} are missing for one or more selected schools in {schoolYear}. Select a school to review its schedule.";
        var groupSections = allSections.Where(section => focus is null || section.SectionGroup == focus).ToArray();
        var filteredSections = groupSections.Where(section => selectedDefinition is not null
            && (section.SectionGroup == "Foundations" || selectedDefinition.FocusAreas.Contains(section.SectionGroup))
            && (string.IsNullOrWhiteSpace(courseNumber) || string.Equals(section.CourseNumber, courseNumber, StringComparison.OrdinalIgnoreCase))
            && (teacherId is null || section.TeacherId == teacherId)).ToArray();
        var lookup = filteredSections.ToDictionary(section => section.Id);
        var roster = new List<DashboardRosterStudent>();
        foreach (var batch in filteredSections.Select(section => section.Id).Chunk(40))
        {
            var filter = "statecode eq 0 and (" + string.Join(" or ", batch.Select(id => $"_fvsd_teachersection_value eq {id:D}")) + ")";
            using var data = await GetAllJsonAsync("fvsd_studentsections?$select=fvsd_studentsectionid,_fvsd_student_value,_fvsd_teachersection_value&$filter="
                + Uri.EscapeDataString(filter) + "&$expand=fvsd_student($select=fvsd_studentdetailid,fvsd_name,fvsd_obfuscatedname,fvsd_asn,fvsd_obfuscatedasn,fvsd_grade)", cancellationToken);
            var memberships = data.RootElement.GetProperty("value").EnumerateArray()
                .Where(row => ReadGuid(row, "fvsd_studentsectionid") is not null)
                .ToDictionary(row => ReadGuid(row, "fvsd_studentsectionid")!.Value, row => ReadGuid(row, "_fvsd_teachersection_value"));
            foreach (var student in ParseStudents(data.RootElement))
            {
                if (memberships.GetValueOrDefault(student.StudentSectionId) is not Guid sectionId || !lookup.TryGetValue(sectionId, out var section)) continue;
                roster.Add(new(new(student.Id, student.Name, student.ObfuscatedName, student.Asn, student.ObfuscatedAsn, student.Grade,
                    TeacherSection: section, GradeValue: student.GradeValue), section.SchoolId, section.SchoolName, section.TeacherId, section.TeacherName));
            }
        }
        bool Required(DashboardRosterStudent row, int window) => configured
            && MatrixRequiresStudent(row.Student, selectedRules.GetValueOrDefault(row.SchoolId), window);
        var records = new HashSet<(Guid StudentId, int Period)>();
        if (selectedDefinition is not null)
        {
            foreach (var batch in roster.Where(row => Enumerable.Range(1, 3).Any(window => Required(row, window)))
                .Select(row => row.Student.Id).Distinct().Chunk(40))
            {
                using var data = await GetAllJsonAsync(BuildMatrixCompletionRecordsQuery(selectedDefinition, batch, schoolYear), cancellationToken);
                foreach (var row in data.RootElement.GetProperty("value").EnumerateArray())
                    if (ReadGuid(row, "_fvsd_student_value") is Guid student && batch.Contains(student)
                        && ReadInteger(row, "fvsd_period") is int window && window is >= 1 and <= 3) records.Add((student, window));
            }
        }
        var periods = Enumerable.Range(1, 3).Select(window =>
        {
            var eligible = roster.Where(row => Required(row, window)).DistinctBy(row => row.Student.Id).ToArray();
            var missing = eligible.Where(row => !records.Contains((row.Student.Id, window))).Select(row => row.Student).ToArray();
            var required = configured && selectedRules.Values.Any(rule => rule!.Periods.Any(item => item.Period == window && item.Required));
            var dates = selectedRules.Values.Where(rule => rule is not null).Select(rule => rule!.Periods.Single(item => item.Period == window).CompleteByDate).Distinct().ToArray();
            var status = !configured ? "not-configured" : !required ? "not-required" : MatrixWindowStatus(schoolYear, window);
            return new CompletionPeriod(window, new[] { "Fall", "Winter", "Spring" }[window - 1], eligible.Length,
                eligible.Length - missing.Length, status == "upcoming" ? [] : missing, status, dates.Length == 1 ? dates[0] : null);
        }).ToArray();
        var division = scopedSchools.Length > 1;
        var accountability = roster.Where(row => Required(row, period))
            .GroupBy(row => division ? (row.SchoolId.ToString("D"), row.SchoolName) : (row.TeacherId.ToString("D"), row.TeacherName))
            .Select(group => {
                var students = group.DistinctBy(row => row.Student.Id).ToArray();
                var completed = students.Count(row => records.Contains((row.Student.Id, period)));
                return new ScreenersDashboardAccountability(group.Key.Item1, group.Key.Item2, students.Length, completed,
                    students.Length - completed, Percentage(completed, students.Length));
            }).OrderBy(row => row.CompletionRate).ThenBy(row => row.Label).ToArray();
        var selectedPeriod = periods[period - 1];
        var individual = teacherId is not null || policy.TeacherLockedToSignedInUser;
        var actions = BuildMatrixDashboardActions(selectedPeriod, accountability, selectedType, individual,
            policy.Role == "Teacher", periods);
        return new(selectedType, schoolYear, policy.Role, GetDashboardScopeLabel(policy.Role, scopedSchools.Length), DateTimeOffset.UtcNow,
            period, schools,
            allSections.Select(section => section.SectionGroup).Distinct().OrderBy(GetSectionGroupOrder).Select(value => new ScreenersDashboardFilterOption(value, value)).ToArray(),
            groupSections.Select(section => new ScreenersDashboardFilterOption(section.CourseNumber, section.CourseName)).DistinctBy(option => option.Value).OrderBy(option => option.Label).ToArray(),
            groupSections.Where(section => string.IsNullOrWhiteSpace(courseNumber) || section.CourseNumber == courseNumber)
                .Select(section => new ScreenersDashboardFilterOption(section.TeacherId.ToString("D"), section.TeacherName)).DistinctBy(option => option.Value).OrderBy(option => option.Label).ToArray(),
            BuildDashboardResponsePeriods(periods, division), BuildDashboardResponseAccountability(accountability, division), actions,
            roster.Select(row => row.Student.Id).Distinct().Count(),
            definitions.Select(definition => new ScreenersDashboardAssessmentOption(definition.Type, definition.Type,
                rules.First(rule => rule.AssessmentType == definition.Type).Curriculum)).ToArray(), configured, requirementMessage,
            roster.Where(row => MatrixGrade(row.Student) is null).Select(row => row.Student.Id).Distinct().Count(),
            selectedDefinition?.FocusAreas.FirstOrDefault(value => value != "Foundations"));
    }

    private static string? NormalizeDashboardFocus(string? value) => string.IsNullOrWhiteSpace(value) ? null
        : value.Trim().Equals("Mathematics", StringComparison.OrdinalIgnoreCase) ? "Numeracy"
        : new[] { "Literacy", "Numeracy", "Foundations" }.FirstOrDefault(focus => focus.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException("Choose Literacy, Numeracy or Foundations for Student Screeners.");

    internal static int? MatrixGrade(CompletionStudent student)
    {
        // Student Detail and matrix grades use the same published 0-14 choices.
        if (student.GradeValue is >= 0 and <= 14) return student.GradeValue;
        var text = student.Grade?.Trim() ?? "";
        if (text.Equals("Kindergarten", StringComparison.OrdinalIgnoreCase) || text.Equals("K", StringComparison.OrdinalIgnoreCase)) return 0;
        if (text.Equals("Collegiate", StringComparison.OrdinalIgnoreCase)) return 13;
        if (text.Equals("Graduated", StringComparison.OrdinalIgnoreCase)) return 14;
        var match = Regex.Match(text, @"^(?:Grade\s*)?(\d{1,2})$", RegexOptions.IgnoreCase);
        return match.Success && int.TryParse(match.Groups[1].Value, out var grade) && grade is >= 1 and <= 12 ? grade : null;
    }

    internal static bool MatrixRequiresStudent(CompletionStudent student, AssessmentTestingRule? rule, int period) =>
        MatrixGrade(student) is int grade && rule?.Periods.Any(window => window.Period == period && window.Required && window.Grades.Contains(grade)) == true;

    internal static string BuildMatrixCompletionRecordsQuery(AssessmentHistoryDefinition definition, IEnumerable<Guid> students, string schoolYear)
    {
        if (!HistoryDefinitions.Contains(definition)) throw new ArgumentException("The assessment completion reader is not supported.");
        var filter = "statecode eq 0 and fvsd_schoolyear eq '" + EscapeODataString(schoolYear) + "' and ("
            + string.Join(" or ", students.Distinct().Select(id => $"_fvsd_student_value eq {id:D}")) + ")";
        return definition.EntitySet + "?$select=_fvsd_student_value,fvsd_period&$filter=" + Uri.EscapeDataString(filter);
    }

    internal static string MatrixWindowStatus(string schoolYear, int period, DateTimeOffset? now = null)
    {
        var years = schoolYear.Split('/', StringSplitOptions.TrimEntries);
        if (years.Length != 2 || !int.TryParse(years[0], out var start) || !int.TryParse(years[1], out var end) || end != start + 1)
            throw new AssessmentWorkspaceConflictException("The testing schedule needs a valid school year.");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now ?? DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Edmonton")).DateTime);
        var opens = period == 1 ? new DateOnly(start, 9, 1) : new DateOnly(end, period == 2 ? 1 : 4, 1);
        var closes = new DateOnly(end, period == 1 ? 1 : period == 2 ? 4 : 7, 1);
        return today < opens ? "upcoming" : today >= closes ? "closed" : "current";
    }

    private static IReadOnlyList<ScreenersDashboardAction> BuildMatrixDashboardActions(CompletionPeriod selected,
        IReadOnlyList<ScreenersDashboardAccountability> accountability, string assessmentType, bool individual, bool own,
        IReadOnlyList<CompletionPeriod> periods)
    {
        var actions = new List<ScreenersDashboardAction>();
        if (selected.WindowStatus is "not-configured" or "not-required" || selected.Expected == 0) return actions;
        var missing = selected.Expected - selected.Completed;
        if (selected.WindowStatus != "upcoming" && missing > 0)
            actions.Add(new("missing", $"{missing} {selected.Label} {assessmentType} {(missing == 1 ? "result remains" : "results remain")} outstanding",
                "Review attendance, exemptions and outstanding assessment entry.", "High priority"));
        var below = accountability.Count(item => item.Expected > 0 && item.CompletionRate < 95);
        if (selected.WindowStatus != "upcoming" && below > 0)
            actions.Add(new("accountability", individual
                ? $"{(own ? "Your" : "The selected teacher's")} completion is below the 95% target"
                : $"{below} {(below == 1 ? "accountability group is" : "accountability groups are")} below the 95% completion target",
                individual ? "Review the outstanding assessments for the assigned students." : "Follow up with the responsible school or teacher teams.", "Review"));
        var next = selected.WindowStatus == "upcoming" ? selected : periods.FirstOrDefault(item => item.Period > selected.Period && item.WindowStatus == "upcoming" && item.Expected > 0);
        if (next is not null) actions.Add(new("readiness", $"{next.Label} {assessmentType} readiness check", "Validate eligible students before the testing window opens.", "Upcoming"));
        return actions;
    }
}
