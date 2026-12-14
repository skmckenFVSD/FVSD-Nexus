using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanReflectionTransitionPrintBlock
{
    internal const string ModuleName = "Reflection and Transition";
    internal static string Missing(string label) => $"No {label} details defined.";

    internal static Table Append(Section section, StudentPlanReflectionTransitionResponse response,
        StudentPlanPrintLayout layout, bool details, string description)
    {
        var first = Heading(section, ModuleName, layout);
        if (!string.IsNullOrWhiteSpace(description) && !string.Equals(description.Trim(), ModuleName, StringComparison.OrdinalIgnoreCase))
            ModuleDescription(section.AddParagraph(description), layout);
        var records = response.Records.Where(record => record.IsActive).ToArray();
        if (records.Length == 0) Paragraph(section, Missing(ModuleName), layout);
        foreach (var (record, index) in records.Select((record, index) => (record, index)))
        {
            // Normally one plan per IPP. Keep any legacy duplicates distinct rather than omitting content.
            if (records.Length > 1) Heading(section, $"Reflection and Transition Plan {index + 1}", layout);
            foreach (var field in Fields(record))
            {
                var paragraphs = StudentPlanRichText.Paragraphs(field.Value);
                if (!details && paragraphs.Count == 0) continue;
                SmallHeading(section, field.Label);
                if (paragraphs.Count == 0) Paragraph(section, Missing(field.Label), layout);
                else foreach (var runs in paragraphs)
                {
                    var text = section.AddParagraph();
                    Style(text, layout.BodyFontPoints, false, Ink);
                    text.Format.SpaceAfter = layout.CellPaddingPoints;
                    StudentPlanRichText.Append(text, runs);
                }
            }
        }
        return first;
    }

    internal static IReadOnlyList<(string Label, string Value)> Fields(StudentReflectionTransition record) => [
        ("Areas of success", record.AreasOfSuccess),
        ("Strategies that worked well", record.StrategiesThatWorkedWell),
        ("Goals and objectives requiring ongoing support", record.GoalsAndObjectivesRequiringOngoingSupport),
        ("Behaviour issues", record.BehaviourIssues),
        ("Behaviour strategies attempted and effective", record.BehaviourStrategiesAttemptedAndEffective),
        ("Recommendations", record.Recommendations),
        ("Transition plan", record.TransitionPlan)
    ];

    private static void Paragraph(Section section, string value, StudentPlanPrintLayout layout)
    {
        var paragraph = section.AddParagraph(value);
        Style(paragraph, layout.BodyFontPoints, false, Muted);
        paragraph.Format.SpaceAfter = layout.CellPaddingPoints;
    }
}
