using System.Globalization;
using System.Text.Json;

namespace FVSDNexus.Api.Dataverse;

public sealed partial class DataverseAssessmentWorkspaceClient
{
    public async Task<StudentPlanGoalsResponse> GetStudentPlanGoalsAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        CancellationToken cancellationToken = default)
    {
        var subject = await GetPlanSubjectAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId, cancellationToken);
        await GetPlanSchoolYearAsync(subject.StudentId, planId, cancellationToken);
        var modules = await GetStudentPlanModulesAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId, planId, cancellationToken);
        return await LoadGoalsAsync(planId, GoalSections(modules), cancellationToken);
    }

    private async Task<StudentPlanGoalsResponse> LoadGoalsAsync(Guid planId, IReadOnlyList<StudentPlanGoalSectionOption> sectionOptions, CancellationToken ct)
    {
        using var parent = await GetJsonAsync($"fvsd_studentipps({planId:D})?$select=fvsd_name", ct);
        using var schema = await GetJsonAsync("EntityDefinitions(LogicalName='fvsd_studentippobjective')/Attributes?$select=LogicalName&$filter=IsCustomAttribute eq true", ct);
        var attributes = schema.RootElement.GetProperty("value").EnumerateArray().Select(row => ReadString(row, "LogicalName")).ToHashSet();
        var hasOrder = attributes.Contains("fvsd_objectiveaddedorder") && attributes.Contains("fvsd_objectivesortorder");
        using var goals = await GetAllJsonAsync(GoalQuery(planId), ct);
        using var objectives = await GetAllJsonAsync(ObjectiveQuery(planId, hasOrder), ct);
        var progress = await GoalChoicesAsync("fvsd_objectiveprogress", "PicklistAttributeMetadata", ct);
        var assessment = await GoalChoicesAsync("fvsd_assessmentprocedures", "MultiSelectPicklistAttributeMetadata", ct);
        var parsedGoals = ParseGoals(goals.RootElement, objectives.RootElement);
        var assignedIds = parsedGoals.SelectMany(goal => ReadOutcomeIds(goal.LearningOutcomes)).Distinct().ToArray();
        var assigned = await LoadAssignedOutcomesAsync(assignedIds, ct);
        var knowledge = await LoadAssignedKnowledgeAsync(parsedGoals.SelectMany(goal => goal.Objectives).SelectMany(objective => ReadOutcomeIds(objective.KnowledgeUnderstandingAndSkills)).Distinct().ToArray(), ct);
        var grades = await LoadCurriculumGradesAsync(ct);
        using var goalTitleSchema = await GetJsonAsync("EntityDefinitions(LogicalName='fvsd_studentippgoal')/Attributes(LogicalName='fvsd_goaltitle')/Microsoft.Dynamics.CRM.StringAttributeMetadata?$select=MaxLength", ct);
        using var objectiveTitleSchema = await GetJsonAsync("EntityDefinitions(LogicalName='fvsd_studentippobjective')/Attributes(LogicalName='fvsd_objectivetitle')/Microsoft.Dynamics.CRM.StringAttributeMetadata?$select=MaxLength", ct);
        return new(planId, ReadString(parent.RootElement, "@odata.etag") ?? "",
            parsedGoals.Select(goal => goal with { Objectives = goal.Objectives.Select(objective => objective with { AssignedKnowledge = ReadOutcomeIds(objective.KnowledgeUnderstandingAndSkills).Select(id => knowledge.FirstOrDefault(item => item.Id == id)
                ?? new StudentPlanCurriculumItem(id, "Unavailable curriculum item", "", "", 0, Active: false)).ToArray() }).ToArray(), AssignedLearningOutcomes = ReadOutcomeIds(goal.LearningOutcomes).Select(id => assigned.FirstOrDefault(item => item.Id == id)
                ?? new StudentPlanCurriculumItem(id, "Unavailable learning outcome", "", "", 0, Active: false)).ToArray() }).ToArray(), progress, assessment, hasOrder, sectionOptions, grades,
            ReadInteger(goalTitleSchema.RootElement, "MaxLength") ?? 100, ReadInteger(objectiveTitleSchema.RootElement, "MaxLength") ?? 100);
    }

    internal static string GoalQuery(Guid planId) => "fvsd_studentippgoals?$select=fvsd_studentippgoalid,fvsd_name,fvsd_goaltitle,fvsd_goaladdedorder,fvsd_goalsortorder,fvsd_longtermgoal,fvsd_parentorguardianresponsibilitiesoractions,fvsd_goaldate,_fvsd_section_value,fvsd_learningoutcomes,statecode&" +
        $"$filter=_fvsd_studentipp_value eq {planId:D}&$orderby=fvsd_goalsortorder asc,fvsd_goaladdedorder asc&$top=5000";
    internal static string ObjectiveQuery(Guid planId, bool hasOrder) =>
        "fvsd_studentippobjectives?$select=fvsd_studentippobjectiveid,fvsd_name,fvsd_objectivetitle,_fvsd_studentippgoal_value,fvsd_shorttermobjective,fvsd_learningstrategies,fvsd_assessmentprocedures,fvsd_objectiveprogress,fvsd_lastassessmentdate,fvsd_knowledgeunderstandingandskills,statecode,createdon" +
        (hasOrder ? ",fvsd_objectiveaddedorder,fvsd_objectivesortorder" : "") +
        $"&$filter=fvsd_studentippgoal/_fvsd_studentipp_value eq {planId:D}&$orderby=" +
        (hasOrder ? "fvsd_objectivesortorder asc,fvsd_objectiveaddedorder asc" : "createdon asc") + "&$top=5000";

    private async Task<IReadOnlyList<StudentPlanSignatureChoiceOption>> GoalChoicesAsync(string field, string type, CancellationToken ct)
    {
        using var choices = await GetJsonAsync($"EntityDefinitions(LogicalName='fvsd_studentippobjective')/Attributes(LogicalName='{field}')/Microsoft.Dynamics.CRM.{type}?$expand=OptionSet,GlobalOptionSet", ct);
        return ParseStudentPlanOralReadingFluencyOptions(choices.RootElement).Select(option => new StudentPlanSignatureChoiceOption(option.Value, option.Label)).ToArray();
    }

    internal static IReadOnlyList<StudentPlanGoal> ParseGoals(JsonElement goals, JsonElement objectives)
    {
        var children = objectives.GetProperty("value").EnumerateArray().Where(row => (ReadInteger(row, "statecode") ?? 0) == 0)
            .Select(row => (Parent: ReadGuid(row, "_fvsd_studentippgoal_value"), Record: new StudentPlanObjective(
                ReadGuid(row, "fvsd_studentippobjectiveid") ?? Guid.Empty, ReadString(row, "fvsd_name") ?? "Objective",
                ReadInteger(row, "fvsd_objectiveaddedorder") ?? 0, ReadInteger(row, "fvsd_objectivesortorder") ?? 0,
                ReadString(row, "fvsd_shorttermobjective") ?? "", ReadString(row, "fvsd_learningstrategies") ?? "",
                (ReadString(row, "fvsd_assessmentprocedures") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(value => int.Parse(value.Trim(), CultureInfo.InvariantCulture)).ToArray(),
                ReadInteger(row, "fvsd_objectiveprogress"), ReadString(row, "fvsd_lastassessmentdate"), ReadString(row, "@odata.etag"), ReadString(row, "fvsd_knowledgeunderstandingandskills"), Title: ReadString(row, "fvsd_objectivetitle"))))
            .ToArray();
        return goals.GetProperty("value").EnumerateArray().Where(row => (ReadInteger(row, "statecode") ?? 0) == 0)
            .Select(row => new StudentPlanGoal(ReadGuid(row, "fvsd_studentippgoalid") ?? Guid.Empty,
                ReadString(row, "fvsd_name") ?? "Goal", ReadInteger(row, "fvsd_goaladdedorder") ?? 0,
                ReadInteger(row, "fvsd_goalsortorder") ?? 0, ReadString(row, "fvsd_longtermgoal") ?? "",
                ReadString(row, "fvsd_parentorguardianresponsibilitiesoractions") ?? "", ReadString(row, "fvsd_goaldate"), ReadString(row, "@odata.etag"),
                children.Where(child => child.Parent == ReadGuid(row, "fvsd_studentippgoalid")).Select(child => child.Record)
                    .OrderBy(child => child.SortOrder).ThenBy(child => child.AddedOrder).ThenBy(child => child.Id).ToArray(), ReadGuid(row, "_fvsd_section_value"), ReadFormattedString(row, "_fvsd_section_value"), ReadString(row, "fvsd_learningoutcomes"), Title: ReadString(row, "fvsd_goaltitle")))
            .OrderBy(goal => goal.SortOrder).ThenBy(goal => goal.AddedOrder).ThenBy(goal => goal.Id).ToArray();
    }

    public async Task<StudentPlanGoalsResponse> ChangeStudentPlanGoalsAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        string currentSchoolYear, StudentPlanGoalsChange command, CancellationToken cancellationToken = default)
    {
        var ct = cancellationToken;
        var subject = await GetPlanSubjectAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId, ct);
        EnsureCurrentPlan(await GetPlanSchoolYearAsync(subject.StudentId, planId, ct), currentSchoolYear);
        var modules = await GetStudentPlanModulesAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId, planId, ct);
        var current = await LoadGoalsAsync(planId, GoalSections(modules), ct);
        using var parent = await GetJsonAsync($"fvsd_studentipps({planId:D})?$select=fvsd_name", ct);
        StudentPlanGoalRules.Version(command.PlanETag, ReadString(parent.RootElement, "@odata.etag"));
        // Every operation updates the same parent version atomically with its child writes.
        // This serializes concurrent creates, reorders and removals within this plan.
        var writes = new List<SignatureWrite> { new(HttpMethod.Patch, $"fvsd_studentipps({planId:D})",
            new Dictionary<string, object?> { ["fvsd_name"] = ReadString(parent.RootElement, "fvsd_name") }, command.PlanETag) };
        var goal = command.GoalId is {} goalId ? current.Goals.FirstOrDefault(row => row.Id == goalId)
            ?? throw new AssessmentWorkspaceAccessException("The selected goal does not belong to this plan.") : null;
        var objective = command.ObjectiveId is {} objectiveId ? goal?.Objectives.FirstOrDefault(row => row.Id == objectiveId)
            ?? throw new AssessmentWorkspaceAccessException("The selected objective does not belong to this goal.") : null;
        switch (command.Operation)
        {
            case "create-goal":
            {
                using var all = await GetAllJsonAsync(GoalQuery(planId), ct);
                var added = NextGoalOrder(all.RootElement, "fvsd_goaladdedorder");
                var payload = GoalPayload(command.Goal, current.GoalTitleMaxLength);
                ApplyGoalSection(payload, command.Goal!, current.SectionOptions ?? [], null);
                await ApplyLearningOutcomesAsync(payload, command.Goal!, null, ct);
                payload["fvsd_name"] = StudentPlanGoalRules.GoalName(ReadString(parent.RootElement, "fvsd_name") ?? throw new ArgumentException("The annual plan requires a name."), added);
                payload["fvsd_goaladdedorder"] = added;
                payload["fvsd_goalsortorder"] = checked(current.Goals.Select(row => row.SortOrder).DefaultIfEmpty().Max() + 1);
                payload["fvsd_studentipp@odata.bind"] = $"/fvsd_studentipps({planId:D})";
                writes.Add(new(HttpMethod.Post, "fvsd_studentippgoals", payload));
                break;
            }
            case "update-goal":
                RequireGoal(goal); StudentPlanGoalRules.Version(command.ETag, goal!.ETag);
                var goalPayload = GoalPayload(command.Goal, current.GoalTitleMaxLength);
                ApplyGoalSection(goalPayload, command.Goal!, current.SectionOptions ?? [], goal.SectionId);
                await ApplyLearningOutcomesAsync(goalPayload, command.Goal!, goal.LearningOutcomes, ct);
                writes.Add(new(HttpMethod.Patch, $"fvsd_studentippgoals({goal.Id:D})", goalPayload, command.ETag));
                break;
            case "remove-goal":
                RequireGoal(goal); StudentPlanGoalRules.Version(command.ETag, goal!.ETag);
                // Retain inactive rows as identity tombstones: added order is never reused.
                foreach (var child in goal.Objectives) writes.Add(Inactivate("fvsd_studentippobjectives", child.Id, child.ETag));
                writes.Add(Inactivate("fvsd_studentippgoals", goal.Id, command.ETag));
                AddOrderWrites(writes, "fvsd_studentippgoals", "fvsd_goalsortorder", current.Goals.Where(row => row.Id != goal.Id).Select(row => new StudentPlanSignatureOrderItem(row.Id, row.ETag)).ToArray());
                break;
            case "order-goals":
                StudentPlanGoalRules.Order(command.Order, current.Goals.Select(row => (row.Id, row.ETag)));
                AddOrderWrites(writes, "fvsd_studentippgoals", "fvsd_goalsortorder", command.Order!);
                break;
            case "create-objective":
            {
                RequireGoal(goal);
                if (!current.ObjectiveOrderingAvailable) throw new ArgumentException("Objective Added order and Sort order columns are not yet available. Finish publishing those columns before adding objectives.");
                using var all = await GetAllJsonAsync(ObjectiveQuery(planId, true), ct);
                var added = checked(all.RootElement.GetProperty("value").EnumerateArray().Where(row => ReadGuid(row, "_fvsd_studentippgoal_value") == goal!.Id).Select(row => ReadInteger(row, "fvsd_objectiveaddedorder") ?? 0).DefaultIfEmpty().Max() + 1);
                var payload = ObjectivePayload(command.Objective, current);
                await ApplyObjectiveKnowledgeAsync(payload, command.Objective!, goal!, null, ct);
                payload["fvsd_name"] = StudentPlanGoalRules.ObjectiveName(goal!.Name, added);
                payload["fvsd_objectiveaddedorder"] = added;
                payload["fvsd_objectivesortorder"] = checked(goal.Objectives.Select(row => row.SortOrder).DefaultIfEmpty().Max() + 1);
                payload["fvsd_studentippgoal@odata.bind"] = $"/fvsd_studentippgoals({goal.Id:D})";
                writes.Add(new(HttpMethod.Post, "fvsd_studentippobjectives", payload));
                break;
            }
            case "update-objective":
                RequireObjective(objective); StudentPlanGoalRules.Version(command.ETag, objective!.ETag);
                var objectivePayload = ObjectivePayload(command.Objective, current);
                await ApplyObjectiveKnowledgeAsync(objectivePayload, command.Objective!, goal!, objective.KnowledgeUnderstandingAndSkills, ct);
                writes.Add(new(HttpMethod.Patch, $"fvsd_studentippobjectives({objective.Id:D})", objectivePayload, command.ETag));
                break;
            case "remove-objective":
                RequireObjective(objective); StudentPlanGoalRules.Version(command.ETag, objective!.ETag);
                writes.Add(Inactivate("fvsd_studentippobjectives", objective.Id, command.ETag));
                if (current.ObjectiveOrderingAvailable) AddOrderWrites(writes, "fvsd_studentippobjectives", "fvsd_objectivesortorder", goal!.Objectives.Where(row => row.Id != objective.Id).Select(row => new StudentPlanSignatureOrderItem(row.Id, row.ETag)).ToArray());
                break;
            case "order-objectives":
                RequireGoal(goal);
                if (!current.ObjectiveOrderingAvailable) throw new ArgumentException("Publish the objective ordering columns before reordering objectives.");
                StudentPlanGoalRules.Order(command.Order, goal!.Objectives.Select(row => (row.Id, row.ETag)));
                AddOrderWrites(writes, "fvsd_studentippobjectives", "fvsd_objectivesortorder", command.Order!);
                break;
            default: throw new ArgumentException("Select a valid goal or objective action.");
        }
        try { await SendSignatureChangeSetAsync(writes, ct); }
        catch (AssessmentWorkspaceConflictException) { throw new AssessmentWorkspaceConflictException("Goals or objectives changed. Reload this section before saving again."); }
        return await LoadGoalsAsync(planId, GoalSections(modules), ct);
    }

    internal static IReadOnlyList<StudentPlanGoalSectionOption> GoalSections(StudentPlanModulesResponse modules) =>
        modules.Modules.Where(module => module.CanHaveGoals && (module.Available || module.Selected))
            .OrderBy(module => StudentPlanModuleOrder.Key(module.SortOrderKey, module.SortOrder), StudentPlanModuleOrder.Comparer)
            .Select(module => new StudentPlanGoalSectionOption(module.Id, module.Name, module.CurriculumId, module.CurriculumName)).ToArray();

    internal static void ApplyGoalSection(Dictionary<string, object?> payload, StudentPlanGoalInput input,
        IReadOnlyList<StudentPlanGoalSectionOption> options, Guid? existingSectionId)
    {
        // Older clients can update goal content without clearing a newly assigned section.
        if (!input.UpdateSection) return;
        if (input.SectionId is {} sectionId && (sectionId == Guid.Empty || sectionId != existingSectionId && !options.Any(option => option.Id == sectionId)))
            throw new ArgumentException("Select an available IPP section.");
        payload["fvsd_section@odata.bind"] = input.SectionId is {} id ? $"/fvsd_ippsections({id:D})" : null;
        // Learning outcomes are independently assigned by the forthcoming curriculum picker.
        // Content/section edits must never rewrite or clear that pipe-separated ID text.
    }

    internal static int NextGoalOrder(JsonElement rows, string field) => checked(rows.GetProperty("value").EnumerateArray().Select(row => ReadInteger(row, field) ?? 0).DefaultIfEmpty().Max() + 1);
    private static void RequireGoal(StudentPlanGoal? goal) { if (goal is null) throw new ArgumentException("Select a goal."); }
    private static void RequireObjective(StudentPlanObjective? objective) { if (objective is null) throw new ArgumentException("Select an objective."); }
    private static SignatureWrite Inactivate(string table, Guid id, string? eTag)
    {
        if (string.IsNullOrWhiteSpace(eTag)) throw new AssessmentWorkspaceConflictException("Reload this section before removing a record.");
        return new(HttpMethod.Patch, $"{table}({id:D})", new Dictionary<string, object?> { ["statecode"] = 1, ["statuscode"] = 2 }, eTag);
    }
    private static void AddOrderWrites(List<SignatureWrite> writes, string table, string field, IReadOnlyList<StudentPlanSignatureOrderItem> order)
    {
        for (var i = 0; i < order.Count; i++) writes.Add(new(HttpMethod.Patch, $"{table}({order[i].Id:D})", new Dictionary<string, object?> { [field] = i + 1 }, order[i].ETag));
    }
    internal static Dictionary<string, object?> GoalPayload(StudentPlanGoalInput? input, int titleMaxLength = 100)
    {
        if (input is null) throw new ArgumentException("Goal details are required.");
        var payload = new Dictionary<string, object?> { ["fvsd_longtermgoal"] = StudentPlanGoalRules.Text(input.Description, "Long-term goal", true),
            ["fvsd_parentorguardianresponsibilitiesoractions"] = StudentPlanGoalRules.Text(input.Responsibilities, "Parent or guardian responsibilities or actions"),
            ["fvsd_goaldate"] = input.GoalDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) };
        if (input.Title is not null) payload["fvsd_goaltitle"] = StudentPlanGoalRules.Title(input.Title, "Goal title", titleMaxLength);
        return payload;
    }
    internal static Dictionary<string, object?> ObjectivePayload(StudentPlanObjectiveInput? input, StudentPlanGoalsResponse current)
    {
        if (input is null) throw new ArgumentException("Objective details are required.");
        var procedures = (input.AssessmentProcedures ?? []).Distinct().Order().ToArray();
        if (procedures.Any(value => !current.AssessmentOptions.Any(option => option.Value == value))
            || input.Progress is {} progress && !current.ProgressOptions.Any(option => option.Value == progress))
            throw new ArgumentException("Select valid objective progress and assessment procedures.");
        var payload = new Dictionary<string, object?> { ["fvsd_shorttermobjective"] = StudentPlanGoalRules.Text(input.Description, "Short-term objective", true),
            ["fvsd_learningstrategies"] = StudentPlanGoalRules.Text(input.LearningStrategies, "Learning strategies"),
            ["fvsd_assessmentprocedures"] = procedures.Length == 0 ? null : string.Join(",", procedures),
            ["fvsd_objectiveprogress"] = input.Progress,
            ["fvsd_lastassessmentdate"] = input.LastAssessmentDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) };
        if (input.Title is not null) payload["fvsd_objectivetitle"] = StudentPlanGoalRules.Title(input.Title, "Objective title", current.ObjectiveTitleMaxLength);
        return payload;
    }
}
