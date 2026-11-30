using System.Text.Json;
using System.Text.RegularExpressions;

namespace FVSDNexus.Api.Dataverse;

public sealed record EmpowerClassOverviewStudent(AssessmentStudent Student, Guid? PlanId,
    IReadOnlyList<StudentPlanEmpowerGoal> Results, Guid TeacherSectionId, bool CanEdit);
public sealed record EmpowerClassOverview(string SchoolYear,
    IReadOnlyList<StudentPlanEmpowerLevelOption> Levels,
    IReadOnlyList<StudentPlanEmpowerGoal> Goals,
    IReadOnlyList<EmpowerClassOverviewStudent> Students);

public sealed partial class DataverseAssessmentWorkspaceClient
{
    public async Task<EmpowerClassOverview> GetEmpowerClassOverviewAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid? schoolId, Guid teacherId, string? sectionGroup, string schoolYear,
        CancellationToken cancellationToken = default, string ippSection = "Empower Reading", string? currentSchoolYear = null)
    {
        if (ippSection is not ("Empower Reading" or "Mathematics"))
            throw new ArgumentException("Select a supported IPP section.");
        var mathematics = ippSection == "Mathematics";
        if (teacherId == Guid.Empty) throw new ArgumentException("Select a single teacher.");
        if (!string.IsNullOrEmpty(sectionGroup) && sectionGroup is not ("Foundations" or "Homeroom"))
            throw new ArgumentException("Select Foundations or Homeroom.");

        // Reuse the governed roster; requesting a teacher never grants additional access.
        var dashboard = await GetStudentProgramPlansDashboardAsync(accessContext, developmentRole,
            isDeveloper, schoolId, schoolYear, cancellationToken);
        bool Matches(AssessmentTeacherSection section) => section.TeacherId == teacherId
            && (string.IsNullOrEmpty(sectionGroup) || section.SectionGroup == sectionGroup);
        if (!dashboard.Sections.Any(Matches))
            throw new AssessmentWorkspaceAccessException("The selected teacher is outside the available class scope.");

        var roster = dashboard.Students.Where(row => row.Assignments.Any(Matches)).ToArray();
        var plans = dashboard.Plans.Where(row => row.Assignments.Any(Matches))
            .GroupBy(row => row.Student.Id).ToDictionary(group => group.Key,
                group => group.OrderBy(row => row.Plan.StatusCode == 2).ThenByDescending(row => row.Plan.ModifiedOn).First().Plan);
        // Master goals belong to the selected IPP section. Student grades do not restrict skill frameworks.
        var goalsQuery = BuildClassOverviewGoalsQuery(ippSection);
        using var goalsDocument = await GetAllJsonAsync(goalsQuery, cancellationToken);
        var levelsQuery = mathematics ? BuildStudentPlanMathematicsLevelsQuery() : BuildStudentPlanEmpowerLevelsQuery();
        using var levelsDocument = await GetAllJsonAsync(levelsQuery.Replace("&$top=5000", ""), cancellationToken);
        using var empty = JsonDocument.Parse("{\"value\":[]}");
        IReadOnlyList<StudentPlanEmpowerGoal> ReadGoals(JsonElement progressRoot) => mathematics
            ? ParseStudentPlanMathematicsGoals(goalsDocument.RootElement, progressRoot).Select(NormalizeMathematicsClassGoal).ToArray()
            : ParseStudentPlanEmpowerGoals(goalsDocument.RootElement, progressRoot);
        var goals = ReadGoals(empty.RootElement);
        var levels = mathematics
            ? ParseStudentPlanMathematicsLevels(levelsDocument.RootElement).Select(level => new StudentPlanEmpowerLevelOption(
                level.Id, level.Name, level.Description, level.FillHex, level.FontHex, level.SortOrder)).ToArray()
            : ParseStudentPlanEmpowerLevels(levelsDocument.RootElement);
        if (goals.Count == 0 || levels.Count == 0)
            throw new InvalidOperationException($"{ippSection} master goals and rating levels must be configured.");

        var progress = new Dictionary<Guid, List<JsonElement>>();
        foreach (var batch in plans.Values.Select(plan => plan.Id).Distinct().Chunk(40))
        {
            using var data = await GetAllJsonAsync(BuildEmpowerClassProgressQuery(batch, ippSection), cancellationToken);
            foreach (var row in data.RootElement.GetProperty("value").EnumerateArray())
            {
                if (ReadGuid(row, "_fvsd_studentipp_value") is not Guid planId) continue;
                if (!progress.TryGetValue(planId, out var records)) progress[planId] = records = [];
                records.Add(row.Clone());
            }
        }
        var students = roster.Select(row =>
        {
            plans.TryGetValue(row.Student.Id, out var plan);
            using var records = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                value = plan is not null && progress.TryGetValue(plan.Id, out var entries) ? entries : []
            }));
            var results = ReadGoals(records.RootElement)
                .Where(goal => goal.ProgressId is not null).ToArray();
            return new EmpowerClassOverviewStudent(row.Student, plan?.Id, results, row.Assignments.First(Matches).Id,
                CanEditClassOverviewPlan(plan, currentSchoolYear));
        }).OrderBy(row => row.Student.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        // Both sections compose saved student goals, like the Canvas colIPPGoalsCompose collection.
        // A child row with no achievement recorded still represents an assigned goal.
        var visibleGoals = FilterClassOverviewGoalsToAssigned(goals, students.SelectMany(student => student.Results));
        return new(schoolYear, levels, visibleGoals, students);
    }

    internal static IReadOnlyList<StudentPlanEmpowerGoal> FilterClassOverviewGoalsToAssigned(
        IReadOnlyList<StudentPlanEmpowerGoal> masterGoals, IEnumerable<StudentPlanEmpowerGoal> studentResults)
    {
        var assignedIds = studentResults.Where(result => result.ProgressId is not null)
            .Select(result => result.GoalId).ToHashSet();
        return masterGoals.Where(goal => assignedIds.Contains(goal.GoalId)).ToArray();
    }

    internal static bool CanEditClassOverviewPlan(StudentPlanHistoryRecord? plan, string? currentSchoolYear) =>
        plan is not null && plan.StatusCode != 2 && !string.IsNullOrWhiteSpace(currentSchoolYear)
        && Regex.Replace(plan.SchoolYear, @"\D", "") == Regex.Replace(currentSchoolYear, @"\D", "");

    internal static string BuildIppSectionLevelsQuery(string sectionName, string curriculumName)
    {
        var names = sectionName switch
        {
            "Mathematics" => new[] { "In Progress", "Met", "Not Met" },
            "FMCS Foundations" => new[] { "Developing", "Met" },
            "RLNS Foundations" => new[] { "Met", "Not Met" },
            _ => Array.Empty<string>()
        };
        var curriculum = names.Length > 0 ? "Mathematics" : curriculumName;
        var filter = $"statecode eq 0 and fvsd_curriculum/fvsd_name eq '{EscapeODataString(curriculum)}'";
        if (names.Length > 0)
            filter += " and (" + string.Join(" or ", names.Select(name => $"fvsd_name eq '{EscapeODataString(name)}'")) + ")";
        return "fvsd_ipplevels?$select=fvsd_ipplevelid,fvsd_name,fvsd_description,fvsd_fillhexcode,fvsd_fonthexcode,fvsd_sortorder&$filter="
            + Uri.EscapeDataString(filter) + "&$expand=fvsd_curriculum($select=fvsd_name)&$orderby=fvsd_sortorder asc,fvsd_name asc";
    }

    internal static string BuildClassOverviewGoalsQuery(string ippSection) => (ippSection switch
    {
        "Empower Reading" => BuildStudentPlanEmpowerGoalsQuery(),
        "Mathematics" => BuildStudentPlanMathematicsGoalsQuery(),
        _ => throw new ArgumentException("Select a supported IPP section.")
    }).Replace("&$top=5000", "");

    internal static StudentPlanEmpowerGoal NormalizeMathematicsClassGoal(StudentPlanMathematicsGoal goal) => new(
        // The shared grid renders Division as its outer heading and FoundationLevel as its inner heading.
        // Mathematics uses Sub Section (Outcome) first, then Grade.
        goal.GoalId, goal.Name, goal.Alias, goal.Description, goal.Grade, goal.Outcome, null, goal.SortOrder,
        goal.ProgressId, goal.InitialLevelId, goal.InitialLevelName, goal.InitialLevelFillHex, goal.InitialLevelFontHex,
        goal.InitialDate, goal.CurrentLevelId, goal.CurrentLevelName, goal.CurrentLevelFillHex, goal.CurrentLevelFontHex,
        goal.CurrentDate, goal.ETag);

    internal static string BuildEmpowerClassProgressQuery(IEnumerable<Guid> planIds, string ippSection = "Empower Reading")
    {
        if (ippSection is not ("Empower Reading" or "Mathematics")) throw new ArgumentException("Select a supported IPP section.");
        var ids = planIds.Distinct().ToArray();
        if (ids.Length == 0) throw new ArgumentException("A permitted plan scope is required.", nameof(planIds));
        var filter = "(" + string.Join(" or ", ids.Select(id => $"_fvsd_studentipp_value eq {id:D}"))
            + $") and fvsd_ippgoal/fvsd_ippsection/fvsd_name eq '{EscapeODataString(ippSection)}'";
        return "fvsd_studentipplevels?$select=fvsd_studentipplevelid,fvsd_initialdateachieved,fvsd_currentdateachieved,"
            + "_fvsd_ippgoal_value,_fvsd_ippinitiallevel_value,_fvsd_ipplevel_value,_fvsd_studentipp_value,modifiedon&$filter="
            + Uri.EscapeDataString(filter)
            + "&$expand=fvsd_ippinitiallevel($select=fvsd_ipplevelid,fvsd_name,fvsd_fillhexcode,fvsd_fonthexcode),"
            + "fvsd_ipplevel($select=fvsd_ipplevelid,fvsd_name,fvsd_fillhexcode,fvsd_fonthexcode)&$orderby=modifiedon desc";
    }
}
