[CmdletBinding()]
param([string]$Root = (Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference = 'Stop'
$workflow = Get-Content -LiteralPath (Join-Path $Root '.github/workflows/release.yml') -Raw
$local = Get-Content -LiteralPath (Join-Path $Root 'release.ps1') -Raw
$pack = $workflow.IndexOf("name: Pack")
$packageSmoke = $workflow.IndexOf("./tests/package-smoke.ps1 -PackageFeed ./packages")
$zipSmoke = $workflow.IndexOf("./tests/player-zip-bridge-smoke.ps1")
$upload = $workflow.IndexOf("uses: actions/upload-artifact")
$publish = $workflow.IndexOf("  publish:")
$requirement = $workflow.Substring($publish)
$localPack = $local.IndexOf("dotnet pack ")
$localSmoke = $local.IndexOf('tests/package-smoke.ps1')
$localTag = $local.IndexOf("git tag -a ")
$missing = @()
if (!($pack -ge 0 -and $pack -lt $packageSmoke -and $packageSmoke -lt $upload)) {
    $missing += 'Exact NuGet package smoke must run after pack and before artifact upload.'
}
if (!($zipSmoke -ge 0 -and $zipSmoke -lt $upload)) {
    $missing += 'Extracted player ZIP smoke must run in the release build before artifact upload.'
}
if ($requirement -notmatch '(?m)^    needs: \[build, template\]' -or
    $requirement -notmatch "(?m)^    if: github.event_name == 'push' && github.ref_type == 'tag'" -or
    $requirement -notmatch '(?m)^    environment: nuget') {
    $missing += 'Public publish must stay tag-only and depend on the gated build and nuget environment.'
}
if (!($localPack -ge 0 -and $localPack -lt $localSmoke -and $localSmoke -lt $localTag) -or
    $local -notmatch '(?m)^& .*package-smoke\.ps1.*-PackageFeed') {
    $missing += 'Local release must validate the exact packed packages before tagging.'
}
if ($missing.Count) { throw ($missing -join [Environment]::NewLine) }
Write-Output 'Release gate contract passed.'
