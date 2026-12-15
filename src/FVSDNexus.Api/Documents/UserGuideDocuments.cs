using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace FVSDNexus.Api.Documents;

public sealed record UserGuidePdf(byte[] Content, string FileName = "FVSD Nexus - User Guide.pdf");
public sealed class UserGuideUnavailableException(string message) : Exception(message);
public interface IUserGuideDocuments
{
    Task<UserGuidePdf> GetPdfAsync(CancellationToken cancellationToken = default);
}

public sealed class UserGuideAssets(IWebHostEnvironment environment)
{
    internal string Root => environment.IsDevelopment()
        ? Path.GetFullPath(Path.Combine(environment.ContentRootPath, "..", "FVSDNexus.Web", "public", "help"))
        : Path.Combine(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "help");

    public async Task<string> ReadHtmlAsync(CancellationToken cancellationToken = default)
    {
        try { return await File.ReadAllTextAsync(Path.Combine(Root, "index.html"), cancellationToken); }
        catch (IOException) { throw new UserGuideUnavailableException("The User Guide has not been packaged for this application yet."); }
    }

    public static string ContentSecurityPolicy(string html)
    {
        var hashes = Regex.Matches(html.Replace("\r\n", "\n"), @"<script\b[^>]*>([\s\S]*?)</script>", RegexOptions.IgnoreCase)
            .Select(match => "'sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(match.Groups[1].Value))) + "'")
            .Distinct();
        return "default-src 'self'; script-src 'self' " + string.Join(" ", hashes) + "; " +
            "frame-src 'self'; object-src 'none'; frame-ancestors 'self'; base-uri 'self'; form-action 'none'; " +
            "style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self';";
    }

    internal string Fingerprint(string html)
    {
        var assets = Path.Combine(Root, "assets");
        var stamp = new StringBuilder(html);
        if (Directory.Exists(assets))
            foreach (var path in Directory.EnumerateFiles(assets, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            {
                var file = new FileInfo(path);
                stamp.Append('|').Append(Path.GetRelativePath(Root, path)).Append('|').Append(file.Length)
                    .Append('|').Append(file.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture));
            }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stamp.ToString())));
    }
}

public sealed class UserGuideDocuments(UserGuideAssets assets, PdfSharpRuntime runtime) : IUserGuideDocuments
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private string? cachedFingerprint;
    private UserGuidePdf? cached;
    public async Task<UserGuidePdf> GetPdfAsync(CancellationToken cancellationToken = default)
    {
        if (!runtime.Licensed) throw new UserGuideUnavailableException("Printable User Guide generation is not configured on this server.");
        var html = await assets.ReadHtmlAsync(cancellationToken);
        var fingerprint = assets.Fingerprint(html);
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (cached is not null && cachedFingerprint == fingerprint) return cached;
            cancellationToken.ThrowIfCancellationRequested();
            var result = new UserGuidePdf(UserGuidePdfRenderer.Render(html, assets.Root));
            cached = result; cachedFingerprint = fingerprint;
            return result;
        }
        finally { gate.Release(); }
    }
}
