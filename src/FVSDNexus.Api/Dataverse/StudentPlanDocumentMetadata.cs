using System.Text.Json;

namespace FVSDNexus.Api.Dataverse;

internal sealed record StudentPlanDocumentClassification(string? Description, string Kind = "composed",
    Guid? EnvelopeId = null, Guid? SourceDocumentId = null);

// Classification only, never authorization or evidence that a PDF is signed.
// Unmarked Notes deliberately remain composed plans for legacy compatibility.
internal static class StudentPlanDocumentMetadata
{
    internal const string Prefix = "[[FVSD-NEXUS-DOCUMENT:";
    internal static string Mark(string? description, string kind, Guid? envelopeId = null, Guid? sourceDocumentId = null)
    {
        if (kind is not ("uploaded" or "signed")) throw new ArgumentException("Only uploaded and signed documents need a marker.");
        var text = Read(description).Description;
        var marker = Prefix + JsonSerializer.Serialize(new { v = 1, kind, envelopeId, sourceDocumentId }) + "]]";
        return string.IsNullOrEmpty(text) ? marker : text + "\n" + marker;
    }

    internal static StudentPlanDocumentClassification Read(string? description)
    {
        if (string.IsNullOrEmpty(description)) return new(description);
        var end = description.TrimEnd();
        var start = end.LastIndexOf(Prefix, StringComparison.Ordinal);
        if (start < 0 || start > 0 && end[start - 1] != '\n' || !end.EndsWith("]]", StringComparison.Ordinal)
            || end.Length - start > 2048) return new(description);
        try
        {
            using var json = JsonDocument.Parse(end[(start + Prefix.Length)..^2]);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("v", out var version)
                || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number != 1
                || !root.TryGetProperty("kind", out var kindValue) || kindValue.ValueKind != JsonValueKind.String) return new(description);
            var kind = kindValue.GetString();
            if (kind is not ("uploaded" or "signed")) return new(description);
            Guid? ReadId(string name) => root.TryGetProperty(name, out var id) && id.ValueKind == JsonValueKind.String
                && Guid.TryParse(id.GetString(), out var guid) ? guid : null;
            var text = description[..start];
            if (text.EndsWith('\n')) text = text[..^1];
            return new(text, kind, ReadId("envelopeId"), ReadId("sourceDocumentId"));
        }
        catch (JsonException) { return new(description); }
    }
}
