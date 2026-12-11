using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanDocumentPreviewEndpointTests
{
    [Fact]
    public async Task Anonymous_preview_is_rejected_before_loading_student_data()
    {
        using var factory = CreateFactory(out var modules, out var renderer);
        using var client = factory.CreateClient();
        using var request = Request(authenticated: false);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, modules.Calls);
        Assert.Equal(0, renderer.Calls);
    }

    [Fact]
    public async Task Out_of_scope_plan_is_rejected_before_rendering()
    {
        using var factory = CreateFactory(out var modules, out var renderer);
        modules.DenyAccess = true;
        using var client = factory.CreateClient();
        using var request = Request();
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, renderer.Calls);
    }

    [Fact]
    public async Task Pending_provider_returns_explicit_unavailability_and_no_pdf()
    {
        using var factory = CreateFactory(out _, out var renderer);
        using var client = factory.CreateClient();
        using var request = Request();
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("document_preview_unavailable", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, renderer.Calls);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData(null, 428)]
    [InlineData("\"old-version\"", 409)]
    public async Task Missing_or_stale_plan_version_does_not_render(string? version, int status)
    {
        using var factory = CreateFactory(out _, out var renderer);
        using var client = factory.CreateClient();
        using var request = Request(version: version);
        var response = await client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(0, renderer.Calls);
    }

    [Fact]
    public async Task Invalid_module_option_does_not_render()
    {
        using var factory = CreateFactory(out _, out var renderer);
        using var client = factory.CreateClient();
        using var request = Request();
        request.Content = JsonContent.Create(new StudentPlanPreviewOptions([Guid.NewGuid()], null));
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, renderer.Calls);
    }

    [Fact]
    public async Task Connected_renderer_returns_inline_pdf_without_persisting_an_export()
    {
        using var factory = CreateFactory(out var modules, out var renderer);
        // Minimal signature bytes exercise the transport seam, not PDF rendering.
        renderer.Document = new(Encoding.ASCII.GetBytes("%PDF-1.7\n%%EOF"));
        using var client = factory.CreateClient();
        using var request = Request();
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Null(response.Content.Headers.ContentDisposition);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(renderer.Document.Content, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(1, modules.Calls); // Proxy rejects every operation except the authorized module read.
    }

    [Theory]
    [InlineData(3, 4, 200)]
    [InlineData(8, 1, 400)]
    public async Task Month_filter_is_bound_to_the_IPP_year_and_rejected_before_rendering_when_invalid(int start, int end, int status)
    {
        using var factory = CreateFactory(out var modules, out var renderer);
        renderer.Document = new(Encoding.ASCII.GetBytes("%PDF-1.7\n%%EOF"));
        using var client = factory.CreateClient();
        using var request = Request();
        request.Content = JsonContent.Create(new StudentPlanPreviewOptions(null, null, MonthFilter: new(start, end)));
        var response = await client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(1, modules.Calls);
        Assert.Equal(status == 200 ? 1 : 0, renderer.Calls);
        if (status == 200)
        {
            Assert.Equal(new(2026, 12, 1), renderer.Source!.DateRange!.Start);
            Assert.Equal(new(2027, 2, 1), renderer.Source.DateRange.EndExclusive);
        }
    }

    private static HttpRequestMessage Request(bool authenticated = true, string? version = "\"v1\"")
    {
        var request = new HttpRequestMessage(HttpMethod.Post,
            $"/api/class-assignments/teacher-sections/{Guid.NewGuid()}/students/{Guid.NewGuid()}/plans/{Guid.NewGuid()}/document-preview")
        { Content = JsonContent.Create(new StudentPlanPreviewOptions(null, null)) };
        if (authenticated) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        if (version is not null) request.Headers.TryAddWithoutValidation("If-Match", version);
        return request;
    }

    private static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateFactory(
        out ModulesProxy modules, out TestRenderer renderer)
    {
        var client = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, ModulesProxy>();
        modules = (ModulesProxy)(object)client;
        var testRenderer = new TestRenderer();
        renderer = testRenderer;
        return new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDataverseAccessContextClient, TestAccessContext>();
                services.AddSingleton(client);
                services.AddSingleton<IStudentPlanPdfRenderer>(testRenderer);
            }));
    }

    public class ModulesProxy : DispatchProxy
    {
        public int Calls { get; private set; }
        public bool DenyAccess { get; set; }
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanModulesAsync))
                throw new InvalidOperationException("Preview must not invoke any writes or unrelated queries.");
            Calls++;
            if (DenyAccess) throw new AssessmentWorkspaceAccessException("Plan is outside the permitted scope.");
            return Task.FromResult(new StudentPlanModulesResponse((Guid)args![5]!, "\"v1\"",
                new("2026 / 2027", null, null, null, null, null, null, null, null, null, null, null),
                [new(Guid.NewGuid(), "Student details", "General", "", "", 1, true, true, false, false, true, null)]));
        }
    }

    private sealed class TestAccessContext : IDataverseAccessContextClient
    {
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DataverseAccessContext(true, Guid.NewGuid(), null, email, entraObjectId,
                "Teacher", "Teacher", false, true, false, null, null));
    }

    private sealed class TestRenderer : IStudentPlanPdfRenderer
    {
        public int Calls { get; private set; }
        public StudentPlanPdfDocument? Document { get; set; }
        public StudentPlanPdfSource? Source { get; private set; }
        public Task<StudentPlanPdfDocument?> RenderAsync(StudentPlanPdfSource source, CancellationToken cancellationToken)
        { Calls++; Source = source; return Task.FromResult(Document); }
    }
}
