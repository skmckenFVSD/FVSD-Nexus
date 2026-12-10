using System.Globalization;
using System.Text.RegularExpressions;
using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanRlnsPrintBlock
{
    internal const string ModuleName = "RLNS Foundations";
    internal sealed record Lesson(string Name, IReadOnlyList<StudentPlanEmpowerGoal> Goals);

    internal static IReadOnlyList<Lesson> Lessons(StudentPlanEmpowerResponse response) => response.Goals
        .Where(goal => goal.ProgressId.HasValue)
        .GroupBy(goal => string.IsNullOrWhiteSpace(goal.Subsection) ? "Lesson not recorded" : goal.Subsection.Trim(), StringComparer.OrdinalIgnoreCase)
        .OrderBy(group => LessonNumber(group.Key))
        .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
        .Select(group => new Lesson(group.Key, group.OrderBy(goal => goal.SortOrder).ThenBy(goal => goal.Alias, StringComparer.OrdinalIgnoreCase).ToArray()))
        .ToArray();

    internal static DocumentObject Append(Section section, StudentPlanEmpowerResponse response, StudentPlanPrintLayout layout,
        bool dualValues, bool showLevelsKey, string description)
    {
        if (response.SectionName != ModuleName) throw new ArgumentException("Select RLNS Foundations for this print block.");
        var heading = Heading(section, ModuleName, layout);
        var intro = string.IsNullOrWhiteSpace(description) ? response.SectionDescription : description;
        if (!string.IsNullOrWhiteSpace(intro))
        {
            var copy = section.AddParagraph(intro);
            Style(copy, layout.BreakBeforeModules ? layout.BodyFontPoints - 1 : 6.5, false, Muted);
            copy.Format.SpaceAfter = layout.BreakBeforeModules ? layout.CellPaddingPoints : .5;
            copy.Format.KeepWithNext = true;
        }
        var lessons = Lessons(response);
        if (lessons.Count == 0)
        {
            Style(section.AddParagraph("No saved progression goals recorded for this plan."), layout.BodyFontPoints, false, Ink);
            return heading;
        }
        if (showLevelsKey && response.Levels.Count > 0) AddLevelsKey(section, response.Levels, layout);
        if (dualValues)
        {
            var hint = section.AddParagraph("Initial and Current achievement and dates");
            Style(hint, layout.BodyFontPoints - 1, false, Muted);
            hint.Format.SpaceAfter = 4;
            hint.Format.KeepWithNext = true;
        }
        for (var index = 0; index < lessons.Count; index++)
        {
            var lesson = lessons[index];
            var grid = StudentPlanProgressionCards.CreateGrid(section, layout);
            var table = grid.Table;
            var subheading = table.AddRow();
            subheading.HeadingFormat = true;
            subheading.KeepWith = 0; // repeat only the lesson heading on continuation pages
            var cell = subheading[0];
            cell.MergeRight = table.Columns.Count - 1;
            cell.Shading.Color = Color.Parse("#123B5E");
            cell.Borders.Left.Width = 1.5;
            cell.Borders.Left.Color = Color.Parse("#0097BC");
            cell.Format.LeftIndent = 5;
            Style(cell.AddParagraph(lesson.Name), layout.BreakBeforeModules ? 10 : 7.5, true, Colors.White);
            StudentPlanProgressionCards.AddHeaderGap(grid, layout);
            var cards = lesson.Goals.Select((goal, taskIndex) => StudentPlanProgressionCard.From(goal, TaskLabel(goal.Alias, taskIndex + 1))).ToArray();
            foreach (var row in cards.Chunk(StudentPlanProgressionCards.CardsPerRow))
                StudentPlanProgressionCards.AddRow(grid, row, layout, dualValues);
            if (index < lessons.Count - 1)
            {
                var gap = section.AddParagraph();
                gap.Format.Font.Size = 1;
                gap.Format.SpaceAfter = layout.BreakBeforeModules ? layout.CellPaddingPoints : 1;
                gap.Format.KeepWithNext = true;
            }
        }
        return heading;
    }

    internal static string TaskLabel(string alias, int fallback)
    {
        var text = alias.Trim();
        var suffix = text.Length >= 2 ? text[^2..] : text;
        return "Task " + (int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var task) ? task : fallback)
            .ToString(CultureInfo.InvariantCulture);
    }

    private static int LessonNumber(string name) => int.TryParse(Regex.Match(name, @"\d+").Value, out var number) ? number : int.MaxValue;

    private static void AddLevelsKey(Section section, IReadOnlyList<StudentPlanEmpowerLevelOption> source, StudentPlanPrintLayout layout)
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
}
