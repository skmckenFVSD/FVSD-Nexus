using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanPdfPreviewTests
{
    private static readonly DataverseAccessContext Access = new(
        true, Guid.NewGuid(), null, "teacher@example.test", null, "Teacher", "Teacher", false, true, false, null, null);

    private static StudentPlanModuleState Module(int order, bool selected = true) => new(
        Guid.NewGuid(), "Test module", "General", "", "", order, selected, true, false, false, true, null);

    private static StudentPlanModulesResponse Plan(params StudentPlanModuleState[] modules) => new(
        Guid.NewGuid(), "\"v1\"", new("2026 / 2027", null, null, null, null, null, null, null, null, null, null, null), modules);

    private static StudentPlanPdfSource Source(StudentPlanModulesResponse plan, StudentPlanPreviewOptions options) =>
        StudentPlanPdfSource.Create(Access, null, false, Guid.NewGuid(), Guid.NewGuid(), plan, options);

    [Fact]
    public void Preview_preserves_authorized_scope_and_sorts_only_selected_modules()
    {
        var first = Module(1);
        var second = Module(2);
        var plan = Plan(second, Module(0, selected: false), first);
        var source = Source(plan, new(null, null));
        Assert.Same(Access, source.AccessContext);
        Assert.Same(plan, source.Plan);
        Assert.Equal([first.Id, second.Id], source.IncludedModules.Select(module => module.Id));
    }

    [Fact]
    public void Export_exclusions_and_note_placement_apply_to_the_same_preview_source()
    {
        var first = Module(1);
        var second = Module(2);
        var source = Source(Plan(first, second), new([first.Id], [first.Id, second.Id]));
        Assert.Equal([second.Id], source.IncludedModules.Select(module => module.Id));
        Assert.Equal([second.Id], source.NotesAfterSectionModuleIds);
    }

    [Fact]
    public void Preview_rejects_options_for_an_unselected_or_unknown_module()
    {
        var selected = Module(1);
        var unselected = Module(2, selected: false);
        var plan = Plan(selected, unselected);
        Assert.Throws<ArgumentException>(() => Source(plan, new([unselected.Id], null)));
        Assert.Throws<ArgumentException>(() => Source(plan, new(null, [Guid.NewGuid()])));
    }

    [Fact]
    public void Preview_requires_an_included_module()
    {
        var module = Module(1);
        Assert.Throws<ArgumentException>(() => Source(Plan(module), new([module.Id], null)));
        Assert.Throws<ArgumentException>(() => Source(Plan(), new(null, null)));
    }

    [Fact]
    public async Task Pending_renderer_never_presents_an_old_export_as_a_new_preview()
    {
        var renderer = new PendingStudentPlanPdfRenderer();
        Assert.Null(await renderer.RenderAsync(Source(Plan(Module(1)), new(null, null)), CancellationToken.None));
    }

    [Fact]
    public async Task Pending_renderer_honours_cancellation()
    {
        var renderer = new PendingStudentPlanPdfRenderer();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => renderer.RenderAsync(
            Source(Plan(Module(1)), new(null, null)), new CancellationToken(canceled: true)));
    }

    [Fact]
    public void Details_and_signatures_share_the_first_document_section_without_merging_the_modules()
    {
        var details = Module(3) with { Name = "Student Details" };
        var signatures = Module(8) with { Name = "Signatures" };
        var other = Module(1);
        var sections = Source(Plan(other, signatures, details), new(null, null)).DocumentSections;
        Assert.Equal("opening", sections[0].Key);
        Assert.Equal([details.Id, signatures.Id], sections[0].Modules.Select(module => module.Id));
        Assert.Equal([other.Id], sections[1].Modules.Select(module => module.Id));
        Assert.Equal(3, sections.SelectMany(section => section.Modules).Select(module => module.Id).Distinct().Count());
    }

    [Fact]
    public void Excluding_signatures_from_export_retains_student_details_in_the_opening_section()
    {
        var details = Module(1) with { Name = "Student Details" };
        var signatures = Module(2) with { Name = "Signatures" };
        var source = Source(Plan(details, signatures), new([signatures.Id], null));
        Assert.Single(source.DocumentSections);
        Assert.Equal([details.Id], source.DocumentSections[0].Modules.Select(module => module.Id));
    }

    [Fact]
    public void A_plan_without_signatures_does_not_add_a_signature_module_for_display()
    {
        var details = Module(1) with { Name = "Student Details" };
        var source = Source(Plan(details, Module(2)), new(null, null));
        Assert.Single(source.DocumentSections[0].Modules);
        Assert.DoesNotContain(source.DocumentSections.SelectMany(section => section.Modules), module => module.Name == "Signatures");
    }
}
