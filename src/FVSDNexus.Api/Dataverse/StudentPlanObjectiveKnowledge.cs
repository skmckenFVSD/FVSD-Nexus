namespace FVSDNexus.Api.Dataverse;

public sealed partial class DataverseAssessmentWorkspaceClient
{
    private async Task<IReadOnlyList<StudentPlanCurriculumItem>> LoadAssignedKnowledgeAsync(IReadOnlyList<Guid> ids, CancellationToken ct, bool activeOnly = false)
    {
        var result = new List<StudentPlanCurriculumItem>();
        foreach (var batch in ids.Distinct().Chunk(40))
        {
            var filter = "(" + string.Join(" or ", batch.Select(id => $"fvsd_albertaeducationknowledgeid eq {id:D}")) + ")";
            if (activeOnly) filter += " and statecode eq 0";
            using var rows = await GetAllJsonAsync($"fvsd_albertaeducationknowledges?$select={KnowledgeSelect}&$filter=" + Uri.EscapeDataString(filter), ct);
            result.AddRange(ParseCurriculum(rows.RootElement, "fvsd_albertaeducationknowledgeid"));
        }
        return result;
    }

    private async Task ApplyObjectiveKnowledgeAsync(Dictionary<string, object?> payload, StudentPlanObjectiveInput input,
        StudentPlanGoal goal, string? existing, CancellationToken ct)
    {
        if (input.KnowledgeIds is null) return;
        var text = SerializeKnowledgeIds(input.KnowledgeIds);
        if ((existing ?? "").Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Any(token => !Guid.TryParse(token, out _)))
            throw new ArgumentException("The existing curriculum references need correction before changing the assigned knowledge, understanding and skills. Other objective fields can still be updated.");
        var retained = ReadOutcomeIds(existing);
        var added = input.KnowledgeIds.Distinct().Except(retained).ToArray();
        var available = await LoadAssignedKnowledgeAsync(added, ct, true);
        var activeOutcomes = await LoadAssignedOutcomesAsync(available.Select(item => item.LearningOutcomeId).OfType<Guid>().Distinct().ToArray(), ct, true);
        available = available.Where(item => activeOutcomes.Any(outcome => outcome.Id == item.LearningOutcomeId)).ToArray();
        ValidateObjectiveKnowledge(input.KnowledgeIds, retained, ReadOutcomeIds(goal.LearningOutcomes), available);
        payload["fvsd_knowledgeunderstandingandskills"] = text;
    }

    internal static void ValidateObjectiveKnowledge(IReadOnlyList<Guid> requested, IReadOnlyList<Guid> retained,
        IReadOnlyList<Guid> goalOutcomes, IReadOnlyList<StudentPlanCurriculumItem> available)
    {
        foreach (var id in requested.Distinct().Except(retained))
        {
            var item = available.FirstOrDefault(item => item.Id == id);
            if (item is null || !item.Active || item.LearningOutcomeId is not {} parent || !goalOutcomes.Contains(parent))
                throw new ArgumentException("Choose knowledge, understanding and skills from learning outcomes assigned to this goal. Reopen the picker to refresh the choices.");
        }
    }

    internal static string? SerializeKnowledgeIds(IReadOnlyList<Guid> ids)
    {
        if (ids.Any(id => id == Guid.Empty)) throw new ArgumentException("Select valid knowledge, understanding and skills items.");
        var text = string.Join("|", ids.Distinct().Select(id => id.ToString("D")));
        if (text.Length > 4000) throw new ArgumentException("The selected knowledge, understanding and skills exceed the field's 4,000-character limit.");
        return text.Length == 0 ? null : text;
    }
}
