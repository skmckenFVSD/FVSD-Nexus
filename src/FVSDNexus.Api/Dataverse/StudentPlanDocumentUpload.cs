namespace FVSDNexus.Api.Dataverse;

public sealed record StudentPlanDocumentUpload(Guid Id, string Title, string Description,
    string FileName, string MimeType, byte[] Content)
{
    public const int MaxBytes = 20 * 1024 * 1024;
    internal StudentPlanComposedDocument Note() => new(Id, Title, FileName,
        StudentPlanDocumentMetadata.Mark(Description, "uploaded"), Content);
    private static readonly IReadOnlyDictionary<string, string> Types = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
        [".pdf"] = "application/pdf", [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"] = "application/vnd.ms-excel", [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".ppt"] = "application/vnd.ms-powerpoint", [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".txt"] = "text/plain", [".csv"] = "text/csv", [".rtf"] = "application/rtf",
        [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".gif"] = "image/gif",
        [".tif"] = "image/tiff", [".tiff"] = "image/tiff",
        [".odt"] = "application/vnd.oasis.opendocument.text", [".ods"] = "application/vnd.oasis.opendocument.spreadsheet",
        [".odp"] = "application/vnd.oasis.opendocument.presentation"
    };

    public static StudentPlanDocumentUpload Create(Guid id, string? title, string? description, string fileName, byte[] content)
    {
        var name = fileName.Replace('\\', '/').Split('/').Last().Trim();
        if (id == Guid.Empty) throw new ArgumentException("A document upload identity is required.");
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.Any(char.IsControl))
            throw new ArgumentException("Choose a file with a valid filename of up to 255 characters.");
        if (!Types.TryGetValue(Path.GetExtension(name), out var mime))
            throw new ArgumentException("Choose a PDF, Office document, text file, OpenDocument file or image.");
        if (content.Length is < 1 or > MaxBytes) throw new ArgumentException("Choose a non-empty document up to 20 MB.");
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Title is required.");
        title = title.Trim();
        description = description?.Trim() ?? "";
        if (title.Length > 500 || description.Length > 10000)
            throw new ArgumentException("Use a title up to 500 characters and a description up to 10,000 characters.");
        return new(id, title, description, name, mime, content);
    }
}

public sealed partial class DataverseAssessmentWorkspaceClient
{
    public async Task<StudentPlanDocument> UploadStudentPlanDocumentAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        StudentPlanDocumentUpload upload, CancellationToken cancellationToken = default)
    {
        await ValidateStudentPlanAccessAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, planId, cancellationToken);
        var document = StudentPlanDocumentUpload.Create(upload.Id, upload.Title, upload.Description, upload.FileName, upload.Content);
        return await SaveComposedNoteAsync(planId, document.Note(), cancellationToken, document.MimeType);
    }
}
