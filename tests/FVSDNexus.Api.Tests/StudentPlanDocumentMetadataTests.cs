using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanDocumentMetadataTests
{
    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("Requested By: Teacher\nComposed: December 14, 2026")]
    [InlineData("Signed document returned from DocuSign")]
    public void Every_unmarked_note_is_a_composed_plan_without_guessing_from_description(string? text)
    {
        var metadata = StudentPlanDocumentMetadata.Read(text);
        Assert.Equal("composed", metadata.Kind); Assert.Equal(text, metadata.Description);
    }

    [Theory]
    [InlineData("uploaded")] [InlineData("signed")]
    public void Structured_markers_round_trip_without_showing_metadata_or_changing_the_description(string kind)
    {
        var envelope = Guid.NewGuid(); var source = Guid.NewGuid();
        const string text = "Teacher's description\nSecond line <strong>retained</strong>.\n";
        var tagged = StudentPlanDocumentMetadata.Mark(text, kind, envelope, source);
        var metadata = StudentPlanDocumentMetadata.Read(tagged);
        Assert.Equal(text, metadata.Description); Assert.Equal(kind, metadata.Kind);
        Assert.Equal(envelope, metadata.EnvelopeId); Assert.Equal(source, metadata.SourceDocumentId);
        var replaced = StudentPlanDocumentMetadata.Mark(tagged, "uploaded");
        Assert.Equal(text, StudentPlanDocumentMetadata.Read(replaced).Description);
        Assert.Equal(1, replaced.Split(StudentPlanDocumentMetadata.Prefix).Length - 1);
    }

    [Theory]
    [InlineData("[[FVSD-NEXUS-DOCUMENT:not-json]]")]
    [InlineData("[[FVSD-NEXUS-DOCUMENT:{\"v\":\"1\",\"kind\":\"signed\"}]]")]
    [InlineData("[[FVSD-NEXUS-DOCUMENT:{\"v\":2,\"kind\":\"signed\"}]]")]
    [InlineData("[[FVSD-NEXUS-DOCUMENT:{\"v\":1,\"kind\":\"unknown\"}]]")]
    [InlineData("Text [[FVSD-NEXUS-DOCUMENT:{\"v\":1,\"kind\":\"signed\"}]]")]
    [InlineData("[[FVSD-NEXUS-DOCUMENT:{\"v\":1,\"kind\":\"signed\"}]]\nMore text")]
    public void Invalid_unknown_or_embedded_markers_preserve_the_original_text(string description)
    {
        var metadata = StudentPlanDocumentMetadata.Read(description);
        Assert.Equal("composed", metadata.Kind); Assert.Equal(description, metadata.Description);
    }

    [Fact]
    public void Gallery_parser_hides_markers_and_keeps_non_PDF_uploads()
    {
        var tagged = StudentPlanDocumentMetadata.Mark("Supporting report", "uploaded");
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(new { value = new[] {
            new { annotationid = Guid.NewGuid(), filename = "Report.docx", notetext = tagged, mimetype = "application/vnd.openxmlformats-officedocument.wordprocessingml.document" },
            new { annotationid = Guid.NewGuid(), filename = "IEP.pdf", notetext = "Legacy export", mimetype = "application/pdf" },
            new { annotationid = Guid.NewGuid(), filename = "Signed.pdf", notetext = StudentPlanDocumentMetadata.Mark("Completed review", "signed"), mimetype = "application/pdf" }
        } }));
        var documents = DataverseAssessmentWorkspaceClient.ParseStudentPlanDocuments(json.RootElement);
        Assert.Equal(["uploaded", "composed", "signed"], documents.Select(document => document.DocumentKind));
        Assert.Equal(["Supporting report", "Legacy export", "Completed review"], documents.Select(document => document.Description));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Uploaded_Word_note_is_returned_cleanly_and_retries_find_it_instead_of_creating_duplicates(bool lostResponse)
    {
        var plan = Guid.NewGuid();
        var upload = StudentPlanDocumentUpload.Create(Guid.NewGuid(), "Report", "Staff observations", "Report.docx", [1, 2, 3]);
        var handler = new NoteHandler(plan, upload, lostResponse);
        var client = new DataverseAssessmentWorkspaceClient(new HttpClient(handler),
            DispatchProxy.Create<ITokenAcquisition, PlanComposerPreferencesTests.TokenProxy>(), Options.Create(new DataverseOptions()),
            NullLogger<DataverseAssessmentWorkspaceClient>.Instance);
        var first = await client.SaveComposedNoteAsync(plan, upload.Note(), default, upload.MimeType);
        var retry = await client.SaveComposedNoteAsync(plan, upload.Note(), default, upload.MimeType);
        Assert.Equal(first.Id, retry.Id); Assert.Equal(1, handler.Posts);
        Assert.All(new[] { first, retry }, document => {
            Assert.Equal("uploaded", document.DocumentKind); Assert.Equal("Staff observations", document.Description);
            Assert.Equal(upload.MimeType, document.MimeType);
        });
    }

    private sealed class NoteHandler(Guid planId, StudentPlanDocumentUpload upload, bool lostResponse) : HttpMessageHandler
    {
        internal int Posts; private bool exists;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.Method == HttpMethod.Get)
            {
                var query = Uri.UnescapeDataString(request.RequestUri!.Query);
                Assert.Contains($"_objectid_value eq {planId:D}", query); Assert.Contains($"annotationid eq {upload.Id:D}", query);
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { value = exists ? new[] {
                    new { annotationid = upload.Id, filename = upload.FileName, subject = upload.Title,
                        notetext = upload.Note().Description, mimetype = upload.MimeType, filesize = upload.Content.Length }
                } : [] }) };
            }
            Assert.Equal(HttpMethod.Post, request.Method); Assert.EndsWith("/annotations", request.RequestUri!.AbsolutePath);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            Assert.Equal(upload.Note().Description, json.RootElement.GetProperty("notetext").GetString());
            Assert.Equal($"/fvsd_studentipps({planId:D})", json.RootElement.GetProperty("objectid_fvsd_studentipp@odata.bind").GetString());
            Posts++; exists = true;
            return lostResponse ? new(HttpStatusCode.InternalServerError) { Content = new StringContent("Lost reply") }
                : new(HttpStatusCode.Created) { Content = JsonContent.Create(new { annotationid = upload.Id }) };
        }
    }
}
