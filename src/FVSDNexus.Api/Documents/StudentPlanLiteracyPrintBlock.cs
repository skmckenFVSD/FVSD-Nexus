using System.Text.RegularExpressions;
using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

// Empower and SHES share four-column cards; each retains its saved goal sets.
internal static class StudentPlanLiteracyPrintBlock
{
    internal sealed record GoalSet(string Foundation, string Division, string Subsection, IReadOnlyList<StudentPlanEmpowerGoal> Goals);

    internal static IReadOnlyList<GoalSet> GoalSets(StudentPlanEmpowerResponse response) => response.Goals
        .Where(goal => goal.ProgressId.HasValue)
        .GroupBy(goal => new {
            Foundation = goal.FoundationLevel == "Unspecified level" ? "" : goal.FoundationLevel.Trim(),
            Division = goal.Division == "All grades" ? "" : goal.Division.Trim(),
            Subsection = goal.Subsection?.Trim() ?? ""
        })
        .OrderBy(group => NumberKey(group.Key.Foundation), StudentPlanModuleOrder.Comparer)
        .ThenBy(group => group.Key.Foundation, StringComparer.OrdinalIgnoreCase)
        .ThenBy(group => group.Key.Division, StringComparer.OrdinalIgnoreCase)
        .ThenBy(group => group.Key.Subsection, StringComparer.OrdinalIgnoreCase)
        .Select(group => new GoalSet(group.Key.Foundation, group.Key.Division, group.Key.Subsection, group.ToArray())).ToArray();

