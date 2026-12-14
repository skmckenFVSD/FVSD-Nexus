using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanBehaviourPlanPrintBlock
{
    internal const string ModuleName = "Behaviour Plan";
    internal static string Missing(string label) => $"No {label} details defined.";
    internal const string NoItems = "No Crisis Management Items Assigned.";

    internal static Table Append(Section section, StudentPlanBehaviourPlansResponse response,
        StudentPlanPrintLayout layout, bool details, string description)
    {
        var first = Heading(section, ModuleName, layout);
        if (!string.IsNullOrWhiteSpace(description)) ModuleDescription(section.AddParagraph(description), layout);
        if (response.BehaviourPlans.Count == 0)
        {
            Paragraph(section, Missing(ModuleName), layout, muted: true);
            Crisis(section, [], layout);
        }
        foreach (var (plan, index) in response.BehaviourPlans.Select((plan, index) => (plan, index)))
        {
            var heading = Table(section, ContentWidthFor(section));
            heading.TopPadding = heading.BottomPadding = layout.CellPaddingPoints;
            heading.Format.KeepWithNext = true;
            var title = heading.AddRow();
            title.Shading.Color = Blue;
            Style(title[0].AddParagraph($"Behaviour Plan {index + 1}"), layout.BodyFontPoints + 1, true, Colors.White);
            var dates = new[] { (Label: "Date started", Value: plan.StartDate), (Label: "Date finished", Value: plan.EndDate) }
                .Where(field => details || !string.IsNullOrWhiteSpace(field.Value)).ToArray();
            if (dates.Length > 0)
            {
                var table = Table(section, Enumerable.Repeat(ContentWidthFor(section) / dates.Length, dates.Length).ToArray());
                table.TopPadding = table.BottomPadding = layout.CellPaddingPoints;
                var row = table.AddRow();
                row.Shading.Color = Color.Parse("#F2F8FA");
                for (var col = 0; col < dates.Length; col++)
                {
                    Style(row[col].AddParagraph(dates[col].Label), layout.BodyFontPoints - 1, true, Ink);
                    Style(row[col].AddParagraph(string.IsNullOrWhiteSpace(dates[col].Value)
                        ? Missing(dates[col].Label) : CalendarDate(dates[col].Value)), layout.BodyFontPoints, false, Ink);
                }
            }
            foreach (var field in Fields(plan))
            {
                var paragraphs = StudentPlanRichText.Paragraphs(field.Value);
                if (!details && paragraphs.Count == 0) continue;
                SmallHeading(section, field.Label);
                if (paragraphs.Count == 0) Paragraph(section, Missing(field.Label), layout, muted: true);
                else foreach (var runs in paragraphs)
                {
                    var text = section.AddParagraph();
                    Style(text, layout.BodyFontPoints, false, Ink);
                    text.Format.SpaceAfter = layout.CellPaddingPoints;
                    StudentPlanRichText.Append(text, runs);
                }
            }
            Crisis(section, plan.CrisisManagementPlans, layout);
            var gap = section.AddParagraph();
            gap.Format.Font.Size = 1;
            gap.Format.SpaceAfter = layout.BodyFontPoints;
        }
        return first;
    }

    internal static IReadOnlyList<(string Label, string Value)> Fields(StudentBehaviourPlan plan) => [
        ("Key understandings", plan.KeyUnderstandings),
        ("Antecedent events", plan.AntecedentEvents),
        ("Warning signs", plan.WarningSigns),
        ("Encouragement of appropriate strategies", plan.EncouragementOfAppropriateStrategies),
        ("Plan for involving parents", plan.PlanForInvolvingParents),
        ("Help peers learn", plan.HelpPeersLearn),
        ("Additional supports", plan.AdditionalSupports)
    ];

    private static void Crisis(Section section, IReadOnlyList<StudentCrisisManagementPlan> items, StudentPlanPrintLayout layout)
    {
        Heading(section, "Crisis Management Plan", layout);
        if (items.Count == 0) { Paragraph(section, NoItems, layout, muted: true); return; }
        foreach (var item in items.OrderBy(row => row.SortOrder).ThenBy(row => row.AddedOrder).ThenBy(row => row.Id))
        {
            string[] labels = ["Behaviour", "Trigger", "Effective strategy", "Effective consequences"];
            string[] values = [item.Behaviour, item.Trigger, item.EffectiveStrategy, item.EffectiveConsequences];
            var table = Table(section, Enumerable.Repeat(ContentWidthFor(section) / 4, 4).ToArray());
            table.TopPadding = table.BottomPadding = layout.CellPaddingPoints;
            var title = table.AddRow();
            title.HeadingFormat = true;
            title.KeepWith = 2;
            title[0].MergeRight = 3;
            title.Shading.Color = Color.Parse("#E1F1ED");
            Style(title[0].AddParagraph($"Plan Item {item.AddedOrder:00}"), layout.BodyFontPoints, true, Ink);
            var headings = table.AddRow();
            headings.HeadingFormat = true;
            headings.Shading.Color = Color.Parse("#F2F8FA");
            for (var col = 0; col < 4; col++)
                Style(headings[col].AddParagraph(labels[col]), layout.BodyFontPoints - 1, true, Ink);
            var sources = values.Select((value, col) => StudentPlanRichText.Paragraphs(value).Count == 0 ? Missing(labels[col]) : value).ToArray();
            // Independent line flow avoids clipping a long rich-text cell and
            // repeats the item/column headers on continuation pages.
            table.Tag = new StudentPlanCurriculumColumnFlow(sources, layout.BodyFontPoints - 1);
            var gap = section.AddParagraph();
            gap.Format.Font.Size = 1;
            gap.Format.SpaceAfter = layout.CellPaddingPoints;
        }
    }

    private static void Paragraph(Section section, string value, StudentPlanPrintLayout layout, bool muted)
    {
        var text = section.AddParagraph(value);
        Style(text, layout.BodyFontPoints, false, muted ? Muted : Ink);
        text.Format.SpaceAfter = layout.CellPaddingPoints;
    }
}
