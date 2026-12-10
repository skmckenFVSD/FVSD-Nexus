using FVSDNexus.Api.Dataverse;
using System.Text.RegularExpressions;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal sealed record StudentPlanProgressionCard(string Name, string ColumnTitle,
    string? InitialLevelName, string? InitialLevelFillHex, string? InitialLevelFontHex, DateTimeOffset? InitialDate,
    string? CurrentLevelName, string? CurrentLevelFillHex, string? CurrentLevelFontHex, DateTimeOffset? CurrentDate,
    string? Description = null)
{
    internal static StudentPlanProgressionCard From(StudentPlanMathematicsGoal goal) => new(goal.Name, goal.ColumnTitle,
        goal.InitialLevelName, goal.InitialLevelFillHex, goal.InitialLevelFontHex, goal.InitialDate,
        goal.CurrentLevelName, goal.CurrentLevelFillHex, goal.CurrentLevelFontHex, goal.CurrentDate);
    internal static StudentPlanProgressionCard From(StudentPlanFmcsGoal goal) => new(goal.Name, goal.ColumnTitle,
        goal.InitialLevelName, goal.InitialLevelFillHex, goal.InitialLevelFontHex, goal.InitialDate,
        goal.CurrentLevelName, goal.CurrentLevelFillHex, goal.CurrentLevelFontHex, goal.CurrentDate);
    internal static StudentPlanProgressionCard From(StudentPlanEmpowerGoal goal, string label, bool includeDescription = false) => new(goal.Name, label,
        goal.InitialLevelName, goal.InitialLevelFillHex, goal.InitialLevelFontHex, goal.InitialDate,
        goal.CurrentLevelName, goal.CurrentLevelFillHex, goal.CurrentLevelFontHex, goal.CurrentDate, includeDescription ? goal.Description : null);
}

// All four literacy programs use the same compact four-slot card geometry.
// A band grows to its tallest card and each complete card row stays together.
internal static class StudentPlanProgressionCards
{
    internal const int CardsPerRow = 4;
    internal static CardGrid CreateGrid(Section section, StudentPlanPrintLayout layout, int levelCount = 0) => new(section, layout, levelCount);

    internal static void AddHeaderGap(CardGrid grid, StudentPlanPrintLayout layout)
    {
        var repeat = grid.Table.Rows.Count > 0 && grid.Table.Rows[grid.Table.Rows.Count - 1].HeadingFormat;
        var gap = grid.Table.AddRow();
        gap.HeadingFormat = repeat;
        gap.Height = layout.BreakBeforeModules ? 2 : 1;
        gap.HeightRule = RowHeightRule.Exactly;
        gap.TopPadding = gap.BottomPadding = 0;
    }

    internal static void AddRow(CardGrid grid, StudentPlanProgressionCard[] goals, StudentPlanPrintLayout layout, bool dualValues,
        double? rowGapPoints = null)
    {
        if (goals.Length is < 1 or > CardsPerRow) throw new ArgumentException("Use between one and four cards per row.");
        var table = grid.Table;
        var firstRow = table.Rows.Count;
        var labels = goals.Any(goal => !string.IsNullOrWhiteSpace(goal.ColumnTitle)) ? table.AddRow() : null;
        var question = table.AddRow();
        var descriptions = goals.Any(goal => !string.IsNullOrWhiteSpace(goal.Description)) ? table.AddRow() : null;
        var phases = dualValues ? table.AddRow() : null;
        var values = table.AddRow();
        var dates = table.AddRow();
        table.Rows[firstRow].KeepWith = table.Rows.Count - firstRow - 1;
        question.Height = layout.BreakBeforeModules ? 14 : 0;
        question.HeightRule = RowHeightRule.AtLeast;
        question.VerticalAlignment = VerticalAlignment.Center;
        var compressed = !layout.BreakBeforeModules;
        for (var card = 0; card < goals.Length; card++)
        {
            var goal = goals[card];
            foreach (var band in new[] { labels, question, descriptions, phases, values, dates })
            {
                if (band is null) continue;
                var cell = grid.Card(band, card);
                cell.Shading.Color = Color.Parse("#F6F9FB");
            }
            if (labels is not null)
                Style(grid.Card(labels, card).AddParagraph(goal.ColumnTitle), compressed ? 5.75 : 6, false, Muted);
            var title = grid.Card(question, card).AddParagraph(goal.Name);
            Style(title, compressed ? 6.5 : 7, true, Ink);
            title.Format.Alignment = ParagraphAlignment.Center;
            if (descriptions is not null && !string.IsNullOrWhiteSpace(goal.Description))
                Style(grid.Card(descriptions, card).AddParagraph(compressed ? Regex.Replace(goal.Description, @"\s+", " ").Trim() : goal.Description),
                    compressed ? 6 : 6.25, false, Ink);
            if (dualValues)
            {
                Rating(grid, phases, values, dates, card, true, true, goal.InitialLevelName,
                    goal.InitialLevelFillHex, goal.InitialLevelFontHex, goal.InitialDate, compressed);
                var arrow = grid.Arrow(values, card).AddParagraph("›");
                grid.Arrow(values, card).Shading.Color = Color.Parse("#F6F9FB");
                Style(arrow, 6, false, Blue);
                arrow.Format.Alignment = ParagraphAlignment.Center;
            }
            Rating(grid, phases, values, dates, card, false, dualValues, goal.CurrentLevelName,
                goal.CurrentLevelFillHex, goal.CurrentLevelFontHex, goal.CurrentDate, compressed);
            var top = grid.Card(labels ?? question, card);
            top.Borders.Top.Width = .5;
            top.Borders.Top.Color = Color.Parse("#A7BDCB");
            // Rate cells merge independently; apply the baseline to each visible span.
            var bottom = grid.Rating(dates, card, false, dualValues);
            bottom.Borders.Bottom.Width = .5;
            bottom.Borders.Bottom.Color = Line;
            if (dualValues)
            {
                var initial = grid.Rating(dates, card, true, true);
                initial.Borders.Bottom.Width = .5;
                initial.Borders.Bottom.Color = Line;
            }
        }
        var gap = table.AddRow();
        gap.Height = rowGapPoints ?? (compressed ? 1 : 3);
        gap.HeightRule = RowHeightRule.Exactly;
        gap.TopPadding = gap.BottomPadding = 0;
    }

