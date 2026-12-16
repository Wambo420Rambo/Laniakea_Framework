# Validate files exactly as an external consumer receives them. No global template registration.
param([switch]$PublicFeed)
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
    Invoke-CheckedDotnet pack "$root/src/Laniakea" -c Release -o $feed '-m:1'
    Invoke-CheckedDotnet pack "$root/templates/Laniakea.Templates" -c Release -o $feed '-m:1'
    $template = "$feed/Laniakea.Templates.$version.nupkg"
}
$env:NUGET_PACKAGES = Join-Path $work 'cache'
Invoke-CheckedDotnet new install $template --debug:custom-hive $hive
Invoke-CheckedDotnet new laniakea -n FirstMenu -o $project --debug:custom-hive $hive --no-update-check
$requested = ([xml](Get-Content "$project/FirstMenu.csproj" -Raw)).Project.ItemGroup.PackageReference.Version
if ($requested -ne $version) { throw "Template points to $requested instead of $version" }
$sources = @('--source', $source)
if (!$PublicFeed) { $sources += @('--source', $feed) }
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
        $runner = Start-Process -FilePath "$work/$mode/FirstMenu.exe" -ArgumentList '--check-frame' `
            -WorkingDirectory "$work/$mode" -WindowStyle Hidden -PassThru
        if (!$runner.WaitForExit(30000)) {
            $runner.Kill()
            throw "$mode failed to draw within 30 seconds."
        }
        if ($runner.ExitCode -ne 0) {
            if (Test-Path "$work/$mode/frame-error.txt") { Get-Content "$work/$mode/frame-error.txt" }
            throw "$mode frame failed with code $($runner.ExitCode)"
        }
        Write-Host "$mode frame passed."
    }
}
$readme = Get-Content "$root/README.md" -Raw
$quick = [regex]::Match($readme, '(?s)## Quick start.*?```csharp(.*?)```')
if (!$quick.Success) { throw 'README quick start missing' }
Set-Content "$project/Program.cs" $quick.Groups[1].Value
Invoke-CheckedDotnet build $project -c Release @sources '-m:1'
$manual = Get-Content "$root/docs-site/docs/getting-started/first-menu.mdx" -Raw
$examples = [regex]::Matches($manual, '(?s)```csharp title="(Settings.cs|Program.cs)"(.*?)```')
if ($examples.Count -ne 2) { throw 'First-menu example missing' }
foreach ($example in $examples) {
    Set-Content (Join-Path $project $example.Groups[1].Value) $example.Groups[2].Value
}
Invoke-CheckedDotnet build $project -c Release @sources '-m:1'
