using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

// Synthetic layout proofs only; no student data or Dataverse calls.
internal static class StudentPlanBehaviourPlanPrintSamples
{
    internal static IReadOnlyList<StudentPlanPrintGroup> Commentary(bool inline)
    {
        var behaviour = StudentPlanCommentsPrintSamples.Module(Guid.NewGuid(), "Behaviour Plan", 5)
            with { SortOrderKey = "05-01", ModuleGrouping = "Complexity", ModuleGroupingOrder = 5 };
        var comments = StudentPlanCommentsPrintSamples.Module(Guid.NewGuid(), StudentPlanCommentsPrintBlock.ModuleName, 6)
            with { SortOrderKey = "06-01", ModuleGrouping = "Commentary", ModuleGroupingOrder = 6 };
        var strengths = StudentPlanCommentsPrintSamples.Module(Guid.NewGuid(), "Strengths", 4)
            with { SortOrderKey = "04-02", ModuleGrouping = "Progress", ModuleGroupingOrder = 4 };
        StudentPlanModuleState[] modules = [comments, behaviour, strengths];
        var response = StudentPlanCommentsPrintSamples.Create("general");
        response = response with { Comments = [response.Comments[0], response.Comments[1] with {
            SectionId = behaviour.Id, CommentsAndNextSteps = "BEHAVIOUR ASSIGNED COMMENT"
        }] };
        var builders = new Dictionary<Guid, StudentPlanBodyPrintBlock> {
            [strengths.Id] = new("Strengths", false, (section, _) => section.AddParagraph("PROGRESS END")),
            [behaviour.Id] = new("Behaviour Plan", false, (section, layout) =>
                StudentPlanBehaviourPlanPrintBlock.Append(section, Create(), layout, false, "Behaviour support."))
        };
        builders = StudentPlanCommentsPrintBlock.Place(builders, comments,
            StudentPlanCommentsPrintBlock.Prepare(response, modules), inline, false, requestedBreak: false);
        var groups = StudentPlanPrintComposition.Compose(StudentPlanDocumentSections.Compose(modules), builders);
        var missing = StudentPlanWritingSnapshotSamples.Create().Snapshots.Single(snapshot => snapshot.CommentDate!.Value.Day == 3);
        return StudentPlanWritingSnapshotPrintBlock.WithAttachments(groups,
            [new(missing, 5, [], "No sample file is attached.", true)], breakBefore: false);
    }

    internal static StudentPlanBehaviourPlansResponse Create(bool stress = false)
    {
        var planId = Guid.NewGuid(); var id = Guid.NewGuid();
        var name = "Demo IPP|BP|12142026";
        string Rich(string label) => stress
            ? string.Concat(Enumerable.Range(1, 22).Select(index => $"<p><strong>{label} {index}.</strong> Practise agreed strategies in familiar activities. Review observations with the team and adapt supports to the student's needs.</p>")) + $"<p>{label} END MARKER</p>"
            : $"<p><strong>{label}.</strong> Use calm, consistent language and <em>agreed supports</em>.</p><ul><li>Offer a clear next step.</li><li>Review the response together.</li></ul>";
        var children = new[] { (Added: 4, Sort: 1), (Added: 2, Sort: 2) }.Select(order => new StudentCrisisManagementPlan(
            Guid.NewGuid(), $"{name}|CMP{order.Added:00}", id, order.Added, order.Sort,
            Rich("BEHAVIOUR"), "<p><br></p>", Rich("STRATEGY"), Rich("CONSEQUENCES"), "W/\"1\"")).ToArray();
        if (stress) children = [children[0] with { Trigger = Rich("TRIGGER") }];
        var parent = new StudentBehaviourPlan(id, name, planId, "2026-12-14", null,
            Rich("KEY UNDERSTANDINGS"), "<div>&nbsp;</div>", "", Rich("ENCOURAGEMENT"),
            "", "", Rich("FAMILY INVOLVEMENT"), "W/\"1\"", children);
        return new(planId, [parent], "2026 / 2027", false);
    }
}
