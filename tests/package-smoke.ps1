# Restore and execute binaries exactly as a user receives them. No global
# template registration, package cache changes or game installation.
param([switch]$PublicFeed, [string]$PackageFeed, [string]$ReleaseZip, [string]$CandidateVersion, [switch]$DesktopExitCheck, [switch]$AotRestartCheck)
if ($PublicFeed -and $AotRestartCheck) { throw 'The AOT restart check requires a local 1.7 package.' }
if ($CandidateVersion -and (!$PackageFeed -or $CandidateVersion -notmatch '^\d+\.\d+\.\d+-rc\.\d+$')) {
    throw 'Use -CandidateVersion x.y.z-rc.n only with a private -PackageFeed.'
}
$templateVersionArgs = if ($CandidateVersion) { @('--LaniakeaVersion', $CandidateVersion) } else { @() }
if (@($PublicFeed.IsPresent, [bool]$PackageFeed, [bool]$ReleaseZip).Where({ $_ }).Count -gt 1) {
    throw 'Choose one of the public feed, a local package feed, or a release zip.'
}
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. "$PSScriptRoot/validation-workspace.ps1"
# ZipFile is not loaded by default in Windows PowerShell's .NET Framework.
if ($PSVersionTable.PSEdition -eq 'Desktop') {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
}
$work = New-ValidationWorkspace 'LaniakeaPackages-'
$previousCache = $env:NUGET_PACKAGES
$project = Join-Path $work 'FirstMenu'
$feed = Join-Path $work 'feed'
$hive = Join-Path $work 'hive'
$source = 'https://api.nuget.org/v3/index.json'
$ids = 'Laniakea', 'Laniakea.Bridge', 'Laniakea.Templates'

function Invoke-CheckedDotnet {
    & dotnet @args
    if ($LASTEXITCODE) { throw "dotnet $args failed ($LASTEXITCODE)" }
}

function Test-PublishedExecutable($folder, $argument, $check, $expectedExit = 0) {
    $runner = Start-Process -FilePath "$folder/FirstMenu.exe" -ArgumentList $argument -WorkingDirectory $folder -WindowStyle Hidden -PassThru
    try {
        if (!$runner.WaitForExit(30000)) {
            if ($PSVersionTable.PSEdition -eq 'Desktop') {
                # The .NET Framework Process.Kill() has no entire-tree overload.
                & "$env:SystemRoot\System32\taskkill.exe" /PID $runner.Id /T /F | Out-Null
            } else { $runner.Kill($true) }
            [void]$runner.WaitForExit(2000)
            throw "$check timed out after 30 seconds."
        }
        if ($runner.ExitCode -ne $expectedExit) {
            if (Test-Path "$folder/frame-error.txt") { Get-Content "$folder/frame-error.txt" }
            throw "$check failed with code $($runner.ExitCode); expected $expectedExit."
        }
        Write-Host "$check passed."
    } finally { $runner.Dispose() }
}

function Confirm-RestoredPackage([string]$id) {
    $lower = $id.ToLowerInvariant()
    $restored = Join-Path $env:NUGET_PACKAGES "$lower/$version/$lower.$version.nupkg"
    $expected = Join-Path $feed "$id.$version.nupkg"
    if (!(Test-Path -LiteralPath $restored -PathType Leaf) -or
        (Get-FileHash -LiteralPath $restored).Hash -ne (Get-FileHash -LiteralPath $expected).Hash) {
        throw "$id was not restored from the package under test."
    }
    Write-Host "Verified restored $id $version bytes."
}

