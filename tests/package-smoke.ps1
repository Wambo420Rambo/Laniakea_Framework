# Validate files exactly as an external consumer receives them. No global template registration.
param([switch]$PublicFeed, [string]$PackageFeed)
if ($PublicFeed -and $PackageFeed) { throw 'Choose either the public feed or a local package feed.' }
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$work = [IO.Directory]::CreateTempSubdirectory("LaniakeaPackages-").FullName
$project = Join-Path $work 'FirstMenu'
$feed = Join-Path $work 'feed'
$hive = Join-Path $work 'hive'
function Invoke-CheckedDotnet {
    & dotnet @args
    if ($LASTEXITCODE) { throw "dotnet $args failed ($LASTEXITCODE)" }
}
$source = 'https://api.nuget.org/v3/index.json'
if ($PublicFeed) {
    $version = (Get-Content "$root/docs-site/stable-version.txt" -Raw).Trim()
    foreach ($id in 'laniakea','laniakea.bridge','laniakea.templates') {
        $versions = (Invoke-RestMethod "https://api.nuget.org/v3-flatcontainer/$id/index.json").versions
        if ($version -notin $versions) { throw "$id $version has not been published" }
    }
    $template = "Laniakea.Templates@$version"
} else {
    $version = ([xml](Get-Content "$root/Directory.Build.props" -Raw)).SelectSingleNode('/Project/PropertyGroup/LaniakeaVersion').InnerText
    if ($PackageFeed) {
        $feed = (Resolve-Path -LiteralPath $PackageFeed).Path
    } else {
        foreach ($packageProject in 'src/Laniakea', 'src/Laniakea.Bridge', 'templates/Laniakea.Templates') {
            Invoke-CheckedDotnet pack "$root/$packageProject" -c Release -o $feed '-m:1'
        }
    }
    foreach ($id in 'Laniakea', 'Laniakea.Bridge', 'Laniakea.Templates') {
        if (!(Test-Path -LiteralPath "$feed/$id.$version.nupkg" -PathType Leaf)) {
            throw "Local release feed is missing $id $version."
        }
    }
    $template = "$feed/Laniakea.Templates.$version.nupkg"
}
$env:NUGET_PACKAGES = Join-Path $work 'cache'
Invoke-CheckedDotnet new install $template --debug:custom-hive $hive
Invoke-CheckedDotnet new laniakea -n FirstMenu -o $project --debug:custom-hive $hive --no-update-check
$requested = ([xml](Get-Content "$project/FirstMenu.csproj" -Raw)).Project.ItemGroup.PackageReference.Version
if ($requested -ne $version) { throw "Template points to $requested instead of $version" }
$sources = @('--source', $source)
if (!$PublicFeed) {
    # Never silently swap a candidate package for the same version on nuget.org.
    $config = Join-Path $work 'NuGet.Config'
    $localPath = [Security.SecurityElement]::Escape($feed)
    @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="candidate" value="$localPath" />
    <add key="nuget.org" value="$source" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="candidate"><package pattern="Laniakea*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
"@ | Set-Content -LiteralPath $config -Encoding utf8
    $sources = @("-p:RestoreConfigFile=$config")
}

