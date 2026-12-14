using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

public sealed record StudentPlanPreviewOptions(
    IReadOnlyList<Guid>? ExcludedModuleIds,
    IReadOnlyList<Guid>? NotesAfterSectionModuleIds,
    bool Compressed = false,
    bool OpeningPageOnly = false,
    IReadOnlyDictionary<Guid, bool>? PageBreakOverrides = null,
    IReadOnlyDictionary<Guid, bool>? DetailsOverrides = null,
    bool BuilderPreview = false,
    bool WritingSnapshotsAtEnd = false,
    bool WritingWordSnapshotsAtEnd = false,
    bool GoalObjectiveDetails = false,
    bool GoalCurriculumDetails = false,
    bool CommentsInline = false,
    StudentPlanComposeMonthFilter? MonthFilter = null);

// Provider-neutral source for the shared preview/export rendering pipeline.
// A renderer must hydrate remaining module content through delegated Dataverse
// clients, using this authorized scope, before producing a complete document.
public sealed record StudentPlanPdfSource(
    DataverseAccessContext AccessContext,
    string? DevelopmentRole,
    bool IsDeveloper,
    Guid TeacherSectionId,
    Guid StudentId,
    StudentPlanModulesResponse Plan,
    IReadOnlyList<StudentPlanModuleState> IncludedModules,
    IReadOnlySet<Guid> NotesAfterSectionModuleIds,
    bool Compressed = false,
    bool OpeningPageOnly = false,
    IReadOnlyDictionary<Guid, bool>? PageBreakOverrides = null,
    IReadOnlyDictionary<Guid, bool>? DetailsOverrides = null,
    bool BuilderPreview = false,
    bool WritingSnapshotsAtEnd = false,
    bool WritingWordSnapshotsAtEnd = false,
    bool GoalObjectiveDetails = false,
    bool GoalCurriculumDetails = false,
    bool CommentsInline = false,
    StudentPlanComposeMonthFilter? MonthFilter = null)
{
    internal StudentPlanComposeDateRange? DateRange => StudentPlanComposeDateRange.Create(Plan.Details.SchoolYear, MonthFilter);
    public bool ShowDetails(Guid moduleId) => DetailsOverrides?.TryGetValue(moduleId, out var show) != true || show;
    // A break starts BEFORE the section. Opening-page modules stay together;
    // compressed layout ignores discretionary breaks. Landscape modules always
    // require a fresh page, even when an older client supplies a false override.
    public IReadOnlySet<Guid> PageBreakBeforeModuleIds => IncludedModules
        .Where(module => module.Name is not ("Student Details" or "Signatures")
            && !(CommentsInline && module.Name == StudentPlanCommentsPrintBlock.ModuleName)
            && (StudentPlanPrintLayout.RequiresPageBreak(module.Name, IncludedModules.Any(item => item.Name == "Behaviour Plan")) || (!Compressed
                && (PageBreakOverrides?.TryGetValue(module.Id, out var enabled) == true ? enabled : module.CompiledPageBreak))))
        .Select(module => module.Id).ToHashSet();
    // The opening document section contains two independently selected modules.
    // Renderers use this composition so the screen and exported document agree.
    public IReadOnlyList<StudentPlanDocumentSection> DocumentSections => StudentPlanDocumentSections.Compose(IncludedModules);

    public static StudentPlanPdfSource Create(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, StudentPlanModulesResponse plan,
        StudentPlanPreviewOptions options)
    {
        var selected = plan.Modules.Where(module => module.Selected)
            .OrderBy(module => StudentPlanModuleOrder.Key(module.SortOrderKey, module.SortOrder), StudentPlanModuleOrder.Comparer).ToArray();
        var selectedIds = selected.Select(module => module.Id).ToHashSet();
        var excluded = (options.ExcludedModuleIds ?? []).ToHashSet();
        var notes = (options.NotesAfterSectionModuleIds ?? []).ToHashSet();
        if (!excluded.IsSubsetOf(selectedIds) || !notes.IsSubsetOf(selectedIds))
            throw new ArgumentException("Preview options must refer to modules selected in this plan.");
        var breaks = options.PageBreakOverrides ?? new Dictionary<Guid, bool>();
        var details = options.DetailsOverrides ?? new Dictionary<Guid, bool>();
        if (details.Keys.Any(id => !selectedIds.Contains(id)) || selected.Any(module => details.ContainsKey(module.Id)
            && module.Name is "Student Details" or "Signatures"))
            throw new ArgumentException("Details options must refer to configurable modules selected in this plan.");
        if (breaks.Keys.Any(id => !selectedIds.Contains(id)))
            throw new ArgumentException("Page-break options must refer to modules selected in this plan.");
        if (selected.Any(module => breaks.ContainsKey(module.Id) && module.Name is "Student Details" or "Signatures"))
            throw new ArgumentException("Student Details and Signatures must remain in the opening document section.");
        var included = selected.Where(module => !excluded.Contains(module.Id)).ToArray();
        if (included.Length == 0)
            throw new ArgumentException("Include at least one module before previewing the document.");
        if ((options.OpeningPageOnly || options.BuilderPreview) && !included.Any(module => module.Name == "Student Details"))
            throw new ArgumentException("Student Details must be included in the opening-page preview.");
        notes.ExceptWith(excluded);
        _ = StudentPlanComposeDateRange.Create(plan.Details.SchoolYear, options.MonthFilter);
        return new(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId, plan, included, notes,
            options.Compressed, options.OpeningPageOnly, breaks.Where(item => !excluded.Contains(item.Key)).ToDictionary(),
            details.Where(item => !excluded.Contains(item.Key)).ToDictionary(), options.BuilderPreview,
            options.WritingSnapshotsAtEnd && included.Any(module => module.Name == StudentPlanWritingSnapshotPrintBlock.ModuleName),
            options.WritingWordSnapshotsAtEnd && !options.WritingSnapshotsAtEnd
                && included.Any(module => module.Name == StudentPlanWritingSnapshotPrintBlock.ModuleName),
            options.GoalObjectiveDetails && included.Any(module => module.Name == StudentPlanGoalsPrintBlock.ModuleName),
            options.GoalCurriculumDetails && included.Any(module => module.Name == StudentPlanGoalsPrintBlock.ModuleName),
            options.CommentsInline && included.Any(module => module.Name == StudentPlanCommentsPrintBlock.ModuleName), options.MonthFilter);
    }
}

