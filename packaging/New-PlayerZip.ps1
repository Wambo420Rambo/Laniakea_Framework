# Publish the menu and package a ready-to-extract BepInEx mod ZIP.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$MenuProject,
    [Parameter(Mandatory)][string]$MenuExe,
    [Parameter(Mandatory)][string[]]$PluginFiles,
    [Parameter(Mandatory)][string]$OutputZip,
    [string]$PluginFolderName,
    [string[]]$ModNotices = @()
)

$ErrorActionPreference = 'Stop'
if ($MenuExe -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]*\.exe$') {
    throw 'MenuExe must be a Windows executable file name (for example MyMod.Menu.exe).'
}
function Test-WindowsFolderName([string]$name) {
    $name -match '^[A-Za-z0-9][A-Za-z0-9._-]*$' -and !$name.EndsWith('.') -and
        $name -notmatch '^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)'
}
$menuFolder = [IO.Path]::GetFileNameWithoutExtension($MenuExe)
if (!(Test-WindowsFolderName $menuFolder) -or
    $menuFolder -in @('plugins', 'core', 'interop', 'config', 'cache', 'patchers')) {
    throw 'The menu executable stem must be a valid Windows folder name and not match a BepInEx folder.'
}
if (!$PluginFolderName) { $PluginFolderName = $menuFolder }
if (!(Test-WindowsFolderName $PluginFolderName)) {
    throw 'PluginFolderName must be a valid Windows folder name for this mod.'
}
$project = Get-Item -LiteralPath $MenuProject
if ($project.PSIsContainer -or $project.Extension -ne '.csproj') {
    throw 'MenuProject must be a .csproj file.'
}
$files = @(foreach ($path in $PluginFiles) {
    $file = Get-Item -LiteralPath $path
    if ($file.PSIsContainer) { throw "PluginFiles must be individual files: $path" }
    $file
})
if ('Laniakea.Bridge.dll' -notin $files.Name -or
    -not ($files | Where-Object { $_.Extension -eq '.dll' -and $_.Name -ne 'Laniakea.Bridge.dll' })) {
    throw 'Supply the built BepInEx plugin DLL and Laniakea.Bridge.dll in PluginFiles.'
}
if (@($files | Group-Object Name | Where-Object Count -gt 1).Count) {
    throw 'PluginFiles must have distinct file names.'
}
$modNoticeFiles = @(foreach ($path in $ModNotices) {
    $file = Get-Item -LiteralPath $path
    if ($file.PSIsContainer) { throw "ModNotices must be individual files: $path" }
    $file
})
if (@($modNoticeFiles | Group-Object Name | Where-Object Count -gt 1).Count) {
    throw 'ModNotices must have distinct file names.'
}
$frameworkRoot = Split-Path $PSScriptRoot -Parent
foreach ($notice in 'LICENSE', 'LICENSES', 'THIRD-PARTY-NOTICES.md') {
    if (!(Test-Path -LiteralPath (Join-Path $frameworkRoot $notice))) {
        throw 'Run this script from a complete Laniakea source checkout so the framework notices can ship.'
    }
}
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputZip)
if ([IO.Path]::GetExtension($output) -ne '.zip') { throw 'OutputZip must end in .zip.' }
if (Test-Path -LiteralPath $output) { throw "Output already exists: $output" }

$temp = Join-Path ([IO.Path]::GetTempPath()) "laniakea-player-$([guid]::NewGuid())"
$stage = Join-Path $temp 'stage'
$bepInEx = Join-Path $stage 'BepInEx'
$plugins = Join-Path (Join-Path $bepInEx 'plugins') $PluginFolderName
$menu = Join-Path $bepInEx $menuFolder
try {
    [IO.Directory]::CreateDirectory($plugins) | Out-Null
    dotnet publish $project.FullName -c Release -r win-x64 --self-contained true -o $menu
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed (exit code $LASTEXITCODE)." }
    if (-not (Test-Path -LiteralPath (Join-Path $menu $MenuExe) -PathType Leaf)) {
        throw "$MenuExe is missing from the publish output. Check MenuExe and the project's AssemblyName."
    }
    foreach ($file in $files) {
        Copy-Item -LiteralPath $file.FullName -Destination $plugins
    }

    $notices = Join-Path $menu 'Licenses'
    $frameworkNotices = Join-Path $notices 'Laniakea'
    if (Test-Path -LiteralPath $frameworkNotices) {
        throw 'The publish output already contains Licenses/Laniakea; reserve that path for the framework notices.'
    }
    [IO.Directory]::CreateDirectory($frameworkNotices) | Out-Null
    foreach ($notice in 'LICENSE', 'LICENSES', 'THIRD-PARTY-NOTICES.md') {
        Copy-Item -LiteralPath (Join-Path $frameworkRoot $notice) -Destination $frameworkNotices -Recurse
    }
    if ($modNoticeFiles.Count) {
        $modNoticeFolder = Join-Path $notices 'Mod'
        if (Test-Path -LiteralPath $modNoticeFolder) {
            throw 'The publish output already contains Licenses/Mod; ship those files from the menu project or supply ModNotices, not both.'
        }
        [IO.Directory]::CreateDirectory($modNoticeFolder) | Out-Null
        foreach ($file in $modNoticeFiles) {
            Copy-Item -LiteralPath $file.FullName -Destination $modNoticeFolder
        }
    }

    # Archive from the staging root so extraction produces BepInEx/ directly.
    # ZipFile preserves the whole publish tree, including nested native files and assets.
    if ($PSVersionTable.PSEdition -eq 'Desktop') {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
    } else {
        Add-Type -AssemblyName System.IO.Compression.ZipFile
    }
    $archive = Join-Path $temp 'player.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $archive)
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($output)) | Out-Null
    [IO.File]::Copy($archive, $output, $false)
    Write-Output $output
} finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
}
