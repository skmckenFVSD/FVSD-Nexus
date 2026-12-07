using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace FVSDNexus.Api.Docusign;

internal sealed class DocusignConnectionStore
{
    private readonly IDataProtector _protector;
    private readonly string _path;
    public DocusignConnectionStore(IDataProtectionProvider protection, IOptions<DocusignOptions> options)
    {
        _protector = protection.CreateProtector("FVSDNexus.Docusign.SharedAccount.v1");
        _path = string.IsNullOrWhiteSpace(options.Value.TokenStorePath)
            ? Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
                "FVSDNexus", "Docusign", options.Value.Environment, "shared-account.protected")
            : Path.GetFullPath(options.Value.TokenStorePath);
    }

    internal async Task<DocusignStoredConnection?> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path)) return null;
        try
        {
            var content = await File.ReadAllTextAsync(_path, cancellationToken);
            return JsonSerializer.Deserialize<DocusignStoredConnection>(_protector.Unprotect(content));
        }
        catch (Exception exception) when (exception is System.Security.Cryptography.CryptographicException or JsonException)
        {
            throw new DocusignConnectionException("The saved Docusign connection could not be opened. Reconnect the designated account.");
        }
    }

    internal async Task SaveAsync(DocusignStoredConnection connection, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporary, _protector.Protect(JsonSerializer.Serialize(connection)), cancellationToken);
            File.Move(temporary, _path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
