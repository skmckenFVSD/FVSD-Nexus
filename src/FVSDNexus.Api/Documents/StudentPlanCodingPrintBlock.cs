using System.Text.RegularExpressions;
using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanCodingPrintBlock
{
    internal const string ModuleName = "Student Conditions and Coding";

    internal static Table Append(Section section, StudentPlanCodingResponse coding, StudentPlanPrintLayout layout,
        bool details, string description)
    {
        var primary = BlockTable(section, layout, ContentWidth);
        var heading = primary.AddRow();
        heading.Shading.Color = Blue;
        Style(heading[0].AddParagraph(ModuleName), 10, true, Colors.White);
        // Keep the section heading with its introduction, primary title and code.
        heading.KeepWith = string.IsNullOrWhiteSpace(description) ? 2 : 3;
        if (!string.IsNullOrWhiteSpace(description))
        {
            var intro = primary.AddRow()[0].AddParagraph(description);
            Style(intro, layout.BodyFontPoints - 1, false, Muted);
            intro.Format.SpaceAfter = layout.CellPaddingPoints;
            intro.Format.KeepWithNext = true;
        }
        Title(primary, ["Primary SPED Coding"], layout);
        Values(primary, ["Coding: " + CodingLabel(coding.Primary, coding.Categories)], layout);
        GroupDetails(primary, [coding.Primary], layout, includeGoals: details);
        if (coding.Accommodations.Count > 0)
        {
            Label(primary, ["Accommodations"], layout);
            foreach (var accommodation in coding.Accommodations)
                Values(primary, ["• " + accommodation], layout);
        }
        Gap(section, layout);
        var additional = coding.AdditionalGroups.Where(group => group.CategoryId.HasValue || !string.IsNullOrWhiteSpace(group.CategoryName)).ToArray();
        for (var i = 0; i < additional.Length; i += 2)
        {
            var pair = additional.Skip(i).Take(2).ToArray();
            var table = BlockTable(section, layout, (ContentWidth - 12) / 2, 12, (ContentWidth - 12) / 2);
            Title(table, pair.Select(group => group.Title).ToArray(), layout);
            Values(table, pair.Select(group => "Coding: " + CodingLabel(group, coding.Categories)).ToArray(), layout);
            GroupDetails(table, pair, layout, includeGoals: details);
            // Keep ordinary pairs intact. Longer saved goals may flow over pages
            // rather than create a row group taller than the printable page.
            var charactersPerLine = (ContentWidth - 12) / 2 / (layout.BodyFontPoints * .55);
            var estimatedLines = pair.Max(group => 6 + group.Conditions.Count
                + (details ? StudentPlanRichText.Paragraphs(group.Observations).Count : 0)
                + (group.Title.Length + CodingLabel(group, coding.Categories).Length
                    + group.Conditions.Sum(value => value.Length) + (details ? group.Observations?.Length ?? 0 : 0)) / charactersPerLine);
            var estimatedHeight = table.Rows.Count * layout.CellPaddingPoints * 2 + estimatedLines * layout.BodyFontPoints * 1.5;
            if (estimatedHeight < (Unit.FromInch(11).Point - 2 * Unit.FromMillimeter(MarginMm).Point) * .8)
                table.Rows[0].KeepWith = table.Rows.Count - 1;
            Gap(section, layout);
        }
        return primary;
    }

    internal static string CodingLabel(StudentPlanCodingGroup group, IReadOnlyList<StudentPlanCodingCategoryOption> categories)
    {
        var category = categories.FirstOrDefault(item => item.Id == group.CategoryId);
        var name = category?.Name ?? group.CategoryName ?? "Not recorded";
        var prefix = Regex.Match(name, @"^\s*Code\s+\(?(\d+)\)?\s*:\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var code = category?.Code.Trim();
        if (prefix.Success)
        {
            name = prefix.Groups[2].Value;
            if (string.IsNullOrWhiteSpace(code)) code = prefix.Groups[1].Value;
        }
        return string.IsNullOrWhiteSpace(code) ? name : $"Code {code}: {name}";
    }

    private static void GroupDetails(Table table, IReadOnlyList<StudentPlanCodingGroup> groups, StudentPlanPrintLayout layout, bool includeGoals)
    {
        if (groups.Any(group => group.Conditions.Count > 0))
        {
            Label(table, groups.Select(group => group.Conditions.Count > 0 ? "Conditions" : "").ToArray(), layout);
            for (var i = 0; i < groups.Max(group => group.Conditions.Count); i++)
                Values(table, groups.Select(group => i < group.Conditions.Count ? "• " + group.Conditions[i] : "").ToArray(), layout);
        }
        if (!includeGoals) return;
        var goals = groups.Select(group => StudentPlanRichText.Paragraphs(group.Observations)).ToArray();
        if (goals.Any(items => items.Count > 0))
        {
            Label(table, goals.Select(items => items.Count > 0 ? "Goals" : "").ToArray(), layout);
            for (var i = 0; i < goals.Max(items => items.Count); i++)
            {
                var row = table.AddRow();
                for (var col = 0; col < goals.Length; col++)
                    if (i < goals[col].Count)
                    {
                        var paragraph = row[col * (table.Columns.Count == 3 ? 2 : 1)].AddParagraph();
                        Style(paragraph, layout.BodyFontPoints, false, Ink);
                        StudentPlanRichText.Append(paragraph, goals[col][i]);
                    }
            }
        }
    }

    private static Table BlockTable(Section section, StudentPlanPrintLayout layout, params double[] widths)
    {
        var table = Table(section, widths);
        table.TopPadding = table.BottomPadding = layout.CellPaddingPoints;
        table.Format.Font.Size = layout.BodyFontPoints;
        return table;
    }

    private static void Title(Table table, string[] values, StudentPlanPrintLayout layout)
    {
        var row = Values(table, values, layout, bold: true);
        row.KeepWith = 1;
        for (var i = 0; i < values.Length; i++) row[i * (table.Columns.Count == 3 ? 2 : 1)].Shading.Color = Color.Parse("#E5F1F4");
    }
    private static void Label(Table table, string[] values, StudentPlanPrintLayout layout)
    {
        var row = Values(table, values, layout, bold: true);
        row.KeepWith = 1;
    }
    private static Row Values(Table table, string[] values, StudentPlanPrintLayout layout, bool bold = false)
    {
        var row = table.AddRow();
        for (var i = 0; i < values.Length; i++)
            Style(row[i * (table.Columns.Count == 3 ? 2 : 1)].AddParagraph(values[i]), layout.BodyFontPoints, bold, Ink);
        return row;
    }
    private static void Gap(Section section, StudentPlanPrintLayout layout)
    {
        var gap = section.AddParagraph();
        gap.Format.Font.Size = 1;
        gap.Format.SpaceAfter = layout.CellPaddingPoints;
    }
}
