# Exercise both directions of the bridge between two source checkouts on Windows.
# This uses scratch builds and the synthetic game, not a Unity or Steam installation.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$PreviousRoot)

$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'The packaged overlay smoke requires Windows.' }
$current = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$previous = (Resolve-Path -LiteralPath $PreviousRoot).Path
if ($current -eq $previous) { throw 'Supply a separate older source checkout.' }

$work = Join-Path ([IO.Path]::GetTempPath()) "laniakea-mixed-bridge-$([guid]::NewGuid())"
$menuProject = 'samples/Laniakea.BepInEx.Menu/Laniakea.BepInEx.Menu.csproj'
$hostProject = 'tests/PlayerZipHost/PlayerZipHost.csproj'

function Publish-Fixture([string]$root, [string]$project, [string]$output) {
    dotnet publish (Join-Path $root $project) -c Release -r win-x64 --no-self-contained -o $output
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $project ($LASTEXITCODE)." }
}

function Test-Pair([string]$name, [string]$hostFolder, [string]$menuFolder) {
    Write-Output "Testing $name"
    & (Join-Path $hostFolder 'PlayerZipHost.exe') (Join-Path $menuFolder 'Laniakea.BepInEx.Menu.exe')
    if ($LASTEXITCODE -ne 0) { throw "Mixed bridge test failed for $name ($LASTEXITCODE)." }
}

try {
    [IO.Directory]::CreateDirectory($work) | Out-Null
    $oldMenu = Join-Path $work 'previous-menu'
    $oldHost = Join-Path $work 'previous-game'
    $newMenu = Join-Path $work 'candidate-menu'
    $newHost = Join-Path $work 'candidate-game'
    Publish-Fixture $previous $menuProject $oldMenu
    Publish-Fixture $previous $hostProject $oldHost
    Publish-Fixture $current $menuProject $newMenu
    Publish-Fixture $current $hostProject $newHost
    Test-Pair 'previous game, candidate menu' $oldHost $newMenu
    Test-Pair 'candidate game, previous menu' $newHost $oldMenu
    Write-Output 'Both mixed bridge pairs passed startup, toggle round trip, and disconnect.'
}
finally {
    if (Test-Path -LiteralPath $work) {
        $resolved = (Resolve-Path -LiteralPath $work).Path
        $expectedParent = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath([IO.Path]::GetTempPath()))
        if ((Split-Path -Parent $resolved) -ne $expectedParent -or
            (Split-Path -Leaf $resolved) -notmatch '^laniakea-mixed-bridge-[a-f0-9-]+$') {
            throw 'Unexpected mixed-bridge scratch path; refusing cleanup.'
        }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