    internal static DocumentObject Append(Section section, StudentPlanEmpowerResponse response, StudentPlanPrintLayout layout,
        bool dualValues, bool showLevelsKey, string description)
    {
        if (response.SectionName is not ("Empower Reading" or "SHES Foundations"))
            throw new ArgumentException("Select Empower Reading or SHES Foundations for this goal-set print block.");
        var sets = GoalSets(response);
        if (sets.Count == 0)
        {
            var empty = Table(section, ContentWidthFor(section));
            var title = empty.AddRow();
            title[0].Shading.Color = Blue;
            Style(title[0].AddParagraph(response.SectionName), 10, true, Colors.White);
            var intro = string.IsNullOrWhiteSpace(description) ? response.SectionDescription : description;
            if (!string.IsNullOrWhiteSpace(intro)) ModuleDescription(empty.AddRow()[0].AddParagraph(intro), layout);
            title.KeepWith = empty.Rows.Count;
            empty.AddRow()[0].AddParagraph("No saved progression goals recorded for this plan.");
            return empty;
        }
        var levels = response.Levels.OrderBy(level => level.SortOrder).ThenBy(level => level.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var compressed = !layout.BreakBeforeModules;
        var empower = response.SectionName == "Empower Reading";
        var divisionCount = sets.Select(set => set.Division).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        Table? first = null;
        if (empower && showLevelsKey && levels.Length > 0)
        {
            var key = StudentPlanProgressionCards.CreateGrid(section, layout, levels.Length);
            AddLevelsKey(key, levels, layout);
            key.Table.Rows[0].KeepWith = key.Table.Rows.Count - 1;
            first = key.Table;
            AddGap(section, 6);
        }
        for (var setIndex = 0; setIndex < sets.Count; setIndex++)
        {
            if (setIndex > 0)
            {
                // Empower's level sections flow below one shared key, separated
                // by twice the key-to-section gap in both layout profiles.
                if (empower) AddGap(section, 12);
                else
                {
                    var gap = section.AddParagraph();
                    gap.Format.Font.Size = 1;
                    gap.Format.SpaceAfter = compressed ? 1 : layout.CellPaddingPoints;
                    gap.Format.KeepWithNext = true;
                }
            }
            var set = sets[setIndex];
            var sharedHeading = !compressed || setIndex == 0;
            var moduleHeading = sharedHeading || empower;
            var setKey = !empower && sharedHeading && showLevelsKey && levels.Length > 0;
            var grid = StudentPlanProgressionCards.CreateGrid(section, layout, setKey ? levels.Length : 0);
            var table = grid.Table;
            first ??= table;
            var title = table.AddRow();
            var titleCell = grid.All(title);
            titleCell.Shading.Color = moduleHeading ? Blue : Color.Parse("#F2F8FA");
            var titleText = (moduleHeading ? response.SectionName : "")
                + (set.Subsection.Length > 0 ? (moduleHeading ? ": " : "") + set.Subsection : "")
                + (set.Foundation.Length > 0 ? " (" + set.Foundation + ")" : "")
                + (divisionCount > 1 && set.Division.Length > 0 ? " - " + set.Division : "");
            Style(titleCell.AddParagraph(titleText), compressed ? moduleHeading ? 9 : 7 : 10, true, moduleHeading ? Colors.White : Blue);
            var intro = string.IsNullOrWhiteSpace(description) ? response.SectionDescription : description;
            if (sharedHeading && !string.IsNullOrWhiteSpace(intro))
                ModuleDescription(grid.All(table.AddRow()).AddParagraph(intro), layout, compressed ? 6.5 : layout.BodyFontPoints - 1);

            if (setKey) AddLevelsKey(grid, levels, layout);
            var headerCount = table.Rows.Count;
            for (var i = 0; i < headerCount; i++) table.Rows[i].HeadingFormat = true;
            foreach (var grade in set.Goals.GroupBy(goal => goal.ProgressionGrade?.Trim() ?? "")
                .OrderBy(group => string.IsNullOrWhiteSpace(group.Key) ? -1 : DataverseAssessmentWorkspaceClient.ParseProgressionGradeOrder(group.Key))
                .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (grade.Key.Length > 0)
                {
                    var gradeRow = table.AddRow();
                    var gradeCell = grid.All(gradeRow);
                    gradeCell.Shading.Color = Color.Parse("#F2F8FA");
                    Style(gradeCell.AddParagraph(grade.Key), layout.BodyFontPoints, true, Blue);
                    gradeRow.KeepWith = 2;
                }
                StudentPlanProgressionCards.AddHeaderGap(grid, layout);
                var cards = grade.OrderBy(goal => goal.SortOrder).ThenBy(goal => goal.Alias, StringComparer.OrdinalIgnoreCase)
                    .Select(goal => StudentPlanProgressionCard.From(goal, "", includeDescription: true)).ToArray();
                foreach (var row in cards.Chunk(StudentPlanProgressionCards.CardsPerRow))
                    StudentPlanProgressionCards.AddRow(grid, row, layout, dualValues, rowGapPoints: empower ? 4 : null);
            }
            title.KeepWith = 0; // repeat only the heading/key rows, never task cards
        }
        return first!;
    }

    private static void AddGap(Section section, double points)
    {
        var gap = section.AddParagraph();
        gap.Format.Font.Size = 1;
        gap.Format.LineSpacingRule = LineSpacingRule.Exactly;
        gap.Format.LineSpacing = points;
        gap.Format.SpaceBefore = gap.Format.SpaceAfter = 0;
        gap.Format.KeepWithNext = true;
    }

    private static void AddLevelsKey(StudentPlanProgressionCards.CardGrid grid,
        StudentPlanEmpowerLevelOption[] levels, StudentPlanPrintLayout layout)
    {
        var compressed = !layout.BreakBeforeModules;
        Style(grid.All(grid.Table.AddRow()).AddParagraph("Rating Levels"), compressed ? 6.5 : layout.BodyFontPoints - 1, true, Blue);
        var names = grid.Table.AddRow();
        var descriptions = grid.Table.AddRow();
        for (var i = 0; i < levels.Length; i++)
        {
            var colour = Colours(levels[i].FillHex, levels[i].FontHex);
            var name = grid.Legend(names, i, levels.Length);
            var detail = grid.Legend(descriptions, i, levels.Length);
            name.Shading.Color = detail.Shading.Color = colour.Fill;
            Style(name.AddParagraph(levels[i].Name), compressed ? 6.5 : layout.BodyFontPoints - 1, true, colour.Font);
            Style(detail.AddParagraph(levels[i].Description), compressed ? 5.75 : Math.Max(6.5, layout.BodyFontPoints - 2), false, colour.Font);
        }
    }

    internal static (Color Fill, Color Font) Colours(string? fill, string? font) =>
        (Hex(fill, "#EDF2F8"), Hex(font, "#1F2430"));
    private static Color Hex(string? value, string fallback)
    {
        var text = value?.Trim().TrimStart('#');
        return Color.Parse(text is not null && Regex.IsMatch(text, "^[0-9a-fA-F]{6}$") ? "#" + text : fallback);
    }
    private static string? NumberKey(string value)
    {
        var number = Regex.Match(value, @"\d+");
        return number.Success ? number.Value : null;
    }

}
