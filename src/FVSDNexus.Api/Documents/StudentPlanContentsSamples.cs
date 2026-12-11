using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanContentsSamples
{
    internal static IReadOnlyList<StudentPlanPrintGroup> Stress() => Enumerable.Range(1, 90)
        .Select(index => {
            var name = $"Module {index:D3}: Learning evidence, classroom strategies and individual supports for planning, assessment and review across the student's educational program";
            var grouping = index <= 35 ? "Literacy" : index <= 65 ? "Numeracy" : "Progress";
            StudentPlanBodyPrintBlock block = new(name, false, (section, layout) => {
                var title = Heading(section, name, layout);
                section.AddParagraph($"CONTENTS TARGET {index:D3}: Synthetic pagination evidence only.");
                return title;
            }, grouping);
            return new StudentPlanPrintGroup(name, [block]);
        }).ToArray();
}
