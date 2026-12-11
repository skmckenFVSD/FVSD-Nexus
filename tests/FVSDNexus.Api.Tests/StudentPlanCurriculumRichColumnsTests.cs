using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanCurriculumRichColumnsTests
{
    private static IReadOnlyList<StudentPlanCurriculumLine> Lines(string source) =>
        StudentPlanCurriculumRichColumns.Lines(source, 45, runs => runs.Sum(run => run.Text.Length));

    [Fact]
    public void Paragraphs_wrap_independently_with_compact_bullets_and_hanging_indents()
    {
        var lines = Lines("<p>A short paragraph.</p><ul><li><p>A list item with enough words to wrap to another line without a detached bullet.</p></li><li>Second item.</li></ul><p>Last paragraph.</p>");
        var text = string.Join(" ", lines.Select(line => string.Concat(line.Runs.Select(run => run.Text))));
        Assert.Contains("• A list item", text);
        Assert.Contains("• Second item.", text);
        Assert.DoesNotContain(lines, line => string.Concat(line.Runs.Select(run => run.Text)).Trim() == "•");
        Assert.Contains(lines, line => line.Indent == 8);
        Assert.Equal(2, lines.Count(line => line.Runs.Count == 0));
        Assert.Equal("Not recorded", Assert.Single(Lines("")).Runs[0].Text);
    }

    [Fact]
    public void Unbroken_words_are_retained_and_columns_use_lines_instead_of_matching_paragraph_rows()
    {
        var longWord = new string('x', 500);
        Assert.Equal(longWord, string.Concat(Lines(longWord).SelectMany(line => line.Runs).Select(run => run.Text)));
        var columns = new[] { Lines("<p>One.</p><p>Two.</p><p>Three.</p>"), Lines("A long continuous paragraph with more words than fit on a single line in this column."), Lines("Short.") };
        var doc = new Document();
        var table = doc.AddSection().AddTable();
        for (var i = 0; i < 3; i++) table.AddColumn(150);
        table.AddRow().HeadingFormat = true;
        table.AddRow().HeadingFormat = true;
        table.AddRow();
        StudentPlanCurriculumRichColumns.Populate(table, columns, 8);
        Assert.Equal(columns.Max(column => column.Count) + 2, table.Rows.Count);
        Assert.All(table.Rows.Cast<Row>().Skip(2), row => {
            Assert.Equal(RowHeightRule.Exactly, row.HeightRule);
            Assert.Equal(12, row.Height.Point);
        });
        // The second paragraph starts independently, without waiting for the
        // other column's first paragraph to finish.
        var secondKnowledge = table.Rows[4][0].Elements.OfType<Paragraph>().Single();
        Assert.Equal("Two.", string.Concat(secondKnowledge.Elements.OfType<FormattedText>().SelectMany(text => text.Elements.OfType<Text>()).Select(text => text.Content)));
    }
}
