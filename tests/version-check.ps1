<#
.SYNOPSIS
  Fails when Directory.Build.props carries a version below the newest release tag.
.DESCRIPTION
  The version only ever goes up (release.ps1 raises it): a branch that builds as an
  older version than a published tag is missing that release's commit. Equal is fine,
  between two releases. Needs the tags: in CI check out with fetch-depth 0.
.PARAMETER Version
  The version to check (for a test run); by default LaniakeaVersion from Directory.Build.props.
#>
param([string]$Version)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Version) {
    $props = [xml](Get-Content (Join-Path $root 'Directory.Build.props') -Raw)
    $Version = @($props.Project.PropertyGroup | ForEach-Object { $_.LaniakeaVersion } | Where-Object { $_ })[0]
}
if ($Version -notmatch '^(\d+\.\d+\.\d+)') { throw "LaniakeaVersion '$Version' isn't a version." }
$current = [version]$Matches[1]

$tags = @(git -C $root tag --list 'v*') | Where-Object { $_ -match '^v(\d+\.\d+\.\d+)$' } | ForEach-Object { [version]($_.Substring(1)) }
if ($tags.Count -eq 0) { throw 'No release tags (v1.2.3) were found. Check out with fetch-depth: 0.' }
$latest = ($tags | Sort-Object -Descending)[0]

if ($current -lt $latest) {
    Write-Error "LaniakeaVersion $Version is below the newest release tag v$latest. Merge that release first."
    exit 1
}
# 1.6.0-rc.1 comes before 1.6.0: once v1.6.0 is released, its release candidate is behind it.
if ($current -eq $latest -and $Version -match '^\d+\.\d+\.\d+-') {
    Write-Error "LaniakeaVersion $Version is a prerelease of v$latest, which is already released. Raise the version."
    exit 1
}
Write-Host "LaniakeaVersion $Version is at or above the newest release tag v$latest."