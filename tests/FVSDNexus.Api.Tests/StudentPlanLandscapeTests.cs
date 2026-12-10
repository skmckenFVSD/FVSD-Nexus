using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanLandscapeTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Program_sections_force_landscape_boundaries_and_later_content_returns_to_portrait(bool compressed)
    {
        string[] names = ["Empower Reading", "SHES Foundations", "FMCS Foundations", "RLNS Foundations", "Mathematics", "Later portrait module"];
        var blocks = names.Select(name => new StudentPlanBodyPrintBlock(name, false, (section, _) => StudentPlanPrintStyles.Heading(section, name))).ToArray();
        var opening = StudentPlanOpeningPageSamples.Create(4);
        var document = StudentPlanPdfCompiler.BuildBuilder(opening, compressed, blocks, out var printed);
        Assert.Equal(7, document.Sections.Count);
        Assert.Equal(Orientation.Portrait, document.Sections[0].PageSetup.Orientation);
        Assert.Equal(Orientation.Portrait, document.LastSection.PageSetup.Orientation);
        for (var i = 1; i <= 5; i++)
        {
            var section = document.Sections[i];
            Assert.Equal(Orientation.Landscape, section.PageSetup.Orientation);
            Assert.Equal(BreakType.BreakNextPage, section.PageSetup.SectionStart);
            Assert.False(section.PageSetup.DifferentFirstPageHeaderFooter);
            var table = Assert.Single(section.Elements.OfType<Table>());
            Assert.Equal(StudentPlanPrintStyles.ContentWidth + 180, table.Columns[0].Width.Point, 3);
        }
        Assert.Equal(names, printed.Select(block => block.Name));
        Assert.Equal(StudentPlanPrintStyles.ContentWidth, document.LastSection.Elements.OfType<Table>().Single().Columns[0].Width.Point, 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_program_builder_uses_the_full_landscape_width(bool compressed)
    {
        StudentPlanBodyPrintBlock[] blocks = [
            new("Empower Reading", false, (section, layout) => StudentPlanLiteracyPrintBlock.Append(section, StudentPlanLiteracySamples.Create("Empower Reading"), layout, true, true, "")),
            new("SHES Foundations", false, (section, layout) => StudentPlanLiteracyPrintBlock.Append(section, StudentPlanLiteracySamples.Create("SHES Foundations"), layout, false, false, "")),
            new("FMCS Foundations", false, (section, layout) => StudentPlanFmcsPrintBlock.Append(section, StudentPlanFmcsSamples.Create(), layout, true, true, "")),
            new("RLNS Foundations", false, (section, layout) => StudentPlanRlnsPrintBlock.Append(section, StudentPlanRlnsSamples.Create(), layout, false, true, "")),
            new("Mathematics", false, (section, layout) => StudentPlanMathematicsProgressionPrintBlock.Append(section, StudentPlanMathematicsSamples.Create(), layout, true, true, ""))
        ];
        var document = StudentPlanPdfCompiler.BuildBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, blocks, out _);
        foreach (var section in document.Sections.Cast<Section>().Skip(1))
        foreach (var table in section.Elements.OfType<Table>())
            Assert.Equal(StudentPlanPrintStyles.ContentWidth + 180, table.Columns.Cast<Column>().Sum(column => column.Width.Point), 3);
    }
}
