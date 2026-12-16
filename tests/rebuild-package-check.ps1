# Compare this run's package payloads against a fresh build of the same Git commit.
# This checks local primary and symbol archives, not published symbol indexing.
#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackageFolder,
    [Parameter(Mandatory)][string]$RepositoryUrl
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.ZipFile
$repo = Split-Path $PSScriptRoot -Parent
$packages = (Get-Item -LiteralPath $PackageFolder).FullName
$temp = [IO.Directory]::CreateTempSubdirectory('Laniakea-Rebuild-').FullName
$checkout = Join-Path $temp 'source'
$rebuilt = Join-Path $temp 'packages'
$worktreeAdded = $false

function Get-ArchiveEntries([string]$path) {
    $payload = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $archive = [IO.Compression.ZipFile]::OpenRead($path)
    try {
        foreach ($entry in $archive.Entries) {
            if (!$entry.Name) { continue }
            $stream = $entry.Open()
            try { $payload.Add($entry.FullName, (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash) }
            finally { $stream.Dispose() }
        }
        if (!$payload.Count) { throw "Package has no files: $path" }
        return ,$payload
    } finally { $archive.Dispose() }
}

function Get-Packages([string]$folder) {
    $files = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($file in Get-ChildItem -LiteralPath $folder -File) {
        if ($file.Extension -cin '.nupkg', '.snupkg') { $files.Add($file.Name, $file.FullName) }
    }
    return ,$files
}

try {
    git -C $repo worktree add --detach $checkout HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Could not create the clean rebuild worktree.' }
    $worktreeAdded = $true
    Push-Location $checkout
    try {
        foreach ($project in 'src/Laniakea', 'src/Laniakea.Bridge', 'templates/Laniakea.Templates') {
            dotnet pack $project -c Release -o $rebuilt "-p:LaniakeaRepositoryUrl=$RepositoryUrl"
            if ($LASTEXITCODE -ne 0) { throw "Clean packing of $project failed." }
        }
    } finally { Pop-Location }

    $expected = Get-Packages $packages
    $actual = Get-Packages $rebuilt
    if ($expected.Count -ne 5 -or $actual.Count -ne 5) {
        throw 'Expected three primary and two symbol packages in each package set.'
    }
    foreach ($name in $expected.Keys) {
        if (!$actual.ContainsKey($name)) { throw "Clean rebuild is missing package: $name" }
        $before = Get-ArchiveEntries $expected[$name]
        $after = Get-ArchiveEntries $actual[$name]
        foreach ($entry in $before.Keys) {
            if (!$after.ContainsKey($entry) -or $before[$entry] -cne $after[$entry]) {
                throw "Clean rebuild payload differs for ${name}: $entry"
            }
        }
        if ($before.Count -ne $after.Count) { throw "Clean rebuild has additional files in $name." }
        Write-Output "Clean rebuild payload matches: $name"
    }
} finally {
    if ($worktreeAdded) {
        git -C $repo worktree remove --force $checkout
        if ($LASTEXITCODE -ne 0) { throw "Could not remove the clean rebuild worktree: $checkout" }
    }
    Remove-Item -LiteralPath $temp -Recurse -Force
}
