#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PrivateKeyPath,
    [Guid]$ClientId = '064f562a-ac71-43a6-9d71-bc4cb57a50a6',
    [string]$ProjectPath = (Join-Path $PSScriptRoot '..\src\FVSDNexus.Api\FVSDNexus.Api.csproj')
)

$ErrorActionPreference = 'Stop'
$resolvedKeyPath = (Resolve-Path -LiteralPath $PrivateKeyPath).Path
$keyFileContent = [System.IO.File]::ReadAllText($resolvedKeyPath)
$privateBlocks = [regex]::Matches($keyFileContent, '-----BEGIN (RSA PRIVATE KEY|PRIVATE KEY)-----[\s\S]*?-----END \1-----')
$publicBlocks = [regex]::Matches($keyFileContent, '-----BEGIN (RSA PUBLIC KEY|PUBLIC KEY)-----[\s\S]*?-----END \1-----')
if ($privateBlocks.Count -ne 1 -or $publicBlocks.Count -gt 1) {
    throw 'The file must contain exactly one RSA private key and at most one public key.'
}
$privatePem = $privateBlocks[0].Value
$publicPem = if ($publicBlocks.Count -eq 1) { $publicBlocks[0].Value } else { '' }
if (-not ('NexusDocusignKeyValidation' -as [type])) {
    Add-Type -TypeDefinition @'
using System.Security.Cryptography;
public static class NexusDocusignKeyValidation {
    public static bool IsPrivateKey(string pem, string publicPem) {
        using (var rsa = RSA.Create()) {
            rsa.ImportFromPem(pem);
            if (!string.IsNullOrWhiteSpace(publicPem)) {
                using (var publicRsa = RSA.Create()) {
                    publicRsa.ImportFromPem(publicPem);
                    if (!CryptographicOperations.FixedTimeEquals(rsa.ExportSubjectPublicKeyInfo(), publicRsa.ExportSubjectPublicKeyInfo())) return false;
                }
            }
            return rsa.KeySize >= 2048 && rsa.ExportParameters(true).D != null;
        }
    }
}
'@
}
try {
    if (-not [NexusDocusignKeyValidation]::IsPrivateKey($privatePem, $publicPem)) { throw 'Invalid key' }
} catch {
    throw 'The file must contain a valid RSA private key of at least 2048 bits; any included public key must match.'
}

# JSON stdin keeps the private key out of the process command line and console output.
$settings = @{
    'DocusignMcp:ClientId' = $ClientId.ToString()
    'DocusignMcp:AuthenticationMode' = 'JwtGrant'
    'DocusignMcp:PrivateKeyPem' = $privatePem
}
$settings | ConvertTo-Json -Compress | dotnet user-secrets set --project $ProjectPath
if ($LASTEXITCODE -ne 0) { throw 'The Docusign settings could not be saved.' }
$privatePem = $null
$publicPem = $null
$keyFileContent = $null
$privateBlocks = $null
$publicBlocks = $null
$settings = $null
Write-Output 'Docusign JWT settings saved locally. Restart the API, authorize the designated account, then test the MCP connection.'
