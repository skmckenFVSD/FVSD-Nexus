using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using MigraDoc.DocumentObjectModel.Tables;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanPrintGroupingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Group_headings_are_distinct_once_and_preserve_modules_across_orientation_changes(bool compressed)
    {
        var groups = StudentPlanGroupedPrintSamples.Create();
        var blocks = groups.SelectMany(group => group.Blocks).ToArray();
        Assert.Equal(["Student Overview", "Literacy", "Literacy", "Literacy", "Numeracy", "Progress", "Progress", "Progress"],
            blocks.Select(block => block.ModuleGrouping));
        var document = StudentPlanPdfCompiler.BuildComposedBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, groups, out var printed);
        var groupTables = document.Sections.Cast<Section>().SelectMany(section => section.Elements.OfType<Table>())
            .Where(table => table.Rows.Count > 0 && table.Rows[0].Shading.Color == StudentPlanPrintStyles.GroupTeal).ToArray();
        Assert.Equal(3, groupTables.Length);
        Assert.NotEqual(StudentPlanPrintStyles.Blue, StudentPlanPrintStyles.GroupTeal);
        var labels = groupTables.Select(table => DdlWriter.WriteToString(table)).ToArray();
        Assert.Contains("Literacy", labels[0]);
        Assert.Contains("Numeracy", labels[1]);
        Assert.Contains("Progress", labels[2]);
        Assert.DoesNotContain("Student Overview", DdlWriter.WriteToString(document));
        Assert.Equal(blocks.Select(block => block.Name), printed.Select(block => block.Name));
        Assert.Equal(Orientation.Landscape, document.Sections[1].PageSetup.Orientation);
        Assert.Contains("Literacy", DdlWriter.WriteToString(document.Sections[1]));
        Assert.Equal(Orientation.Portrait, document.LastSection.PageSetup.Orientation);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_group_start_forces_one_page_break_even_when_compressed_or_module_break_is_off(bool compressed)
    {
        var document = new Document();
        var section = document.AddSection();
        StudentPlanPdfCompiler.StartBodyBlock(section, false, compressed, false, groupStarts: true);
        Assert.Single(section.Elements.OfType<PageBreak>());
        StudentPlanPdfCompiler.StartBodyBlock(section, false, compressed, false);
        Assert.Single(section.Elements.OfType<PageBreak>());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Flowing_modules_have_two_lines_of_separation_and_no_trailing_spacer(bool compressed, bool requestedBreak)
    {
        StudentPlanBodyPrintBlock[] blocks = [
            new("First module", false, (section, _) => section.AddParagraph("FIRST MODULE END")),
            new("Next module", requestedBreak, (section, _) => section.AddParagraph("NEXT MODULE START"))
        ];
        var document = StudentPlanPdfCompiler.BuildBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, blocks, out _);
        var elements = document.LastSection.Elements.Cast<DocumentObject>().ToArray();
        var first = Array.FindIndex(elements, element => element is Paragraph paragraph
            && paragraph.Elements.OfType<Text>().Any(text => text.Content == "FIRST MODULE END"));
        var next = Array.FindIndex(elements, element => element is Paragraph paragraph
            && paragraph.Elements.OfType<Text>().Any(text => text.Content == "NEXT MODULE START"));
        Assert.Equal(first + 2, next);
        Assert.Equal(elements.Length - 1, next);
        if (!compressed && requestedBreak) Assert.IsType<PageBreak>(elements[first + 1]);
        else
        {
            var gap = Assert.IsType<Paragraph>(elements[first + 1]);
            Assert.Empty(gap.Elements);
            Assert.Equal(LineSpacingRule.Exactly, gap.Format.LineSpacingRule);
            Assert.Equal(2 * StudentPlanPrintLayout.For(compressed).BodyFontPoints, gap.Format.LineSpacing.Point);
            Assert.True(gap.Format.KeepWithNext);
        }
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(7, 11)]
    public void Footer_uses_Alberta_local_clock_with_requested_ABT_label_and_no_preview_prefix(int month, int hour)
    {
        var sample = StudentPlanOpeningPageSamples.Create(0) with { PrintedAt = new DateTimeOffset(2026, month, 10, 17, 0, 0, TimeSpan.Zero) };
        var document = StudentPlanOpeningPage.Build(sample);
        var footer = DdlWriter.WriteToString(document.Sections[0].Footers.FirstPage);
        Assert.Contains("Private and Confidential | Last Composed:", footer);
        Assert.Contains($"at {hour}:00 a.m. ABT", footer);
        Assert.DoesNotContain("preview", footer, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Last printed", footer);
        Assert.DoesNotContain("MST", footer);
        Assert.DoesNotContain("MDT", footer);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void A_writing_sample_reuses_its_group_boundary_without_stranding_the_group_heading(bool compressed, bool requestedBreak)
    {
        var snapshot = StudentPlanWritingSnapshotSamples.Create().Snapshots.First(entry => entry.HasWritingSampleImage);
        StudentPlanPreparedSnapshot sample = new(snapshot, 1, [], "Synthetic image status", false);
        StudentPlanBodyPrintBlock[] blocks = [
            new("Previous module", false, (section, _) => section.AddParagraph("Previous evidence"), "Student Overview"),
            new("Writing Snapshot", requestedBreak, (section, layout) => StudentPlanWritingSnapshotPrintBlock.Append(section, [sample], layout, "Sample description"), "Literacy")
        ];
        var document = StudentPlanPdfCompiler.BuildBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, blocks, out _);
        // Opening/body boundary, then mandatory Literacy boundary; no extra sample break after the banner.
        Assert.Equal(2, document.LastSection.Elements.OfType<PageBreak>().Count());
    }
}
