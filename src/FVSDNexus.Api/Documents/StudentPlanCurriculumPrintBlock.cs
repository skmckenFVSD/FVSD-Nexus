namespace FVSDNexus.Api.Documents;

// A parent arranges reusable child builders; children keep their own controls,
// and the compiler remains responsible for page size and orientation boundaries.
internal sealed record StudentPlanPrintGroup(string Name, IReadOnlyList<StudentPlanBodyPrintBlock> Blocks,
    bool IsCurriculum = false);

internal static class StudentPlanElaPrintBlock
{
    internal static StudentPlanPrintGroup Compose(IReadOnlyList<StudentPlanBodyPrintBlock> blocks) =>
        new(StudentPlanDocumentSections.EnglishLanguageArts, blocks, true);
}

internal static class StudentPlanMathematicsPrintBlock
{
    internal static StudentPlanPrintGroup Compose(IReadOnlyList<StudentPlanBodyPrintBlock> blocks) =>
        new(StudentPlanDocumentSections.Mathematics, blocks, true);
}

internal static class StudentPlanPrintComposition
{
    internal static IReadOnlyList<StudentPlanPrintGroup> Compose(IReadOnlyList<StudentPlanDocumentSection> sections,
        IReadOnlyDictionary<Guid, StudentPlanBodyPrintBlock> builders)
    {
        var result = new List<StudentPlanPrintGroup>();
        var emitted = new HashSet<Guid>();
        foreach (var section in sections.Where(section => section.Key != "opening"))
        {
            var blocks = section.Modules.Where(module => builders.ContainsKey(module.Id) && emitted.Add(module.Id))
                .Select(module => builders[module.Id] with { ModuleGrouping = module.ModuleGrouping }).ToArray();
            // Pending child builders must not create a misleading empty heading.
            if (blocks.Length == 0) continue;
            result.Add(section.CurriculumName switch {
                StudentPlanDocumentSections.EnglishLanguageArts => StudentPlanElaPrintBlock.Compose(blocks),
                StudentPlanDocumentSections.Mathematics => StudentPlanMathematicsPrintBlock.Compose(blocks),
                _ => new(section.Modules[0].Name, blocks)
            });
        }
        return result;
    }
}
