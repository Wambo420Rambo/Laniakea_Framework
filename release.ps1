# Makes one local release of Laniakea, Laniakea.Bridge and Laniakea.Templates.
#
#   .\release.ps1                    the version in Directory.Build.props if it has no tag yet,
#                                    else the next patch number (1.2.0 -> 1.2.1)
#   .\release.ps1 -Version 1.0.0     exactly this version
#   .\release.ps1 -NoDesktopTests    explicitly omit interactive desktop qualification
#
# Order matters, so every binary names the commit it was built from:
#   1. the working tree must be clean (everything committed);
#   2. build and the full test suite on this desktop (stops on any failure);
#   3. the version is raised and the CHANGELOG heading "## Unreleased (<version>)" becomes
#      "## <version> - <date>", both committed ("Release <version>");
#   4. Laniakea, Laniakea.Bridge and Laniakea.Templates are packed from that commit into packages\
#      (SourceLink ties the release PDBs to that commit);
#   5. write release\Laniakea-<version>\ and the zip (+ .sha256); test the extracted zip;
#   6. tag the commit v<version> (local only, never pushed).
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
# The normal suites are headless. Desktop qualification is a separate required
# pass on an idle desktop unless explicitly omitted with -NoDesktopTests.
Remove-Item Env:LANIAKEA_DESKTOP_TESTS -ErrorAction SilentlyContinue

function Step($text) { Write-Host "`n== $text" -ForegroundColor Cyan }
function Check($what) { if ($LASTEXITCODE -ne 0) { throw "$what failed (exit $LASTEXITCODE)." } }

Step 'Working tree'
$dirty = git status --porcelain
if ($dirty) { throw "Commit or stash these first:`n$($dirty -join "`n")" }

$props = Join-Path $root 'Directory.Build.props'
$current = ([xml](Get-Content $props -Raw)).SelectSingleNode('/Project/PropertyGroup/LaniakeaVersion').InnerText  # one node, even with several PropertyGroups
if (-not $Version) {
    # A version already set for the coming release (no tag yet) is that release.
    if (-not (git tag --list "v$current")) { $Version = $current }
    elseif ($current -notmatch '^(.*?)(\d+)$') { throw "Can't raise '$current' on its own: pass -Version." }
    else { $Version = $Matches[1] + ([int]$Matches[2] + 1) }
}
if ($Version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$') {
    throw 'Package version must be Major.Minor.Patch with an optional prerelease suffix.'
}
if (git tag --list "v$Version") { throw "Tag v$Version already exists." }
Write-Host "Releasing $Version (was $current)"

# The release notes must name this version: "## Unreleased (<version>)" is dated in the
# release commit, "## <version> - <date>" is already final. Checked before the long tests.
$changelog = Join-Path $root 'CHANGELOG.md'
$notes = [IO.File]::ReadAllText($changelog)
$unreleased = "## Unreleased ($Version)"
$changelogPending = $notes.Contains("`n$unreleased`n")
if (-not $changelogPending -and $notes -notmatch ("(?m)^## " + [regex]::Escape($Version) + " - \d{4}-\d{2}-\d{2}$")) {
    throw "CHANGELOG.md has no '$unreleased' or '## $Version - <date>' heading. Add the release notes first."
}

Step 'Build and test'
dotnet build Laniakea.slnx -c Debug --nologo; Check 'Build (Debug)'
dotnet test --project tests/Laniakea.Tests -c Debug --no-build; Check 'Tests (Debug)'
dotnet build Laniakea.slnx -c Release --nologo; Check 'Build (Release)'
dotnet test --project tests/Laniakea.Tests -c Release --no-build; Check 'Tests (Release)'
dotnet test --project tests/Laniakea.Bridge.FrameworkTests -c Release --no-build; Check 'Bridge on .NET Framework'
if (!$NoDesktopTests) {
    Step 'Qualify the interactive Windows desktop'
    & "$root/run-windows-e2e.ps1" -Desktop -NoBuild -Configuration Release
    Check 'Desktop qualification'
} else { Write-Host 'Interactive Windows desktop qualification omitted by -NoDesktopTests.' }
$dirty = git status --porcelain
if ($dirty) { throw "The build or tests changed tracked files:`n$($dirty -join "`n")" }

if ($Version -eq $current -and -not $changelogPending) {
    Write-Host "Version $Version is already set and dated; no release commit needed."
    $commit = (git rev-parse --short HEAD).Trim()
}
else {
    Step 'Version commit'
    $utf8 = New-Object Text.UTF8Encoding $false
    $changed = @()
    if ($Version -ne $current) {
        $template = Join-Path $root 'templates\Laniakea.Templates\content\laniakea\.template.config\template.json'
        (Get-Content $props -Raw) -replace '<LaniakeaVersion>[^<]*</LaniakeaVersion>', "<LaniakeaVersion>$Version</LaniakeaVersion>" |
            Set-Content $props -NoNewline
        (Get-Content $template -Raw) -replace ('("defaultValue":\s*")' + [regex]::Escape($current) + '"'), ('${1}' + $Version + '"') |
            Set-Content $template -NoNewline
        # Stable installation instructions follow the verified public feed independently.
        $config = Join-Path $root 'docs-site\docusaurus.config.js'
        $text = [IO.File]::ReadAllText($config).Replace("const laniakeaVersion = '$current'", "const laniakeaVersion = '$Version'")
        [IO.File]::WriteAllText($config, $text, $utf8)
        $changed += $props, $template, $config
    }
    if ($changelogPending) {
        $dated = "## $Version - $(Get-Date -Format 'yyyy-MM-dd')"
        [IO.File]::WriteAllText($changelog, $notes.Replace("`n$unreleased`n", "`n$dated`n"), $utf8)
        $changed += $changelog
    }
    git add -- $changed; Check 'git add'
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

Step 'Release folder and zip'
$releaseRoot = [IO.Path]::GetFullPath((Join-Path $root 'release'))
$out = [IO.Path]::GetFullPath((Join-Path $releaseRoot "Laniakea-$Version"))
if ([IO.Path]::GetDirectoryName($out) -ne $releaseRoot) { throw 'Unexpected release folder location.' }
if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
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

Step 'Verify the exact release zip'
$pwsh = Get-Command pwsh -CommandType Application -ErrorAction SilentlyContinue
if (!$pwsh) { throw 'PowerShell 7 (pwsh) is required to verify the release zip before tagging.' }
$localChecks = @()
if (!$NoDesktopTests) { $localChecks = @('-AotRestartCheck', '-DesktopExitCheck') }
& $pwsh.Source -NoProfile -File "$root/tests/package-smoke.ps1" -ReleaseZip $zip @localChecks
Check 'Exact release zip smoke'
if (git status --porcelain) { throw 'Package verification changed tracked files; no tag was created.' }

Step 'Tag'
git tag -a "v$Version" -m "Laniakea UI $Version (local release)"; Check 'git tag'

Write-Host "`nDone: $Version at $commit, tag v$Version"
Write-Host "  $zip"
Write-Host "  SHA-256 $hash"
} finally {
    if ($null -eq $previousDesktopTests) { Remove-Item Env:LANIAKEA_DESKTOP_TESTS -ErrorAction SilentlyContinue }
    else { $env:LANIAKEA_DESKTOP_TESTS = $previousDesktopTests }
    Pop-Location
}
