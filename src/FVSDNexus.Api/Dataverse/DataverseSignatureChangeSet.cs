using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FVSDNexus.Api.Dataverse;

internal sealed record SignatureWrite(HttpMethod Method, string RelativeUri,
    IReadOnlyDictionary<string, object?> Payload, string? ETag = null);

internal static class DataverseSignatureChangeSet
{
    internal static string Build(Uri apiBaseUrl, string batch, string changeSet, IReadOnlyList<SignatureWrite> writes)
    {
        var body = new StringBuilder();
        body.Append($"--{batch}\r\nContent-Type: multipart/mixed; boundary={changeSet}\r\n\r\n");
        for (var index = 0; index < writes.Count; index++)
        {
            var write = writes[index];
            if (write.ETag?.IndexOfAny(['\r', '\n']) >= 0) throw new ArgumentException("Invalid record version.");
            body.Append($"--{changeSet}\r\nContent-Type: application/http\r\nContent-Transfer-Encoding: binary\r\nContent-ID: {index + 1}\r\n\r\n");
            body.Append($"{write.Method} {new Uri(apiBaseUrl, write.RelativeUri).AbsoluteUri} HTTP/1.1\r\nContent-Type: application/json\r\nAccept: application/json\r\n");
            if (write.ETag is not null) body.Append($"If-Match: {write.ETag}\r\n");
            body.Append($"\r\n{JsonSerializer.Serialize(write.Payload)}\r\n");
        }
        body.Append($"--{changeSet}--\r\n--{batch}--\r\n");
        return body.ToString();
    }

    internal static void EnsureSuccess(string responseBody, int expectedWrites)
    {
        var statuses = Regex.Matches(responseBody, @"^HTTP/1\.[01] (\d{3})(?: |\r?$)", RegexOptions.Multiline)
            .Select(match => int.Parse(match.Groups[1].Value)).ToArray();
        if (statuses.Any(status => status is 409 or 412))
            throw new AssessmentWorkspaceConflictException("A signature or annual plan changed. Reload the signatures before saving again.");
        var failed = statuses.FirstOrDefault(status => status is < 200 or >= 300);
        if (failed != 0) throw new HttpRequestException("The changes could not be saved. No changes in the transaction were applied.", null, (HttpStatusCode)failed);
        if (statuses.Length != expectedWrites)
            throw new HttpRequestException("The transaction response could not be confirmed. Reload the section before trying again.");
    }
}