function Test-PublishedExecutable($folder, $argument, $check) {
    $runner = Start-Process -FilePath "$folder/FirstMenu.exe" -ArgumentList $argument `
        -WorkingDirectory $folder -WindowStyle Hidden -PassThru
    try {
        if (!$runner.WaitForExit(30000)) {
            $runner.Kill()
            throw "$check timed out after 30 seconds."
        }
        if ($runner.ExitCode -ne 0) {
            if (Test-Path "$folder/frame-error.txt") { Get-Content "$folder/frame-error.txt" }
            throw "$check failed with code $($runner.ExitCode)."
        }
        Write-Host "$check passed."
    } finally { $runner.Dispose() }
}
Invoke-CheckedDotnet build $project -c Release @sources '-m:1'
if (!$PublicFeed) {
    $localized = Join-Path $work 'Localized'
    Invoke-CheckedDotnet new laniakea -n Localized -o $localized --languageSwitch --debug:custom-hive $hive --no-update-check
    if (!(Select-String -Quiet -SimpleMatch 'menu.Translate' -Path "$localized/Program.cs")) { throw "Language selector missing" }
    Invoke-CheckedDotnet build $localized -c Release @sources '-m:1'
    $program = Get-Content "$project/Program.cs" -Raw
    if (!$program.Contains('menu.Run();')) { throw 'Template entry point changed' }
    Copy-Item "$PSScriptRoot/package-frame.cs" "$project/PackageFrame.cs"
    Set-Content "$project/Program.cs" ($program.Replace('menu.Run();',
        'if (args.Contains("--check-frame")) return PackageFrame.Run(menu); menu.Run(); return 0;'))
    foreach ($mode in 'framework','selfcontained','single','aot') {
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
    }

    # Build the package-based tutorial project far enough to verify plugin staging.
    # Keep its documented SDK properties; omit only the packages needed to compile
    # Unity code, so this check does not depend on BepInEx's feed or a game install.
    $guide = Get-Content "$root/docs-site/docs/getting-started/bepinex.mdx" -Raw
    $pluginProject = [regex]::Match($guide, '(?s)```xml title="MyGamePlugin/MyGamePlugin\.csproj"\s*(.*?)```')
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
        Set-Content -LiteralPath (Join-Path $pluginDir.FullName 'TutorialPlugin.cs')
    Invoke-CheckedDotnet build $pluginPath -c Release @sources '-m:1'
    if (!(Test-Path -LiteralPath (Join-Path $pluginDir.FullName 'bin/Release/netstandard2.0/Laniakea.Bridge.dll') -PathType Leaf)) {
        throw 'BepInEx tutorial build did not stage Laniakea.Bridge.dll for copying to plugins.'
    }

    # Actual separately packed and restored binaries, joined using the public APIs.
    # This proves the artifacts talk to each other; it does not simulate BepInEx loading.
    $csproj = "$project/FirstMenu.csproj"
    [xml]$xml = Get-Content -LiteralPath $csproj -Raw
    $bridge = $xml.CreateElement('PackageReference')
    $bridge.SetAttribute('Include', 'Laniakea.Bridge')
    $bridge.SetAttribute('Version', "[$version]")
    $group = $xml.SelectSingleNode('/Project/ItemGroup[PackageReference]')
    [void]$group.AppendChild($bridge)
    $xml.Save($csproj)
    Copy-Item "$PSScriptRoot/package-pair.cs" "$project/PackagePair.cs"
    Set-Content "$project/Program.cs" ($program.Replace('menu.Run();',
        'if (args.Contains("--check-pair")) return PackagePair.Run(menu, () => settings.Enabled); menu.Run(); return 0;'))
    Invoke-CheckedDotnet publish $project -c Release -r win-x64 --no-self-contained -o "$work/pair" @sources '-m:1'
    foreach ($file in 'Laniakea.dll', 'Laniakea.Bridge.dll') {
        if (!(Test-Path -LiteralPath "$work/pair/$file" -PathType Leaf)) { throw "Paired publish is missing $file." }
    }
    Test-PublishedExecutable "$work/pair" '--check-pair' 'Packaged Bridge handshake and setting round trip'
}
$readme = Get-Content "$root/README.md" -Raw
$quick = [regex]::Match($readme, '(?s)## Quick start.*?```csharp(.*?)```')
if (!$quick.Success) { throw 'README quick start missing' }
Set-Content "$project/Program.cs" $quick.Groups[1].Value
Invoke-CheckedDotnet build $project -c Release @sources '-m:1'
$manual = Get-Content "$root/docs-site/docs/getting-started/first-menu.mdx" -Raw
$example = [regex]::Match($manual, '(?s)```csharp title="Program\.cs"(.*?)```')
if (!$example.Success) { throw 'First-menu Program.cs example missing' }
# Follow the documented one-file tutorial in the generated temporary project.
$settingsFile = Join-Path $project 'Settings.cs'
if (!(Test-Path -LiteralPath $settingsFile -PathType Leaf)) { throw 'Generated Settings.cs missing' }
Remove-Item -LiteralPath $settingsFile
Set-Content (Join-Path $project 'Program.cs') $example.Groups[1].Value
Invoke-CheckedDotnet build $project -c Release @sources '-m:1'
