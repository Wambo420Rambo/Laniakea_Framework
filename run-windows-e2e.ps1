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
    [string]$Trait = ""
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$env:DOTNET_NOLOGO = '1'

if (-not $NoBuild) {
    dotnet build "$root\Laniakea.slnx" -c Debug --nologo
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}

$testArgs = @(
    'test', "$root\tests\Laniakea.Tests\Laniakea.Tests.csproj",
    '-c', 'Debug', '--nologo', '--',
    '--output', 'normal'
)
$previousDesktop = $env:LANIAKEA_DESKTOP_TESTS
$previousVisuals = $env:LANIAKEA_UPDATE_VISUALS
if ($UpdateVisuals) {
    # Look at TestResults\visual first: this accepts whatever the renderer draws now.
    $env:LANIAKEA_UPDATE_VISUALS = '1'
    $Visual = $true
}
if ($Desktop) {
    $testArgs += @('--filter-trait', 'Category=Desktop')
    # Without the switch every Desktop fact skips (TestCategories.RequireDesktop).
    $env:LANIAKEA_DESKTOP_TESTS = '1'
} elseif ($Visual) {
    $testArgs += @('--filter-trait', 'Category=Visual')
} elseif ($GPU) {
    $testArgs += @('--filter-trait', 'Category=GPU')
} elseif ($Trait) {
    $testArgs += @('--filter-trait', $Trait)
}

try {
    & dotnet @testArgs
    $code = $LASTEXITCODE
}
finally {
    if ($Desktop) { $env:LANIAKEA_DESKTOP_TESTS = $previousDesktop }
    if ($UpdateVisuals) { $env:LANIAKEA_UPDATE_VISUALS = $previousVisuals }
}
exit $code
