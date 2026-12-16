# Exercise the packaging entry point without the .NET SDK or a BepInEx install.
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) "laniakea-zip-test-$([guid]::NewGuid())"
$script = Join-Path $PSScriptRoot '../packaging/New-PlayerZip.ps1'
$global:LaniakeaZipTestFailPublish = $false

function dotnet {
    if ($global:LaniakeaZipTestFailPublish) { $global:LASTEXITCODE = 17; return }
    if ($args[0] -ne 'publish' -or 'win-x64' -notin $args -or '--self-contained' -notin $args) {
        throw 'Expected a self-contained win-x64 publish.'
    }
    $out = $args[([array]::IndexOf($args, '-o') + 1)]
    foreach ($path in @('MyMod.Menu.exe', 'MyMod.Menu.dll', 'coreclr.dll', 'Fonts/Inter-Regular.ttf', 'assets/nested/example.txt')) {
        $file = Join-Path $out $path
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file)) | Out-Null
        [IO.File]::WriteAllText($file, $path)
    }
    $global:LASTEXITCODE = 0
}

function Expect-Error([scriptblock]$action, [string]$message) {
    try { & $action } catch {
        if ($_.Exception.Message -like "*$message*") { return }
        throw
    }
    throw "Expected error containing: $message"
}

try {
    [IO.Directory]::CreateDirectory($root) | Out-Null
    foreach ($name in @('Menu.csproj', 'MyMod.dll', 'Laniakea.Bridge.dll', 'MyMod-LICENSE.txt')) {
        [IO.File]::WriteAllText((Join-Path $root $name), $name)
    }
    $output = Join-Path $root 'artifacts/MyMod-1.0.0-win-x64.zip'
    $parameters = @{
        MenuProject = Join-Path $root 'Menu.csproj'
        MenuExe = 'MyMod.Menu.exe'
        PluginFiles = @(Join-Path $root 'MyMod.dll'; Join-Path $root 'Laniakea.Bridge.dll')
        OutputZip = $output
        ModNotices = @(Join-Path $root 'MyMod-LICENSE.txt')
    }
    & $script @parameters | Out-Null
    $zip = [IO.Compression.ZipFile]::OpenRead($output)
    try {
        $expected = @(
            'BepInEx/plugins/MyMod.Menu/MyMod.dll', 'BepInEx/plugins/MyMod.Menu/Laniakea.Bridge.dll',
            'BepInEx/MyMod.Menu/MyMod.Menu.exe', 'BepInEx/MyMod.Menu/MyMod.Menu.dll',
            'BepInEx/MyMod.Menu/coreclr.dll', 'BepInEx/MyMod.Menu/Fonts/Inter-Regular.ttf',
            'BepInEx/MyMod.Menu/assets/nested/example.txt',
            'BepInEx/MyMod.Menu/Licenses/Laniakea/LICENSE',
            'BepInEx/MyMod.Menu/Licenses/Laniakea/THIRD-PARTY-NOTICES.md',
            'BepInEx/MyMod.Menu/Licenses/Mod/MyMod-LICENSE.txt'
        )
        $expected += @(Get-ChildItem (Join-Path $PSScriptRoot '../LICENSES') -File |
            ForEach-Object { "BepInEx/MyMod.Menu/Licenses/Laniakea/LICENSES/$($_.Name)" })
        $actual = @($zip.Entries | Where-Object Name | ForEach-Object { $_.FullName.Replace('\', '/') })
        if (Compare-Object $expected $actual) { throw "Unexpected ZIP entries: $actual" }
    } finally { $zip.Dispose() }

    Expect-Error { & $script @parameters } 'Output already exists'
    $parameters.OutputZip = Join-Path $root 'named.zip'
    $parameters.PluginFolderName = 'MyMod'
    & $script @parameters | Out-Null
    $zip = [IO.Compression.ZipFile]::OpenRead($parameters.OutputZip)
    try {
        $paths = @($zip.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
        if ('BepInEx/plugins/MyMod/Laniakea.Bridge.dll' -notin $paths -or
            'BepInEx/plugins/Laniakea.Bridge.dll' -in $paths) { throw 'Plugin files are not isolated.' }
    } finally { $zip.Dispose() }
    $parameters.OutputZip = Join-Path $root 'failed.zip'
    $parameters.MenuExe = 'Wrong.exe'
    Expect-Error { & $script @parameters } 'is missing from the publish output'
    $parameters.MenuExe = 'MyMod.Menu.exe'
    $global:LaniakeaZipTestFailPublish = $true
    Expect-Error { & $script @parameters } 'dotnet publish failed (exit code 17)'
    if (Test-Path -LiteralPath $parameters.OutputZip) { throw 'Failed publish created a ZIP.' }
    Write-Output 'Player ZIP layout and failure checks passed.'
} finally {
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}

# GitHub Actions forwards LASTEXITCODE; only a verified negative path reaches success.
exit 0
