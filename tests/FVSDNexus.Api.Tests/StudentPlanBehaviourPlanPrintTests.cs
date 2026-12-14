using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using MigraDoc.DocumentObjectModel.Tables;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanBehaviourPlanPrintTests
{
    private static Document Build(bool details, bool compressed, bool stress = false)
    {
        StudentPlanBodyPrintBlock[] blocks = [
            new("Preceding module", false, (section, _) => section.AddParagraph("PRECEDING MODULE END")),
            new(StudentPlanBehaviourPlanPrintBlock.ModuleName, false, (section, layout) =>
                StudentPlanBehaviourPlanPrintBlock.Append(section, StudentPlanBehaviourPlanPrintSamples.Create(stress), layout, details, "Saved description"))
        ];
        return StudentPlanPdfCompiler.BuildBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, blocks, out _);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Details_controls_blank_parent_fields_but_crisis_fields_always_print(bool details, bool compressed)
    {
        var document = Build(details, compressed);
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains("Saved description", ddl);
        Assert.Contains("KEY UNDERSTANDINGS", ddl);
        Assert.Contains("ENCOURAGEMENT", ddl);
        Assert.Contains("FAMILY INVOLVEMENT", ddl);
        Assert.Equal(details, ddl.Contains("No Antecedent events details defined.", StringComparison.Ordinal));
        Assert.Equal(details, ddl.Contains("No Date finished details defined.", StringComparison.Ordinal));
        Assert.Equal(details, ddl.Contains("No Warning signs details defined.", StringComparison.Ordinal));
        Assert.Equal(details, ddl.Contains("No Help peers learn details defined.", StringComparison.Ordinal));
        Assert.Equal(details, ddl.Contains("No Additional supports details defined.", StringComparison.Ordinal));
        Assert.Equal(details, ddl.Contains("Antecedent events", StringComparison.Ordinal));
        Assert.Equal(details, ddl.Contains("Date finished", StringComparison.Ordinal));
        Assert.Contains("Crisis Management Plan", ddl);
        Assert.True(ddl.IndexOf("Plan Item 04", StringComparison.Ordinal) < ddl.IndexOf("Plan Item 02", StringComparison.Ordinal));
        var crisis = document.Sections.Cast<Section>().SelectMany(section => section.Elements.OfType<Table>())
            .Where(table => table.Tag is StudentPlanCurriculumColumnFlow).ToArray();
        Assert.Equal(2, crisis.Length);
        Assert.All(crisis, table => {
            var flow = (StudentPlanCurriculumColumnFlow)table.Tag!;
            Assert.Equal("No Trigger details defined.", flow.Sources[1]);
            PopulateWithCharacterWidths(table);
            Assert.Equal(4, table.Columns.Count);
            Assert.True(table.Rows[0].HeadingFormat);
            Assert.True(table.Rows[1].HeadingFormat);
            Assert.True(table.Rows.Count > 2);
            Assert.Equal(4, ((StudentPlanCurriculumColumnFlow)table.Tag!).Sources.Count);
        });
    }

    [Fact]
    public void Empty_crisis_section_keeps_explicit_placeholder_in_both_modes()
    {
        foreach (var details in new[] { false, true })
        {
            var sample = StudentPlanBehaviourPlanPrintSamples.Create();
            var document = new Document(); var section = document.AddSection();
            StudentPlanBehaviourPlanPrintBlock.Append(section,
                sample with { BehaviourPlans = [sample.BehaviourPlans[0] with { CrisisManagementPlans = [] }] },
                StudentPlanPrintLayout.Full, details, "");
            Assert.Contains(StudentPlanBehaviourPlanPrintBlock.NoItems, DdlWriter.WriteToString(document));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Behaviour_module_requires_a_page_start_even_with_a_false_break_override(bool compressed)
    {
        var document = Build(false, compressed);
        var elements = document.LastSection.Elements.Cast<DocumentObject>().ToArray();
        var predecessor = Array.FindIndex(elements, element => element is Paragraph paragraph
            && paragraph.Elements.OfType<Text>().Any(text => text.Content == "PRECEDING MODULE END"));
        Assert.True(predecessor >= 0);
        Assert.IsType<PageBreak>(elements[predecessor + 1]);
        Assert.False(StudentPlanPrintLayout.UsesLandscape(StudentPlanBehaviourPlanPrintBlock.ModuleName));
    }

    [Fact]
    public void Long_four_column_rich_text_retains_every_end_marker()
    {
        var document = Build(true, true, stress: true);
        var table = Assert.Single(document.Sections.Cast<Section>().SelectMany(section => section.Elements.OfType<Table>()),
            table => table.Tag is StudentPlanCurriculumColumnFlow);
        PopulateWithCharacterWidths(table);
        string[] markers = ["BEHAVIOUR END MARKER", "TRIGGER END MARKER", "STRATEGY END MARKER", "CONSEQUENCES END MARKER"];
        for (var col = 0; col < markers.Length; col++)
        {
            var content = string.Join(" ", table.Rows.Cast<Row>().Skip(2).Select(row => string.Concat(
                row[col].Elements.OfType<Paragraph>().SelectMany(paragraph => paragraph.Elements.OfType<FormattedText>())
                    .SelectMany(formatted => formatted.Elements.OfType<Text>()).Select(text => text.Content))));
            Assert.Contains(markers[col], content);
        }
    }

    // Font measurement and actual pagination are checked by the licensed PDF
    // proofs. Unit tests exercise independent column flow without a license.
    private static void PopulateWithCharacterWidths(Table table)
    {
        var flow = (StudentPlanCurriculumColumnFlow)table.Tag!;
        var columns = flow.Sources.Select(source => StudentPlanCurriculumRichColumns.Lines(source, 32,
            runs => runs.Sum(run => run.Text.Length))).ToArray();
        StudentPlanCurriculumRichColumns.Populate(table, columns, flow.FontSize);
    }
}
