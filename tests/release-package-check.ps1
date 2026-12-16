# Verify publish gate policy with local archives and simulated NuGet responses.
#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = [IO.Directory]::CreateTempSubdirectory('Laniakea-Release-Check-').FullName
$script = Join-Path $PSScriptRoot '../packaging/Test-PublishedPackages.ps1'
$local = Join-Path $root 'local'
$remote = Join-Path $root 'remote'
$version = '9.9.9-Preview.1'
$ids = @('Laniakea', 'Laniakea.Bridge', 'Laniakea.Templates')
$global:LaniakeaReleaseTestFeed = $remote
$global:LaniakeaReleaseTestStatus = $null
Add-Type -AssemblyName System.IO.Compression.ZipFile

function Invoke-WebRequest {
    param([string]$Uri, [string]$OutFile, [switch]$PassThru, [switch]$SkipHttpErrorCheck,
        [int]$TimeoutSec, [hashtable]$Headers)
    if ($Uri -cnotmatch '^https://api\.nuget\.org/v3-flatcontainer/[a-z.]+/9\.9\.9-preview\.1/[a-z.]+\.9\.9\.9-preview\.1\.nupkg$') {
        throw "Unexpected package URI: $Uri"
    }
    $path = Join-Path $global:LaniakeaReleaseTestFeed ([uri]$Uri).Segments[-1]
    if ($global:LaniakeaReleaseTestStatus) { return @{ StatusCode = $global:LaniakeaReleaseTestStatus } }
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { return @{ StatusCode = 404 } }
    Copy-Item -LiteralPath $path -Destination $OutFile -Force
    return @{ StatusCode = 200 }
}

function New-TestPackage([string]$path, [string]$content, [switch]$Signed, [switch]$Extra) {
    $archive = [IO.Compression.ZipFile]::Open($path, [IO.Compression.ZipArchiveMode]::Create)
    try {
        $entries = @{ 'lib/package.dll' = $content; 'package.nuspec' = '<package />' }
        if ($Signed) { $entries['.signature.p7s'] = 'simulated repository signature' }
        if ($Extra) { $entries['extra.txt'] = 'unexpected content' }
        foreach ($name in $entries.Keys) {
            $entry = $archive.CreateEntry($name)
            $writer = [IO.StreamWriter]::new($entry.Open())
            try { $writer.Write($entries[$name]) } finally { $writer.Dispose() }
        }
    } finally { $archive.Dispose() }
}

function Expect-Error([scriptblock]$action, [string]$message) {
    try { & $action } catch {
        if ($_.Exception.Message -like "*$message*") { return }
        throw
    }
    throw "Expected error containing: $message"
}

try {
    [IO.Directory]::CreateDirectory($local) | Out-Null
    [IO.Directory]::CreateDirectory($remote) | Out-Null
    foreach ($id in $ids) {
        New-TestPackage (Join-Path $local "$id.$version.nupkg") $id
    }
    $parameters = @{ PackageFolder = $local; Version = $version; Attempts = 1 }
    & $script @parameters                     # a first publish can proceed
    Expect-Error { & $script @parameters -RequirePublished } 'has not exposed all three matching packages'

    New-TestPackage (Join-Path $remote "Laniakea.$version.nupkg".ToLowerInvariant()) 'Laniakea' -Signed
    & $script @parameters                     # a partial publish with an identical payload can resume
    foreach ($id in $ids | Select-Object -Skip 1) {
        New-TestPackage (Join-Path $remote "$id.$version.nupkg".ToLowerInvariant()) $id -Signed
    }
    & $script @parameters -RequirePublished   # added signing entry does not change the payload

    $bridge = Join-Path $remote "Laniakea.Bridge.$version.nupkg".ToLowerInvariant()
    Remove-Item -LiteralPath $bridge
    New-TestPackage $bridge 'a different run' -Signed
    Expect-Error { & $script @parameters } 'different payload'
    Remove-Item -LiteralPath $bridge
    New-TestPackage $bridge 'Laniakea.Bridge' -Signed -Extra
    Expect-Error { & $script @parameters -RequirePublished } 'additional payload files'

    $global:LaniakeaReleaseTestStatus = 503
    Expect-Error { & $script @parameters } 'NuGet returned HTTP 503'
    Write-Output 'Release package feed checks passed.'
} finally {
    Remove-Variable -Name LaniakeaReleaseTestFeed, LaniakeaReleaseTestStatus -Scope Global
    Remove-Item -LiteralPath $root -Recurse -Force
}
