# Compile selected copyable snippets straight from their published source.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$work = [IO.Directory]::CreateTempSubdirectory('LaniakeaDocsSnippets-').FullName

function Read-CSharpBlock($path, $includes) {
    $text = Get-Content -LiteralPath (Join-Path $root $path) -Raw
    foreach ($block in [regex]::Matches($text, '(?m)^```csharp[^\r\n]*\r?\n([\s\S]*?)^```[ \t]*\r?$')) {
        if ($block.Groups[1].Value.Contains($includes)) { return $block.Groups[1].Value }
    }
    throw "No C# snippet contains '$includes' in $path."
}

function Test-Snippet($name, $project, $code, $target, $outputType = 'Library') {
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
    & dotnet build $csproj --configuration Release --nologo
    if ($LASTEXITCODE -ne 0) { throw "Documentation snippet '$name' failed ($LASTEXITCODE)." }
}

try {
    $ui = 'src/Laniakea/Laniakea.csproj'
    $first = Read-CSharpBlock 'docs-site/docs/getting-started/first-menu.mdx' 'return LaniakeaMenu.Run'
    Test-Snippet 'FirstMenu' $ui $first 'net10.0-windows' 'Exe'
    $stepper = Read-CSharpBlock 'docs-site/docs/custom-components/overview.mdx' 'public sealed class BoundedStepperAttribute'
    Test-Snippet 'BoundedStepper' $ui ($stepper + @"

public sealed class Settings
{
    [BoundedStepper(12)] public int Steps;
}
"@) 'net10.0-windows'

    $sharedExamples = Get-Content -LiteralPath (Join-Path $root 'docs-site/src/components/BridgeExamples.js') -Raw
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
} finally {
    $target = [IO.Path]::GetFullPath($work)
    $temp = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath([IO.Path]::GetTempPath()))
    if ([IO.Path]::GetDirectoryName($target) -eq $temp -and
        [IO.Path]::GetFileName($target).StartsWith('LaniakeaDocsSnippets-')) {
        Remove-Item -LiteralPath $target -Recurse -Force
    }
}
