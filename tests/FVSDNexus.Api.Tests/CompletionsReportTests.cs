using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using MigraDoc.DocumentObjectModel.Tables;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class CompletionsReportTests
{
    private static AssessmentTestingRule Rule(string assessment, params int[] grades) => new(Guid.NewGuid(), assessment, Guid.NewGuid(), assessment, assessment,
        Guid.NewGuid(), assessment == "PNSA" ? "Mathematics" : "Literacy", Guid.NewGuid(), "2026 / 2027", null, true,
        [new(1, "Fall", true, grades, null), new(2, "Winter", false, [], null), new(3, "Spring", true, [3], null)]);

    [Theory]
    [InlineData(2, 1, true, false, "submitted")]
    [InlineData(2, 1, false, false, "not-submitted")]
    [InlineData(2, 1, true, true, "not-applicable")]
    [InlineData(2, 2, true, false, "not-applicable")]
    [InlineData(2, 3, false, false, "not-applicable")]
    [InlineData(3, 3, false, false, "not-submitted")]
    public void Cells_use_matrix_grade_period_and_exempt_before_presence(int grade, int period, bool saved, bool exempt, string expected) =>
        Assert.Equal(expected, DataverseAssessmentWorkspaceClient.CompletionCellStatus(Rule("PNSA", 2), grade, period, saved, exempt));

    [Fact]
    public void Curriculum_options_include_all_configured_families_and_Foundations_combines_both()
    {
        var rules = new[] { Rule("TOSREC", 2), Rule("LeNS", 2), Rule("PNSA", 2), Rule("CTOPP", 2) };
        Assert.Equal(3, DataverseAssessmentWorkspaceClient.CompletionsRules(rules, "Literacy").Count);
        Assert.Equal("PNSA", Assert.Single(DataverseAssessmentWorkspaceClient.CompletionsRules(rules, "Mathematics")).AssessmentType);
        Assert.Equal(4, DataverseAssessmentWorkspaceClient.CompletionsRules(rules, "Foundations").Count);
        Assert.Equal(4, DataverseAssessmentWorkspaceClient.CompletionsRules(rules, "Homeroom").Count);
    }

    [Fact]
    public void Reads_are_bounded_and_only_select_presence_and_exemption_fields()
    {
        var definition = DataverseAssessmentWorkspaceClient.HistoryDefinitions.Single(item => item.Type == "PNSA");
        var id = Guid.NewGuid();
        var query = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildCompletionsReportQuery(definition, [id], "2026 / 2027", [1]));
        Assert.Contains("_fvsd_student_value eq " + id, query); Assert.Contains("fvsd_exempt", query);
        Assert.Contains("statecode eq 0", query); Assert.Contains("2026 / 2027", query); Assert.Contains("2026/2027", query);
        Assert.Contains("fvsd_period eq 1", query); Assert.DoesNotContain("fvsd_period eq 2", query); Assert.DoesNotContain("score", query);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BuildCompletionsReportQuery(definition, [], "2026 / 2027", [1]));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BuildCompletionsReportQuery(definition, Enumerable.Range(0, 41).Select(_ => Guid.NewGuid()).ToArray(), "2026 / 2027", [1]));
    }

    [Fact]
    public void Document_is_landscape_periods_start_new_pages_and_grade_column_headings_repeat()
    {
        var data = CompletionsReportSamples.Create(); var document = CompletionsReportPdf.Build(data, DateTimeOffset.UtcNow);
        Assert.Equal(3, document.Sections.Count);
        foreach (var section in document.Sections.Cast<Section>())
        {
            Assert.Equal(Orientation.Landscape, section.PageSetup.Orientation); Assert.Equal(BreakType.BreakNextPage, section.PageSetup.SectionStart);
            Assert.Contains("PRIVATE AND CONFIDENTIAL", DdlWriter.WriteToString(section.Headers.Primary));
            var tables = section.Elements.OfType<Table>().ToArray(); Assert.Equal(2, tables.Length);
            Assert.All(tables, table => { Assert.True(table.Rows[0].HeadingFormat); Assert.True(table.Rows[1].HeadingFormat); Assert.Equal(11, table.Columns.Count); });
            Assert.Equal(67, tables[0].Rows.Count); Assert.Equal(21, tables[1].Rows.Count);
        }
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains("Grade 2", ddl); Assert.Contains("Grade 3", ddl); Assert.Contains("N/A", ddl); Assert.Contains("✓", ddl); Assert.Contains("×", ddl);
        var masked = DdlWriter.WriteToString(CompletionsReportPdf.Build(data with { ObfuscateStudents = true }, DateTimeOffset.UtcNow));
        Assert.DoesNotContain(data.Students[0].Name, masked); Assert.Contains("Learner 001", masked);
    }

    [Fact]
    public void Snapshot_is_owner_bound_private_and_expires()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions()); var clock = new Clock(); var snapshots = new CompletionsReportSnapshots(cache, clock);
        var data = CompletionsReportSamples.Create(3); var token = snapshots.Create("owner", data);
        Assert.Same(data, snapshots.Get(token, "owner"));
        Assert.Throws<AssessmentWorkspaceAccessException>(() => snapshots.Get(token, "another role or user"));
        clock.Now += TimeSpan.FromMinutes(16); Assert.Throws<AssessmentWorkspaceConflictException>(() => snapshots.Get(token, "owner"));
        Assert.DoesNotContain("Dataset", JsonSerializer.Serialize(new CompletionsReportResults(data.SchoolYear, data.Section.Id, 3, 3, [], token, data)));
    }

    [Fact]
    public async Task Endpoints_keep_the_whole_class_reauthorize_and_never_requery_results_for_PDF()
    {
        var data = CompletionsReportSamples.Create(3); var api = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, DataProxy>();
        var proxy = (DataProxy)(object)api; proxy.Data = data;
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services => {
            services.AddSingleton<IDataverseAccessContextClient, AccessClient>(); services.AddSingleton(api); services.AddSingleton<ICompletionsReportPdfRenderer, Renderer>();
        }));
        using var client = factory.CreateClient();
        using var optionsRequest = new HttpRequestMessage(HttpMethod.Get, "/api/class-assignments/report-options?schoolId=" + data.Section.SchoolId);
        optionsRequest.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        var optionsResponse = await client.SendAsync(optionsRequest); Assert.Equal(HttpStatusCode.OK, optionsResponse.StatusCode);
        var options = await optionsResponse.Content.ReadFromJsonAsync<ScreenerReportOptions>();
        Assert.Equal("TOSREC", Assert.Single(options!.AssessmentTypes).Group);
        Assert.Equal(data.SchoolYear, proxy.MatrixYear);
        HttpRequestMessage Request(string route, object body, string actor = "00000000-0000-0000-0000-000000000002")
        { var request = new HttpRequestMessage(HttpMethod.Post, "/api/class-assignments/completions/" + route) { Content = JsonContent.Create(body) }; request.Headers.Add("X-Test-Object-Id", actor); return request; }
        var request = new CompletionsReportRequest(data.Section.SchoolId, "Foundations", data.Section.Id, data.SchoolYear, [1], null);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(Request("results", request with { TeacherSectionId = Guid.Empty }))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(Request("results", request with { SchoolYear = "2000 / 2001" }))).StatusCode);
        Assert.Equal(0, proxy.Reads);
        var loaded = await client.SendAsync(Request("results", request)); Assert.Equal(HttpStatusCode.OK, loaded.StatusCode);
        var json = await loaded.Content.ReadFromJsonAsync<JsonElement>(); Assert.False(json.TryGetProperty("dataset", out _));
        var token = json.GetProperty("resultToken").GetString()!;
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Request("pdf", new CompletionsReportPdfRequest(token), "00000000-0000-0000-0000-000000000003"))).StatusCode);
        var pdf = await client.SendAsync(Request("pdf", new CompletionsReportPdfRequest(token)));
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode); Assert.True(pdf.Headers.CacheControl?.NoStore);
        Assert.Equal(1, proxy.Reads); Assert.Equal(1, proxy.RosterReads);
        proxy.RosterChanged = true;
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(Request("pdf", new CompletionsReportPdfRequest(token)))).StatusCode);
        Assert.Equal(1, proxy.Reads);
    }
    public class DataProxy : DispatchProxy
    {
        internal CompletionsReportDataset Data = null!; internal int Reads, RosterReads; internal bool RosterChanged; internal string? MatrixYear;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetScreenerReportOptionsAsync))
                return Task.FromResult(new ScreenerReportOptions([Data.SchoolYear], [new(Guid.NewGuid(), "TOSREC", "TOSREC", "TOSREC", "Literacy", 1),
                    new(Guid.NewGuid(), "CTOPP", "CTOPP", "CTOPP", "Literacy", 2)]));
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetAssessmentTestingMatrixAsync))
            { MatrixYear = (string)args![4]!; return Task.FromResult(new AssessmentTestingMatrixResponse(Data.Section.SchoolId, Data.SchoolYear, [Rule("TOSREC", 2)])); }
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetCompletionsReportAsync))
            { Reads++; return Task.FromResult(new CompletionsReportResults(Data.SchoolYear, Data.Section.Id, Data.Students.Count, 3, [], Dataset: Data)); }
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetStudentsAsync))
            { RosterReads++; return Task.FromResult<IReadOnlyList<AssessmentStudent>>(RosterChanged ? Data.Students.Skip(1).ToArray() : Data.Students); }
            throw new InvalidOperationException("Unexpected completions query.");
        }
    }
    private sealed class AccessClient : IDataverseAccessContextClient
    {
        private readonly Guid id = Guid.NewGuid();
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DataverseAccessContext(true, id, null, email, entraObjectId, "Executive", "Executive", false, true, false, null, null));
    }
    private sealed class Renderer : ICompletionsReportPdfRenderer
    { public byte[] Render(CompletionsReportDataset data, CancellationToken cancellationToken) => System.Text.Encoding.ASCII.GetBytes("%PDF-synthetic"); }
    private sealed class Clock : TimeProvider
    { internal DateTimeOffset Now = new(2026, 12, 16, 18, 0, 0, TimeSpan.Zero); public override DateTimeOffset GetUtcNow() => Now; }
}
