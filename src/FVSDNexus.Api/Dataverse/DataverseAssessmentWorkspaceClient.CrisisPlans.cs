using System.Globalization;
using System.Text.Json;

namespace FVSDNexus.Api.Dataverse;

public sealed partial class DataverseAssessmentWorkspaceClient
{
    public async Task<StudentPlanBehaviourPlansResponse> ChangeStudentPlanCrisisManagementPlansAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        StudentCrisisManagementPlanChange command, CancellationToken cancellationToken = default)
    {
        var subject = await GetPlanSubjectAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, cancellationToken);
        var year = await GetPlanSchoolYearAsync(subject.StudentId, planId, cancellationToken);
        EnsureCurrentPlan(year, currentSchoolYear);
        var current = await LoadBehaviourPlansAsync(planId, year, currentSchoolYear, cancellationToken);
        var parent = current.BehaviourPlans.FirstOrDefault(row => row.Id == command.BehaviourPlanId)
            ?? throw new AssessmentWorkspaceAccessException("The selected Behaviour Plan does not belong to this IPP.");
        ValidateCrisisVersion(command.BehaviourPlanETag, parent.ETag);
        // Include inactive rows when allocating Added Order. Deleting an entry never
        // renames siblings or reuses its identity, matching Goals and Objectives.
        using var history = command.Operation == "create"
            ? await GetAllJsonAsync(CrisisManagementHistoryQuery(parent.Id), cancellationToken) : null;
        var writes = CrisisManagementWrites(parent, command, history?.RootElement);
        try { await SendSignatureChangeSetAsync(writes, cancellationToken); }
        catch (AssessmentWorkspaceConflictException)
        {
            throw new AssessmentWorkspaceConflictException("The Behaviour Plan or its crisis entries changed. Reload before saving again.");
        }
        return await LoadBehaviourPlansAsync(planId, year, currentSchoolYear, cancellationToken);
    }

    internal static string CrisisManagementHistoryQuery(Guid parentId) =>
        "fvsd_studentcrisismanagementplans?$select=fvsd_studentcrisismanagementplanid,fvsd_name," +
        "fvsd_addedorder,statecode&" + $"$filter=_fvsd_studentbehaviourplan_value eq {parentId:D}&$top=5000";

    internal static string CrisisManagementName(string parentName, int addedOrder)
    {
        if (addedOrder < 1) throw new ArgumentException("Crisis Management Plan Added Order must be positive.");
        var name = $"{parentName}|CMP{addedOrder.ToString("00", CultureInfo.InvariantCulture)}";
        return name.Length <= 300 ? name : throw new ArgumentException("The generated Crisis Management Plan name exceeds 300 characters.");
    }

    internal static Dictionary<string, object?> CrisisManagementPayload(StudentCrisisManagementPlanInput? input)
    {
        if (input is null) throw new ArgumentException("Crisis Management Plan details are required.");
        string Text(string? value, string label)
        {
            var text = value ?? "";
            if (text.Length > 4000) throw new ArgumentException($"{label} cannot exceed 4,000 characters, including formatting.");
            return text;
        }
        return new()
        {
            ["fvsd_behavior"] = Text(input.Behaviour, "Behaviour"),
            ["fvsd_trigger"] = Text(input.Trigger, "Trigger"),
            ["fvsd_effectivestrategy"] = Text(input.EffectiveStrategy, "Effective Strategy"),
            ["fvsd_effectiveconsequences"] = Text(input.EffectiveConsequences, "Effective Consequences")
        };
    }

    private static void ValidateCrisisVersion(string? requested, string? current)
    {
        if (string.IsNullOrWhiteSpace(requested) || requested != current
            || !requested.StartsWith("W/\"", StringComparison.Ordinal) || !requested.EndsWith('"')
            || requested.IndexOfAny(['\r', '\n']) >= 0)
            throw new AssessmentWorkspaceConflictException("The Behaviour Plan or its crisis entries changed. Reload before saving again.");
    }

    internal static IReadOnlyList<SignatureWrite> CrisisManagementWrites(StudentBehaviourPlan parent,
        StudentCrisisManagementPlanChange command, JsonElement? history = null)
    {
        if (parent.Id != command.BehaviourPlanId)
            throw new AssessmentWorkspaceAccessException("The crisis entry belongs to a different Behaviour Plan.");
        ValidateCrisisVersion(command.BehaviourPlanETag, parent.ETag);
        var rows = parent.CrisisManagementPlans;
        var entry = command.Id is {} id ? rows.FirstOrDefault(row => row.Id == id
            && row.BehaviourPlanId == parent.Id)
            ?? throw new AssessmentWorkspaceAccessException("The crisis entry does not belong to this Behaviour Plan.") : null;
        // Updating the parent ETag in the same atomic changeset serializes concurrent
        // creates, reorders, edits and deletions without overwriting draft form fields.
        var writes = new List<SignatureWrite> { new(HttpMethod.Patch,
            $"fvsd_studentbehaviourplans({parent.Id:D})", new Dictionary<string, object?> { ["fvsd_name"] = parent.Name }, parent.ETag) };
        const string table = "fvsd_studentcrisismanagementplans";
        switch (command.Operation)
        {
            case "create":
            {
                if (history is null) throw new ArgumentException("Reload crisis entry numbering before adding an entry.");
                var added = NextGoalOrder(history.Value, "fvsd_addedorder");
                var payload = CrisisManagementPayload(command.Entry);
                payload["fvsd_name"] = CrisisManagementName(parent.Name, added);
                payload["fvsd_addedorder"] = added;
                payload["fvsd_sortorder"] = checked(rows.Select(row => row.SortOrder).DefaultIfEmpty().Max() + 1);
                payload["fvsd_studentbehaviourplan@odata.bind"] = $"/fvsd_studentbehaviourplans({parent.Id:D})";
                writes.Add(new(HttpMethod.Post, table, payload));
                break;
            }
            case "update":
                if (entry is null) throw new ArgumentException("Select a Crisis Management Plan.");
                ValidateCrisisVersion(command.ETag, entry.ETag);
                var updated = CrisisManagementPayload(command.Entry);
                updated["fvsd_name"] = CrisisManagementName(parent.Name, entry.AddedOrder);
                writes.Add(new(HttpMethod.Patch, $"{table}({entry.Id:D})", updated, command.ETag));
                break;
            case "delete":
                if (entry is null) throw new ArgumentException("Select a Crisis Management Plan.");
                ValidateCrisisVersion(command.ETag, entry.ETag);
                writes.Add(Inactivate(table, entry.Id, command.ETag));
                AddOrderWrites(writes, table, "fvsd_sortorder", rows.Where(row => row.Id != entry.Id)
                    .Select(row => new StudentPlanSignatureOrderItem(row.Id, row.ETag)).ToArray());
                break;
            case "order":
                if (command.Order is null || command.Order.Count != rows.Count
                    || command.Order.Select(row => row.Id).Distinct().Count() != rows.Count
                    || command.Order.Any(row => !rows.Any(current => current.Id == row.Id)))
                    throw new ArgumentException("The new order must contain each crisis entry exactly once.");
                foreach (var item in command.Order) ValidateCrisisVersion(item.ETag, rows.Single(row => row.Id == item.Id).ETag);
                AddOrderWrites(writes, table, "fvsd_sortorder", command.Order);
                break;
            default: throw new ArgumentException("Select a valid Crisis Management Plan action.");
        }
        return writes;
    }
}
