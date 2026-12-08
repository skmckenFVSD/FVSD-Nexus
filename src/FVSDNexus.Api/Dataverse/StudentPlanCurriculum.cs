using System.Globalization;
using System.Text.Json;

namespace FVSDNexus.Api.Dataverse;

public sealed record StudentPlanCurriculumItem(Guid Id, string Name, string Title, string Description, decimal SortOrder,
    Guid? CurriculumId = null, string? CurriculumName = null, int? Grade = null, string? GradeLabel = null,
    bool Active = true, string? OrganizingIdeaTitle = null, Guid? LearningOutcomeId = null,
    string? Knowledge = null, string? Understanding = null, string? SkillsAndProcedures = null);

public sealed partial class DataverseAssessmentWorkspaceClient
{
    internal const string OutcomeGradeExpand = "&$expand=fvsd_guidingquestion($select=fvsd_albertaeducationguidingquestionid;$expand=fvsd_organizingidea($select=fvsd_grade))";
    internal const string KnowledgeSelect = "fvsd_albertaeducationknowledgeid,fvsd_name,fvsd_title,fvsd_sortorder,_fvsd_learningoutcome_value,statecode,fvsd_knowledge,fvsd_understanding,fvsd_skillsandprocedures";
    public async Task<IReadOnlyList<StudentPlanCurriculumItem>> GetStudentPlanCurriculumAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper, Guid teacherSectionId,
        Guid studentId, Guid planId, string level, Guid? parentId, CancellationToken cancellationToken = default, Guid? curriculumId = null, int? grade = null)
    {
        var subject = await GetPlanSubjectAsync(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId, cancellationToken);
        await GetPlanSchoolYearAsync(subject.StudentId, planId, cancellationToken);
        var (table, id, parent) = CurriculumLevel(level);
        var filter = CurriculumFilter(level, parentId, curriculumId, grade);
        var extra = level == "ideas" ? ",_fvsd_curriculum_value,fvsd_grade" : "";
        var fields = level == "knowledge" ? KnowledgeSelect : $"{id},fvsd_name,fvsd_title,fvsd_description,fvsd_sortorder{extra}";
        var expand = level == "questions" ? "&$expand=fvsd_organizingidea($select=fvsd_title)" : level == "outcomes" ? OutcomeGradeExpand : "";
        using var rows = await GetAllJsonAsync($"{table}?$select={fields}&$filter={Uri.EscapeDataString(filter)}{expand}", cancellationToken);
        return ParseCurriculum(rows.RootElement, id);
    }

    internal static string CurriculumFilter(string level, Guid? parentId, Guid? curriculumId, int? grade)
    {
        var (_, _, parent) = CurriculumLevel(level);
        if (grade is < 0 or > 14) throw new ArgumentException("Choose a valid grade.");
        if (level == "questions" && parentId is null)
        {
            if (curriculumId is null || curriculumId == Guid.Empty || grade is null) throw new ArgumentException("Choose curriculum and grade first.");
            return $"statecode eq 0 and fvsd_organizingidea/statecode eq 0 and fvsd_organizingidea/_fvsd_curriculum_value eq {curriculumId:D} and fvsd_organizingidea/fvsd_grade eq {grade}";
        }
        if (parent is not null && (parentId is null || parentId == Guid.Empty)) throw new ArgumentException("Choose the parent curriculum item first.");
        return "statecode eq 0" + (parent is not null ? $" and _{parent}_value eq {parentId:D}" : "");
    }

    private async Task<IReadOnlyList<StudentPlanSignatureChoiceOption>> LoadCurriculumGradesAsync(CancellationToken ct)
    {
        using var document = await GetJsonAsync("EntityDefinitions(LogicalName='fvsd_albertaeducationorganizingidea')/Attributes(LogicalName='fvsd_grade')/Microsoft.Dynamics.CRM.PicklistAttributeMetadata?$expand=OptionSet,GlobalOptionSet", ct);
        return ParseStudentPlanOralReadingFluencyOptions(document.RootElement).Select(option => new StudentPlanSignatureChoiceOption(option.Value, option.Label)).ToArray();
    }

    internal static (string Table, string Id, string? Parent) CurriculumLevel(string level) => level switch
    {
        "ideas" => ("fvsd_albertaeducationorganizingideas", "fvsd_albertaeducationorganizingideaid", null),
        "questions" => ("fvsd_albertaeducationguidingquestions", "fvsd_albertaeducationguidingquestionid", "fvsd_organizingidea"),
        "outcomes" => ("fvsd_albertaeducationlearningoutcomes", "fvsd_albertaeducationlearningoutcomeid", "fvsd_guidingquestion"),
        "knowledge" => ("fvsd_albertaeducationknowledges", "fvsd_albertaeducationknowledgeid", "fvsd_learningoutcome"),
        _ => throw new ArgumentException("Choose a valid curriculum level.")
    };

    internal static IReadOnlyList<StudentPlanCurriculumItem> ParseCurriculum(JsonElement rows, string id) => rows.GetProperty("value").EnumerateArray()
        .Where(row => ReadGuid(row, id) is not null).Select(row => new StudentPlanCurriculumItem(ReadGuid(row, id)!.Value,
            ReadString(row, "fvsd_name") ?? "Curriculum item", ReadString(row, "fvsd_title") ?? "",
            ReadString(row, "fvsd_description") ?? "",
            decimal.TryParse(ReadString(row, "fvsd_sortorder"), NumberStyles.Number, CultureInfo.InvariantCulture, out var order) ? order : decimal.MaxValue,
            ReadGuid(row, "_fvsd_curriculum_value"), ReadFormattedString(row, "_fvsd_curriculum_value"), ReadInteger(CurriculumGradeRow(row), "fvsd_grade"),
            ReadFormattedString(CurriculumGradeRow(row), "fvsd_grade"), (ReadInteger(row, "statecode") ?? 0) == 0, ReadString(row, "fvsd_organizingidea", "fvsd_title"), ReadGuid(row, "_fvsd_learningoutcome_value"), ReadString(row, "fvsd_knowledge"), ReadString(row, "fvsd_understanding"), ReadString(row, "fvsd_skillsandprocedures")))
        .OrderBy(item => item.SortOrder).ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();

    private static JsonElement CurriculumGradeRow(JsonElement row) =>
        row.TryGetProperty("fvsd_guidingquestion", out var question) && question.ValueKind == JsonValueKind.Object
        && question.TryGetProperty("fvsd_organizingidea", out var idea) && idea.ValueKind == JsonValueKind.Object ? idea : row;

    internal static IReadOnlyList<Guid> ReadOutcomeIds(string? value) => (value ?? "").Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Select(token => Guid.TryParse(token, out var id) ? (Guid?)id : null).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();

    internal static string? SerializeOutcomeIds(IReadOnlyList<Guid> ids)
    {
        if (ids.Any(id => id == Guid.Empty)) throw new ArgumentException("Select valid learning outcomes.");
        var text = string.Join("|", ids.Distinct().Select(id => id.ToString("D")));
        if (text.Length > 4000) throw new ArgumentException("The selected learning outcomes exceed the field's 4,000-character limit.");
        return text.Length == 0 ? null : text;
    }

    private async Task<IReadOnlyList<StudentPlanCurriculumItem>> LoadAssignedOutcomesAsync(IReadOnlyList<Guid> ids, CancellationToken ct, bool activeOnly = false)
    {
        if (activeOnly)
        {
            // Dataverse limits filters traversing multiple lookup levels. Validate each stage with flat queries.
            var outcomes = await LoadActiveCurriculumRowsAsync("fvsd_albertaeducationlearningoutcomes", "fvsd_albertaeducationlearningoutcomeid", ids,
                "fvsd_name,fvsd_title,fvsd_description,fvsd_sortorder,_fvsd_guidingquestion_value", ct);
            var questions = await LoadActiveCurriculumRowsAsync("fvsd_albertaeducationguidingquestions", "fvsd_albertaeducationguidingquestionid",
                outcomes.Select(row => ReadGuid(row, "_fvsd_guidingquestion_value")).OfType<Guid>().ToArray(), "_fvsd_organizingidea_value", ct);
            var ideas = await LoadActiveCurriculumRowsAsync("fvsd_albertaeducationorganizingideas", "fvsd_albertaeducationorganizingideaid",
                questions.Select(row => ReadGuid(row, "_fvsd_organizingidea_value")).OfType<Guid>().ToArray(), "fvsd_name", ct);
            var ideaIds = ideas.Select(row => ReadGuid(row, "fvsd_albertaeducationorganizingideaid")).OfType<Guid>().ToHashSet();
            var questionIds = questions.Where(row => ReadGuid(row, "_fvsd_organizingidea_value") is {} idea && ideaIds.Contains(idea))
                .Select(row => ReadGuid(row, "fvsd_albertaeducationguidingquestionid")).OfType<Guid>().ToHashSet();
            var eligible = outcomes.Where(row => ReadGuid(row, "_fvsd_guidingquestion_value") is {} question && questionIds.Contains(question));
            return ParseCurriculum(JsonSerializer.SerializeToElement(new { value = eligible }), "fvsd_albertaeducationlearningoutcomeid");
        }
        var result = new List<StudentPlanCurriculumItem>();
        foreach (var batch in ids.Distinct().Chunk(40))
        {
            var filter = "(" + string.Join(" or ", batch.Select(id => $"fvsd_albertaeducationlearningoutcomeid eq {id:D}")) + ")";
            using var rows = await GetAllJsonAsync("fvsd_albertaeducationlearningoutcomes?$select=fvsd_albertaeducationlearningoutcomeid,fvsd_name,fvsd_title,fvsd_description,fvsd_sortorder,statecode&$filter=" + Uri.EscapeDataString(filter) + OutcomeGradeExpand, ct);
            result.AddRange(ParseCurriculum(rows.RootElement, "fvsd_albertaeducationlearningoutcomeid"));
        }
        return result;
    }

    private async Task<IReadOnlyList<JsonElement>> LoadActiveCurriculumRowsAsync(string table, string idField,
        IReadOnlyList<Guid> ids, string fields, CancellationToken ct)
    {
        var rows = new List<JsonElement>();
        foreach (var batch in ids.Distinct().Chunk(40))
        {
            var filter = "statecode eq 0 and (" + string.Join(" or ", batch.Select(id => $"{idField} eq {id:D}")) + ")";
            using var document = await GetAllJsonAsync($"{table}?$select={idField},{fields}&$filter={Uri.EscapeDataString(filter)}", ct);
            rows.AddRange(document.RootElement.GetProperty("value").EnumerateArray().Select(row => row.Clone()));
        }
        return rows;
    }

    private async Task ApplyLearningOutcomesAsync(Dictionary<string, object?> payload, StudentPlanGoalInput input, string? existing, CancellationToken ct)
    {
        if (input.LearningOutcomeIds is null) return; // Omitted means preserve, [] means explicitly clear.
        var text = SerializeOutcomeIds(input.LearningOutcomeIds);
        if ((existing ?? "").Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Any(token => !Guid.TryParse(token, out _)))
            throw new ArgumentException("The existing outcome references need correction before changing the assigned outcomes. Other goal fields can still be updated.");
        var retained = ReadOutcomeIds(existing).ToHashSet();
        var added = input.LearningOutcomeIds.Distinct().Where(id => !retained.Contains(id)).ToArray();
        var available = await LoadAssignedOutcomesAsync(added, ct, true);
        if (added.Any(id => !available.Any(item => item.Id == id))) throw new ArgumentException("One or more selected learning outcomes are no longer available. Reopen the curriculum picker.");
        payload["fvsd_learningoutcomes"] = text;
    }
}
