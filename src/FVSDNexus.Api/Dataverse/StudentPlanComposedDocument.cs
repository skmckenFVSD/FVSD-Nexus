namespace FVSDNexus.Api.Dataverse;

public sealed record StudentPlanComposedDocument(Guid Id, string Title, string FileName, string Description, byte[] Content);

public sealed partial class DataverseAssessmentWorkspaceClient
{
    public async Task<StudentPlanDocument> SaveStudentPlanDocumentAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        StudentPlanComposedDocument document, CancellationToken cancellationToken = default)
    {
        await ValidateStudentPlanAccessAsync(accessContext, developmentRole, isDeveloper,
            teacherSectionId, studentId, planId, cancellationToken);
        return await SaveComposedNoteAsync(planId, document, cancellationToken);
    }

    internal async Task<StudentPlanDocument> SaveComposedNoteAsync(Guid planId, StudentPlanComposedDocument document,
        CancellationToken cancellationToken, string mimeType = "application/pdf")
    {
        var existing = await FindComposedNoteAsync(planId, document.Id, cancellationToken);
        if (existing is not null) return existing;
        try
        {
            await CreateRecordAsync("annotations", BuildComposedNotePayload(planId, document, mimeType), "annotationid", cancellationToken);
        }
        catch (HttpRequestException)
        {
            // A retry or simultaneous click can encounter the same primary key.
            // Never create a second attachment or overwrite an existing note.
            existing = await FindComposedNoteAsync(planId, document.Id, cancellationToken);
            if (existing is not null) return existing;
            throw;
        }
        var metadata = StudentPlanDocumentMetadata.Read(document.Description);
        return new(document.Id, document.Title, metadata.Description, document.FileName, mimeType, document.Content.Length, null, metadata.Kind);
    }

    private async Task<StudentPlanDocument?> FindComposedNoteAsync(Guid planId, Guid noteId, CancellationToken cancellationToken)
    {
        using var response = await GetJsonAsync("annotations?$select=annotationid,subject,notetext,filename,mimetype,filesize,modifiedon&$filter="
            + Uri.EscapeDataString($"annotationid eq {noteId:D} and _objectid_value eq {planId:D} and isdocument eq true") + "&$top=1", cancellationToken);
        return ParseStudentPlanDocuments(response.RootElement).SingleOrDefault();
    }

    internal static Dictionary<string, object?> BuildComposedNotePayload(Guid planId, StudentPlanComposedDocument document, string mimeType = "application/pdf") => new()
    {
        ["annotationid"] = document.Id,
        ["subject"] = document.Title,
        ["notetext"] = document.Description,
        ["isdocument"] = true,
        ["filename"] = document.FileName,
        ["mimetype"] = mimeType,
        ["documentbody"] = Convert.ToBase64String(document.Content),
        ["objectid_fvsd_studentipp@odata.bind"] = $"/fvsd_studentipps({planId:D})",
    };
}
