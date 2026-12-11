using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FVSDNexus.Api.Docusign;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace FVSDNexus.Api.Tests;

public sealed class DocusignConnectionTests
{
    [Fact]
    public void Setup_requires_registration_and_pins_the_vendor_endpoints()
    {
        var missing = new DocusignOptions().MissingConfiguration();
        Assert.Contains("Integration Key (ClientId)", missing);
        Assert.Contains("Docusign account ID", missing);
        Assert.Empty(Settings().MissingConfiguration());
        Assert.Equal("https://mcp.docusign.com/mcp", Settings().McpEndpoint.AbsoluteUri);
        Assert.Equal("https://account.docusign.com/", Settings().Authority.AbsoluteUri);
        Assert.Equal("https://mcp-d.docusign.com/mcp", new DocusignOptions { Environment = "Demo" }.McpEndpoint.AbsoluteUri);
        Assert.NotEmpty(new DocusignOptions { CallbackUrl = "http://public.example/api/integrations/docusign/callback" }.MissingConfiguration());
    }

    [Fact]
    public void Designated_identity_is_checked_by_email_user_and_account()
    {
        using var identity = JsonDocument.Parse("""{"sub":"user-one","email":"OWNER@example.ca","accounts":[{"account_id":"account-one"}]}""");
        Assert.Equal("user-one", DocusignConnection.ValidateIdentity(identity.RootElement, Settings()).UserId);
        using var other = JsonDocument.Parse("""{"sub":"user-two","email":"owner@example.ca","accounts":[{"account_id":"account-one"}]}""");
        Assert.Throws<DocusignConnectionException>(() => DocusignConnection.ValidateIdentity(other.RootElement, Settings()));
        using var wrongAccount = JsonDocument.Parse("""{"sub":"user-one","email":"owner@example.ca","accounts":[{"account_id":"other"}]}""");
        Assert.Throws<DocusignConnectionException>(() => DocusignConnection.ValidateIdentity(wrongAccount.RootElement, Settings()));
        using var wrongEmail = JsonDocument.Parse("""{"sub":"user-one","email":"other@example.ca","accounts":[{"account_id":"account-one"}]}""");
        Assert.Throws<DocusignConnectionException>(() => DocusignConnection.ValidateIdentity(wrongEmail.RootElement, Settings()));
    }

