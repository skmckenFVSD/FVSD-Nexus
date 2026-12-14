using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanDocumentUploadTests
{
    private static readonly Guid Teacher = Guid.NewGuid(), Student = Guid.NewGuid(), Plan = Guid.NewGuid(), Note = Guid.NewGuid();
    private static string BasePath => $"/api/class-assignments/teacher-sections/{Teacher}/students/{Student}/plans/{Plan}";

    [Theory]
    [InlineData("C:\\uploads\\Report.DOCX", "Report.DOCX", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("/uploads/report.pdf", "report.pdf", "application/pdf")]
    [InlineData("Progress.xlsx", "Progress.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [InlineData("Sample.png", "Sample.png", "image/png")]
    public void Note_payload_preserves_file_bytes_and_type_and_binds_only_to_this_IPP(string name, string safeName, string mime)
    {
        var upload = StudentPlanDocumentUpload.Create(Note, " Supporting report ", " Reviewed report ", name, [1, 2, 3]);
        Assert.Equal(safeName, upload.FileName); Assert.Equal(mime, upload.MimeType);
        Assert.Equal("Supporting report", upload.Title); Assert.Equal("Reviewed report", upload.Description);
        var payload = DataverseAssessmentWorkspaceClient.BuildComposedNotePayload(Plan,
            upload.Note(), upload.MimeType);
        var classification = StudentPlanDocumentMetadata.Read((string)payload["notetext"]!);
        Assert.Equal("uploaded", classification.Kind); Assert.Equal(upload.Description, classification.Description);
        Assert.Equal($"/fvsd_studentipps({Plan:D})", payload["objectid_fvsd_studentipp@odata.bind"]);
        Assert.Equal(mime, payload["mimetype"]); Assert.Equal(true, payload["isdocument"]);
        Assert.Equal(upload.Content, Convert.FromBase64String((string)payload["documentbody"]!));
        Assert.Equal(8, payload.Count); Assert.DoesNotContain("ownerid", payload.Keys);
    }

    [Fact]
    public void Upload_validation_rejects_invalid_files_and_overlong_metadata()
    {
        foreach (var title in new[] { null, "", "   " })
            Assert.Throws<ArgumentException>(() => StudentPlanDocumentUpload.Create(Note, title, null, "Report.pdf", [1]));
        foreach (var name in new[] { "", "report.html", "report.svg", "run.exe", "report\n.pdf", new string('a', 255) + ".pdf" })
            Assert.Throws<ArgumentException>(() => StudentPlanDocumentUpload.Create(Note, null, null, name, [1]));
        Assert.Throws<ArgumentException>(() => StudentPlanDocumentUpload.Create(Guid.Empty, null, null, "Report.pdf", [1]));
        Assert.Throws<ArgumentException>(() => StudentPlanDocumentUpload.Create(Note, null, null, "Report.pdf", []));
        Assert.Throws<ArgumentException>(() => StudentPlanDocumentUpload.Create(Note, null, null, "Report.pdf", new byte[StudentPlanDocumentUpload.MaxBytes + 1]));
        Assert.Throws<ArgumentException>(() => StudentPlanDocumentUpload.Create(Note, new string('a', 501), null, "Report.pdf", [1]));
    }

    [Fact]
    public async Task Upload_endpoint_passes_exact_bytes_and_the_scoped_note_identity_without_a_composition_receipt()
    {
        using var factory = Factory(out var proxy); using var client = factory.CreateClient();
        using var request = UploadRequest();
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(1, proxy.ScopeChecks); Assert.Equal(1, proxy.Uploads);
        Assert.Equal(Note, proxy.Last!.Id); Assert.Equal(new byte[] { 1, 2, 3 }, proxy.Last.Content);
        Assert.Equal("application/vnd.openxmlformats-officedocument.wordprocessingml.document", proxy.Last.MimeType);
        var saved = await response.Content.ReadFromJsonAsync<StudentPlanDocument>();
        Assert.Equal("Report.docx", saved!.FileName);
    }

    [Theory]
    [InlineData("anonymous", 401)] [InlineData("out-of-scope", 403)]
    [InlineData("missing-header", 400)] [InlineData("missing-file", 400)]
    [InlineData("empty", 400)] [InlineData("unsupported", 400)] [InlineData("missing-id", 400)]
    [InlineData("missing-title", 400)] [InlineData("blank-title", 400)]
    public async Task Invalid_uploads_cannot_create_notes(string scenario, int status)
    {
        using var factory = Factory(out var proxy); using var client = factory.CreateClient();
        proxy.Deny = scenario == "out-of-scope";
        using var request = UploadRequest(scenario);
        Assert.Equal(status, (int)(await client.SendAsync(request)).StatusCode);
        Assert.Equal(0, proxy.Uploads);
    }

    [Theory]
    [InlineData("application/pdf", "inline", "application/pdf")]
    [InlineData("application/msword", "attachment", "application/octet-stream")]
    [InlineData("text/html", "attachment", "application/octet-stream")]
    public async Task Only_PDF_notes_display_inline_other_files_download_with_the_original_filename(string mime, string disposition, string expectedType)
    {
        using var factory = Factory(out var proxy); using var client = factory.CreateClient(); proxy.ContentType = mime;
        using var request = new HttpRequestMessage(HttpMethod.Get, BasePath + $"/documents/{Note}/content?download=false");
        request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        var result = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode); Assert.Equal(expectedType, result.Content.Headers.ContentType!.MediaType);
        if (disposition == "inline") Assert.Null(result.Content.Headers.ContentDisposition);
        else { Assert.Equal("attachment", result.Content.Headers.ContentDisposition!.DispositionType); Assert.Contains("Report.docx", result.Content.Headers.ContentDisposition.ToString()); }
    }

    private static HttpRequestMessage UploadRequest(string scenario = "valid")
    {
        var form = new MultipartFormDataContent { { new StringContent(scenario == "missing-id" ? "" : Note.ToString()), "id" },
            { new StringContent(scenario == "missing-title" ? "" : scenario == "blank-title" ? "   " : "Supporting report"), "title" }, { new StringContent("Evidence"), "description" } };
        if (scenario != "missing-file") form.Add(new ByteArrayContent(scenario == "empty" ? [] : [1, 2, 3]), "file", scenario == "unsupported" ? "run.exe" : "Report.docx");
        var request = new HttpRequestMessage(HttpMethod.Post, BasePath + "/documents/upload") { Content = form };
        if (scenario != "anonymous") request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        if (scenario != "missing-header") request.Headers.Add("X-Nexus-Document-Upload", "true");
        return request;
    }

    private static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Factory(out UploadProxy proxy)
    {
        var assessments = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, UploadProxy>(); proxy = (UploadProxy)(object)assessments;
        return new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services => {
            services.AddSingleton<IDataverseAccessContextClient, Access>(); services.AddSingleton(assessments);
        }));
    }
    public class UploadProxy : DispatchProxy
    {
        public int Uploads, ScopeChecks; public bool Deny; public string ContentType = "application/pdf"; public StudentPlanDocumentUpload? Last;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Teacher, args![3]); Assert.Equal(Student, args[4]); Assert.Equal(Plan, args[5]);
            if (Deny) throw new AssessmentWorkspaceAccessException("Outside plan scope.");
            if (method!.Name == nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanModulesAsync)) {
                ScopeChecks++; return Task.FromResult(new StudentPlanModulesResponse(Plan, "v1", StudentPlanOpeningPageSamples.Create(0).Details, []));
            }
            if (method.Name == nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanDocumentContentAsync)) {
                Assert.Equal(Note, args[6]); return Task.FromResult(new StudentPlanDocumentContent(Note, "Report.docx", ContentType, [1, 2, 3]));
            }
            Assert.Equal(nameof(IDataverseAssessmentWorkspaceClient.UploadStudentPlanDocumentAsync), method.Name);
            Uploads++; Last = (StudentPlanDocumentUpload)args[6]!;
            return Task.FromResult(new StudentPlanDocument(Last.Id, Last.Title, Last.Description, Last.FileName, Last.MimeType, Last.Content.Length, null));
        }
    }
    private sealed class Access : IDataverseAccessContextClient
    {
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DataverseAccessContext(true, Guid.NewGuid(), null, email, entraObjectId, "Teacher", "Teacher", false, true, false, null, null));
    }
}
