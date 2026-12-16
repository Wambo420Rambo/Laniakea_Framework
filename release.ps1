# Makes one reproducible local release of Laniakea, Laniakea.Bridge and Laniakea.Templates.
#
#   .\release.ps1                    next patch number (1.2.0 -> 1.2.1)
#   .\release.ps1 -Version 1.0.0     exactly this version
#   .\release.ps1 -NoDesktopTests    skip the desktop/overlay facts (headless agent)
#
# Order matters, so every binary names the commit it was built from:
#   1. the working tree must be clean (everything committed);
#   2. build and the full test suite on this desktop (stops on any failure);
#   3. the version is raised and committed ("Release <version>");
#   4. Laniakea, Laniakea.Bridge and Laniakea.Templates are packed from that commit into packages\
#      (the DLLs' version ends in +<that commit>);
#   5. the commit is tagged v<version> (local only, never pushed);
#   6. release\Laniakea-<version>\ and release\Laniakea-<version>.zip (+ .sha256) are written.
# Nothing is published or pushed. To publish, push the commit and the tag:
#   git push origin main; git push origin v<version>
# .github/workflows/release.yml then builds, tests and packs that tag again on GitHub,
# pushes the packages to nuget.org and creates the GitHub release with the zip.
param([string]$Version, [switch]$NoDesktopTests)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$previousDesktopTests = $env:LANIAKEA_DESKTOP_TESTS
Push-Location $root
try {
$env:DOTNET_NOLOGO = '1'
# Run the desktop/overlay facts too on this machine, unless asked not to (a
# headless agent skips them by TestCategories.RequireDesktop anyway).
if ($NoDesktopTests) { Remove-Item Env:LANIAKEA_DESKTOP_TESTS -ErrorAction SilentlyContinue }
else { $env:LANIAKEA_DESKTOP_TESTS = '1' }

function Step($text) { Write-Host "`n== $text" -ForegroundColor Cyan }
function Check($what) { if ($LASTEXITCODE -ne 0) { throw "$what failed (exit $LASTEXITCODE)." } }

Step 'Working tree'
$dirty = git status --porcelain
if ($dirty) { throw "Commit or stash these first:`n$($dirty -join "`n")" }

$props = Join-Path $root 'Directory.Build.props'
$current = ([xml](Get-Content $props -Raw)).SelectSingleNode('/Project/PropertyGroup/LaniakeaVersion').InnerText  # one node, even with several PropertyGroups
if (-not $Version) {
    if ($current -notmatch '^(.*?)(\d+)$') { throw "Can't raise '$current' on its own: pass -Version." }
    $Version = $Matches[1] + ([int]$Matches[2] + 1)
}
if (git tag --list "v$Version") { throw "Tag v$Version already exists." }
Write-Host "Releasing $Version (was $current)"

Step 'Build and test'
dotnet build Laniakea.slnx -c Debug --nologo; Check 'Build'
dotnet test --project tests/Laniakea.Tests -c Debug; Check 'Tests'
dotnet test --project tests/Laniakea.Tests -c Release; Check 'Tests (Release)'  # the packages ship Release builds
$dirty = git status --porcelain
if ($dirty) { throw "The build or tests changed tracked files:`n$($dirty -join "`n")" }

if ($Version -eq $current) {
    Write-Host "Version $Version is already set; no release commit needed."
    $commit = (git rev-parse --short HEAD).Trim()
}
else {
    Step 'Version commit'
    $template = Join-Path $root 'templates\Laniakea.Templates\content\laniakea\.template.config\template.json'
    (Get-Content $props -Raw) -replace '<LaniakeaVersion>[^<]*</LaniakeaVersion>', "<LaniakeaVersion>$Version</LaniakeaVersion>" |
        Set-Content $props -NoNewline
    (Get-Content $template -Raw) -replace ('("defaultValue":\s*")' + [regex]::Escape($current) + '"'), ('${1}' + $Version + '"') |
        Set-Content $template -NoNewline
    # Stable installation instructions follow the verified public feed independently.
    $config = Join-Path $root 'docs-site\docusaurus.config.js'
    $text = [IO.File]::ReadAllText($config).Replace("const laniakeaVersion = '$current'", "const laniakeaVersion = '$Version'")
    [IO.File]::WriteAllText($config, $text, (New-Object Text.UTF8Encoding $false))
    git add -- $props $template $config; Check 'git add'
    git commit -q -m "Release $Version"; Check 'git commit'
    $commit = (git rev-parse --short HEAD).Trim()
}

Step "Pack $Version at $commit"
$packages = Join-Path $root 'packages'
New-Item -ItemType Directory -Force $packages | Out-Null
Get-ChildItem $packages -Filter 'Laniakea*.*nupkg' | Remove-Item
foreach ($project in 'src\Laniakea', 'src\Laniakea.Bridge', 'templates\Laniakea.Templates') {
    dotnet pack (Join-Path $root $project) -c Release -o $packages -nologo -v q; Check "Packing $project"
}
Get-ChildItem $packages -Filter '*.nupkg' | ForEach-Object { Write-Host "  $($_.Name)" }
Get-ChildItem $packages -Filter '*.snupkg' | ForEach-Object { Write-Host "  $($_.Name)" }
if (git status --porcelain) { throw 'Packing changed tracked files; the release commit is not what was packed.' }

Step 'Verify the exact packed packages'
$pwsh = Get-Command pwsh -CommandType Application -ErrorAction SilentlyContinue
if (!$pwsh) { throw 'PowerShell 7 (pwsh) is required to verify the packed packages before tagging.' }
& $pwsh.Source -NoProfile -File "$root/tests/package-smoke.ps1" -PackageFeed $packages
Check 'Exact package smoke'
if (git status --porcelain) { throw 'Package verification changed tracked files; no tag was created.' }

Step 'Tag'
git tag -a "v$Version" -m "Laniakea UI $Version (local release)"; Check 'git tag'

Step 'Release folder and zip'
$out = Join-Path $root "release\Laniakea-$Version"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Force "$out\packages" | Out-Null
Copy-Item "packages\*$Version*.nupkg" "$out\packages"
Copy-Item "packages\*$Version*.snupkg" "$out\packages"
Copy-Item README.md, CHANGELOG.md, LICENSE, THIRD-PARTY-NOTICES.md $out
Copy-Item LICENSES "$out\LICENSES" -Recurse
$sums = Get-ChildItem $out -Recurse -File | Sort-Object FullName | ForEach-Object {
    "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash, $_.FullName.Substring($out.Length + 1)
}
$sums | Set-Content "$out\SHA256SUMS.txt"
$zip = "$out.zip"
if (Test-Path $zip) { Remove-Item $zip }
# ZipFile, not Compress-Archive: Windows PowerShell 5.1's Compress-Archive writes '\' into entry names.
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($out, $zip)
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash
"$hash  Laniakea-$Version.zip" | Set-Content "$zip.sha256"

Write-Host "`nDone: $Version at $commit, tag v$Version"
Write-Host "  $zip"
Write-Host "  SHA-256 $hash"
} finally {
    if ($null -eq $previousDesktopTests) { Remove-Item Env:LANIAKEA_DESKTOP_TESTS -ErrorAction SilentlyContinue }
    else { $env:LANIAKEA_DESKTOP_TESTS = $previousDesktopTests }
    Pop-Location
}
