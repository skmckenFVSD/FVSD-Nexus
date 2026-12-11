using System.Security.Cryptography;
using System.Text.Json;
using FVSDNexus.Api.DevelopmentRoles;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace FVSDNexus.Api.Docusign;

public static class DocusignEndpoints
{
    public const string CallbackPath = "/api/integrations/docusign/callback";
    internal const string StateCookie = "nexus-docusign-oauth";
    private sealed record OAuthState(string Nonce, string Verifier, DateTimeOffset ExpiresUtc, string AuthenticationMode);

    public static IServiceCollection AddDocusign(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DocusignOptions>(configuration.GetSection(DocusignOptions.SectionName));
        services.AddSingleton<DocusignConnectionStore>();
        services.AddSingleton<DocusignConnection>();
        services.AddSingleton<IDocusignAccessTokenProvider>(provider => provider.GetRequiredService<DocusignConnection>());
        services.AddSingleton<IDocusignMcpClient, DocusignMcpClient>();
        services.AddScoped<StudentPlanEnvelopePreparation>();
        services.AddScoped<StudentPlanEnvelopePostSend>();
        services.AddSingleton<StudentPlanSignatureReviewStore>();
        services.AddScoped<StudentPlanSignatureWorkflow>();
        services.AddScoped<IDocusignSenderIdentity, DocusignSenderIdentity>();
        services.AddScoped<IDocusignEnvelopeSendingClient, DocusignEnvelopeSendingClient>();
        services.AddHttpClient("Docusign", client => client.Timeout = TimeSpan.FromSeconds(45))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        return services;
    }

    public static void MapDocusign(this WebApplication app)
    {
        app.MapGet("/api/integrations/docusign/status", async (HttpContext context, IDevelopmentRoleService roles,
            DocusignConnection connection, CancellationToken cancellationToken) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (!roles.IsDeveloper(context.User)) return Results.Forbid();
            try { return Results.Ok(await connection.GetStatusAsync(cancellationToken)); }
            catch (DocusignConnectionException exception) { return Problem(exception); }
        });

        app.MapPost("/api/integrations/docusign/connect", (HttpContext context, IDevelopmentRoleService roles,
            IOptions<DocusignOptions> options, IDataProtectionProvider protection, TimeProvider clock) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (!roles.IsDeveloper(context.User)) return Results.Forbid();
            if (!IsSameOriginAction(context, options.Value)) return Results.BadRequest(new { error = "Use the Nexus integration settings to connect Docusign." });
            var settings = options.Value;
            if (settings.MissingConfiguration().Count > 0 || !settings.HasValidCallback)
                return Results.BadRequest(new { error = "Complete the Docusign registration, registered callback URL, and server configuration first." });
            var nonce = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            var state = protection.CreateProtector("FVSDNexus.Docusign.OAuthState.v1").Protect(
                JsonSerializer.Serialize(new OAuthState(nonce, verifier, clock.GetUtcNow().AddMinutes(10), settings.AuthenticationMode)));
            context.Response.Cookies.Append(StateCookie, nonce, new CookieOptions
            {
                HttpOnly = true, Secure = context.Request.IsHttps, SameSite = SameSiteMode.Lax,
                Path = CallbackPath, MaxAge = TimeSpan.FromMinutes(10), IsEssential = true
            });
            var parameters = new Dictionary<string, string?>
                {
                    ["response_type"] = "code", ["client_id"] = settings.ClientId, ["redirect_uri"] = settings.CallbackUrl,
                    ["scope"] = settings.IsJwt ? "signature impersonation" : "signature extended", ["state"] = state,
                    ["login_hint"] = settings.DesignatedAccountEmail
                };
            if (!settings.IsJwt)
            {
                parameters["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(verifier)));
                parameters["code_challenge_method"] = "S256";
            }
            var url = QueryHelpers.AddQueryString(new Uri(settings.Authority, "oauth/auth").AbsoluteUri, parameters);
            return Results.Ok(new { authorizationUrl = url });
        });

