namespace FVSDNexus.Api.Documents;

// Composition proofs only. The ELA child samples deliberately identify themselves
// as synthetic; their real content builders will replace these as they are added.
internal static class StudentPlanCurriculumSamples
{
    internal static IReadOnlyList<StudentPlanPrintGroup> Create()
    {
        StudentPlanBodyPrintBlock Child(string name, bool pageBreak) => new(name, pageBreak, (section, layout) => {
            var heading = StudentPlanPrintStyles.Heading(section, name, layout);
            section.AddParagraph("Synthetic composition sample for " + name + ". This verifies parent placement and child page-break controls only.");
            return heading;
        });
        StudentPlanBodyPrintBlock mathematics = new("Mathematics", false, (section, layout) =>
            StudentPlanMathematicsProgressionPrintBlock.Append(section, StudentPlanMathematicsSamples.Create(), layout, false, false, ""));
        return [
            StudentPlanElaPrintBlock.Compose([Child("Oral Reading Fluency (ORF)", false), Child("Word Study", false), Child("Writing Snapshot", false)]),
            StudentPlanMathematicsPrintBlock.Compose([mathematics, Child("Mathematics section comments", false)]),
            new("Screener Results", [new("Screener Results", false, (section, layout) =>
                StudentPlanScreenersPrintBlock.Append(section, StudentPlanScreenersSamples.Create(), layout, ""))])
        ];
    }
}
