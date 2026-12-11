using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace FVSDNexus.Api.Dataverse;

public sealed class DataversePlanComposerPreferencesClient(
    HttpClient httpClient, ITokenAcquisition tokenAcquisition, IOptions<DataverseOptions> options)
    : IPlanComposerPreferencesClient
{
    internal const string ConfigurationColumn = "fvsd_fvsdnexusexusconfiguration";
    private readonly DataverseOptions _options = options.Value;

    public async Task<PlanComposerPreferences?> ReadAsync(Guid userRoleId, CancellationToken cancellationToken)
    {
        var (configuration, _) = await LoadAsync(userRoleId, cancellationToken);
        return PlanComposerConfiguration.Read(PlanComposerConfiguration.Parse(configuration));
    }

    public async Task SaveAsync(Guid userRoleId, PlanComposerPreferences preferences, CancellationToken cancellationToken)
    {
        preferences.Validate();
        var (configuration, eTag) = await LoadAsync(userRoleId, cancellationToken);
        if (string.IsNullOrEmpty(eTag))
            throw new AssessmentWorkspaceConflictException("The configuration version is unavailable. Please try saving again.");
        var merged = PlanComposerConfiguration.Merge(PlanComposerConfiguration.Parse(configuration), preferences);
        using var request = await CreateRequestAsync(HttpMethod.Patch, $"fvsd_userroles({userRoleId:D})");
        request.Headers.TryAddWithoutValidation("If-Match", eTag);
        request.Content = JsonContent.Create(new Dictionary<string, string> { [ConfigurationColumn] = merged });
        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.PreconditionFailed)
            throw new AssessmentWorkspaceConflictException("Your Nexus configuration changed while saving. Please select Save Preferences again.");
        response.EnsureSuccessStatusCode();
    }

    private async Task<(string? Configuration, string? ETag)> LoadAsync(Guid userRoleId, CancellationToken cancellationToken)
    {
        using var request = await CreateRequestAsync(HttpMethod.Get,
            $"fvsd_userroles({userRoleId:D})?$select={ConfigurationColumn}");
        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var root = document.RootElement;
        var configuration = root.TryGetProperty(ConfigurationColumn, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;
        var eTag = response.Headers.ETag?.ToString()
            ?? (root.TryGetProperty("@odata.etag", out var version) ? version.GetString() : null);
        return (configuration, eTag);
    }

    private async Task<HttpRequestMessage> CreateRequestAsync(HttpMethod method, string path)
    {
        var accessToken = await tokenAcquisition.GetAccessTokenForUserAsync([_options.Scope]);
        var request = new HttpRequestMessage(method, new Uri(_options.ApiBaseUrl, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.TryAddWithoutValidation("OData-Version", "4.0");
        request.Headers.TryAddWithoutValidation("OData-MaxVersion", "4.0");
        return request;
    }
}
