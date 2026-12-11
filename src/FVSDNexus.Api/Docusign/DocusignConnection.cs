using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace FVSDNexus.Api.Docusign;

internal sealed class DocusignConnection(IHttpClientFactory clients, IOptions<DocusignOptions> options,
    DocusignConnectionStore store, TimeProvider clock) : IDocusignAccessTokenProvider
{
    private readonly DocusignOptions _options = options.Value;
    private readonly SemaphoreSlim _gate = new(1, 1);

    internal async Task<DocusignConnectionStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        var saved = await store.LoadAsync(cancellationToken);
        var missing = _options.MissingConfiguration();
        return new(missing.Count == 0, missing.Count == 0 && Matches(saved)
                && (saved!.ExpiresUtc > clock.GetUtcNow() || _options.IsJwt || !string.IsNullOrWhiteSpace(saved.RefreshToken)),
            _options.Environment, _options.AuthenticationMode, _options.DesignatedAccountEmail,
            Matches(saved) ? saved!.Email : null, missing, _options.McpEndpoint.AbsoluteUri);
    }

    internal async Task ConnectAsync(string code, string verifier, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        if (_options.IsJwt) throw new DocusignConnectionException("JWT authentication uses the configured designated user and RSA key.");
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var token = await RequestTokenAsync(new()
            {
                ["grant_type"] = "authorization_code", ["code"] = code,
                ["redirect_uri"] = _options.CallbackUrl, ["code_verifier"] = verifier
            }, cancellationToken);
            var identity = await LoadIdentityAsync(token.AccessToken, cancellationToken);
            var existing = await store.LoadAsync(cancellationToken);
            if (Matches(existing) && !string.Equals(existing!.UserId, identity.UserId, StringComparison.OrdinalIgnoreCase))
                throw new DocusignConnectionException("This connection is pinned to a different designated Docusign user. Update the server configuration before changing accounts.");
            if (string.IsNullOrWhiteSpace(token.RefreshToken))
                throw new DocusignConnectionException("Docusign did not return a refresh token. Reconnect with the extended scope.");
            await store.SaveAsync(new(_options.ClientId, _options.Environment, _options.AuthenticationMode,
                identity.UserId, identity.AccountId, identity.Email, token.AccessToken, token.RefreshToken, token.ExpiresUtc), cancellationToken);
        }
        finally { _gate.Release(); }
    }

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        EnsureConfigured();
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var saved = await store.LoadAsync(cancellationToken);
            if (Matches(saved) && saved!.ExpiresUtc > clock.GetUtcNow().AddMinutes(5)) return saved.AccessToken;
            TokenResult token;
            if (_options.IsJwt)
            {
                token = await RequestTokenAsync(new()
                {
                    ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                    ["assertion"] = BuildJwtAssertion(_options, clock.GetUtcNow())
                }, cancellationToken);
                var identity = await LoadIdentityAsync(token.AccessToken, cancellationToken);
                saved = new(_options.ClientId, _options.Environment, _options.AuthenticationMode,
                    identity.UserId, identity.AccountId, identity.Email, token.AccessToken, null, token.ExpiresUtc);
            }
            else
            {
                if (!Matches(saved) || string.IsNullOrWhiteSpace(saved!.RefreshToken))
                    throw new DocusignConnectionException("Connect the designated Docusign account before using this integration.");
                token = await RequestTokenAsync(new() { ["grant_type"] = "refresh_token", ["refresh_token"] = saved.RefreshToken }, cancellationToken);
                saved = saved with { AccessToken = token.AccessToken, RefreshToken = token.RefreshToken ?? saved.RefreshToken, ExpiresUtc = token.ExpiresUtc };
            }
            await store.SaveAsync(saved, cancellationToken);
            return saved.AccessToken;
        }
        finally { _gate.Release(); }
    }

    private bool Matches(DocusignStoredConnection? saved) => saved is not null
        && saved.ClientId == _options.ClientId && saved.Environment == _options.Environment
        && saved.AuthenticationMode == _options.AuthenticationMode
        && string.Equals(saved.Email, _options.DesignatedAccountEmail, StringComparison.OrdinalIgnoreCase)
        && string.Equals(saved.AccountId, _options.AccountId, StringComparison.OrdinalIgnoreCase)
        && (string.IsNullOrWhiteSpace(_options.DesignatedUserId) || string.Equals(saved.UserId, _options.DesignatedUserId, StringComparison.OrdinalIgnoreCase));

    private void EnsureConfigured()
    {
        if (_options.MissingConfiguration().Count > 0)
            throw new DocusignConnectionException("Complete the Docusign shared-account registration and server configuration first.");
    }

    private sealed record TokenResult(string AccessToken, string? RefreshToken, DateTimeOffset ExpiresUtc);

    private async Task<TokenResult> RequestTokenAsync(Dictionary<string, string> parameters, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_options.Authority, "oauth/token"))
        { Content = new FormUrlEncodedContent(parameters) };
        if (!_options.IsJwt)
            request.Headers.Authorization = new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.ClientId}:{_options.ClientSecret}")));
        using var response = await clients.CreateClient("Docusign").SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new DocusignConnectionException("Docusign authentication failed. Check the registration, designated account consent, or reconnect the shared account.");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var root = document.RootElement;
        if (!root.TryGetProperty("access_token", out var access) || string.IsNullOrWhiteSpace(access.GetString())
            || !root.TryGetProperty("expires_in", out var expiry) || !expiry.TryGetInt32(out var seconds) || seconds <= 0)
            throw new DocusignConnectionException("Docusign returned an incomplete token response.");
        return new(access.GetString()!, root.TryGetProperty("refresh_token", out var refresh) ? refresh.GetString() : null,
            clock.GetUtcNow().AddSeconds(seconds));
    }

    private async Task<(string UserId, string AccountId, string Email)> LoadIdentityAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_options.Authority, "oauth/userinfo"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await clients.CreateClient("Docusign").SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new DocusignConnectionException("The designated Docusign identity could not be verified.");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return ValidateIdentity(document.RootElement, _options);
    }

    internal static (string UserId, string AccountId, string Email) ValidateIdentity(JsonElement root, DocusignOptions options)
    {
        var email = root.TryGetProperty("email", out var mail) ? mail.GetString() : null;
        var userId = root.TryGetProperty("sub", out var subject) ? subject.GetString() : null;
        if (string.IsNullOrWhiteSpace(userId) || !string.Equals(email, options.DesignatedAccountEmail, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(options.DesignatedUserId) && !string.Equals(userId, options.DesignatedUserId, StringComparison.OrdinalIgnoreCase)))
            throw new DocusignConnectionException("Sign in with the configured designated Docusign account. This connection does not follow the current Nexus user.");
        if (!root.TryGetProperty("accounts", out var accounts) || accounts.ValueKind != JsonValueKind.Array
            || !accounts.EnumerateArray().Any(account => account.TryGetProperty("account_id", out var id)
                && string.Equals(id.GetString(), options.AccountId, StringComparison.OrdinalIgnoreCase)))
            throw new DocusignConnectionException("The designated user does not belong to the configured Docusign account.");
        var selectedAccount = accounts.EnumerateArray().First(account => account.TryGetProperty("account_id", out var id)
            && string.Equals(id.GetString(), options.AccountId, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(options.AccountBaseUri)
            && (!selectedAccount.TryGetProperty("base_uri", out var baseUri)
                || !Uri.TryCreate(baseUri.GetString(), UriKind.Absolute, out var actualUri)
                || !Uri.TryCreate(options.AccountBaseUri, UriKind.Absolute, out var expectedUri)
                || !string.Equals(actualUri.AbsoluteUri, expectedUri.AbsoluteUri, StringComparison.OrdinalIgnoreCase)))
            throw new DocusignConnectionException("The Docusign account base URI does not match the configured designated account.");
        return (userId, options.AccountId, email!);
    }

    internal static string BuildJwtAssertion(DocusignOptions options, DateTimeOffset now)
    {
        var header = WebEncoders.Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT" }));
        var payload = WebEncoders.Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new
        {
            iss = options.ClientId, sub = options.DesignatedUserId, aud = options.Authority.Host,
            iat = now.ToUnixTimeSeconds(), exp = now.AddHours(1).ToUnixTimeSeconds(), scope = "signature impersonation"
        }));
        var input = $"{header}.{payload}";
        using var rsa = RSA.Create();
        // Secret-entry UIs can preserve line breaks as literal escape sequences.
        // Accept that representation as well as the original multiline PEM.
        var pem = options.PrivateKeyPem.Replace("\\r\\n", "\n", StringComparison.Ordinal)
            .Replace("\\n", "\n", StringComparison.Ordinal).Replace("\\r", "\n", StringComparison.Ordinal);
        rsa.ImportFromPem(pem);
        return input + "." + WebEncoders.Base64UrlEncode(rsa.SignData(Encoding.ASCII.GetBytes(input), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }
}
