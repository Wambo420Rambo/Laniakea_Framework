# Repeat the repository's Windows validation gates. -Full also checks the shipped
# packages and documentation. Desktop qualification remains explicitly selectable.
param([switch]$Full, [switch]$Desktop)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$previousDesktop = $env:LANIAKEA_DESKTOP_TESTS
$previousVisuals = $env:LANIAKEA_UPDATE_VISUALS

function Invoke-Check([string]$Name, [scriptblock]$Run) {
    Write-Host "Checking $Name"
    & $Run
    if ($LASTEXITCODE -ne 0) { throw "$Name failed ($LASTEXITCODE)." }
}

Push-Location $root
try {
    $env:LANIAKEA_DESKTOP_TESTS = $null
    $env:LANIAKEA_UPDATE_VISUALS = $null
    Invoke-Check 'solution' { dotnet build Laniakea.slnx -c Release -m:1 -p:UseSharedCompilation=false }
    Invoke-Check 'main suite' { & './tests/Laniakea.Tests/bin/Release/net10.0-windows/Laniakea.Tests.exe' -noLogo -noColor }
    Invoke-Check '.NET Framework bridge' { & './tests/Laniakea.Bridge.FrameworkTests/bin/Release/net48/Laniakea.Bridge.FrameworkTests.exe' -noLogo -noColor }
    Invoke-Check 'release version' { & './tests/version-check.ps1' }
    Invoke-Check 'whitespace' { git diff --check }

    if ($Full) {
        Invoke-Check 'packages, template and Native AOT' { & './tests/package-smoke.ps1' -AotRestartCheck:$Desktop -DesktopExitCheck:$Desktop }
        Invoke-Check 'documentation examples' { & './tests/docs-snippets.ps1' }
        $before = @{}
        Get-ChildItem 'docs-site/docs/api' -File | ForEach-Object { $before[$_.FullName] = [IO.File]::ReadAllText($_.FullName) }
        Invoke-Check 'API documentation generator' { dotnet run --project tools/ApiDocs --configuration Release }
        $after = @(Get-ChildItem 'docs-site/docs/api' -File)
        if ($after.Count -ne $before.Count -or @($after | Where-Object {
            !$before.ContainsKey($_.FullName) -or $before[$_.FullName] -cne [IO.File]::ReadAllText($_.FullName)
        }).Count) { throw 'Generated API documentation changed. Review the generated files and run again.' }
        Push-Location 'docs-site'
        try {
            Invoke-Check 'documentation dependencies' { npm ci }
            Invoke-Check 'documentation site' { npm run build }
        } finally { Pop-Location }
        New-Item 'TestResults' -ItemType Directory -Force | Out-Null
        Invoke-Check 'headless benchmarks' {
            dotnet run -c Release --no-build --project tools/Laniakea.Benchmarks -- --quick --out TestResults/repository-performance.md
        }
    }

    if ($Desktop) {
        Invoke-Check 'interactive desktop' { & './run-windows-e2e.ps1' -NoBuild -Desktop -Configuration Release }
    }
    Write-Host 'All selected repository checks passed.'
} finally {
    $env:LANIAKEA_DESKTOP_TESTS = $previousDesktop
    $env:LANIAKEA_UPDATE_VISUALS = $previousVisuals
    Pop-Location
}
