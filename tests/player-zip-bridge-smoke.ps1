# Real extracted ZIP and two processes on Windows, with a synthetic game host.
# This does not load Unity or exercise BepInEx's plugin loader.
$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'The packaged overlay smoke requires Windows.' }
$root = Join-Path $PSScriptRoot '..'
$work = Join-Path ([IO.Path]::GetTempPath()) "laniakea-player-smoke-$([guid]::NewGuid())"
$menuExe = 'Laniakea.BepInEx.Menu.exe'
$pluginName = 'Laniakea.BepInEx.Sample.dll'
$menuLog = $null
function Invoke-Dotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $args failed ($LASTEXITCODE)." }
}
try {
    [IO.Directory]::CreateDirectory($work) | Out-Null
    $pluginProject = Join-Path $root 'samples/Laniakea.BepInEx.Sample/Laniakea.BepInEx.Sample.csproj'
    $pluginOutput = Join-Path $work 'plugin'
    Invoke-Dotnet build $pluginProject -c Release -o $pluginOutput
    $menuProject = Join-Path $root 'samples/Laniakea.BepInEx.Menu/Laniakea.BepInEx.Menu.csproj'
    $zip = Join-Path $work 'player.zip'
    & "$root/packaging/New-PlayerZip.ps1" -MenuProject $menuProject -MenuExe $menuExe `
        -PluginFiles @((Join-Path $pluginOutput $pluginName), (Join-Path $pluginOutput 'Laniakea.Bridge.dll')) -OutputZip $zip | Out-Null

    $install = Join-Path $work 'installed game'
    Expand-Archive -LiteralPath $zip -DestinationPath $install
    $plugins = @(Get-ChildItem (Join-Path $install 'BepInEx/plugins') -Recurse -Filter $pluginName -File)
    if ($plugins.Count -ne 1) { throw 'Expected exactly one installed starter plugin.' }
    $packagedBridge = Join-Path $plugins[0].Directory.FullName 'Laniakea.Bridge.dll'
    $menuFolder = Join-Path $install 'BepInEx/Laniakea.BepInEx.Menu'
    $menu = Join-Path $menuFolder $menuExe
    $menuLog = Join-Path $menuFolder 'bridge-starter.log'
    if (!(Test-Path (Join-Path $menuFolder 'coreclr.dll') -PathType Leaf)) { throw 'The ZIP did not include a self-contained runtime.' }

    $game = Join-Path $install 'synthetic-game'
    Invoke-Dotnet publish "$PSScriptRoot/PlayerZipHost/PlayerZipHost.csproj" -c Release -r win-x64 --no-self-contained -o $game
    Copy-Item -LiteralPath $packagedBridge -Destination (Join-Path $game 'Laniakea.Bridge.dll') -Force
    $hostExe = Join-Path $game 'PlayerZipHost.exe'
    & $hostExe $menu
    if ($LASTEXITCODE -ne 0) { throw "Synthetic game smoke failed ($LASTEXITCODE)." }

    Rename-Item -LiteralPath $menu -NewName "$menuExe.missing"
    & $hostExe $menu
    if ($LASTEXITCODE -ne 3) { throw "Missing overlay did not produce the expected diagnostic exit (got $LASTEXITCODE)." }
} catch {
    if ($menuLog -and (Test-Path -LiteralPath $menuLog)) { Get-Content -LiteralPath $menuLog -Tail 30 }
    throw
} finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}

# GitHub Actions forwards LASTEXITCODE; only a verified negative path reaches success.
exit 0