    [Fact]
    public void Jwt_assertion_uses_the_designated_user_and_docusign_audience()
    {
        using var rsa = RSA.Create(2048);
        var now = DateTimeOffset.UtcNow;
        var options = new DocusignOptions { ClientId = "integration", DesignatedUserId = "service-user", PrivateKeyPem = rsa.ExportRSAPrivateKeyPem() };
        var jwt = DocusignConnection.BuildJwtAssertion(options, now).Split('.');
        using var payload = JsonDocument.Parse(WebEncoders.Base64UrlDecode(jwt[1]));
        Assert.Equal("service-user", payload.RootElement.GetProperty("sub").GetString());
        Assert.Equal("account.docusign.com", payload.RootElement.GetProperty("aud").GetString());
        Assert.Equal("signature impersonation", payload.RootElement.GetProperty("scope").GetString());
        Assert.Equal(3600, payload.RootElement.GetProperty("exp").GetInt64() - payload.RootElement.GetProperty("iat").GetInt64());
        Assert.True(rsa.VerifyData(Encoding.ASCII.GetBytes(jwt[0] + "." + jwt[1]), WebEncoders.Base64UrlDecode(jwt[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [Theory]
    [InlineData("\\n")]
    [InlineData("\\r\\n")]
    public void Jwt_key_accepts_literal_newline_escapes_from_secret_entry_forms(string lineEnding)
    {
        using var rsa = RSA.Create(2048);
        var options = new DocusignOptions { ClientId = "integration", DesignatedUserId = "service-user",
            PrivateKeyPem = rsa.ExportRSAPrivateKeyPem().ReplaceLineEndings(lineEnding) };
        var jwt = DocusignConnection.BuildJwtAssertion(options, DateTimeOffset.UtcNow).Split('.');
        Assert.True(rsa.VerifyData(Encoding.ASCII.GetBytes(jwt[0] + "." + jwt[1]),
            WebEncoders.Base64UrlDecode(jwt[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [Theory]
    [InlineData("https://ca.docusign.net", true)]
    [InlineData("https://ca.docusign.net/", true)]
    [InlineData("https://na1.docusign.net", false)]
    [InlineData("http://ca.docusign.net", false)]
    public void Designated_account_region_is_verified_from_userinfo(string returnedUri, bool matches)
    {
        var settings = new DocusignOptions { DesignatedAccountEmail = "owner@example.ca", AccountId = "account-one", AccountBaseUri = "https://ca.docusign.net" };
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            sub = "user-one", email = "owner@example.ca", accounts = new[] { new { account_id = "account-one", base_uri = returnedUri } }
        }));
        if (matches) Assert.Equal("account-one", DocusignConnection.ValidateIdentity(document.RootElement, settings).AccountId);
        else Assert.Throws<DocusignConnectionException>(() => DocusignConnection.ValidateIdentity(document.RootElement, settings));
    }

    [Fact]
    public void Connection_actions_reject_cross_origin_requests()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("nexus.example");
        Assert.False(DocusignEndpoints.IsSameOriginAction(context));
        context.Request.Headers["X-FVSD-Nexus-Integration"] = "1";
        context.Request.Headers.Origin = "https://attacker.example";
        Assert.False(DocusignEndpoints.IsSameOriginAction(context));
        context.Request.Headers.Origin = "https://nexus.example";
        Assert.True(DocusignEndpoints.IsSameOriginAction(context));
    }

    [Fact]
    public async Task Tokens_are_encrypted_and_shared_refresh_is_serialized_and_rotated()
    {
        var path = Path.Combine(Path.GetTempPath(), "nexus-docusign-test-" + Guid.NewGuid().ToString("N"), "connection");
        try
        {
            var settings = Settings(path);
            var store = new DocusignConnectionStore(new EphemeralDataProtectionProvider(), Options.Create(settings));
            await store.SaveAsync(new(settings.ClientId, settings.Environment, settings.AuthenticationMode,
                "user-one", "account-one", "owner@example.ca", "expired-access", "old-refresh", DateTimeOffset.UtcNow.AddMinutes(-1)), CancellationToken.None);
            var encrypted = await File.ReadAllTextAsync(path);
            Assert.DoesNotContain("old-refresh", encrypted);
            Assert.DoesNotContain("owner@example.ca", encrypted);
            var handler = new QueueHandler(Json("""{"access_token":"new-access","refresh_token":"rotated-refresh","expires_in":3600,"token_type":"Bearer"}"""));
            var service = new DocusignConnection(new ClientFactory(handler), Options.Create(settings), store, TimeProvider.System);
            var tokens = await Task.WhenAll(service.GetAccessTokenAsync(CancellationToken.None), service.GetAccessTokenAsync(CancellationToken.None));
            Assert.Equal(new[] { "new-access", "new-access" }, tokens);
            Assert.Single(handler.Bodies);
            Assert.Contains("grant_type=refresh_token", handler.Bodies[0]);
            Assert.Contains("old-refresh", handler.Bodies[0]);
            Assert.Equal("rotated-refresh", (await store.LoadAsync(CancellationToken.None))!.RefreshToken);
            var status = JsonSerializer.Serialize(await service.GetStatusAsync(CancellationToken.None));
            Assert.DoesNotContain("new-access", status);
            Assert.DoesNotContain("rotated-refresh", status);
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [Theory]
    [InlineData("http://localhost:5173", true)]
    [InlineData("http://localhost:5174", false)]
    [InlineData("https://attacker.example", false)]
    [InlineData("http://localhost:5173.attacker.example", false)]
    [InlineData("null", false)]
    public void Proxy_requests_use_the_configured_public_origin_without_trusting_forwarded_headers(string origin, bool accepted)
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("localhost", 5029);
        context.Request.Headers.Origin = origin;
        context.Request.Headers["X-Forwarded-Host"] = "attacker.example";
        context.Request.Headers["X-FVSD-Nexus-Integration"] = "1";
        Assert.Equal(accepted, DocusignEndpoints.IsSameOriginAction(context, Settings()));
        context.Request.Headers.Remove("X-FVSD-Nexus-Integration");
        Assert.False(DocusignEndpoints.IsSameOriginAction(context, Settings()));
    }

    [Fact]
    public async Task Wrong_identity_cannot_replace_the_shared_connection()
    {
        var path = Path.Combine(Path.GetTempPath(), "nexus-docusign-test-" + Guid.NewGuid().ToString("N"), "connection");
        try
        {
            var settings = Settings(path);
            var store = new DocusignConnectionStore(new EphemeralDataProtectionProvider(), Options.Create(settings));
            var handler = new QueueHandler(
                Json("""{"access_token":"access","refresh_token":"refresh","expires_in":3600}"""),
                Json("""{"sub":"wrong-user","email":"intruder@example.ca","accounts":[{"account_id":"account-one"}]}"""));
            var connection = new DocusignConnection(new ClientFactory(handler), Options.Create(settings), store, TimeProvider.System);
            await Assert.ThrowsAsync<DocusignConnectionException>(() => connection.ConnectAsync("code", "verifier", CancellationToken.None));
            Assert.Null(await store.LoadAsync(CancellationToken.None));
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    internal static DocusignOptions Settings(string path = "") => new()
    {
        Enabled = true, ClientId = "integration-key", ClientSecret = "test-secret", AccountId = "account-one",
        DesignatedAccountEmail = "owner@example.ca", DesignatedUserId = "user-one", TokenStorePath = path,
        CallbackUrl = "http://localhost:5173/api/integrations/docusign/callback"
    };
    internal static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    internal sealed class ClientFactory(QueueHandler handler) : IHttpClientFactory
    {
        private readonly HttpClient _client = new(handler);
        public HttpClient CreateClient(string name) => _client;
    }
    internal sealed class QueueHandler(params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses = new(responses);
        public List<string> Bodies { get; } = [];
        public List<Dictionary<string, string>> Headers { get; } = [];
        public List<long?> ContentLengths { get; } = [];
        public List<string> Methods { get; } = [];
        public List<string> Uris { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
            Methods.Add(request.Method.Method);
            Uris.Add(request.RequestUri!.AbsoluteUri);
            ContentLengths.Add(request.Content?.Headers.ContentLength);
            Headers.Add(request.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value), StringComparer.OrdinalIgnoreCase));
            return _responses.Dequeue();
        }
    }
}
