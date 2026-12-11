using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using MigraDoc.DocumentObjectModel.Fields;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanContentsPrintTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Contents_groups_only_emitted_modules_and_links_to_unique_native_destinations(bool compressed, bool signatures)
    {
        var opening = StudentPlanOpeningPageSamples.Create(signatures ? 8 : 0) with { IncludeSignatures = signatures };
        var groups = StudentPlanGroupedPrintSamples.Create(inline: true);
        var document = StudentPlanPdfCompiler.BuildComposedBuilder(opening, compressed, groups, out var printed, includeContents: true);
        var contents = Assert.IsType<StudentPlanContentsState>(document.Tag);
        Assert.Equal(printed.Count + (signatures ? 2 : 1), contents.Entries.Count);
        Assert.Equal(["Student Overview", "Literacy", "Numeracy", "Progress"], contents.Entries.Select(entry => entry.Group).Distinct());
        Assert.Equal("Student Details", contents.Entries[0].Name);
        Assert.Equal(signatures, contents.Entries.Any(entry => entry.Name == "Signatures"));
        Assert.DoesNotContain(contents.Entries, entry => entry.Name == StudentPlanCommentsPrintBlock.ModuleName);
        Assert.Equal(contents.Entries.Count, contents.Entries.Select(entry => entry.Bookmark).Distinct().Count());
        var ddl = DdlWriter.WriteToString(document);
        var links = document.Sections[1].Elements.OfType<Paragraph>().SelectMany(paragraph => paragraph.Elements.OfType<Hyperlink>()).ToArray();
        Assert.Equal(contents.Entries.Count + 4, links.Length);
        var pageRefs = links.SelectMany(link => link.Elements.OfType<PageRefField>()).ToArray();
        Assert.Equal(contents.Entries.Select(entry => entry.Bookmark), pageRefs.Select(field => field.Name));
        foreach (var entry in contents.Entries) Assert.Contains(entry.Bookmark, ddl);
        Assert.Contains("Contents", DdlWriter.WriteToString(document.Sections[1]));
        Assert.Equal(Orientation.Portrait, document.Sections[1].PageSetup.Orientation);
        foreach (var section in document.Sections.Cast<Section>())
        {
            Assert.Equal(10, section.PageSetup.LeftMargin.Millimeter, 5);
            Assert.Equal(10, section.PageSetup.RightMargin.Millimeter, 5);
            Assert.Equal(10, section.PageSetup.TopMargin.Millimeter, 5);
            Assert.Equal(10, section.PageSetup.BottomMargin.Millimeter, 5);
        }
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(7, 11)]
    public void Properties_use_identity_local_composition_date_and_only_supplied_print_enabled_modules(int month, int hour)
    {
        var opening = StudentPlanOpeningPageSamples.Create(4) with {
            PrintedAt = new DateTimeOffset(2026, month, 10, 17, 0, 0, TimeSpan.Zero),
            PrintedModuleNames = ["Student Details", "Goals and Objectives", "Teacher Comment and Next Steps", "Goals and Objectives"]
        };
        var document = new Document();
        StudentPlanDocumentProperties.Apply(document, opening, ["Excluded module", "Attachments"]);
        Assert.Equal("Student, Demo | Individual Education Plan", document.Info.Title);
        Assert.StartsWith("Student, Demo | IEP | Composed ", document.Info.Subject);
        Assert.EndsWith($"at {hour}:00 a.m. ABT", document.Info.Subject);
        Assert.Equal("Student Details; Goals and Objectives; Teacher Comment and Next Steps", document.Info.Keywords);
        Assert.DoesNotContain("999999", document.Info.Subject);
        Assert.DoesNotContain("Signatures", document.Info.Keywords);
        Assert.DoesNotContain("Excluded module", document.Info.Keywords);
        Assert.DoesNotContain("Attachments", document.Info.Keywords);
    }

    [Fact]
    public void Opening_only_output_has_correct_properties_without_a_blank_contents_page()
    {
        var opening = StudentPlanOpeningPageSamples.Create(0) with { IncludeSignatures = false };
        var document = StudentPlanPdfCompiler.BuildComposedBuilder(opening, true, [], out var printed, includeContents: true);
        Assert.Single(document.Sections.Cast<Section>());
        Assert.Null(document.Tag);
        Assert.Empty(printed);
        Assert.Equal("Student Details", document.Info.Keywords);
        Assert.DoesNotContain("preview", document.Info.Title, StringComparison.OrdinalIgnoreCase);
    }
}
