using System.Text.Json;

namespace FVSDNexus.Api.Dataverse;

public sealed record ConnectivitySurveySummary(Guid Id, string SchoolYear, int Period, DateTimeOffset? SurveyDate, string? GradeAtSurvey);
public sealed record ConnectivityStudent(CompletionStudent Student, IReadOnlyList<ConnectivitySurveySummary> Surveys);
public sealed record StudentConnectivityDashboard(string SchoolYear, string Role, DateTimeOffset RefreshedAt, int SelectedPeriod,
    IReadOnlyList<ScreenersDashboardFilterOption> Teachers, IReadOnlyList<CompletionPeriod> Periods,
    IReadOnlyList<ScreenersDashboardAccountability> Accountability, IReadOnlyList<ConnectivityStudent> Students,
    int RosterCount, int EligibleCount, int UnmappedGradeStudents);
public sealed record ConnectivityAnswer(int Number, string Question, string? Answer);
public sealed record ConnectivityBes(int Value, int Maximum, string Risk, string QuestionBank);
public sealed record ConnectivityHistoryRecord(Guid Id, string SchoolYear, int Period, DateTimeOffset? SurveyDate,
    string? GradeAtSurvey, ConnectivityBes Bes);
public sealed record ConnectivitySurvey(Guid Id, string SchoolYear, int Period, DateTimeOffset? SurveyDate,
    string? GradeAtSurvey, string? SchoolAtSurvey, string? TeacherAtSurvey, IReadOnlyList<ConnectivityAnswer> Answers, ConnectivityBes Bes);

