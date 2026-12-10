using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using MigraDoc.DocumentObjectModel.Tables;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanFourColumnTests
{
    public static IEnumerable<object[]> Variants =>
        from name in new[] { "Empower Reading", "SHES Foundations", "FMCS Foundations", "RLNS Foundations", "Mathematics" }
        from compressed in new[] { false, true }
        from dual in new[] { false, true }
        select new object[] { name, compressed, dual };

    [Theory]
    [MemberData(nameof(Variants))]
    public void Eight_tasks_in_one_skill_form_two_four_card_rows_in_every_layout(string name, bool compressed, bool dual)
    {
        var section = Build(name, 8, compressed, dual);
        var rows = TitleRows(section);
        Assert.Equal(2, rows.Length);
        for (var index = 1; index <= 8; index++)
        {
            var expectedRow = (index - 1) / 4;
            Assert.Contains($"Test card {index}", rows[expectedRow]);
            Assert.DoesNotContain($"Test card {index}", rows[1 - expectedRow]);
        }
        var ddl = DdlWriter.WriteToString(section);
        Assert.Equal(dual, ddl.Contains("Initial-only rating", StringComparison.Ordinal));
        Assert.Contains("Current rating", ddl);
        var cardText = section.Elements.OfType<Table>().SelectMany(table => table.Rows.Cast<Row>())
            .SelectMany(row => row.Cells.Cast<Cell>()).SelectMany(cell => cell.Elements.OfType<Paragraph>())
            .SelectMany(paragraph => paragraph.Elements.OfType<Text>()).Select(text => text.Content).ToArray();
        Assert.Equal(dual ? 8 : 0, cardText.Count(text => text == "Current"));
        Assert.Equal(dual ? 8 : 0, cardText.Count(text => text == "Initial"));
        if (name is "Empower Reading" or "SHES Foundations") Assert.Contains("Full strategy description", ddl);
    }

    [Theory]
    [InlineData("Empower Reading")]
    [InlineData("SHES Foundations")]
    [InlineData("FMCS Foundations")]
    [InlineData("RLNS Foundations")]
    [InlineData("Mathematics")]
    public void A_partial_third_row_retains_the_ninth_task_without_truncation(string name)
    {
        var rows = TitleRows(Build(name, 9, false, true));
        Assert.Equal(3, rows.Length);
        Assert.Contains("Test card 8", rows[1]);
        Assert.DoesNotContain("Test card 9", rows[1]);
        Assert.Contains("Test card 9", rows[2]);
    }

    private static string[] TitleRows(Section section) => section.Elements.OfType<Table>()
        .SelectMany(table => table.Rows.Cast<Row>()).Select(row => DdlWriter.WriteToString(row))
        .Where(text => text.Contains("Test card ", StringComparison.Ordinal)).ToArray();

    private static Section Build(string name, int count, bool compressed, bool dual)
    {
        var section = new Document().AddSection();
        section.PageSetup.Orientation = Orientation.Landscape;
        var layout = StudentPlanPrintLayout.For(compressed);
        if (name == "Mathematics")
        {
            var response = StudentPlanMathematicsSamples.Create();
            var template = response.Goals[0];
            response = response with { Goals = Enumerable.Range(1, count).Select(index => template with {
                Name = $"Test card {index}", SortOrder = index, ColumnTitle = $"Level {index:00}",
                InitialLevelName = "Initial-only rating", CurrentLevelName = "Current rating"
            }).ToArray() };
            StudentPlanMathematicsProgressionPrintBlock.Append(section, response, layout, dual, false, "");
        }
        else if (name == "FMCS Foundations")
        {
            var response = StudentPlanFmcsSamples.Create();
            var template = response.Goals[0];
            response = response with { Goals = Enumerable.Range(1, count).Select(index => template with {
                Name = $"Test card {index}", SortOrder = index, ColumnTitle = $"Task {index:00}",
                InitialLevelName = "Initial-only rating", CurrentLevelName = "Current rating"
            }).ToArray() };
            StudentPlanFmcsPrintBlock.Append(section, response, layout, dual, false, "");
        }
        else
        {
            var response = name == "RLNS Foundations" ? StudentPlanRlnsSamples.Create() : StudentPlanLiteracySamples.Create(name);
            var template = response.Goals[0];
            response = response with { Goals = Enumerable.Range(1, count).Select(index => template with {
                Name = $"Test card {index}", SortOrder = index, Description = "Full strategy description",
                InitialLevelName = "Initial-only rating", CurrentLevelName = "Current rating"
            }).ToArray() };
            if (name == "RLNS Foundations") StudentPlanRlnsPrintBlock.Append(section, response, layout, dual, false, "");
            else StudentPlanLiteracyPrintBlock.Append(section, response, layout, dual, false, "");
        }
        return section;
    }
}
