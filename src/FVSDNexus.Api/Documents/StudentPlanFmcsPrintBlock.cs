using System.Text.RegularExpressions;
using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

// School literacy tasks use up to four cards per row under subsection headings.
// Native merged cells align titles, ratings and dates without nested tables.
internal static class StudentPlanFmcsPrintBlock
{
    internal const string ModuleName = "FMCS Foundations";
    internal sealed record TaskGroup(string Subsection, string Grade, IReadOnlyList<StudentPlanFmcsGoal> Goals);

    internal static IReadOnlyList<TaskGroup> Groups(StudentPlanFmcsResponse response) => response.Goals
        .Where(goal => goal.ProgressId.HasValue)
        .GroupBy(goal => new { Subsection = Normalize(goal.Outcome), Grade = goal.ProgressionGrade?.Trim() ?? "" })
        .OrderBy(group => group.Key.Subsection, StringComparer.OrdinalIgnoreCase)
        .ThenBy(group => string.IsNullOrWhiteSpace(group.Key.Grade) ? -1 : DataverseAssessmentWorkspaceClient.ParseProgressionGradeOrder(group.Key.Grade))
        .ThenBy(group => group.Key.Grade, StringComparer.OrdinalIgnoreCase)
        .Select(group => new TaskGroup(group.Key.Subsection, group.Key.Grade,
            group.OrderBy(goal => goal.SortOrder).ThenBy(goal => goal.Alias, StringComparer.OrdinalIgnoreCase).ToArray()))
        .ToArray();

    internal static DocumentObject Append(Section section, StudentPlanFmcsResponse response, StudentPlanPrintLayout layout,
        bool dualValues, bool showLevelsKey, string description)
    {
        if (response.SectionName != ModuleName) throw new ArgumentException("Select FMCS Foundations for this print block.");
        var heading = Heading(section, ModuleName, layout);
        var intro = string.IsNullOrWhiteSpace(description) ? response.SectionDescription : description;
        if (!string.IsNullOrWhiteSpace(intro))
        {
            var copy = section.AddParagraph(intro);
            Style(copy, layout.BreakBeforeModules ? layout.BodyFontPoints - 1 : 6.5, false, Muted);
            copy.Format.SpaceAfter = layout.BreakBeforeModules ? layout.CellPaddingPoints : .5;
            copy.Format.KeepWithNext = true;
        }
        var groups = Groups(response);
        if (groups.Count == 0)
        {
            Style(section.AddParagraph("No saved progression goals recorded for this plan."), layout.BodyFontPoints, false, Ink);
            return heading;
        }
        if (showLevelsKey && response.Levels.Count > 0) AddLevelsKey(section, response.Levels, layout);
        foreach (var group in groups)
        {
            var grid = StudentPlanProgressionCards.CreateGrid(section, layout);
            var table = grid.Table;
            var subheading = table.AddRow();
            subheading.HeadingFormat = true;
            // HeadingFormat repeats only the subsection heading on continuation
            // pages. KeepWith here would also repeat the first task-card row.
            subheading.KeepWith = 0;
            var cell = subheading[0];
            cell.MergeRight = table.Columns.Count - 1;
            cell.Shading.Color = Color.Parse("#F2F8FA");
            cell.Borders.Left.Width = 1.5;
            cell.Borders.Left.Color = Color.Parse("#0097BC");
            cell.Format.LeftIndent = 5;
            Style(cell.AddParagraph(group.Subsection), layout.BreakBeforeModules ? layout.BodyFontPoints : 7, true, Blue);
            StudentPlanProgressionCards.AddHeaderGap(grid, layout);
            foreach (var row in group.Goals.Chunk(StudentPlanProgressionCards.CardsPerRow))
                StudentPlanProgressionCards.AddRow(grid, row.Select(StudentPlanProgressionCard.From).ToArray(), layout, dualValues);
            var gap = section.AddParagraph();
            gap.Format.Font.Size = 1;
            gap.Format.SpaceAfter = layout.BreakBeforeModules ? layout.CellPaddingPoints : 1;
            gap.Format.KeepWithNext = true;
        }
        // Do not leave a KeepWithNext spacer before the next module's page break.
        section.Elements.RemoveObjectAt(section.Elements.Count - 1);
        return heading;
    }

    private static void AddLevelsKey(Section section, IReadOnlyList<StudentPlanFmcsLevelOption> source, StudentPlanPrintLayout layout)
    {
        var levels = source.OrderBy(level => level.SortOrder).ThenBy(level => level.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        if (layout.BreakBeforeModules) SmallHeading(section, "Rating Levels");
        else
        {
            var caption = section.AddParagraph("Rating Levels");
            Style(caption, 6.5, true, Blue);
            caption.Format.SpaceBefore = caption.Format.SpaceAfter = 1;
            caption.Format.KeepWithNext = true;
        }
        var table = Table(section, Enumerable.Repeat(ContentWidthFor(section) / levels.Length, levels.Length).ToArray());
        table.TopPadding = table.BottomPadding = layout.BreakBeforeModules ? layout.CellPaddingPoints : .6;
        if (!layout.BreakBeforeModules) table.Format.Font.Size = 5.25;
        var names = table.AddRow();
        var descriptions = table.AddRow();
        names.KeepWith = 1;
        for (var i = 0; i < levels.Length; i++)
        {
            var colour = StudentPlanLiteracyPrintBlock.Colours(levels[i].FillHex, levels[i].FontHex);
            names[i].Shading.Color = descriptions[i].Shading.Color = colour.Fill;
            Style(names[i].AddParagraph(levels[i].Name), layout.BreakBeforeModules ? layout.BodyFontPoints - 1 : 6.5, true, colour.Font);
            Style(descriptions[i].AddParagraph(levels[i].Description), layout.BreakBeforeModules ? 6.5 : 5.75, false, colour.Font);
        }
    }

    private static string Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? "Learning Outcomes" : Regex.Replace(value.Trim(), @"\s+", " ");
}
