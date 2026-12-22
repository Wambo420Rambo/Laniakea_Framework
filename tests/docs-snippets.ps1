# Compile selected copyable snippets straight from their published source.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. "$PSScriptRoot/validation-workspace.ps1"
$work = New-ValidationWorkspace 'LaniakeaDocsSnippets-'

function Read-CSharpBlock($path, $includes) {
    $text = Get-Content -LiteralPath (Join-Path $root $path) -Raw -Encoding utf8
    foreach ($block in [regex]::Matches($text, '(?m)^```csharp[^\r\n]*\r?\n([\s\S]*?)^```[ \t]*\r?$')) {
        if ($block.Groups[1].Value.Contains($includes)) { return $block.Groups[1].Value }
    }
    throw "No C# snippet contains '$includes' in $path."
}

function Build-Snippet($name, $project, $configuration = 'Release') {
    & dotnet build $project --configuration $configuration --nologo
    if ($LASTEXITCODE -ne 0) { throw "Documentation snippet '$name' failed ($LASTEXITCODE)." }
}

function Test-Snippet($name, $project, $code, $target, $outputType = 'Library', $files = @{}, $configuration = 'Release') {
    $directory = New-Item -ItemType Directory -Path (Join-Path $work $name)
    $reference = [Security.SecurityElement]::Escape((Join-Path $root $project))
    $csproj = Join-Path $directory.FullName "$name.csproj"
    Set-Content -LiteralPath $csproj -Encoding utf8 -Value @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>$target</TargetFramework>
    <OutputType>$outputType</OutputType>
    <LangVersion>latest</LangVersion><Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup><ProjectReference Include="$reference" /></ItemGroup>
</Project>
"@
    Set-Content -LiteralPath (Join-Path $directory.FullName 'Snippet.cs') -Encoding utf8 -Value $code
    foreach ($file in $files.Keys) {
        Set-Content -LiteralPath (Join-Path $directory.FullName $file) -Encoding utf8 -Value $files[$file]
    }
    Build-Snippet $name $csproj $configuration
}

function Test-MonoPlugin($name, $code, $monoProject) {
    $directory = New-Item -ItemType Directory -Path (Join-Path $work $name)
    $csproj = Join-Path $directory.FullName "$name.csproj"
    $project = [xml]$monoProject
    $package = $project.SelectSingleNode('/Project/ItemGroup/PackageReference[@Include="Laniakea.Bridge"]')
    if (!$package) { throw 'BepInEx tutorial does not reference Laniakea.Bridge.' }
    # Keep the exact loader/Unity references and compiler settings from the docs.
    # Resolve Bridge from this checkout so a stable package cannot hide an API regression.
    $reference = $project.CreateElement('ProjectReference')
    $reference.SetAttribute('Include', (Join-Path $root 'src/Laniakea.Bridge/Laniakea.Bridge.csproj'))
    [void]$package.ParentNode.ReplaceChild($reference, $package)
    $warnings = $project.CreateElement('TreatWarningsAsErrors')
    $warnings.InnerText = 'true'
    [void]$project.SelectSingleNode('/Project/PropertyGroup').AppendChild($warnings)
    $project.Save($csproj)
    Copy-Item -LiteralPath (Join-Path $root 'samples/Laniakea.BepInEx.Sample/nuget.config') -Destination $directory.FullName
    Set-Content -LiteralPath (Join-Path $directory.FullName 'Plugin.cs') -Encoding utf8 -Value $code
    Build-Snippet $name $csproj
}