        app.MapGet(CallbackPath, async (HttpContext context, IOptions<DocusignOptions> options,
            IDataProtectionProvider protection, TimeProvider clock, DocusignConnection connection, CancellationToken cancellationToken) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var cookie = context.Request.Cookies[StateCookie];
            context.Response.Cookies.Delete(StateCookie, new CookieOptions { Path = CallbackPath });
            try
            {
                var protectedState = context.Request.Query["state"].ToString();
                if (protectedState.Length is 0 or > 4096) throw new DocusignConnectionException("Restart the Docusign connection from Nexus settings.");
                var state = JsonSerializer.Deserialize<OAuthState>(protection.CreateProtector("FVSDNexus.Docusign.OAuthState.v1").Unprotect(protectedState));
                if (state is null || state.ExpiresUtc < clock.GetUtcNow() || state.AuthenticationMode != options.Value.AuthenticationMode || string.IsNullOrEmpty(cookie)
                    || !CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(cookie), System.Text.Encoding.UTF8.GetBytes(state.Nonce)))
                    throw new DocusignConnectionException("The Docusign sign-in expired or belongs to a different browser. Restart it from Nexus settings.");
                if (context.Request.Query.ContainsKey("error") || string.IsNullOrWhiteSpace(context.Request.Query["code"]))
                    throw new DocusignConnectionException("Docusign sign-in was not completed. Reconnect the designated account.");
                if (options.Value.IsJwt)
                    await connection.GetAccessTokenAsync(cancellationToken);
                else
                    await connection.ConnectAsync(context.Request.Query["code"].ToString(), state.Verifier, cancellationToken);
                var callback = new Uri(options.Value.CallbackUrl);
                return Results.Redirect(callback.GetLeftPart(UriPartial.Authority) + "/?docusign=connected");
            }
            catch (Exception exception) when (exception is CryptographicException or JsonException)
            { return Results.BadRequest(new { error = "The Docusign sign-in could not be verified. Restart it from Nexus settings." }); }
            catch (DocusignConnectionException exception) { return Problem(exception); }
        }).AllowAnonymous();

        app.MapPost("/api/integrations/docusign/test", async (HttpContext context, IDevelopmentRoleService roles,
            IDocusignMcpClient client, IOptions<DocusignOptions> options, CancellationToken cancellationToken) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (!roles.IsDeveloper(context.User)) return Results.Forbid();
            if (!IsSameOriginAction(context, options.Value)) return Results.BadRequest(new { error = "Use the Nexus integration settings to test Docusign." });
            try
            {
                var tools = await client.ListToolsAsync(cancellationToken);
                return Results.Ok(new { connected = true, tools, message = "Connected using the designated account. Tool discovery completed; no envelopes were sent or modified." });
            }
            catch (DocusignConnectionException exception) { return Problem(exception); }
            catch (HttpRequestException) { return Results.Problem(title: "Docusign could not be reached. Try again.", statusCode: 502); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            { return Results.Problem(title: "The Docusign connection test timed out.", statusCode: 504); }
        });
    }

    internal static bool IsSameOriginAction(HttpContext context, DocusignOptions? options = null)
    {
        if (context.Request.Headers["X-FVSD-Nexus-Integration"] != "1") return false;
        var origin = context.Request.Headers.Origin.ToString();
        if (origin.Length == 0) return true;
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var browserOrigin)
            || browserOrigin.AbsolutePath != "/" || browserOrigin.Query.Length != 0
            || browserOrigin.Fragment.Length != 0 || browserOrigin.UserInfo.Length != 0) return false;
        var authority = browserOrigin.GetLeftPart(UriPartial.Authority);
        if (string.Equals(authority, $"{context.Request.Scheme}://{context.Request.Host}", StringComparison.OrdinalIgnoreCase)) return true;
        // A reverse proxy can replace the backend Host. Trust only the configured
        // public callback origin, never caller-supplied forwarded-host headers.
        return options?.HasValidCallback == true
            && string.Equals(authority, new Uri(options.CallbackUrl).GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
    }

    private static IResult Problem(DocusignConnectionException exception) =>
        Results.Problem(title: exception.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
}
