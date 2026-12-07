using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using FVSDNexus.Api.Docusign;

namespace FVSDNexus.Api.Tests;

public sealed class DocusignEndpointTests : IClassFixture<DevelopmentRoleEndpointTests.RoleWebApplicationFactory>, IDisposable
{
    private const string DeveloperId = "0cf3f9d4-2ff0-40f6-ba39-4eec8f4f62d5";
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public DocusignEndpointTests(DevelopmentRoleEndpointTests.RoleWebApplicationFactory factory)
    {
        _factory = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DocusignMcp:Enabled"] = "true", ["DocusignMcp:ClientId"] = "test-integration",
                ["DocusignMcp:AuthenticationMode"] = "AuthorizationCode",
                ["DocusignMcp:ClientSecret"] = "test-secret", ["DocusignMcp:AccountId"] = "test-account",
                ["DocusignMcp:DesignatedAccountEmail"] = "owner@example.ca",
                ["DocusignMcp:CallbackUrl"] = "http://localhost/api/integrations/docusign/callback",
                ["DocusignMcp:TokenStorePath"] = Path.Combine(Path.GetTempPath(), "nexus-unused-" + Guid.NewGuid().ToString("N"), "connection")
            })));
        _client = _factory.CreateClient(new() { AllowAutoRedirect = false });
    }

    [Theory]
    [InlineData("/api/integrations/docusign/status", "GET")]
    [InlineData("/api/integrations/docusign/connect", "POST")]
    [InlineData("/api/integrations/docusign/test", "POST")]
    public async Task Shared_connection_administration_requires_the_real_developer_identity(string url, string method)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        request.Headers.Add("X-Test-Object-Id", Guid.NewGuid().ToString());
        request.Headers.Add("X-FVSD-Nexus-Integration", "1");
        using var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Connect_requires_the_same_origin_action_header()
    {
        using var request = DeveloperRequest(HttpMethod.Post, "/api/integrations/docusign/connect");
        using var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Connect_uses_pkce_and_a_bound_cookie_and_only_signature_scopes()
    {
        using var request = DeveloperRequest(HttpMethod.Post, "/api/integrations/docusign/connect");
        request.Headers.Add("X-FVSD-Nexus-Integration", "1");
        using var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var url = json.RootElement.GetProperty("authorizationUrl").GetString()!;
        Assert.StartsWith("https://account.docusign.com/oauth/auth?", url);
        Assert.Contains("code_challenge_method=S256", url);
        Assert.Contains("signature%20extended", url);
        Assert.DoesNotContain("test-secret", url);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), value => value.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task Callback_with_forged_state_cannot_establish_a_shared_connection()
    {
        using var response = await _client.GetAsync("/api/integrations/docusign/callback?code=fake&state=forged");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Jwt_consent_requests_signature_and_impersonation_without_authcode_pkce()
    {
        using var jwtFactory = _factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DocusignMcp:AuthenticationMode"] = "JwtGrant",
                ["DocusignMcp:DesignatedUserId"] = "test-user",
                ["DocusignMcp:PrivateKeyPem"] = "configured-in-test"
            })));
        using var client = jwtFactory.CreateClient(new() { AllowAutoRedirect = false });
        using var request = DeveloperRequest(HttpMethod.Post, "/api/integrations/docusign/connect");
        request.Headers.Add("X-FVSD-Nexus-Integration", "1");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var url = json.RootElement.GetProperty("authorizationUrl").GetString()!;
        Assert.Contains("signature%20impersonation", url);
        Assert.DoesNotContain("code_challenge", url);
        Assert.Contains("state=", url);
    }

    private static HttpRequestMessage DeveloperRequest(HttpMethod method, string url)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-Test-Object-Id", DeveloperId);
        return request;
    }

    [Theory]
    [InlineData("connect")]
    [InlineData("test")]
    public async Task Both_buttons_work_when_the_proxy_changes_the_backend_host(string action)
    {
        using var proxyFactory = _factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<IDocusignMcpClient, StubMcpClient>()));
        using var client = proxyFactory.CreateClient(new() { AllowAutoRedirect = false });
        using var request = DeveloperRequest(HttpMethod.Post, $"http://localhost:5029/api/integrations/docusign/{action}");
        request.Headers.Add("X-FVSD-Nexus-Integration", "1");
        request.Headers.Add("Origin", "http://localhost");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private sealed class StubMcpClient : IDocusignMcpClient
    {
        public Task<DocusignEnvelopeStatus> GetEnvelopeStatusAsync(Guid envelopeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<DocusignEnvelopeStatus> GetEnvelopeStatusViaApiAsync(Guid envelopeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<DocusignMcpTool>> ListToolsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DocusignMcpTool>>([new("test-tool", null)]);
    }
    public void Dispose() { _client.Dispose(); _factory.Dispose(); }
}
