# The repeatable Windows test command for Laniakea UI.
#
#   .\run-windows-e2e.ps1                 # build + all tests (desktop facts skip with a reason)
#   .\run-windows-e2e.ps1 -Desktop        # only Category=Desktop, really run (sets LANIAKEA_DESKTOP_TESTS=1; needs an interactive desktop)
#   .\run-windows-e2e.ps1 -GPU            # only Category=GPU (WARP is enough)
#   .\run-windows-e2e.ps1 -Visual         # only the screenshot comparison (Category=Visual, WARP, no window)
#   .\run-windows-e2e.ps1 -UpdateVisuals  # write the current pictures as the new baselines in tests/Laniakea.Tests/Visuals
#   .\run-windows-e2e.ps1 -Trait "Category=Windows"
#   .\run-windows-e2e.ps1 -NoBuild
param(
    [switch]$NoBuild,
    [switch]$Desktop,
    [switch]$GPU,
    [switch]$Visual,
    [switch]$UpdateVisuals,
    [string]$Trait = "",
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$env:DOTNET_NOLOGO = '1'

$previousDesktop = $env:LANIAKEA_DESKTOP_TESTS
$previousVisuals = $env:LANIAKEA_UPDATE_VISUALS
Push-Location $root
try {
    if (-not $NoBuild) {
        dotnet build "$root\Laniakea.slnx" -c $Configuration --nologo
        if ($LASTEXITCODE) { exit $LASTEXITCODE }
    }

    $testArgs = @('test', '--project', "$root\tests\Laniakea.Tests\Laniakea.Tests.csproj",
        '-c', $Configuration, '--no-build', '--nologo', '--output', 'normal')
    $frameworkArgs = @()

    if ($UpdateVisuals) {
        # Look at TestResults\visual first: this accepts whatever the renderer draws now.
        $env:LANIAKEA_UPDATE_VISUALS = '1'
        $Visual = $true
    }
    if ($Desktop) {
        # Explicit qualification must not succeed by skipping the desktop cases.
        $testArgs += @('--minimum-expected-tests', '10')
        $frameworkArgs = @('--filter-trait', 'Category=Desktop', '--fail-skips', 'on')
        $env:LANIAKEA_DESKTOP_TESTS = '1'
    } elseif ($Visual) {
        $frameworkArgs = @('--filter-trait', 'Category=Visual')
    } elseif ($GPU) {
        $frameworkArgs = @('--filter-trait', 'Category=GPU')
    } elseif ($Trait) {
        $frameworkArgs = @('--filter-trait', $Trait)
    }
    if ($frameworkArgs.Count) { $testArgs += @('--') + $frameworkArgs }
    & dotnet @testArgs
    $code = $LASTEXITCODE
}
finally {
    if ($Desktop) { $env:LANIAKEA_DESKTOP_TESTS = $previousDesktop }
    if ($UpdateVisuals) { $env:LANIAKEA_UPDATE_VISUALS = $previousVisuals }
    Pop-Location
}
exit $code
