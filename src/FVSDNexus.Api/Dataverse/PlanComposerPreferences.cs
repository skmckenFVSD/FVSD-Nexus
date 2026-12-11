using System.Text.Json;
using System.Text.Json.Nodes;

namespace FVSDNexus.Api.Dataverse;

public sealed record PlanComposerModulePreferences(
    bool Print = true, bool PageBreak = false, bool Details = true,
    bool ObjectiveDetails = false, bool CurriculumDetails = false,
    bool Inline = false, bool SnapshotsAtEnd = false, bool WordSnapshotsAtEnd = false);

public sealed record PlanComposerPreferences(int Version, Dictionary<Guid, PlanComposerModulePreferences> Modules)
{
    internal void Validate()
    {
        if (Version != 1 || Modules is null || Modules.Count > 100
            || Modules.Any(pair => pair.Key == Guid.Empty || pair.Value is null
                || (pair.Value.SnapshotsAtEnd && pair.Value.WordSnapshotsAtEnd)))
            throw new ArgumentException("The saved module preferences are invalid or use an unsupported version.");
    }
}

public interface IPlanComposerPreferencesClient
{
    Task<PlanComposerPreferences?> ReadAsync(Guid userRoleId, CancellationToken cancellationToken);
    Task SaveAsync(Guid userRoleId, PlanComposerPreferences preferences, CancellationToken cancellationToken);
}

// Keep this feature in its own namespace: the User Role column is shared with
// future Nexus configuration. Never replace malformed or unfamiliar data.
internal static class PlanComposerConfiguration
{
    private const string Key = "planComposer";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    internal static JsonObject Parse(string? configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration)) return new JsonObject();
        try
        {
            return JsonNode.Parse(configuration) as JsonObject
                ?? throw new JsonException();
        }
        catch (JsonException)
        {
            throw new AssessmentWorkspaceConflictException("Your saved Nexus configuration could not be read. It has been left unchanged.");
        }
    }

    internal static PlanComposerPreferences? Read(JsonObject configuration)
    {
        if (!configuration.ContainsKey(Key)) return null;
        try
        {
            var preferences = configuration[Key]?.Deserialize<PlanComposerPreferences>(JsonOptions)
                ?? throw new JsonException();
            preferences.Validate();
            return preferences;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            throw new AssessmentWorkspaceConflictException("Your saved module preferences could not be read or use an unsupported version. They have been left unchanged.");
        }
    }

    internal static string Merge(JsonObject configuration, PlanComposerPreferences preferences)
    {
        preferences.Validate();
        // Saving from a student with fewer modules retains choices for modules
        // seen on other students. Recall still intersects with the current IPP.
        var modules = new Dictionary<Guid, PlanComposerModulePreferences>(Read(configuration)?.Modules ?? []);
        foreach (var pair in preferences.Modules) modules[pair.Key] = pair.Value;
        var merged = new PlanComposerPreferences(1, modules);
        merged.Validate();
        configuration[Key] = JsonSerializer.SerializeToNode(merged, JsonOptions);
        var result = configuration.ToJsonString(JsonOptions);
        if (result.Length > 10000)
            throw new AssessmentWorkspaceConflictException("Your Nexus configuration is full. The existing preferences have been left unchanged.");
        return result;
    }
}
