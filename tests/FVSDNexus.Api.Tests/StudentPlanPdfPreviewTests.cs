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

    [Fact]
    public void Preview_preserves_hierarchical_order_and_inline_metadata_without_changing_composition()
    {
        var second = Module(int.MaxValue) with { SortOrderKey = "02-01", CanBeInline = true };
        var first = Module(int.MaxValue) with { SortOrderKey = "01-10" };
        var source = Source(Plan(second, first), new(null, null));
        Assert.Equal([first.Id, second.Id], source.IncludedModules.Select(module => module.Id));
        Assert.True(source.IncludedModules[1].CanBeInline);
        Assert.Equal(2, source.DocumentSections.Count);
    }

    [Fact]
    public void Opening_page_is_explicit_and_uses_the_same_authorized_selection_and_layout_option()
    {
        var details = Module(1) with { Name = "Student Details" };
        var signatures = Module(2) with { Name = "Signatures" };
        var source = Source(Plan(details, signatures), new([signatures.Id], null, Compressed: true, OpeningPageOnly: true));
        Assert.True(source.OpeningPageOnly);
        Assert.True(source.Compressed);
        Assert.Equal([details.Id], source.IncludedModules.Select(module => module.Id));
        Assert.False(Source(Plan(details), new(null, null)).OpeningPageOnly);
        Assert.Throws<ArgumentException>(() => Source(Plan(details, signatures), new([details.Id], null, OpeningPageOnly: true)));
    }

    [Fact]
    public void Page_breaks_use_defaults_and_session_overrides_but_never_split_the_opening_modules()
    {
        var details = Module(1) with { Name = "Student Details", CompiledPageBreak = true };
        var signatures = Module(2) with { Name = "Signatures", CompiledPageBreak = true };
        var startsPage = Module(3) with { CompiledPageBreak = true };
        var flows = Module(4);
        var plan = Plan(details, signatures, startsPage, flows);
        Assert.Equal([startsPage.Id], Source(plan, new(null, null)).PageBreakBeforeModuleIds);
        var options = new StudentPlanPreviewOptions(null, null, PageBreakOverrides: new Dictionary<Guid, bool>
            { [startsPage.Id] = false, [flows.Id] = true });
        Assert.Equal([flows.Id], Source(plan, options).PageBreakBeforeModuleIds);
        Assert.Empty(Source(plan, options with { Compressed = true }).PageBreakBeforeModuleIds);
        Assert.Equal([flows.Id], Source(plan, options).PageBreakBeforeModuleIds);
        Assert.True(startsPage.CompiledPageBreak);
        Assert.False(flows.CompiledPageBreak);
        Assert.Empty(Source(plan, options with { ExcludedModuleIds = [flows.Id] }).PageBreakBeforeModuleIds);
    }

    [Fact]
    public void Landscape_page_breaks_cannot_be_disabled_by_compression_or_older_client_overrides()
    {
        var modules = new[] { "Empower Reading", "SHES Foundations", "FMCS Foundations", "RLNS Foundations", "Mathematics" }
            .Select((name, index) => Module(index + 1) with { Name = name, CompiledPageBreak = false }).ToArray();
        var overrides = modules.ToDictionary(module => module.Id, _ => false);
        var plan = Plan(modules);
        foreach (var compressed in new[] { false, true })
        {
            var source = Source(plan, new(null, null, Compressed: compressed, PageBreakOverrides: overrides));
            Assert.True(modules.Select(module => module.Id).ToHashSet().SetEquals(source.PageBreakBeforeModuleIds));
            var excluded = Source(plan, new([modules[0].Id], null, Compressed: compressed, PageBreakOverrides: overrides));
            Assert.DoesNotContain(modules[0].Id, excluded.PageBreakBeforeModuleIds);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Behaviour_page_start_is_required_even_when_the_client_requests_no_break(bool compressed)
    {
        var behaviour = Module(1) with { Name = "Behaviour Plan", CompiledPageBreak = false };
        var plan = Plan(behaviour, Module(2));
        var source = Source(plan, new(null, null, Compressed: compressed,
            PageBreakOverrides: new Dictionary<Guid, bool> { [behaviour.Id] = false }));
        Assert.Contains(behaviour.Id, source.PageBreakBeforeModuleIds);
        Assert.Empty(Source(plan, new([behaviour.Id], null, Compressed: compressed)).PageBreakBeforeModuleIds);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Reflection_requires_a_break_only_when_behaviour_is_not_included_and_restores_the_saved_override(bool compressed)
    {
        var behaviour = Module(1) with { Name = "Behaviour Plan" };
        var reflection = Module(2) with { Name = "Reflection and Transition", CompiledPageBreak = false };
        var plan = Plan(behaviour, reflection);
        var options = new StudentPlanPreviewOptions(null, null, Compressed: compressed,
            PageBreakOverrides: new Dictionary<Guid, bool> { [reflection.Id] = false });
        Assert.DoesNotContain(reflection.Id, Source(plan, options).PageBreakBeforeModuleIds);
        Assert.Contains(reflection.Id, Source(plan, options with { ExcludedModuleIds = [behaviour.Id] }).PageBreakBeforeModuleIds);
        Assert.DoesNotContain(reflection.Id, Source(plan, options with { ExcludedModuleIds = [reflection.Id] }).PageBreakBeforeModuleIds);
        Assert.DoesNotContain(reflection.Id, Source(plan, options).PageBreakBeforeModuleIds);
        var absent = Source(Plan(reflection, behaviour with { Selected = false }), options);
        Assert.Contains(reflection.Id, absent.PageBreakBeforeModuleIds);
        var requested = options with { PageBreakOverrides = new Dictionary<Guid, bool> { [reflection.Id] = true } };
        Assert.Equal(!compressed, Source(plan, requested).PageBreakBeforeModuleIds.Contains(reflection.Id));
    }

    [Fact]
    public void Page_break_overrides_reject_out_of_scope_and_locked_modules()
    {
        var details = Module(1) with { Name = "Student Details" };
        var signatures = Module(2) with { Name = "Signatures" };
        var unselected = Module(3, selected: false);
        var plan = Plan(details, signatures, unselected);
        foreach (var id in new[] { details.Id, signatures.Id, unselected.Id, Guid.NewGuid() })
            Assert.Throws<ArgumentException>(() => Source(plan, new(null, null,
                PageBreakOverrides: new Dictionary<Guid, bool> { [id] = true })));
    }

    [Fact]
    public void Details_choices_are_session_only_scoped_to_the_plan_and_work_in_both_layouts()
    {
        var details = Module(1) with { Name = "Student Details" };
        var coding = Module(2) with { Name = "Student Conditions and Coding" };
        var plan = Plan(details, coding);
        var options = new StudentPlanPreviewOptions(null, null, DetailsOverrides: new Dictionary<Guid, bool> { [coding.Id] = false }, BuilderPreview: true);
        Assert.False(Source(plan, options).ShowDetails(coding.Id));
        Assert.False(Source(plan, options with { Compressed = true }).ShowDetails(coding.Id));
        Assert.True(Source(plan, new(null, null)).ShowDetails(coding.Id));
        Assert.Empty(Source(plan, options with { ExcludedModuleIds = [coding.Id] }).DetailsOverrides!);
        Assert.Throws<ArgumentException>(() => Source(plan, options with { DetailsOverrides = new Dictionary<Guid, bool> { [Guid.NewGuid()] = false } }));
        Assert.Throws<ArgumentException>(() => Source(plan, options with { DetailsOverrides = new Dictionary<Guid, bool> { [details.Id] = false } }));
    }
}
