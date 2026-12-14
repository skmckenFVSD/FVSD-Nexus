using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

// Synthetic layout proofs only; no Dataverse reads or student records.
internal static class StudentPlanReflectionTransitionPrintSamples
{
    internal static StudentPlanReflectionTransitionResponse Create(bool stress = false)
    {
        var plan = Guid.NewGuid();
        string Rich(string label) => string.Concat(Enumerable.Range(1, stress ? 30 : 1).Select(index =>
            $"<p><strong>{label} {index}.</strong> Review the student's progress with the team. Use agreed strategies and <em>consistent support</em> in familiar activities.</p>"))
            + "<ul><li>Recognize progress and strengths.</li><li>Plan the next steps together.</li></ul>" + $"<p>{label} END MARKER</p>";
        return new(plan, "2026 / 2027", false, [new(Guid.NewGuid(), plan, "Synthetic IPP|RT", true,
            Rich("SUCCESS"), "<p><br></p>", Rich("ONGOING SUPPORT"), "<div>&nbsp;</div>", "",
            Rich("RECOMMENDATIONS"), Rich("TRANSITION"), "W/\"1\"")]);
    }

    internal static IReadOnlyList<StudentPlanBodyPrintBlock> Blocks(bool behaviourIncluded, bool requestedBreak,
        bool details, bool stress = false, bool empty = false)
    {
        var blocks = new List<StudentPlanBodyPrintBlock> {
            new("Synthetic preceding module", false, (section, _) => section.AddParagraph("PRECEDING MODULE END"), "Progress")
        };
        if (behaviourIncluded)
            blocks.Add(new("Behaviour Plan", false, (section, layout) => {
                var heading = StudentPlanPrintStyles.Heading(section, "Behaviour Plan", layout);
                section.AddParagraph("BEHAVIOUR PLAN END");
                return heading;
            }, "Complexity"));
        var reflection = Create(stress);
        if (empty) reflection = reflection with { Records = [] };
        blocks.Add(new(StudentPlanReflectionTransitionPrintBlock.ModuleName, requestedBreak,
            (section, layout) => StudentPlanReflectionTransitionPrintBlock.Append(section, reflection, layout, details,
                "Reflection on progress and planning for the next stage."), "Complexity"));
        blocks.Add(new("Following module", false, (section, _) => section.AddParagraph("FOLLOWING MODULE START"), "Complexity"));
        return blocks;
    }
}
