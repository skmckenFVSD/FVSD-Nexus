using System.Text.RegularExpressions;
using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanMathematicsProgressionPrintBlock
{
    internal const string ModuleName = "Mathematics";
    internal sealed record GoalSet(string Outcome, string Grade, string GradeDescription, IReadOnlyList<StudentPlanMathematicsGoal> Goals);

    internal static IReadOnlyList<GoalSet> GoalSets(StudentPlanMathematicsResponse response) => response.Goals
        .Where(goal => goal.ProgressId.HasValue)
        .GroupBy(goal => new { Outcome = goal.Outcome.Trim(), Grade = goal.Grade.Trim() })
        .OrderBy(group => Regex.Replace(group.Key.Outcome, @"\d+", match => match.Value.PadLeft(10, '0')), StringComparer.OrdinalIgnoreCase)
        .ThenBy(group => DataverseAssessmentWorkspaceClient.ParseProgressionGradeOrder(group.Key.Grade))
        .ThenBy(group => group.Key.Grade, StringComparer.OrdinalIgnoreCase)
        .Select(group => new GoalSet(string.IsNullOrWhiteSpace(group.Key.Outcome) ? "Outcome not recorded" : group.Key.Outcome,
            string.IsNullOrWhiteSpace(group.Key.Grade) ? "Grade not recorded" : group.Key.Grade,
            group.FirstOrDefault(goal => goal.SortOrder == 1)?.Description.Trim() ?? "",
            group.OrderBy(goal => goal.SortOrder).ThenBy(goal => goal.Alias, StringComparer.OrdinalIgnoreCase).ToArray())).ToArray();

    internal static DocumentObject Append(Section section, StudentPlanMathematicsResponse response,
        StudentPlanPrintLayout layout, bool dualValues, bool showLevelsKey, string description)
    {
        if (response.SectionName != ModuleName) throw new ArgumentException("Select Mathematics for this print block.");
        var sets = GoalSets(response);
        if (sets.Count == 0)
        {
            var heading = Heading(section, ModuleName, layout);
            var intro = string.IsNullOrWhiteSpace(description) ? response.SectionDescription : description;
            if (!string.IsNullOrWhiteSpace(intro)) ModuleDescription(section.AddParagraph(intro), layout);
            Style(section.AddParagraph("No saved progression goals recorded for this plan."), layout.BodyFontPoints, false, Ink);
            return heading;
        }
        var compressed = !layout.BreakBeforeModules;
        var levels = response.Levels.OrderBy(level => level.SortOrder).ThenBy(level => level.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        Table? first = null;
        for (var index = 0; index < sets.Count; index++)
        {
            if (index > 0)
            {
                // Preserve the reference's named outcome/grade pages in Full.
                // Compressed lets the same complete groups flow naturally.
                if (!compressed) section.AddPageBreak();
                else
                {
                    var gap = section.AddParagraph();
                    gap.Format.Font.Size = 1;
                    gap.Format.SpaceAfter = 5;
                    gap.Format.KeepWithNext = true;
                }
            }
            var set = sets[index];
            var key = index == 0 && showLevelsKey && levels.Length > 0;
            var grid = StudentPlanProgressionCards.CreateGrid(section, layout, key ? levels.Length : 0);
            var table = grid.Table;
            first ??= table;
            var title = grid.All(table.AddRow());
            title.Shading.Color = Blue;
            Style(title.AddParagraph(ModuleName + ": " + set.Outcome), compressed ? 9 : 10, true, Colors.White);
            if (index == 0 || !compressed)
            {
                var intro = string.IsNullOrWhiteSpace(description) ? response.SectionDescription : description;
                if (!string.IsNullOrWhiteSpace(intro))
                    ModuleDescription(grid.All(table.AddRow()).AddParagraph(intro), layout, compressed ? 6.5 : layout.BodyFontPoints - 1);
            }
            if (key)
            {
                Style(grid.All(table.AddRow()).AddParagraph("Rating Levels"), compressed ? 6.5 : 8, true, Blue);
                var names = table.AddRow();
                var descriptions = table.AddRow();
                for (var level = 0; level < levels.Length; level++)
                {
                    var colours = StudentPlanLiteracyPrintBlock.Colours(levels[level].FillHex, levels[level].FontHex);
                    var name = grid.Legend(names, level, levels.Length);
                    var detail = grid.Legend(descriptions, level, levels.Length);
                    name.Shading.Color = detail.Shading.Color = colours.Fill;
                    Style(name.AddParagraph(levels[level].Name), compressed ? 6.5 : 8, true, colours.Font);
                    Style(detail.AddParagraph(levels[level].Description), compressed ? 5.75 : 6.5, false, colours.Font);
                }
            }
            var gradeCell = grid.All(table.AddRow());
            gradeCell.Shading.Color = Color.Parse("#F2F8FA");
            gradeCell.Borders.Left.Width = 1.5;
            gradeCell.Borders.Left.Color = Color.Parse("#0097BC");
            Style(gradeCell.AddParagraph(set.Grade + (set.GradeDescription.Length > 0 ? ": " + set.GradeDescription : "")), compressed ? 7 : 9, true, Blue);
            foreach (var row in table.Rows.Cast<Row>()) row.HeadingFormat = true;
            StudentPlanProgressionCards.AddHeaderGap(grid, layout);
            var cards = set.Goals.Select(StudentPlanProgressionCard.From).ToArray();
            foreach (var cardsRow in cards.Chunk(StudentPlanProgressionCards.CardsPerRow))
                StudentPlanProgressionCards.AddRow(grid, cardsRow, layout, dualValues, rowGapPoints: 4);
        }
        return first!;
    }
}
