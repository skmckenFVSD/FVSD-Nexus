#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$LicensePath,
    [string]$ProjectPath = (Join-Path $PSScriptRoot '..\src\FVSDNexus.Api\FVSDNexus.Api.csproj')
)

$ErrorActionPreference = 'Stop'
$content = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $LicensePath).Path)
# Read the supplied document as data. Never execute its sample C# or other text.
$candidates = [regex]::Matches($content, '(?<![A-Za-z0-9+/=])[A-Za-z0-9+/=]{200,}')
$keys = @($candidates | ForEach-Object {
    try {
        $metadata = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($_.Value)) | ConvertFrom-Json
        if ($metadata.Version -and $metadata.Licensee -and $metadata.SignedHashValue) { $_.Value }
    } catch { }
})
if ($keys.Count -ne 1) { throw 'The file must contain exactly one complete PDFsharp commercial licence key.' }

# JSON stdin keeps the key out of process arguments and console output.
@{ 'PdfRendering:LicenseKey' = $keys[0] } | ConvertTo-Json -Compress | dotnet user-secrets set --project $ProjectPath
if ($LASTEXITCODE -ne 0) { throw 'The PDFsharp licence could not be saved locally.' }
$keys = $null
$candidates = $null
$metadata = $null
$content = $null
Write-Output 'PDFsharp licence saved in local server secrets. Restart the API to validate it.'