    private static void Rating(CardGrid grid, Row? phases, Row values, Row dates, int card, bool initial, bool dual,
        string? name, string? fill, string? font, DateTimeOffset? date, bool compressed)
    {
        if (phases is not null)
        {
            var phaseCell = grid.Rating(phases, card, initial, dual);
            phaseCell.Shading.Color = Color.Parse("#F6F9FB");
            var label = phaseCell.AddParagraph(initial ? "Initial" : "Current");
            Style(label, compressed ? 5.75 : 6, false, Muted);
            label.Format.Alignment = ParagraphAlignment.Center;
        }
        var cell = grid.Rating(values, card, initial, dual);
        var colour = StudentPlanLiteracyPrintBlock.Colours(fill, font);
        cell.Shading.Color = colour.Fill;
        var rating = cell.AddParagraph(string.IsNullOrWhiteSpace(name) ? "—" : name);
        Style(rating, 6.5, true, colour.Font);
        rating.Format.Alignment = ParagraphAlignment.Center;
        var dateCell = grid.Rating(dates, card, initial, dual);
        dateCell.Shading.Color = Color.Parse("#F6F9FB");
        var dateText = dateCell.AddParagraph(date?.ToString("MMM d, yyyy", Canadian) ?? "—");
        Style(dateText, compressed ? 5.75 : 6, false, Muted);
        dateText.Format.Alignment = ParagraphAlignment.Center;
    }

    // Use the union of card, phase and legend boundaries. Native merged cells
    // preserve four equal card slots and an independently sized rating legend.
    internal sealed class CardGrid
    {
        private readonly decimal[] _boundaries;
        private readonly decimal[][] _cards;
        private readonly decimal _width;
        internal Table Table { get; }
        internal CardGrid(Section section, StudentPlanPrintLayout layout, int levelCount)
        {
            _width = (decimal)ContentWidthFor(section);
            const decimal gutter = 2.5m;
            var cardWidth = (_width - (CardsPerRow - 1) * gutter) / CardsPerRow;
            _cards = Enumerable.Range(0, CardsPerRow).Select(index => {
                var start = index * (cardWidth + gutter);
                return new[] { start, start + cardWidth * .48m, start + cardWidth * .52m, index == CardsPerRow - 1 ? _width : start + cardWidth };
            }).ToArray();
            var boundaries = new SortedSet<decimal>(_cards.SelectMany(card => card));
            for (var index = 1; index < levelCount; index++) boundaries.Add(_width * index / levelCount);
            _boundaries = boundaries.ToArray();
            Table = StudentPlanPrintStyles.Table(section, _boundaries.Zip(_boundaries.Skip(1), (from, to) => (double)(to - from)).ToArray());
            Table.LeftPadding = Table.RightPadding = 0;
            Table.TopPadding = Table.BottomPadding = layout.BreakBeforeModules ? 1.5 : .6;
            // Empty gutter/merged cells also contribute their default paragraph
            // height. Use metadata size rather than the 8pt body default, which
            // otherwise inflates every label, phase, pill and date band.
            Table.Format.Font.Size = layout.BreakBeforeModules ? layout.BodyFontPoints : 5.25;
        }
        internal Cell All(Row row) => Span(row, 0, _width);
        internal Cell Legend(Row row, int index, int count) => Span(row, _width * index / count, _width * (index + 1) / count);
        internal Cell Card(Row row, int index) => Span(row, _cards[index][0], _cards[index][3]);
        internal Cell Arrow(Row row, int index) => Span(row, _cards[index][1], _cards[index][2], 0);
        internal Cell Rating(Row row, int index, bool initial, bool dual) => initial
            ? Span(row, _cards[index][0], _cards[index][1], .5)
            : Span(row, _cards[index][dual ? 2 : 0], _cards[index][3], .5);
        private Cell Span(Row row, decimal start, decimal end, double indent = 2)
        {
            var from = Array.IndexOf(_boundaries, start);
            var to = Array.IndexOf(_boundaries, end);
            var cell = row[from];
            cell.MergeRight = to - from - 1;
            cell.Format.LeftIndent = cell.Format.RightIndent = indent;
            return cell;
        }
    }
}
