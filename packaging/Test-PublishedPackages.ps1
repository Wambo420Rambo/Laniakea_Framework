# Verify the NuGet payload against this run's tested release artifacts; never writes to the feed.
#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackageFolder,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$')][string]$Version,
    [switch]$RequirePublished,
    [ValidateRange(1, 30)][int]$Attempts = 15
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.ZipFile

function Get-Payload([string]$path) {
    $payload = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $archive = [IO.Compression.ZipFile]::OpenRead($path)
    try {
        foreach ($entry in $archive.Entries) {
            # Repository signing adds/replaces this entry; it does not change the payload.
            if (!$entry.Name -or $entry.FullName -ceq '.signature.p7s') { continue }
            $stream = $entry.Open()
            try { $payload.Add($entry.FullName, (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash) }
            finally { $stream.Dispose() }
        }
        if (!$payload.Count) { throw "Package has no payload: $path" }
        return ,$payload
    } finally { $archive.Dispose() }
}

function Assert-MatchingPayload($expected, $actual, [string]$label) {
    foreach ($entry in $expected.Keys) {
        if (!$actual.ContainsKey($entry) -or $actual[$entry] -cne $expected[$entry]) {
            throw "$label is already published with a different payload (entry: $entry). Do not publish mixed artifacts. Use the original release artifacts or a new version."
        }
    }
    if ($expected.Count -ne $actual.Count) {
        throw "$label is already published with additional payload files. Do not publish mixed artifacts. Use the original release artifacts or a new version."
    }
}

$feed = 'https://api.nuget.org/v3-flatcontainer'
$normalized = $Version.ToLowerInvariant()
$pending = [Collections.Generic.List[object]]::new()
foreach ($id in 'Laniakea', 'Laniakea.Bridge', 'Laniakea.Templates') {
    $file = Join-Path $PackageFolder "$id.$Version.nupkg"
    $local = (Get-Item -LiteralPath $file).FullName
    $lowerId = $id.ToLowerInvariant()
    $pending.Add(@{
        Label = "$id $Version"
        Uri = "$feed/$lowerId/$normalized/$lowerId.$normalized.nupkg"
        Payload = Get-Payload $local
    })
}
$limit = if ($RequirePublished) { $Attempts } else { 1 }
$temp = [IO.Directory]::CreateTempSubdirectory('Laniakea-Published-').FullName
try {
    for ($attempt = 1; $attempt -le $limit; $attempt++) {
        $checked = [Collections.Generic.List[object]]::new()
        foreach ($item in $pending) {
            $download = Join-Path $temp 'published.nupkg'
            $response = Invoke-WebRequest -Uri $item.Uri -OutFile $download -PassThru `
                -SkipHttpErrorCheck -TimeoutSec 20 -Headers @{ 'Cache-Control' = 'no-cache' }
            switch ([int]$response.StatusCode) {
                200 {
                    Assert-MatchingPayload $item.Payload (Get-Payload $download) $item.Label
                    Write-Host "$($item.Label): published payload matches this release."
                    $checked.Add($item)
                }
                404 {
                    if (!$RequirePublished) { Write-Host "$($item.Label): not yet published." }
                }
                default { throw "$($item.Label): NuGet returned HTTP $($response.StatusCode); cannot verify this release." }
            }
        }
        foreach ($item in $checked) { [void]$pending.Remove($item) }
        if (!$pending.Count -or !$RequirePublished) { return }
        if ($attempt -lt $limit) { Start-Sleep -Seconds 20 }
    }
    throw "NuGet has not exposed all three matching packages yet: $($pending.Label -join ', '). Retry this publish job with the same tested artifacts."
} finally { Remove-Item -LiteralPath $temp -Recurse -Force }
