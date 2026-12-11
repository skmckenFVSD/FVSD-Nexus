using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanCurriculumCompositionTests
{
    private static StudentPlanModuleState Module(string name, string order, string? curriculum = null, bool selected = true) =>
        new(Guid.NewGuid(), name, curriculum ?? "General", "", "", 0, selected, true, false, false, true, null,
            ModuleGrouping: "A visual menu heading", CurriculumName: curriculum, SortOrderKey: order);

    [Fact]
    public void Curriculum_parents_include_only_selected_children_in_section_order_and_programs_stay_standalone()
    {
        var opening = Module("Student Details", "01-01");
        var empower = Module("Empower Reading", "02-01", StudentPlanDocumentSections.EnglishLanguageArts);
        var orf = Module("Oral Reading Fluency (ORF)", "03-01", StudentPlanDocumentSections.EnglishLanguageArts);
        var wordStudy = Module("Word Study", "03-02", StudentPlanDocumentSections.EnglishLanguageArts);
        var mathematics = Module("Mathematics", "04-01", "Mathematics");
        var omitted = Module("Writing Snapshot", "03-03", StudentPlanDocumentSections.EnglishLanguageArts, false);
        var sections = StudentPlanDocumentSections.Compose([mathematics, wordStudy, omitted, opening, empower, orf]);
        Assert.Equal(["opening", empower.Id.ToString("D"), "ela", "mathematics"], sections.Select(section => section.Key));
        Assert.Equal([orf.Id, wordStudy.Id], sections[2].Modules.Select(module => module.Id));
        Assert.Equal([mathematics.Id], sections[3].Modules.Select(module => module.Id));
        Assert.Null(sections[1].CurriculumName);
        Assert.DoesNotContain(sections.SelectMany(section => section.Modules), module => module.Id == omitted.Id);
        Assert.Equal(5, sections.SelectMany(section => section.Modules).Select(module => module.Id).Distinct().Count());
        Assert.True(sections[2].ContainsSection(orf.Id));
        Assert.False(sections[3].ContainsSection(orf.Id));
        Assert.False(sections[2].ContainsSection(Guid.NewGuid()));
    }

    [Fact]
    public void Display_group_names_do_not_assign_a_curriculum_and_duplicate_child_ids_do_not_print_twice()
    {
        var comment = Module("Teacher Comment and Next Steps", "05-01") with { ModuleGrouping = "Mathematics" };
        var sections = StudentPlanDocumentSections.Compose([comment, comment]);
        var section = Assert.Single(sections);
        Assert.Null(section.CurriculumName);
        Assert.Single(section.Modules);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Compiled_parents_preserve_child_controls_orientation_and_scoped_headers(bool compressed)
    {
        var orf = Module("Oral Reading Fluency (ORF)", "03-01", StudentPlanDocumentSections.EnglishLanguageArts);
        var wordStudy = Module("Word Study", "03-02", StudentPlanDocumentSections.EnglishLanguageArts);
        var mathematics = Module("Mathematics", "04-01", "Mathematics");
        var omitted = Module("Not selected", "03-00", StudentPlanDocumentSections.EnglishLanguageArts, false);
        var builders = new Dictionary<Guid, StudentPlanBodyPrintBlock> {
            [orf.Id] = new(orf.Name, false, (section, _) => section.AddParagraph("ORF selected content")),
            [wordStudy.Id] = new(wordStudy.Name, true, (section, _) => section.AddParagraph("Word Study selected content")),
            [mathematics.Id] = new(mathematics.Name, false, (section, _) => section.AddParagraph("Math selected content")),
            [omitted.Id] = new(omitted.Name, false, (section, _) => section.AddParagraph("Unselected content"))
        };
        var groups = StudentPlanPrintComposition.Compose(StudentPlanDocumentSections.Compose([wordStudy, mathematics, orf, omitted]), builders);
        Assert.Equal([StudentPlanDocumentSections.EnglishLanguageArts, "Mathematics"], groups.Select(group => group.Name));
        Assert.True(groups[0].Blocks[1].BreakBefore);
        var document = StudentPlanPdfCompiler.BuildComposedBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, groups, out var printed);
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains("ORF selected content", ddl);
        Assert.Contains("Word Study selected content", ddl);
        Assert.Contains("Math selected content", ddl);
        Assert.DoesNotContain(StudentPlanDocumentSections.EnglishLanguageArts, ddl);
        Assert.DoesNotContain("Unselected content", ddl);
        Assert.Equal(Orientation.Portrait, document.Sections[0].PageSetup.Orientation);
        Assert.Equal(Orientation.Landscape, document.LastSection.PageSetup.Orientation);
        Assert.Equal([orf.Name, wordStudy.Name, "Mathematics"], printed.Select(block => block.Name));
        Assert.Equal([StudentPlanDocumentSections.EnglishLanguageArts, StudentPlanDocumentSections.EnglishLanguageArts, "Mathematics"],
            printed.Select(block => block.CurriculumName));
    }

    [Fact]
    public void Parents_without_an_implemented_included_child_do_not_add_empty_output()
    {
        var orf = Module("Oral Reading Fluency (ORF)", "03-01", StudentPlanDocumentSections.EnglishLanguageArts);
        var sections = StudentPlanDocumentSections.Compose([orf]);
        Assert.Empty(StudentPlanPrintComposition.Compose(sections, new Dictionary<Guid, StudentPlanBodyPrintBlock>()));
    }
}
