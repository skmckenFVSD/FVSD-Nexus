namespace FVSDNexus.Api.Docusign;

public sealed class DocusignOptions
{
    public const string SectionName = "DocusignMcp";
    public bool Enabled { get; init; }
    public string Environment { get; init; } = "Production";
    public string AuthenticationMode { get; init; } = "AuthorizationCode";
    public string ClientId { get; init; } = "";
    public string ClientSecret { get; init; } = "";
    public string DesignatedAccountEmail { get; init; } = "";
    public string DesignatedUserId { get; init; } = "";
    public string AccountId { get; init; } = "";
    public string AccountBaseUri { get; init; } = "";
    public string CallbackUrl { get; init; } = "";
    public string PrivateKeyPem { get; init; } = "";
    public string TokenStorePath { get; init; } = "";
    public bool IsDemo => Environment == "Demo";
    public Uri Authority => new(IsDemo ? "https://account-d.docusign.com/" : "https://account.docusign.com/");
    public Uri McpEndpoint => new(IsDemo ? "https://mcp-d.docusign.com/mcp" : "https://mcp.docusign.com/mcp");
    public bool IsJwt => AuthenticationMode == "JwtGrant";
    public bool HasValidCallback => Uri.TryCreate(CallbackUrl, UriKind.Absolute, out var callback)
        && callback.AbsolutePath == DocusignEndpoints.CallbackPath
        && callback.Query.Length == 0 && callback.Fragment.Length == 0 && callback.UserInfo.Length == 0
        && (callback.Scheme == "https" || (callback.IsLoopback && callback.Scheme == "http"));

    public IReadOnlyList<string> MissingConfiguration()
    {
        var missing = new List<string>();
        if (!Enabled) missing.Add("Enable the Docusign connection");
        if (Environment is not ("Production" or "Demo")) missing.Add("Environment must be Production or Demo");
        if (AuthenticationMode is not ("AuthorizationCode" or "JwtGrant")) missing.Add("Choose AuthorizationCode or JwtGrant");
        if (string.IsNullOrWhiteSpace(ClientId)) missing.Add("Integration Key (ClientId)");
        if (string.IsNullOrWhiteSpace(DesignatedAccountEmail)) missing.Add("Designated account email");
        if (string.IsNullOrWhiteSpace(AccountId)) missing.Add("Docusign account ID");
        if (!string.IsNullOrWhiteSpace(AccountBaseUri)
            && (!Uri.TryCreate(AccountBaseUri, UriKind.Absolute, out var accountUri)
                || accountUri.Scheme != "https" || accountUri.AbsolutePath != "/"
                || accountUri.Query.Length > 0 || accountUri.Fragment.Length > 0 || accountUri.UserInfo.Length > 0))
            missing.Add("Valid HTTPS Docusign account base URI");
        if (IsJwt)
        {
            if (string.IsNullOrWhiteSpace(DesignatedUserId)) missing.Add("Designated Docusign user ID");
            if (string.IsNullOrWhiteSpace(PrivateKeyPem)) missing.Add("RSA private key in server secret configuration");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(ClientSecret)) missing.Add("Client secret in server secret configuration");
            if (!HasValidCallback)
                missing.Add("Registered HTTPS callback URL (HTTP localhost is allowed locally)");
        }
        return missing;
    }
}

public sealed record DocusignConnectionStatus(bool Configured, bool Connected, string Environment,
    string AuthenticationMode, string DesignatedAccountEmail, string? ConnectedEmail,
    IReadOnlyList<string> MissingConfiguration, string McpEndpoint);

internal sealed record DocusignStoredConnection(string ClientId, string Environment, string AuthenticationMode,
    string UserId, string AccountId, string Email, string AccessToken, string? RefreshToken, DateTimeOffset ExpiresUtc);

public interface IDocusignAccessTokenProvider
{
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken);
}

public sealed class DocusignConnectionException(string message) : Exception(message);