public sealed partial class DataverseAssessmentWorkspaceClient
{
    public async Task<StudentConnectivityDashboard> GetStudentConnectivityDashboardAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid schoolId, Guid? teacherId, int period, string schoolYear, CancellationToken cancellationToken = default)
    {
        ValidateConnectivityPeriod(period);
        var policy = AssessmentAccessPolicy.Create(accessContext, developmentRole, isDeveloper);
        // Homeroom is enforced here; client fields cannot widen this scope.
        var sections = await GetTeacherSectionsAsync(accessContext, developmentRole, isDeveloper, schoolId, "Homeroom", cancellationToken);
        var homerooms = sections.Where(section => section.SectionGroup == "Homeroom" && section.SchoolId == schoolId).ToArray();
        var selected = homerooms.Where(section => teacherId is null || section.TeacherId == teacherId).ToDictionary(section => section.Id);
        var roster = new Dictionary<Guid, DashboardRosterStudent>();
        foreach (var batch in selected.Keys.Chunk(40))
        {
            var filter = "statecode eq 0 and fvsd_student/statecode eq 0 and (" + string.Join(" or ", batch.Select(id => $"_fvsd_teachersection_value eq {id:D}")) + ")";
            using var data = await GetAllJsonAsync("fvsd_studentsections?$select=fvsd_studentsectionid,_fvsd_student_value,_fvsd_teachersection_value&$filter="
                + Uri.EscapeDataString(filter) + "&$expand=fvsd_student($select=fvsd_studentdetailid,fvsd_name,fvsd_obfuscatedname,fvsd_asn,fvsd_obfuscatedasn,fvsd_grade)", cancellationToken);
            var membership = data.RootElement.GetProperty("value").EnumerateArray().Where(row => ReadGuid(row, "fvsd_studentsectionid") is not null)
                .ToDictionary(row => ReadGuid(row, "fvsd_studentsectionid")!.Value, row => ReadGuid(row, "_fvsd_teachersection_value"));
            foreach (var student in ParseStudents(data.RootElement))
            {
                if (membership.GetValueOrDefault(student.StudentSectionId) is not Guid sectionId || !selected.TryGetValue(sectionId, out var section)) continue;
                roster.TryAdd(student.Id, new(new(student.Id, student.Name, student.ObfuscatedName, student.Asn, student.ObfuscatedAsn, student.Grade,
                    TeacherSection: section, GradeValue: student.GradeValue), section.SchoolId, section.SchoolName, section.TeacherId, section.TeacherName));
            }
        }
        var eligible = roster.Values.Where(row => ConnectivityEligible(row.Student)).OrderBy(row => row.Student.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var records = new Dictionary<Guid, (Guid Student, ConnectivitySurveySummary Survey)>();
        foreach (var batch in eligible.Select(row => row.Student.Id).Chunk(40))
        {
            using var data = await GetAllJsonAsync(BuildConnectivityCompletionQuery(batch, schoolYear), cancellationToken);
            foreach (var row in data.RootElement.GetProperty("value").EnumerateArray())
            {
                if (ReadGuid(row, "fvsd_studentconnectivityid") is not Guid id || ReadGuid(row, "_fvsd_student_value") is not Guid student
                    || !batch.Contains(student) || ReadInteger(row, "fvsd_period") is not (1 or 3)
                    || !AssessmentGovernance.SameSchoolYear(ReadString(row, "fvsd_schoolyear"), schoolYear)) continue;
                records.TryAdd(id, (student, new(id, schoolYear, ReadInteger(row, "fvsd_period")!.Value,
                    ReadDateTimeOffset(row, "fvsd_surveydate"), ReadFormattedString(row, "fvsd_gradeatsurvey"))));
            }
        }
        bool Completed(Guid student, int window) => records.Values.Any(row => row.Student == student && row.Survey.Period == window);
        var periods = new[] { 1, 3 }.Select(window => {
            var missing = eligible.Where(row => !Completed(row.Student.Id, window)).Select(row => row.Student).ToArray();
            var status = MatrixWindowStatus(schoolYear, window);
            return new CompletionPeriod(window, window == 1 ? "Fall" : "Spring", eligible.Length, eligible.Length - missing.Length,
                status == "upcoming" ? [] : missing, status);
        }).ToArray();
        var accountability = eligible.GroupBy(row => (row.TeacherId, row.TeacherName)).Select(group => {
            var students = group.ToArray();
            var completed = students.Count(row => Completed(row.Student.Id, period));
            return new ScreenersDashboardAccountability(group.Key.TeacherId.ToString("D"), group.Key.TeacherName,
                students.Length, completed, students.Length - completed, Percentage(completed, students.Length));
        }).OrderBy(row => row.CompletionRate).ThenBy(row => row.Label, StringComparer.OrdinalIgnoreCase).ToArray();
        return new(schoolYear, policy.Role, DateTimeOffset.UtcNow, period,
            homerooms.DistinctBy(section => section.TeacherId).OrderBy(section => section.TeacherName, StringComparer.OrdinalIgnoreCase)
                .Select(section => new ScreenersDashboardFilterOption(section.TeacherId.ToString("D"), section.TeacherName)).ToArray(),
            periods, accountability, eligible.Select(row => new ConnectivityStudent(row.Student, records.Values
                .Where(record => record.Student == row.Student.Id && record.Survey.Period == period)
                .Select(record => record.Survey).OrderByDescending(survey => survey.SurveyDate).ThenBy(survey => survey.Id).ToArray())).ToArray(),
            roster.Count, eligible.Length, roster.Values.Count(row => MatrixGrade(row.Student) is null));
    }

    internal static bool ConnectivityEligible(CompletionStudent student) => MatrixGrade(student) is >= 1 and <= 12;
    internal static void ValidateConnectivityPeriod(int period)
    {
        if (period is not (1 or 3)) throw new ArgumentException("Connectivity surveys are available for Fall or Spring only.");
    }
    internal static string BuildConnectivityCompletionQuery(IEnumerable<Guid> students, string schoolYear) =>
        "fvsd_studentconnectivities?$select=fvsd_studentconnectivityid,_fvsd_student_value,fvsd_schoolyear,fvsd_period,fvsd_surveydate,fvsd_gradeatsurvey&$filter="
        + Uri.EscapeDataString($"statecode eq 0 and fvsd_schoolyear eq '{schoolYear.Replace("'", "''")}' and (fvsd_period eq 1 or fvsd_period eq 3) and ("
            + string.Join(" or ", students.Distinct().Select(id => $"_fvsd_student_value eq {id:D}")) + ")");

    public async Task<IReadOnlyList<ConnectivitySurvey>> GetStudentConnectivitySurveysAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, CancellationToken cancellationToken = default)
    {
        var students = await GetStudentsAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, cancellationToken);
        if (!students.Any(student => student.Id == studentId))
            throw new AssessmentWorkspaceAccessException("The selected student is outside the signed-in user's section scope.");
        using var section = await GetJsonAsync("fvsd_teachersections?$select=fvsd_teachersectionid&$filter="
            + Uri.EscapeDataString($"statecode eq 0 and fvsd_teachersectionid eq {teacherSectionId:D} and (fvsd_sectiongrouping eq 3 or fvsd_sectiongrouping eq 5)") + "&$top=1", cancellationToken);
        if (section.RootElement.GetProperty("value").GetArrayLength() != 1)
            throw new AssessmentWorkspaceAccessException("Connectivity survey viewing requires a permitted Homeroom or Foundations section.");
        using var references = await GetAllJsonAsync("fvsd_connectivityreferences?$select=fvsd_connectivityreferenceid,fvsd_name,fvsd_bank,fvsd_questionno,fvsd_sortorder&$filter=statecode%20eq%200", cancellationToken);
        var questionColumns = string.Join(",", Enumerable.Range(1, 12).SelectMany(number => new[] { $"fvsd_q{number}question", $"fvsd_q{number}value" }));
        using var data = await GetAllJsonAsync("fvsd_studentconnectivities?$select=fvsd_studentconnectivityid,_fvsd_student_value,fvsd_schoolyear,fvsd_period,fvsd_surveydate,fvsd_gradeatsurvey,fvsd_schoolatsurvey,fvsd_teacheratsurvey,"
            + questionColumns + "&$filter=" + Uri.EscapeDataString($"statecode eq 0 and _fvsd_student_value eq {studentId:D} and (fvsd_period eq 1 or fvsd_period eq 3)")
            + "&$orderby=fvsd_schoolyear desc,fvsd_surveydate desc", cancellationToken);
        return data.RootElement.GetProperty("value").EnumerateArray()
            .Where(row => ReadGuid(row, "_fvsd_student_value") == studentId && ReadInteger(row, "fvsd_period") is 1 or 3
                && ReadGuid(row, "fvsd_studentconnectivityid") is not null)
            .Select(row => ParseConnectivitySurvey(row, references.RootElement)).ToArray();
    }

    internal static ConnectivitySurvey ParseConnectivitySurvey(JsonElement row, JsonElement references)
    {
        var grade = ReadInteger(row, "fvsd_gradeatsurvey");
        var bank = grade is >= 1 and <= 3 ? "GR13" : grade is >= 4 and <= 12 ? "GR412" : null;
        var questions = references.GetProperty("value").EnumerateArray().ToArray();
        var answers = new List<ConnectivityAnswer>();
        for (var number = 1; number <= 12; number++)
        {
            var snapshot = ReadString(row, $"fvsd_q{number}question");
            var answer = ReadString(row, $"fvsd_q{number}value");
            var reference = questions.FirstOrDefault(item => Guid.TryParse(snapshot, out var id)
                && ReadGuid(item, "fvsd_connectivityreferenceid") == id);
            if (reference.ValueKind != JsonValueKind.Object && bank is not null)
                reference = questions.FirstOrDefault(item => ReadString(item, "fvsd_bank") == bank && ReadInteger(item, "fvsd_questionno") == number);
            if (string.IsNullOrWhiteSpace(snapshot) && string.IsNullOrWhiteSpace(answer) && reference.ValueKind != JsonValueKind.Object) continue;
            var question = !string.IsNullOrWhiteSpace(snapshot) && !Guid.TryParse(snapshot, out _) ? snapshot
                : reference.ValueKind == JsonValueKind.Object ? ReadString(reference, "fvsd_name") : null;
            answers.Add(new(number, question ?? $"Question {number}", answer));
        }
        return new(ReadGuid(row, "fvsd_studentconnectivityid")!.Value, ReadString(row, "fvsd_schoolyear") ?? "School year not recorded",
            ReadInteger(row, "fvsd_period")!.Value, ReadDateTimeOffset(row, "fvsd_surveydate"), ReadFormattedString(row, "fvsd_gradeatsurvey"),
            ReadString(row, "fvsd_schoolatsurvey"), ReadString(row, "fvsd_teacheratsurvey"), answers, CalculateConnectivityBes(row));
    }

    // Exact mapping supplied from the Fabric SQL: primary Q1-5, secondary Q1-10.
    // SQL's NULL grade uses ELSE; NULL/non-YES answers contribute zero. Nothing is persisted.
    internal static ConnectivityBes CalculateConnectivityBes(JsonElement row)
    {
        var primary = ReadInteger(row, "fvsd_gradeatsurvey") is <= 3;
        var maximum = primary ? 5 : 10;
        var score = Enumerable.Range(1, maximum).Count(number => {
            var value = ReadString(row, $"fvsd_q{number}value") ?? "";
            if (value.Length > 100) value = value[..100]; // CAST AS varchar(100), then LTRIM/RTRIM.
            return string.Equals(value.Trim(' '), "YES", StringComparison.OrdinalIgnoreCase);
        });
        var risk = score >= (primary ? 5 : 8) ? "Low Concern" : score >= (primary ? 3 : 5) ? "Moderate Concern" : "High Concern";
        return new(score, maximum, risk, primary ? "Grade 1 to 3" : "Grade 4 to 12");
    }
}