Push-Location $root
try {
    if ($PublicFeed) {
        $version = (Get-Content "$root/docs-site/stable-version.txt" -Raw).Trim()
        if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Invalid stable version: $version" }
        if ($DesktopExitCheck -and [version]$version -lt [version]'1.6.0') {
            throw "The public $version template lacks the final-save exit-code contract."
        }
        New-Item -ItemType Directory -Path $feed | Out-Null
        foreach ($id in $ids) {
            $lower = $id.ToLowerInvariant()
            $url = "https://api.nuget.org/v3-flatcontainer/$lower/$version/$lower.$version.nupkg"
            Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile (Join-Path $feed "$id.$version.nupkg")
        }
    } else {
        $version = ([xml](Get-Content "$root/Directory.Build.props" -Raw)).SelectSingleNode('/Project/PropertyGroup/LaniakeaVersion').InnerText
        if ($CandidateVersion) { $version = $CandidateVersion }
        if ($ReleaseZip) {
            $archive = (Resolve-Path -LiteralPath $ReleaseZip).Path
            $expected = ((Get-Content -LiteralPath "$archive.sha256" -Raw).Trim() -split '\s+')[0]
            if ($expected -notmatch '^[0-9a-f]{64}$' -or
                (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $expected) {
                throw 'Release zip SHA-256 does not match the sidecar.'
            }
            $extracted = Join-Path $work 'extracted'
            [IO.Compression.ZipFile]::ExtractToDirectory($archive, $extracted)
            $feed = Join-Path $extracted 'packages'
        } elseif ($PackageFeed) {
            $feed = (Resolve-Path -LiteralPath $PackageFeed).Path
        } else {
            foreach ($packageProject in 'src/Laniakea', 'src/Laniakea.Bridge', 'templates/Laniakea.Templates') {
                Invoke-CheckedDotnet pack "$root/$packageProject" -c Release -o $feed '-m:1'
            }
        }
    }

    foreach ($id in $ids) {
        if (!(Test-Path -LiteralPath (Join-Path $feed "$id.$version.nupkg") -PathType Leaf)) {
            throw "Package feed is missing $id $version."
        }
    }
    # Even if the system cache has the same version, consume only the chosen package bytes.
    $env:NUGET_PACKAGES = Join-Path $work 'cache'
    $config = Join-Path $work 'NuGet.Config'
    $localPath = [Security.SecurityElement]::Escape($feed)
    @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="under-test" value="$localPath" />
    <add key="nuget.org" value="$source" />
  </packageSources>
  <packageSourceMapping>
    <clear />
    <packageSource key="under-test"><package pattern="Laniakea*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
"@ | Set-Content -LiteralPath $config -Encoding utf8
    $sources = @("-p:RestoreConfigFile=$config")
    Invoke-CheckedDotnet new install (Join-Path $feed "Laniakea.Templates.$version.nupkg") --debug:custom-hive $hive
    Invoke-CheckedDotnet new laniakea -n FirstMenu -o $project --debug:custom-hive $hive --no-update-check @templateVersionArgs
    $requested = ([xml](Get-Content "$project/FirstMenu.csproj" -Raw)).Project.ItemGroup.PackageReference.Version
    if ($requested -ne $version) { throw "Template points to $requested instead of $version" }
    if (!$PublicFeed -and (Test-Path -LiteralPath (Join-Path $project 'AGENTS.md'))) { throw 'Unexpected AGENTS.md in generated project' }
    Invoke-CheckedDotnet build $project -c Release @sources '-m:1'
    Confirm-RestoredPackage 'Laniakea'

    if (!$PublicFeed) {
        $localized = Join-Path $work 'Localized'
        Invoke-CheckedDotnet new laniakea -n Localized -o $localized --languageSwitch --debug:custom-hive $hive --no-update-check @templateVersionArgs
        if (!(Select-String -Quiet -SimpleMatch 'menu.Translate' -Path "$localized/Program.cs")) { throw 'Language selector missing' }
        Invoke-CheckedDotnet build $localized -c Release @sources '-m:1'
    }
    $program = Get-Content "$project/Program.cs" -Raw -Encoding utf8
    if (!$program.Contains('menu.Run();')) { throw 'Template entry point changed' }
    # The published 1.5.0 template does not return the final status itself.
    if (!$program.Contains('return menu.Error is null ? 0 : 1;')) {
        if ($DesktopExitCheck) { throw 'The tested template is missing its final-save exit code.' }
        $program += "`nreturn 0;"
    }
    if (!$PublicFeed -or ([version]$version -ge [version]'1.5.0')) {
        # The attached frame handoff is available from 1.5.0. Compile calls
        # directly for published packages too, including Native AOT candidates.
        $templateProject = "$project/FirstMenu.csproj"
        $templateXml = [xml](Get-Content $templateProject -Raw)
        $propertyGroup = $templateXml.CreateElement('PropertyGroup')
        $defineConstants = $templateXml.CreateElement('DefineConstants')
        $defineConstants.InnerText = '$(DefineConstants);LANIAKEA_HAS_COMPLETE_FRAME'
        [void]$propertyGroup.AppendChild($defineConstants)
        [void]$templateXml.Project.AppendChild($propertyGroup)
        $templateXml.Save($templateProject)
    }
    Copy-Item "$PSScriptRoot/package-frame.cs" "$project/PackageFrame.cs"
    $frameProgram = $program
    if ($AotRestartCheck) {
        Copy-Item "$PSScriptRoot/package-aot.cs" "$project/PackageAot.cs"
        $entry = @'
if (args.Contains("--aot-write")) return PackageAot.Run(false);
if (args.Contains("--aot-read")) return PackageAot.Run(true);
var settings = new Settings();
'@
        $frameProgram = $program.Replace('var settings = new Settings();', $entry)
        if ($frameProgram -eq $program) { throw 'Cannot install AOT restart probe.' }
    }
    Set-Content "$project/Program.cs" -Encoding utf8 ($frameProgram.Replace('menu.Run();',
        'if (args.Contains("--check-frame")) return PackageFrame.Run(menu); menu.Run();'))
    $modes = if ($PublicFeed) { 'framework' } else { 'framework', 'selfcontained', 'single', 'aot' }
    foreach ($mode in $modes) {
        [string[]]$options = switch ($mode) {
            'framework' { '--no-self-contained' }
            'selfcontained' { '--self-contained' }
            'single' { '--self-contained','-p:PublishSingleFile=true' }
            'aot' { '--self-contained','-p:PublishAot=true' }
        }
        Invoke-CheckedDotnet publish $project -c Release -r win-x64 -o "$work/$mode" @options @sources '-m:1'
        $expected = @('FirstMenu.exe','cimgui.dll','Fonts/Inter-Regular.ttf','Fonts/Inter-Medium.ttf','Fonts/Inter-SemiBold.ttf')
        if ($mode -eq 'framework') { $expected += 'FirstMenu.dll','FirstMenu.deps.json','FirstMenu.runtimeconfig.json','Laniakea.dll' }
        foreach ($file in $expected) {
            if (!(Test-Path -LiteralPath "$work/$mode/$file")) { throw "$mode missing $file" }
        }
        Test-PublishedExecutable "$work/$mode" '--check-frame' "$mode frame"
        if ($AotRestartCheck -and $mode -eq 'aot') {
            Test-PublishedExecutable "$work/$mode" '--aot-write' 'Native AOT save'
            if (!(Test-Path -LiteralPath "$work/$mode/aot-restart.json" -PathType Leaf)) {
                throw 'Native AOT did not create its isolated settings file.'
            }
            Test-PublishedExecutable "$work/$mode" '--aot-read' 'Native AOT restart'
        }
    }

    if ($DesktopExitCheck) {
        # Opt-in: use the actual desktop overlay and the template's normal Run/exit return.
        $options = @'
    DataDirectory = AppContext.BaseDirectory,
    SettingsFile = "exit-settings.json",
    LogFile = "exit-app.log",
    ErrorDialog = ErrorDialog.Never,
'@
        $beforeRun = @'
if (args.Contains("--check-standalone-exit"))
{
    menu.Frame += () =>
    {
        menu.Set(s => s.Enabled = false);
        menu.Stop();
    };
}
menu.Run();
'@
        $desktop = $program.Replace('    AutoSave = true,', "    AutoSave = true," + [Environment]::NewLine + $options)
        if ($desktop -eq $program) { throw 'Cannot set isolated options for the standalone check.' }
        Set-Content "$project/Program.cs" -Encoding utf8 ($desktop.Replace('menu.Run();', $beforeRun))
        $standalone = "$work/standalone-exit"
        Invoke-CheckedDotnet publish $project -c Release -r win-x64 --no-self-contained -o $standalone @sources '-m:1'
        $settings = Join-Path $standalone 'exit-settings.json'
        $log = Join-Path $standalone 'exit-app.log'
        $original = '{"version":1,"settings":{"Enabled":true}}'

        [IO.File]::WriteAllText($settings, $original)
        Test-PublishedExecutable $standalone '--check-standalone-exit' 'Standalone normal exit'
        $saved = Get-Content -LiteralPath $settings -Raw | ConvertFrom-Json
        if ($null -eq $saved.settings.Enabled -or $saved.settings.Enabled) { throw 'Normal exit did not save Enabled=false.' }

        # A newer schema deliberately disables writes. Keep the successful
        # exit contract but require a diagnostic even on the first frame.
        $newer = '{"version":99,"settings":{"Enabled":true}}'
        [IO.File]::WriteAllText($settings, $newer)
        Test-PublishedExecutable $standalone '--check-standalone-exit' 'Standalone newer settings exit'
        if ([IO.File]::ReadAllText($settings) -cne $newer) { throw 'Newer settings were replaced.' }
        if (!(Select-String -Quiet -SimpleMatch 'version 99' -LiteralPath $log)) {
            throw 'The read-only load problem was not recorded before exit.'
        }

        [IO.File]::WriteAllText($settings, $original)
        $locked = [IO.File]::Open($settings, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read)
        try {
            Test-PublishedExecutable $standalone '--check-standalone-exit' 'Standalone failed-save exit' 1
        } finally { $locked.Dispose() }
        if ([IO.File]::ReadAllText($settings) -cne $original) { throw 'Failed save modified the original settings file.' }
        if (!(Select-String -Quiet -SimpleMatch "Couldn't save" -LiteralPath $log)) {
            throw 'The final save failure was not recorded before the standalone process exited.'
        }
    }

    # Verify the documented plugin output without depending on BepInEx's feed or a game install.
    $guide = Get-Content "$root/docs-site/docs/getting-started/bepinex.mdx" -Raw -Encoding utf8
    $pluginProject = [regex]::Match($guide, '(?s)\x60{3}xml title="MyGamePlugin/MyGamePlugin\.csproj"\s*(.*?)\x60{3}')
    if (!$pluginProject.Success) { throw 'BepInEx tutorial project missing.' }
    [xml]$plugin = $pluginProject.Groups[1].Value
    foreach ($reference in $plugin.SelectNodes('/Project/ItemGroup/PackageReference')) {
        if ($reference.Include -eq 'Laniakea.Bridge') { $reference.SetAttribute('Version', "[$version]") }
        else { [void]$reference.ParentNode.RemoveChild($reference) }
    }
    $pluginDir = New-Item -ItemType Directory -Path (Join-Path $work 'TutorialPlugin')
    $pluginPath = Join-Path $pluginDir.FullName 'TutorialPlugin.csproj'
    $plugin.Save($pluginPath)
    'public sealed class TutorialPlugin { public void Attach() => _ = typeof(Laniakea.Bridge.LaniakeaLink); }' |
        Set-Content -LiteralPath (Join-Path $pluginDir.FullName 'TutorialPlugin.cs') -Encoding utf8
    Invoke-CheckedDotnet build $pluginPath -c Release @sources '-m:1'
    Confirm-RestoredPackage 'Laniakea.Bridge'
    if (!(Test-Path -LiteralPath (Join-Path $pluginDir.FullName 'bin/Release/netstandard2.0/Laniakea.Bridge.dll') -PathType Leaf)) {
        throw 'BepInEx tutorial build did not stage Laniakea.Bridge.dll for plugins.'
    }

    # Each endpoint is its own executable with its own package reference.
    $game = (New-Item -ItemType Directory -Path (Join-Path $work 'GameProject')).FullName
    Copy-Item "$PSScriptRoot/package-game.cs" "$game/Program.cs"
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup><PackageReference Include="Laniakea.Bridge" Version="[$version]" /></ItemGroup>
</Project>
"@ | Set-Content -LiteralPath "$game/PackageGame.csproj" -Encoding utf8
    Invoke-CheckedDotnet publish "$game/PackageGame.csproj" -c Release -r win-x64 --no-self-contained -o "$work/game" @sources '-m:1'
    Copy-Item "$PSScriptRoot/package-pair.cs" "$project/PackagePair.cs"
    Set-Content "$project/Program.cs" -Encoding utf8 ($program.Replace('menu.Run();',
        'if (args.Contains("--check-pair")) return PackagePair.Run(menu, () => settings.Enabled); menu.Run();'))
    Invoke-CheckedDotnet publish $project -c Release -r win-x64 --no-self-contained -o "$work/pair" @sources '-m:1'
    foreach ($file in "$work/pair/Laniakea.dll", "$work/game/Laniakea.Bridge.dll", "$work/game/PackageGame.exe") {
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Paired publish is missing $file." }
    }
    Test-PublishedExecutable "$work/pair" '--check-pair' 'Packaged two-process Bridge handshake and setting round trip'

    if ($AotRestartCheck) {
        $pairEntry = @'
if (args.Contains("--aot-pair"))
{
    using var nativeMenu = PackageAot.CreateBridgeMenu();
    return PackagePair.Run(nativeMenu, () => nativeMenu.Settings.Enabled, checkCollections: true);
}
var settings = new Settings();
'@
        $nativePair = $program.Replace('var settings = new Settings();', $pairEntry)
        if ($nativePair -eq $program) { throw 'Cannot install Native AOT bridge probe.' }
        Set-Content "$project/Program.cs" -Encoding utf8 $nativePair
        Invoke-CheckedDotnet publish $project -c Release -r win-x64 --self-contained '-p:PublishAot=true' -o "$work/aot-pair" @sources '-m:1'
        Test-PublishedExecutable "$work/aot-pair" '--aot-pair' 'Native AOT two-process bridge collection and privacy check'
    }

    $readme = Get-Content "$root/README.md" -Raw -Encoding utf8
    $quick = [regex]::Match($readme, '(?s)## Quick start.*?\x60{3}csharp(.*?)\x60{3}')
    if (!$quick.Success) { throw 'README quick start missing' }
    Set-Content "$project/Program.cs" -Encoding utf8 $quick.Groups[1].Value
    Invoke-CheckedDotnet build $project -c Release @sources '-m:1'
    $manual = Get-Content "$root/docs-site/docs/getting-started/first-menu.mdx" -Raw -Encoding utf8
    $example = [regex]::Match($manual, '(?s)`{3}csharp title="Settings\.cs"(.*?)`{3}')
    if (!$example.Success) { throw 'First-menu Settings.cs example missing' }
    $settingsFile = Join-Path $project 'Settings.cs'
    if (!(Test-Path -LiteralPath $settingsFile -PathType Leaf)) { throw 'Generated Settings.cs missing' }
    $starterSettings = Get-Content -LiteralPath $settingsFile -Raw -Encoding utf8
    $classEnd = $starterSettings.LastIndexOf('}')
    if ($classEnd -lt 0) { throw 'Generated Settings class does not close.' }
    $before = $starterSettings.Substring(0, $classEnd)
    $after = $starterSettings.Substring($classEnd)
    Set-Content -LiteralPath $settingsFile -Encoding utf8 ($before + $example.Groups[1].Value + $after)
    Set-Content (Join-Path $project 'Program.cs') -Encoding utf8 $program
    Invoke-CheckedDotnet build $project -c Release @sources '-m:1'
    Set-Content -LiteralPath $settingsFile -Encoding utf8 $starterSettings

    # Old stable packages keep their immutable README. Compile the exact README of new candidates.
    if (!$PublicFeed) {
        $archive = [IO.Compression.ZipFile]::OpenRead((Join-Path $feed "Laniakea.$version.nupkg"))
        try {
            $entry = $archive.GetEntry('README.md')
            if (!$entry) { throw 'The packaged README is missing.' }
            $reader = [IO.StreamReader]::new($entry.Open())
            try { $packageReadme = $reader.ReadToEnd() } finally { $reader.Dispose() }
        } finally { $archive.Dispose() }
        $example = [regex]::Match($packageReadme, '(?s)## A menu in one class.*?\x60{3}csharp(.*?)\x60{3}')
        if (!$example.Success) { throw 'The packaged README starter example is missing.' }
        Set-Content (Join-Path $project 'Program.cs') -Encoding utf8 $example.Groups[1].Value
        Invoke-CheckedDotnet build $project -c Release @sources '-m:1'
    }
} finally {
    $env:NUGET_PACKAGES = $previousCache
    Pop-Location
    Remove-ValidationWorkspace $work 'LaniakeaPackages-'
}
