using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel.IO;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class ScreenerReportPdfTests
{
    [Fact]
    public void Body_uses_student_H1_curriculum_H2_subassessment_H3_and_shared_chrome()
    {
        var data = ScreenerReportSamples.Create(); var student = data.Students[0];
        var document = ScreenerReportPdf.BuildStudent(data, student, DateTimeOffset.UtcNow, 7);
        var ddl = DdlWriter.WriteToString(document);
        foreach (var expected in new[] { student.Name, "Literacy", "Numeracy", "Heading1", "Heading2", "Heading3",
            "Comprehension (TOSREC)", "Decoding Real Words (TOWRE RW)", "Math Computation (WRAT-5)", "Fort Vermilion School Division", "PRIVATE AND CONFIDENTIAL", "Generated:", "Page ", "7" })
            Assert.Contains(expected, ddl);
        Assert.Single(document.Sections.Cast<Section>());
        var paragraphs = document.Sections[0].Elements.OfType<Table>().SelectMany(table => table.Rows.Cast<Row>())
            .SelectMany(row => row.Cells.Cast<Cell>()).SelectMany(cell => cell.Elements.OfType<Paragraph>());
        Assert.Contains(paragraphs, paragraph => paragraph.Style == StyleNames.Heading3 && paragraph.Format.LeftIndent.Point == 12);
        Assert.DoesNotContain(student.Name, DdlWriter.WriteToString(document.Sections[0].Footers.Primary));
        Assert.DoesNotContain(student.Name, DdlWriter.WriteToString(document.Sections[0].Headers.Primary));
        Assert.Contains("0", ddl); Assert.Contains("Below Average", ddl);
        var fallOnly = data with { Entries = data.Entries.Where(entry => entry.Period == 1).ToArray() };
        var fallDocument = ScreenerReportPdf.BuildStudent(fallOnly, student, DateTimeOffset.UtcNow, 1);
        var fallDdl = DdlWriter.WriteToString(fallDocument);
        foreach (var period in new[] { "Fall", "Winter", "Spring" }) Assert.Contains(period, fallDdl);
        Assert.DoesNotContain("Example Teacher 2", fallDdl); Assert.DoesNotContain("Example Teacher 3", fallDdl);
        Assert.Contains("—", fallDdl);
        var fullWidths = document.Sections[0].Elements.OfType<Table>().Where(table => table.Columns.Count == 6).Select(table => table.Columns[1].Width.Point).ToArray();
        var fallWidths = fallDocument.Sections[0].Elements.OfType<Table>().Where(table => table.Columns.Count == 6).Select(table => table.Columns[1].Width.Point).ToArray();
        Assert.Equal(fullWidths, fallWidths);
    }

    [Fact]
    public void CTOPP_PA_is_last_composite_and_other_subtests_are_labelled_once()
    {
        var data = ScreenerReportSamples.Create(); var entries = data.Entries.Where(entry => entry.StudentId == data.Students[1].Id).ToArray();
        Assert.Equal(14, entries.Length);
        var types = ScreenerReportPdf.OrderedTypes(data, entries);
        Assert.True(ScreenerReportPdf.IsPa(types[^1]));
        Assert.Equal("Phonological Awareness (Composite)", ScreenerReportPdf.AssessmentTitle(types[^1]));
        foreach (var type in types.Where(type => type.Name != "CTOPP" && !ScreenerReportPdf.IsPa(type)))
        {
            var title = ScreenerReportPdf.AssessmentTitle(type);
            Assert.EndsWith(" (Sub Test)", title); Assert.DoesNotContain("(Sub Test) (Sub Test)", title);
        }
        Assert.Equal(18, data.Entries.Count(entry => entry.StudentId == data.Students[0].Id));
    }

    [Fact]
    public void HTML_descriptions_are_plain_content_without_scripts_or_external_media()
    {
        Assert.Equal("A clear explanation.", ScreenerReportPdf.Plain("<p>A <strong>clear</strong> explanation.</p><script>FORBIDDEN</script><img src='https://example.invalid/image'>"));
    }

    [Fact]
    public void Masked_identity_replaces_name_in_the_document_and_bookmark_source()
    {
        var data = ScreenerReportSamples.Create() with { ObfuscateStudents = true };
        var student = data.Students[0]; var document = ScreenerReportPdf.BuildStudent(data, student, DateTimeOffset.UtcNow, 1);
        Assert.DoesNotContain(student.Name, DdlWriter.WriteToString(document));
        Assert.Contains(student.ObfuscatedName!, DdlWriter.WriteToString(document));
    }

    [Fact]
    public void Snapshots_are_owner_bound_and_expire_without_exposing_datasets_to_the_browser()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions()); var clock = new Clock(); var snapshots = new ScreenerReportSnapshots(cache, clock);
        var data = ScreenerReportSamples.Create(); var token = snapshots.Create("owner and role", data);
        Assert.Same(data, snapshots.Get(token, "owner and role"));
        Assert.Throws<AssessmentWorkspaceAccessException>(() => snapshots.Get(token, "different user or role"));
        clock.Now += TimeSpan.FromMinutes(16);
        Assert.Throws<AssessmentWorkspaceConflictException>(() => snapshots.Get(token, "owner and role"));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => snapshots.Get("not-a-token", "owner and role"));
        var response = new ScreenerReportResults(data.SchoolYear, data.Section.Id, [], [], token, data);
        Assert.DoesNotContain("Entries", JsonSerializer.Serialize(response)); Assert.DoesNotContain("Dataset", JsonSerializer.Serialize(response));
    }

    [Fact]
    public async Task Preview_reuses_snapshot_checks_current_membership_and_returns_private_PDF()
    {
        using var test = new Endpoint(); using var client = test.Factory.CreateClient();
        var token = await test.Load(client);
        var response = await client.SendAsync(test.Pdf(token));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore); Assert.Equal(1, test.Api.ResultsReads); Assert.Equal(1, test.Api.RosterReads);
        Assert.Equal(1, test.Renderer.Calls);
        response = await client.SendAsync(test.Pdf(token, [test.Data.Students[1].Id]));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Equal(1, test.Api.ResultsReads); Assert.Equal(2, test.Renderer.Calls);
    }

    [Fact]
    public async Task Another_user_changed_role_or_unknown_student_cannot_reuse_results()
    {
        using var test = new Endpoint(); using var client = test.Factory.CreateClient(); var token = await test.Load(client);
        using var other = test.Pdf(token, actor: "00000000-0000-0000-0000-000000000003");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(other)).StatusCode);
        using var unknown = test.Pdf(token, [Guid.NewGuid()]); Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(unknown)).StatusCode);
        test.Access.Role = "Teacher";
        using var role = test.Pdf(token); Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(role)).StatusCode);
        Assert.Equal(0, test.Renderer.Calls); Assert.Equal(0, test.Api.RosterReads);
    }

    [Fact]
    public async Task Removed_student_expired_results_and_missing_licence_return_explicit_failures()
    {
        using var test = new Endpoint(); using var client = test.Factory.CreateClient(); var token = await test.Load(client);
        test.Api.RemoveStudents = true;
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(test.Pdf(token))).StatusCode); Assert.Equal(0, test.Renderer.Calls);
        test.Api.RemoveStudents = false; test.Renderer.Pending = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.SendAsync(test.Pdf(token))).StatusCode);
        test.Factory.Services.GetRequiredService<IMemoryCache>().Remove("screener-report:" + token);
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(test.Pdf(token))).StatusCode);
    }

    private sealed class Endpoint : IDisposable
    {
        internal readonly ScreenerReportDataset Data = ScreenerReportSamples.Create();
        internal readonly AccessClient Access = new(); internal readonly TestRenderer Renderer = new(); internal readonly DataProxy Api;
        internal readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Factory;
        public Endpoint()
        {
            var api = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, DataProxy>(); Api = (DataProxy)(object)api; Api.Data = Data;
            Factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services => {
                services.AddSingleton<IDataverseAccessContextClient>(Access); services.AddSingleton(api); services.AddSingleton<IScreenerReportPdfRenderer>(Renderer);
            }));
        }
        internal async Task<string> Load(HttpClient client)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/class-assignments/report-card/results") {
                Content = JsonContent.Create(new ScreenerReportRequest(Data.Section.SchoolId, "Foundations", Data.Section.Id, null, Data.SchoolYear,
                    [1, 2, 3], null, ["TOSREC"], [Data.Types[0].Id])) };
            request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
            var response = await client.SendAsync(request); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.False(json.RootElement.TryGetProperty("dataset", out _)); return json.RootElement.GetProperty("resultToken").GetString()!;
        }
        internal HttpRequestMessage Pdf(string token, IReadOnlyList<Guid>? students = null, string actor = "00000000-0000-0000-0000-000000000002")
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/class-assignments/report-card/pdf") { Content = JsonContent.Create(new ScreenerReportPdfRequest(token, students ?? [Data.Students[0].Id])) };
            request.Headers.Add("X-Test-Object-Id", actor); return request;
        }
        public void Dispose() => Factory.Dispose();
    }
    public class DataProxy : DispatchProxy
    {
        internal ScreenerReportDataset Data = null!; internal int ResultsReads, RosterReads; internal bool RemoveStudents;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetScreenerReportResultsAsync))
            { ResultsReads++; return Task.FromResult(new ScreenerReportResults(Data.SchoolYear, Data.Section.Id, [], [], Dataset: Data)); }
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetStudentsAsync))
            { RosterReads++; return Task.FromResult<IReadOnlyList<AssessmentStudent>>(RemoveStudents ? [] : Data.Students); }
            throw new InvalidOperationException("PDF refinements must not repeat assessment queries or perform writes.");
        }
    }
    private sealed class AccessClient : IDataverseAccessContextClient
    {
        private readonly Guid id = Guid.NewGuid(); public string Role = "Executive";
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DataverseAccessContext(true, id, null, email, entraObjectId, Role, Role, false, true, false, null, null));
    }
    private sealed class TestRenderer : IScreenerReportPdfRenderer
    {
        public int Calls; public bool Pending;
        public byte[]? Render(ScreenerReportDataset data, IReadOnlyList<Guid> students, CancellationToken cancellationToken)
        { Calls++; return Pending ? null : Encoding.ASCII.GetBytes("%PDF-synthetic-endpoint-proof"); }
    }
    private sealed class Clock : TimeProvider
    { public DateTimeOffset Now = new(2026, 12, 16, 18, 0, 0, TimeSpan.Zero); public override DateTimeOffset GetUtcNow() => Now; }
}
