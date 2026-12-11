using System.Reflection;
using System.Text;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Docusign;
using FVSDNexus.Api.Documents;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanEnvelopeDocumentTests
{
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7\n/sig1/ /date1/ /comments1/\n%%EOF");

    [Theory]
    [InlineData("Student, Demo - IEP (December 11, 2026).pdf", "Student, Demo - IEP (December 11, 2026).pdf")]
    [InlineData(null, "Document.pdf")]
    [InlineData("", "Document.pdf")]
    [InlineData("  ", "Document.pdf")]
    public void Selected_Note_bytes_and_filename_are_used_without_rebuilding_or_transforming_the_PDF(string? name, string expected)
    {
        var planId = Guid.NewGuid();
        var document = new StudentPlanDocumentContent(Guid.NewGuid(), name!, "application/pdf", Pdf);
        var draft = StudentPlanEnvelopeContent.DraftWithDocument(planId, "Student, Demo", document);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(draft));
        var attachment = Assert.Single(json.RootElement.GetProperty("documents").EnumerateArray());
        Assert.Equal(expected, attachment.GetProperty("name").GetString());
        Assert.Equal("pdf", attachment.GetProperty("fileExtension").GetString());
        Assert.Equal("1", attachment.GetProperty("documentId").GetString());
        Assert.Equal("false", attachment.GetProperty("transformPdfFields").GetString());
        Assert.Equal(Pdf, Convert.FromBase64String(attachment.GetProperty("documentBase64").GetString()!));
        Assert.False(attachment.TryGetProperty("assignTabsToRecipientId", out _));
        Assert.False(attachment.TryGetProperty("remoteUrl", out _));
        Assert.Equal("created", json.RootElement.GetProperty("status").GetString());
        Assert.Equal(planId.ToString("D"), Assert.Single(json.RootElement.GetProperty("customFields")
            .GetProperty("textCustomFields").EnumerateArray()).GetProperty("value").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("%PDF")]
    [InlineData("Word document")]
    public void Missing_or_non_PDF_content_cannot_be_attached_as_an_IPP(string content)
    {
        var document = new StudentPlanDocumentContent(Guid.NewGuid(), "Plan.pdf", "application/pdf", Encoding.ASCII.GetBytes(content));
        Assert.Throws<ArgumentException>(() => StudentPlanEnvelopeContent.DraftWithDocument(Guid.NewGuid(), "Demo", document));
    }

    [Fact]
    public async Task Preparation_uses_the_preview_selection_even_when_it_is_not_the_latest_export_and_makes_only_authorised_reads()
    {
        var client = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, SelectedNoteProxy>();
        var reader = (SelectedNoteProxy)(object)client;
        var access = new DataverseAccessContext(true, Guid.NewGuid(), null, "teacher@example.test", null,
            "Teacher", "Teacher", false, true, false, null, null);
        var prepared = await new StudentPlanEnvelopePreparation(client).PrepareDocumentAsync(access, null, false,
            reader.Teacher, reader.Student, reader.Plan, reader.Selected);
        Assert.Equal(reader.Selected, prepared.DocumentId);
        Assert.Equal("Earlier selected export.pdf", prepared.FileName);
        Assert.Equal(2, reader.Reads);
        Assert.Same(Pdf, reader.ContentRead);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Out_of_scope_or_mismatched_document_selection_cannot_produce_a_draft(bool deny, bool mismatch)
    {
        var client = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, SelectedNoteProxy>();
        var reader = (SelectedNoteProxy)(object)client;
        reader.Deny = deny; reader.Mismatch = mismatch;
        var access = new DataverseAccessContext(true, Guid.NewGuid(), null, "teacher@example.test", null,
            "Teacher", "Teacher", false, true, false, null, null);
        await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => new StudentPlanEnvelopePreparation(client)
            .PrepareDocumentAsync(access, null, false, reader.Teacher, reader.Student, reader.Plan, reader.Selected));
    }

    public class SelectedNoteProxy : DispatchProxy
    {
        internal readonly Guid Teacher = Guid.NewGuid(), Student = Guid.NewGuid(), Plan = Guid.NewGuid(), Selected = Guid.NewGuid();
        internal int Reads; internal bool Deny, Mismatch; internal byte[]? ContentRead;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Teacher, args![3]); Assert.Equal(Student, args[4]); Assert.Equal(Plan, args[5]);
            if (Deny) throw new AssessmentWorkspaceAccessException("Outside the permitted IPP scope.");
            Reads++;
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanModulesAsync))
                return Task.FromResult(new StudentPlanModulesResponse(Plan, "\"v1\"", StudentPlanOpeningPageSamples.Create(0).Details,
                    [], new("Student, Demo", "999999")));
            if (method?.Name != nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanDocumentContentAsync))
                throw new InvalidOperationException("Preparation must not select a latest document, regenerate a PDF, or invoke any write.");
            Assert.Equal(Selected, args[6]);
            ContentRead = Pdf;
            return Task.FromResult(new StudentPlanDocumentContent(Mismatch ? Guid.NewGuid() : Selected, "Earlier selected export.pdf", "application/pdf", Pdf));
        }
    }
}
