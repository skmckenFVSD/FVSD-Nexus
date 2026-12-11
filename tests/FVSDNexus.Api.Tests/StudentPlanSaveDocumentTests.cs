using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanSaveDocumentTests
{
    private static readonly Guid Teacher = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid Student = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid Plan = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private const string UserId = "00000000-0000-0000-0000-000000000002";
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7\nExact composed preview bytes\n%%EOF");
    private static readonly DateTimeOffset Composed = new(2026, 12, 12, 1, 15, 0, TimeSpan.Zero);
    private const string Keywords = "Student Details; Signatures; Oral Reading Fluency (ORF)";
    private static readonly StudentPlanModulesResponse Modules = new(Plan, "\"v1\"",
        StudentPlanOpeningPageSamples.Create(0).Details,
        [new(Guid.NewGuid(), "Student Details", "General", "", "", 1, true, true, false, false, true, null)],
        new("Demo, Student", "999999"));
    private static ClaimsPrincipal User(string id = UserId) => new(new ClaimsIdentity([new Claim("oid", id)], "test"));
    private static StudentPlanPdfDocument Document => new(Pdf, "builder-preview", [], Composed, Keywords);

    [Theory]
    [InlineData("2026-12-12T01:15:00+00:00", "December 11, 2026", "December 11, 2026 at 6:15 pm")]
    [InlineData("2026-07-01T05:30:00+00:00", "June 30, 2026", "June 30, 2026 at 11:30 pm")]
    public void Name_and_description_use_Alberta_local_composition_time_and_the_PDF_keywords(string timestamp, string date, string composed)
    {
        var clock = new Clock();
        var tickets = new StudentPlanCompositionTicket(new EphemeralDataProtectionProvider(), clock);
        var document = Document with { ComposedAt = DateTimeOffset.Parse(timestamp) };
        var ticket = tickets.Create(User(), Teacher, Student, Modules, document);
        var receipt = tickets.Validate(ticket, User(), Teacher, Student, Plan, Modules.ETag, Pdf);
        var note = receipt.Note("Test Full Name", Pdf);
        Assert.Equal($"Demo, Student - IEP ({date}).pdf", note.FileName);
        Assert.Equal($"Demo, Student - IEP ({date})", note.Title);
        Assert.Equal($"Requested By: Test Full Name\nComposed: {composed} Mountain Time\nModules: {Keywords}", note.Description);
        Assert.Equal(Pdf, note.Content);
        Assert.DoesNotContain("999999", note.Description);
    }

    [Fact]
    public void Receipt_binds_exact_bytes_owner_assignment_student_plan_version_and_expiry()
    {
        var clock = new Clock();
        var tickets = new StudentPlanCompositionTicket(new EphemeralDataProtectionProvider(), clock);
        var ticket = tickets.Create(User(), Teacher, Student, Modules, Document);
        var first = tickets.Validate(ticket, User(), Teacher, Student, Plan, Modules.ETag, Pdf);
        Assert.Equal(first.NoteId, tickets.Validate(ticket, User(), Teacher, Student, Plan, Modules.ETag, Pdf).NoteId);
        Assert.Throws<AssessmentWorkspaceAccessException>(() => tickets.Validate(ticket, User(Guid.NewGuid().ToString()), Teacher, Student, Plan, Modules.ETag, Pdf));
        Assert.Throws<AssessmentWorkspaceAccessException>(() => tickets.Validate(ticket, User(), Guid.NewGuid(), Student, Plan, Modules.ETag, Pdf));
        Assert.Throws<AssessmentWorkspaceAccessException>(() => tickets.Validate(ticket, User(), Teacher, Guid.NewGuid(), Plan, Modules.ETag, Pdf));
        Assert.Throws<AssessmentWorkspaceAccessException>(() => tickets.Validate(ticket, User(), Teacher, Student, Guid.NewGuid(), Modules.ETag, Pdf));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => tickets.Validate(ticket, User(), Teacher, Student, Plan, "\"v2\"", Pdf));
        Assert.Throws<ArgumentException>(() => tickets.Validate(ticket, User(), Teacher, Student, Plan, Modules.ETag, "%PDF-changed"u8.ToArray()));
        Assert.Throws<ArgumentException>(() => tickets.Validate(ticket, User(), Teacher, Student, Plan, Modules.ETag, []));
        Assert.Throws<ArgumentException>(() => tickets.Validate("forged receipt", User(), Teacher, Student, Plan, Modules.ETag, Pdf));
        clock.Now = clock.Now.AddHours(2);
        Assert.Throws<AssessmentWorkspaceConflictException>(() => tickets.Validate(ticket, User(), Teacher, Student, Plan, Modules.ETag, Pdf));
    }

    [Fact]
    public void Note_payload_targets_the_standard_IPP_annotation_and_never_changes_ownership_or_IPP_data()
    {
        var ticket = new StudentPlanCompositionTicket(new EphemeralDataProtectionProvider(), new Clock());
        var note = ticket.Validate(ticket.Create(User(), Teacher, Student, Modules, Document), User(), Teacher, Student, Plan, Modules.ETag, Pdf).Note("Full Name", Pdf);
        var payload = DataverseAssessmentWorkspaceClient.BuildComposedNotePayload(Plan, note);
        Assert.Equal($"/fvsd_studentipps({Plan:D})", payload["objectid_fvsd_studentipp@odata.bind"]);
        Assert.Equal(note.Id, payload["annotationid"]);
        Assert.Equal("application/pdf", payload["mimetype"]);
        Assert.Equal(true, payload["isdocument"]);
        Assert.Equal(Pdf, Convert.FromBase64String((string)payload["documentbody"]!));
        Assert.Equal(8, payload.Count);
        Assert.DoesNotContain("ownerid", payload.Keys);
    }

    [Fact]
    public void Filename_is_safe_and_bounded_without_changing_the_description_keywords()
    {
        var tickets = new StudentPlanCompositionTicket(new EphemeralDataProtectionProvider(), new Clock());
        var plan = Modules with { DocumentIdentity = new("Bad:/\\Name?\n" + new string('x', 300), "999999") };
        var note = tickets.Validate(tickets.Create(User(), Teacher, Student, plan, Document), User(), Teacher, Student, Plan, Modules.ETag, Pdf).Note("Full Name", Pdf);
        Assert.True(note.FileName.Length < 255);
        Assert.DoesNotContain('/', note.FileName);
        Assert.DoesNotContain('\n', note.FileName);
        Assert.Contains(Keywords, note.Description);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Annotation_transport_is_idempotent_even_when_the_create_response_is_lost(bool lostResponse)
    {
        var note = new StudentPlanComposedDocument(Guid.NewGuid(), "IEP", "IEP.pdf", "Requested By: Full Name", Pdf);
        var handler = new NoteHandler(note, lostResponse);
        var client = new DataverseAssessmentWorkspaceClient(new HttpClient(handler),
            DispatchProxy.Create<ITokenAcquisition, PlanComposerPreferencesTests.TokenProxy>(),
            Options.Create(new DataverseOptions()), NullLogger<DataverseAssessmentWorkspaceClient>.Instance);
        var first = await client.SaveComposedNoteAsync(Plan, note, default);
        var retried = await client.SaveComposedNoteAsync(Plan, note, default);
        Assert.Equal(note.Id, first.Id);
        Assert.Equal(first.Id, retried.Id);
        Assert.Equal(1, handler.Posts);
    }

    [Fact]
    public async Task Preview_to_save_transfers_the_exact_PDF_without_rendering_again_and_receipt_is_retry_stable()
    {
        using var factory = Factory(out var proxy, out var renderer);
        using var client = factory.CreateClient();
        var (receipt, bytes) = await Preview(client);
        Assert.Equal(Pdf, bytes);
        Assert.Equal(1, renderer.Calls);
        using var save = Save(receipt, bytes);
        var saved = await client.SendAsync(save);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.True(saved.Headers.CacheControl?.NoStore);
        using var result = JsonDocument.Parse(await saved.Content.ReadAsStringAsync());
        Assert.Equal("Demo, Student - IEP (December 11, 2026).pdf", result.RootElement.GetProperty("fileName").GetString());
        Assert.Contains("Requested By: Test Display Name", proxy.LastNote!.Description);
        Assert.Contains(Keywords, proxy.LastNote.Description);
        Assert.Equal(Pdf, proxy.LastNote.Content);
        var noteId = proxy.LastNote.Id;
        using var retry = Save(receipt, bytes);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(retry)).StatusCode);
        Assert.Equal(noteId, proxy.LastNote.Id);
        Assert.Equal(1, renderer.Calls); // Save never silently regenerates the reviewed document.
        Assert.Equal(2, proxy.Saves);
    }

    [Theory]
    [InlineData("anonymous", 401)]
    [InlineData("out-of-scope", 403)]
    [InlineData("stale-version", 409)]
    [InlineData("missing-version", 428)]
    [InlineData("changed-pdf", 400)]
    [InlineData("forged-receipt", 400)]
    [InlineData("other-owner", 403)]
    [InlineData("expired", 409)]
    [InlineData("missing-file", 400)]
    public async Task Invalid_save_requests_cannot_write_a_Note(string scenario, int status)
    {
        using var factory = Factory(out var proxy, out _);
        using var client = factory.CreateClient();
        var (receipt, bytes) = await Preview(client);
        if (scenario == "out-of-scope") proxy.DenyAccess = true;
        if (scenario == "expired") factory.Services.GetRequiredService<Clock>().Now = Composed.AddHours(3);
        using var request = Save(scenario == "forged-receipt" ? "forged" : receipt,
            scenario == "changed-pdf" ? "%PDF-other"u8.ToArray() : bytes,
            authenticated: scenario != "anonymous", version: scenario == "missing-version" ? null : scenario == "stale-version" ? "\"old\"" : "\"v1\"");
        if (scenario == "other-owner")
        {
            request.Headers.Remove("X-Test-Object-Id");
            request.Headers.Add("X-Test-Object-Id", Guid.NewGuid().ToString());
        }
        if (scenario == "missing-file") request.Content = new MultipartFormDataContent { { new StringContent(receipt), "composition" } };
        var response = await client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(0, proxy.Saves);
    }

    private static async Task<(string Receipt, byte[] Bytes)> Preview(HttpClient client)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Path + "/document-preview")
        { Content = JsonContent.Create(new StudentPlanPreviewOptions(null, null, BuilderPreview: true)) };
        request.Headers.Add("X-Test-Object-Id", UserId);
        request.Headers.TryAddWithoutValidation("If-Match", "\"v1\"");
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (response.Headers.GetValues("X-Nexus-Composition").Single(), await response.Content.ReadAsByteArrayAsync());
    }

    private static string Path => $"/api/class-assignments/teacher-sections/{Teacher}/students/{Student}/plans/{Plan}";
    private static HttpRequestMessage Save(string receipt, byte[] bytes, bool authenticated = true, string? version = "\"v1\"")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Path + "/documents")
        { Content = new MultipartFormDataContent { { new StringContent(receipt), "composition" }, { new ByteArrayContent(bytes), "pdf", "ignored-client-name.pdf" } } };
        if (authenticated) request.Headers.Add("X-Test-Object-Id", UserId);
        if (version is not null) request.Headers.TryAddWithoutValidation("If-Match", version);
        return request;
    }

    private static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Factory(out PlanProxy proxy, out Renderer renderer)
    {
        var client = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, PlanProxy>();
        proxy = (PlanProxy)(object)client;
        renderer = new Renderer();
        var testRenderer = renderer;
        var clock = new Clock();
        return new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IDataverseAccessContextClient, Access>();
            services.AddSingleton(client);
            services.AddSingleton<IStudentPlanPdfRenderer>(testRenderer);
            services.AddSingleton(clock);
            services.AddSingleton<TimeProvider>(clock);
        }));
    }

    public class PlanProxy : DispatchProxy
    {
        public int Saves; public bool DenyAccess; public StudentPlanComposedDocument? LastNote;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Teacher, args![3]); Assert.Equal(Student, args[4]); Assert.Equal(Plan, args[5]);
            if (DenyAccess) throw new AssessmentWorkspaceAccessException("Outside plan scope.");
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanModulesAsync)) return Task.FromResult(Modules);
            if (method?.Name != nameof(IDataverseAssessmentWorkspaceClient.SaveStudentPlanDocumentAsync)) throw new InvalidOperationException("Unexpected query/write.");
            Saves++; LastNote = (StudentPlanComposedDocument)args[6]!;
            return Task.FromResult(new StudentPlanDocument(LastNote.Id, LastNote.Title, LastNote.Description, LastNote.FileName, "application/pdf", LastNote.Content.Length, Composed));
        }
    }
    private sealed class Access : IDataverseAccessContextClient
    {
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DataverseAccessContext(true, Guid.NewGuid(), null, email, entraObjectId, "Teacher", "Teacher", false, true, false, null, null));
    }
    public sealed class Renderer : IStudentPlanPdfRenderer
    {
        public int Calls;
        public Task<StudentPlanPdfDocument?> RenderAsync(StudentPlanPdfSource source, CancellationToken cancellationToken)
        { Calls++; return Task.FromResult<StudentPlanPdfDocument?>(Document); }
    }
    public sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = Composed;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class NoteHandler(StudentPlanComposedDocument note, bool lostResponse) : HttpMessageHandler
    {
        internal int Posts;
        private bool _exists;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("annotations", request.RequestUri!.Segments.Last());
            if (request.Method == HttpMethod.Get)
            {
                var query = Uri.UnescapeDataString(request.RequestUri.Query);
                Assert.Contains($"annotationid eq {note.Id:D}", query);
                Assert.Contains($"_objectid_value eq {Plan:D}", query);
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { value = _exists
                    ? new[] { new { annotationid = note.Id, subject = note.Title, notetext = note.Description,
                        filename = note.FileName, mimetype = "application/pdf", filesize = Pdf.Length } } : [] }) };
            }
            Assert.Equal(HttpMethod.Post, request.Method);
            using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            Assert.Equal(note.Id, payload.RootElement.GetProperty("annotationid").GetGuid());
            Assert.Equal($"/fvsd_studentipps({Plan:D})", payload.RootElement.GetProperty("objectid_fvsd_studentipp@odata.bind").GetString());
            Assert.Equal(Pdf, Convert.FromBase64String(payload.RootElement.GetProperty("documentbody").GetString()!));
            Assert.False(_exists);
            Posts++; _exists = true;
            return lostResponse ? new(HttpStatusCode.InternalServerError) { Content = new StringContent("Synthetic lost response") }
                : new(HttpStatusCode.Created) { Content = JsonContent.Create(new { annotationid = note.Id }) };
        }
    }
}
