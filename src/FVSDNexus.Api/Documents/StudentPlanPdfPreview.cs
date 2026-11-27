using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

public sealed record StudentPlanPreviewOptions(
    IReadOnlyList<Guid>? ExcludedModuleIds,
    IReadOnlyList<Guid>? NotesAfterSectionModuleIds);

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
    IReadOnlySet<Guid> NotesAfterSectionModuleIds)
{
    public static StudentPlanPdfSource Create(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, StudentPlanModulesResponse plan,
        StudentPlanPreviewOptions options)
    {
        var selected = plan.Modules.Where(module => module.Selected).OrderBy(module => module.SortOrder).ToArray();
        var selectedIds = selected.Select(module => module.Id).ToHashSet();
        var excluded = (options.ExcludedModuleIds ?? []).ToHashSet();
        var notes = (options.NotesAfterSectionModuleIds ?? []).ToHashSet();
        if (!excluded.IsSubsetOf(selectedIds) || !notes.IsSubsetOf(selectedIds))
            throw new ArgumentException("Preview options must refer to modules selected in this plan.");
        var included = selected.Where(module => !excluded.Contains(module.Id)).ToArray();
        if (included.Length == 0)
            throw new ArgumentException("Include at least one module before previewing the document.");
        notes.ExceptWith(excluded);
        return new(accessContext, developmentRole, isDeveloper, teacherSectionId, studentId, plan, included, notes);
    }
}

public sealed record StudentPlanPdfDocument(byte[] Content);

public interface IStudentPlanPdfRenderer
{
    Task<StudentPlanPdfDocument?> RenderAsync(StudentPlanPdfSource source, CancellationToken cancellationToken);
}

// Replaced in DI by the approved PDF provider once its package and licence are
// confirmed. Never substitute a historical export or incomplete sample PDF.
public sealed class PendingStudentPlanPdfRenderer : IStudentPlanPdfRenderer
{
    public Task<StudentPlanPdfDocument?> RenderAsync(StudentPlanPdfSource source, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<StudentPlanPdfDocument?>(null);
    }
}