try {
    $ui = 'src/Laniakea/Laniakea.csproj'
    $first = Read-CSharpBlock 'docs-site/docs/getting-started/first-menu.mdx' 'public float WarmupSeconds'
    Test-Snippet 'FirstMenu' $ui "using Laniakea; public sealed class Settings { $first }" 'net10.0-windows'
    $controls = 'docs-site/docs/custom-components/overview.mdx'
    $regularStepper = Read-CSharpBlock $controls 'public sealed class StepperAttribute'
    $stepperField = Read-CSharpBlock $controls '[Stepper(Label = "Burst")] public int Burst'
    Test-Snippet 'Stepper' $ui $regularStepper 'net10.0-windows' -files @{
        'Settings.cs' = "public sealed class Settings { $stepperField }"
    }
    $stepper = Read-CSharpBlock $controls 'public sealed class BoundedStepperAttribute'
    Test-Snippet 'BoundedStepper' $ui ($stepper + @"

public sealed class Settings
{
    [BoundedStepper(12)] public int Steps;
}
"@) 'net10.0-windows'

    $picture = 'docs-site/docs/components/picture.mdx'
    Test-Snippet 'PictureMenu' $ui (Read-CSharpBlock $picture 'draw.Picture(file') 'net10.0-windows' 'Exe' @{
        'Settings.cs' = Read-CSharpBlock $picture 'public sealed class Settings'
    }

    $overview = 'docs-site/docs/bridge/overview.mdx'
    $tutorial = 'docs-site/docs/getting-started/bepinex.mdx'
    foreach ($guide in @(@{ Name = 'BridgeOverview'; Path = $overview }, @{ Name = 'MonoTutorial'; Path = $tutorial })) {
        Test-Snippet ($guide.Name + 'Menu') $ui (Read-CSharpBlock $guide.Path 'menu.OpenBridge("MyGame")') 'net10.0-windows' 'Exe' @{
            'Settings.cs' = Read-CSharpBlock $guide.Path 'public sealed class Settings'
        }
    }
    $guideText = Get-Content -LiteralPath (Join-Path $root $tutorial) -Raw -Encoding utf8
    $mono = [regex]::Match($guideText, '(?m)^```xml title="MyGamePlugin/MyGamePlugin\.csproj"\r?\n([\s\S]*?)^```[ \t]*\r?$')
    if (!$mono.Success) { throw 'Mono tutorial project block not found.' }
    Test-MonoPlugin 'BridgeOverviewPlugin' (Read-CSharpBlock $overview 'public sealed class Plugin : BaseUnityPlugin') $mono.Groups[1].Value
    $tutorialPlugin = (Read-CSharpBlock $tutorial 'public sealed class Plugin : BaseUnityPlugin').TrimEnd()
    Test-MonoPlugin 'MonoTutorialPlugin' $tutorialPlugin $mono.Groups[1].Value
    $mouse = Read-CSharpBlock $tutorial 'private void WireMouse()'
    Test-MonoPlugin 'MonoTutorialMouse' ($tutorialPlugin.Substring(0, $tutorialPlugin.Length - 1) + "`n$mouse`n}") $mono.Groups[1].Value

    $immortality = Read-CSharpBlock 'docs-site/docs/bridge/laniakea-link.mdx' 'void ApplyImmortality()'
    Test-MonoPlugin 'BridgeLinkImmortality' @"
using BepInEx;
using Laniakea.Bridge;
[BepInPlugin("docs.immortality", "Bridge immortality", "0.1.0")]
public sealed class ImmortalityPlugin : BaseUnityPlugin
{
    private void Subscribe(LaniakeaLink link)
    {
$immortality
    }
}
"@ $mono.Groups[1].Value

    $debug = Read-CSharpBlock 'docs-site/docs/bridge/laniakea-bridge.mdx' 'menu.Log.Written'
    Test-Snippet 'BridgeDebug' $ui @"
using System;
using Laniakea;
using var menu = LaniakeaMenu.Create(new Settings());
$debug
public sealed class Settings { [Toggle] public bool Enabled = false; }
"@ 'net10.0-windows' 'Exe' -configuration 'Debug'

    $sharedExamples = Get-Content -LiteralPath (Join-Path $root 'docs-site/src/components/BridgeExamples.js') -Raw -Encoding utf8
    $examples = [regex]::Match($sharedExamples, '(?m)^const examples = (\[[\s\S]*?\r?\n\]);')
    if (!$examples.Success) { throw 'Cannot find the shared Bridge C# examples.' }
    $examples = ConvertFrom-Json $examples.Groups[1].Value
    if ($examples.Count -ne 2) { throw 'Expected a menu and a plugin snippet.' }
    Test-Snippet 'BridgeMenu' $ui $examples[0].code 'net10.0-windows' 'Exe'
    # Host stub supplies only the logger; all Bridge API calls compile against the real game-side project.
    $plugin = @"
using Laniakea;
using Laniakea.Bridge;
public sealed class Plugin
{
    private static class Logger
    {
        public static void LogInfo(string message) { }
    }
$($examples[1].code)
}
"@
    Test-Snippet 'BridgePlugin' 'src/Laniakea.Bridge/Laniakea.Bridge.csproj' $plugin 'netstandard2.0'

    # The Showcase shows one settings class page by page; Theme and Configs show Program.cs options.
    $showcase = (Get-Content -LiteralPath (Join-Path $root 'docs-site/src/components/showcaseCode.js') -Raw -Encoding utf8).Replace("`r`n", "`n")
    $pages = [ordered]@{}
    foreach ($page in [regex]::Matches($showcase, "(?m)^  '?([^:'\n]+)'?: r``([\s\S]*?)``,$")) {
        $pages[$page.Groups[1].Value] = $page.Groups[2].Value
    }
    if ($pages.Count -ne 11) { throw "Expected 11 Showcase pages, found $($pages.Count)." }
    $programPages = 'Panels & HUD', 'Theme', 'Configs'
    $configs = $pages['Configs'] -split '(?m)^// In Settings\.cs.*$'
    if ($configs.Count -ne 2) { throw "The Showcase Configs page has no 'In Settings.cs' part." }
    $members = @($pages.Keys | Where-Object { $_ -notin $programPages } | ForEach-Object { $pages[$_] }) + $configs[1]
    $settings = "using System; using System.Collections.Generic; using System.Numerics; using Laniakea;`npublic sealed class Settings`n{`n$($members -join "`n`n")`n}"
    $program = "using System; using System.Numerics; using Laniakea;`n{`n$($pages['Theme'])`n}`n{`n$($configs[0])`n}`n$($pages['Panels & HUD'])"
    Test-Snippet 'Showcase' $ui $program 'net10.0-windows' 'Exe' @{ 'Settings.cs' = $settings }

    $nested = Read-CSharpBlock 'docs-site/docs/components/nested.mdx' 'public sealed class AimSettings'
    Test-Snippet 'Nested' $ui "using Laniakea;`n$nested" 'net10.0-windows'
} finally {
    Remove-ValidationWorkspace $work 'LaniakeaDocsSnippets-'
}
