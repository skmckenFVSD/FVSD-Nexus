using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using MigraDoc.DocumentObjectModel.Tables;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanReflectionTransitionPrintTests
{
    [Theory]
    [InlineData(false, false)] [InlineData(false, true)] [InlineData(true, false)] [InlineData(true, true)]
    public void Details_controls_blank_fields_and_preserves_formatted_content_without_crisis_or_dates(bool details, bool compressed)
    {
        var doc = new Document(); var section = doc.AddSection();
        StudentPlanReflectionTransitionPrintBlock.Append(section, StudentPlanReflectionTransitionPrintSamples.Create(),
            StudentPlanPrintLayout.For(compressed), details, "Saved reflection description");
        var ddl = DdlWriter.WriteToString(doc);
        Assert.Contains("Saved reflection description", ddl);
        foreach (var label in new[] { "Strategies that worked well", "Behaviour issues", "Behaviour strategies attempted and effective" })
        {
            Assert.Equal(details, ddl.Contains(label, StringComparison.Ordinal));
            Assert.Equal(details, ddl.Contains($"No {label} details defined.", StringComparison.Ordinal));
        }
        foreach (var marker in new[] { "SUCCESS END MARKER", "ONGOING SUPPORT END MARKER", "RECOMMENDATIONS END MARKER", "TRANSITION END MARKER" })
            Assert.Contains(marker, ddl);
        Assert.DoesNotContain("Crisis Management", ddl); Assert.DoesNotContain("Date started", ddl);
        Assert.Contains("Bold = true", ddl); Assert.Contains("Italic = true", ddl);
        var elements = section.Elements.Cast<DocumentObject>().ToArray();
        var descriptionIndex = Array.FindIndex(elements, element => element is Paragraph p && p.Elements.OfType<Text>().Any(text => text.Content == "Saved reflection description"));
        Assert.True(descriptionIndex > 0);
        var paragraph = Assert.IsType<Paragraph>(elements[descriptionIndex]);
        Assert.Equal(StudentPlanPrintLayout.For(compressed).BodyFontPoints, paragraph.Format.SpaceAfter.Point);
    }

    [Fact]
    public void Empty_or_inactive_records_have_a_placeholder_and_the_repeated_description_is_omitted()
    {
        var sample = StudentPlanReflectionTransitionPrintSamples.Create();
        foreach (var records in new[] { Array.Empty<FVSDNexus.Api.Dataverse.StudentReflectionTransition>(), sample.Records.Select(row => row with { IsActive = false }).ToArray() })
        {
            var doc = new Document(); var section = doc.AddSection();
            StudentPlanReflectionTransitionPrintBlock.Append(section, sample with { Records = records }, StudentPlanPrintLayout.Full, false, "Reflection and Transition");
            var ddl = DdlWriter.WriteToString(doc);
            Assert.Contains("No Reflection and Transition details defined.", ddl);
            Assert.DoesNotContain("SUCCESS END MARKER", ddl);
            Assert.DoesNotContain(section.Elements.OfType<Paragraph>(), p => p.Elements.OfType<Text>().Any(text => text.Content == "Reflection and Transition"));
        }
    }

    [Theory]
    [InlineData(false, false, false)] [InlineData(false, false, true)]
    [InlineData(false, true, false)] [InlineData(false, true, true)]
    [InlineData(true, false, false)] [InlineData(true, false, true)]
    [InlineData(true, true, false)] [InlineData(true, true, true)]
    public void Compiler_forces_without_behaviour_and_otherwise_honours_optional_breaks_and_compression(
        bool behaviourIncluded, bool requestedBreak, bool compressed)
    {
        // Same group throughout isolates the Reflection rule from the independently required group page start.
        var blocks = new List<StudentPlanBodyPrintBlock> {
            new(behaviourIncluded ? "Behaviour Plan" : "Another Complexity module", false,
                (section, _) => section.AddParagraph("PRECEDING END"), "Complexity"),
            new(StudentPlanReflectionTransitionPrintBlock.ModuleName, requestedBreak,
                (section, layout) => StudentPlanReflectionTransitionPrintBlock.Append(section,
                    StudentPlanReflectionTransitionPrintSamples.Create(), layout, false, ""), "Complexity")
        };
        var doc = StudentPlanPdfCompiler.BuildBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, blocks, out _);
        var elements = doc.LastSection.Elements.Cast<DocumentObject>().ToArray();
        var before = Array.FindIndex(elements, element => element is Paragraph p && p.Elements.OfType<Text>().Any(text => text.Content == "PRECEDING END"));
        Assert.True(before >= 0);
        Assert.Equal(!behaviourIncluded || requestedBreak && !compressed, elements[before + 1] is PageBreak);
        if (behaviourIncluded && (!requestedBreak || compressed))
            Assert.Same(StudentPlanPrintStyles.FlowBlockGapTag, elements[before + 1].Tag);
        Assert.False(StudentPlanPrintLayout.UsesLandscape(StudentPlanReflectionTransitionPrintBlock.ModuleName));
        Assert.Single(doc.LastSection.Elements.OfType<Table>(), table => ReferenceEquals(table.Tag, StudentPlanPrintStyles.GroupHeadingTag));
    }

    [Fact]
    public void Long_rich_text_keeps_all_end_markers_for_pagination()
    {
        var doc = new Document(); var section = doc.AddSection();
        StudentPlanReflectionTransitionPrintBlock.Append(section, StudentPlanReflectionTransitionPrintSamples.Create(stress: true), StudentPlanPrintLayout.Full, false, "");
        var ddl = DdlWriter.WriteToString(doc);
        foreach (var marker in new[] { "SUCCESS END MARKER", "ONGOING SUPPORT END MARKER", "RECOMMENDATIONS END MARKER", "TRANSITION END MARKER" }) Assert.Contains(marker, ddl);
    }
}