public sealed record StudentPlanDocumentSection(string Key, IReadOnlyList<StudentPlanModuleState> Modules,
    string? CurriculumName = null)
{
    // Goals and comments retain their Section GUID when added to a parent block.
    public bool ContainsSection(Guid sectionId) => Modules.Any(module => module.Id == sectionId);
}

public static class StudentPlanDocumentSections
{
    public static IReadOnlyList<StudentPlanDocumentSection> Compose(IReadOnlyList<StudentPlanModuleState> modules)
    {
        var selected = modules.Where(module => module.Selected).DistinctBy(module => module.Id)
            .OrderBy(module => StudentPlanModuleOrder.Key(module.SortOrderKey, module.SortOrder), StudentPlanModuleOrder.Comparer).ToArray();
        var opening = selected.Where(module => IsOpeningModule(module.Name))
            .OrderBy(module => module.Name == "Student Details" ? 0 : 1).ToArray();
        var sections = new List<StudentPlanDocumentSection>();
        if (opening.Length > 0) sections.Add(new("opening", opening));
        var body = selected.Where(module => !IsOpeningModule(module.Name)).ToArray();
        var emitted = new HashSet<Guid>();
        foreach (var module in body)
        {
            if (!emitted.Add(module.Id)) continue;
            var curriculum = Curriculum(module);
            var children = curriculum is null ? [module] : body.Where(item => Curriculum(item) == curriculum).ToArray();
            foreach (var child in children) emitted.Add(child.Id);
            sections.Add(new(curriculum switch {
                EnglishLanguageArts => "ela", Mathematics => "mathematics", _ => module.Id.ToString("D")
            }, children, curriculum));
        }
        return sections;
    }

    public const string EnglishLanguageArts = "English Language Arts and Literature";
    public const string Mathematics = "Mathematics";

    private static string? Curriculum(StudentPlanModuleState module)
    {
        // These intervention programs remain independent, even with an ELA lookup.
        if (module.Name is "Empower Reading" or "SHES Foundations" or "FMCS Foundations" or "RLNS Foundations") return null;
        if (module.Name == Mathematics) return Mathematics;
        var curriculum = !string.IsNullOrWhiteSpace(module.CurriculumName) ? module.CurriculumName : module.Group;
        return curriculum?.Trim() switch {
            EnglishLanguageArts or "English Language Arts" or "ELA" => EnglishLanguageArts,
            Mathematics => Mathematics,
            _ => null
        };
    }

    private static bool IsOpeningModule(string name) => name is "Student Details" or "Signatures";
}

public sealed record StudentPlanPdfDocument(byte[] Content, string PreviewScope = "plan",
    IReadOnlyList<StudentPlanSignatureAnchors>? SignatureAnchors = null,
    DateTimeOffset? ComposedAt = null, string? Keywords = null);

public interface IStudentPlanPdfRenderer
{
    Task<StudentPlanPdfDocument?> RenderAsync(StudentPlanPdfSource source, CancellationToken cancellationToken);
}

// Explicit unavailable fallback for hosts without a configured renderer.
// The local licensed opening-page renderer is registered separately in DI.
public sealed class PendingStudentPlanPdfRenderer : IStudentPlanPdfRenderer
{
    public Task<StudentPlanPdfDocument?> RenderAsync(StudentPlanPdfSource source, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<StudentPlanPdfDocument?>(null);
    }
}
