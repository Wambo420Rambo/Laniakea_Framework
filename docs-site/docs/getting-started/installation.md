---
title: Installation
description: Install Laniakea UI from nuget.org, create a project with dotnet new laniakea, and build it. The GitHub release zip supplies a local feed for the three Laniakea packages.
---

# Installation

## What you need

- **.NET 10 SDK** to build. ([download](https://dotnet.microsoft.com/download/dotnet/10.0))
- **.NET 10 Runtime** to run a framework-dependent build, or publish
  self-contained (see [Shipping a mod](../features/shipping.mdx)).
- **Windows x64 with Direct3D 11.** Use a Windows release that
  [.NET 10 supports](https://learn.microsoft.com/dotnet/core/install/windows#supported-versions).
  Windows 11 is the baseline; supported Windows 10 editions are limited to
  the LTSC/Enterprise releases listed by Microsoft.

## The packages

| Package | What | For |
|---|---|---|
| [`Laniakea`](https://www.nuget.org/packages/Laniakea) | The menu toolkit (`net10.0-windows`) | The menu app |
| [`Laniakea.Bridge`](https://www.nuget.org/packages/Laniakea.Bridge) | The game side of the bridge (`netstandard2.0`, no dependencies) | A mod or plugin inside the game, optional |
| [`Laniakea.Templates`](https://www.nuget.org/packages/Laniakea.Templates) | The `dotnet new laniakea` template | Starting a new project |

:::note Version
`Laniakea`, `Laniakea.Bridge` and `Laniakea.Templates` are released together.
The walkthrough below pins the published stable release, **1.3.0**. Use matching
versions on both sides. The **1.3.1 preview** is a separate build from this
checkout; it is not the package installed by the stable commands. To try it,
follow [Try the preview](#try-the-preview-from-source). Preview-only APIs include
live language, notification corner and keyboard navigation setters.
:::

## 1. Install the template

```bash
dotnet new install Laniakea.Templates@1.3.0
```

This adds the `laniakea` template. Check it with `dotnet new laniakea --help`.

## 2. Create a project

```bash
dotnet new laniakea -n MyMod
cd MyMod
```

You get a working overlay menu, a settings class, and a HUD panel. The project
name becomes the namespace; open `Program.cs` to change the title of your menu.

With the **1.3.1 preview template**, use **Settings → Input → Keyboard navigation**
to turn general arrow-key and Tab navigation on or off while the menu is open.
It starts off and remembers your choice with the generated app's default
`AutoSave` configuration. Search, text entry, key capture and gamepad controls
still work when it is off. The switch is local to the menu; it is not sent to
the game through Bridge.

## 3. Build and run

```bash
dotnet run -c Release
```

The first build restores `Laniakea` from nuget.org. The menu opens on its own
overlay window; press **Insert** (the default
[`MenuKey`](../features/options.mdx)) to show and hide it.

## Add Laniakea UI to an existing project

The menu app must target `net10.0-windows`:

```bash
dotnet add package Laniakea --version 1.3.0
```

For the game side of a [bridge](../bridge/overview.mdx), in your mod or plugin
project (any target that runs `netstandard2.0`):

```bash
dotnet add package Laniakea.Bridge --version 1.3.0
```

## Updating

Choose one released version and update every Laniakea package to it. In
particular, rebuild and ship the menu and plugin together. Installing a newer
template affects new projects only; it does not update package references in
projects you already created. See the [releases](https://github.com/Wambo420Rambo/Laniakea_Framework/releases)
for the available versions and changelogs.

## Try the preview from source

In PowerShell at the repository root, use the SDK pinned by `global.json`. Pack
from one checkout into an empty feed so older local build outputs cannot mix in:

```powershell
$feed = Join-Path ([System.IO.Path]::GetTempPath()) "laniakea-$([guid]::NewGuid())"
foreach ($project in @('src/Laniakea', 'src/Laniakea.Bridge', 'templates/Laniakea.Templates')) {
    dotnet pack $project -c Release -o $feed
    if ($LASTEXITCODE -ne 0) { throw "Pack failed: $project" }
}
dotnet new install (Join-Path $feed 'Laniakea.Templates.1.3.1.nupkg')
if ($LASTEXITCODE -ne 0) { throw 'Preview template installation failed.' }
```

Outside the checkout, generate a fresh app with
`dotnet new laniakea -n MyPreview --LaniakeaVersion 1.3.1`. Add the
`nuget.config` shown below next to its project file, using the value of
`$feed` for the package folder. Keep nuget.org or your normal dependency
mirror enabled. If another enabled feed already offers 1.3.1, map the exact
`Laniakea` and `Laniakea.Bridge` package IDs to `laniakea-local` in your
NuGet configuration so the source is unambiguous. For this trial, set `$env:NUGET_PACKAGES = Join-Path $feed "cache"` in the same PowerShell window before the
first restore, so a previously cached 1.3.1 does not win. Run
`dotnet nuget list source` to confirm the local feed is enabled, then run
`dotnet run -c Release` from the generated project.
If you also build a plugin, restore `Laniakea.Bridge` 1.3.1 from the same feed.
Close the trial shell to discard its cache override. Run
`dotnet new install Laniakea.Templates@1.3.0` to return to the stable template.

## Without nuget.org

The GitHub release ZIP is a local feed for the three Laniakea packages, not a fully
offline installer. It includes `Laniakea`, `Laniakea.Bridge` and
`Laniakea.Templates` as `.nupkg` files in the `packages` folder. For an offline
build, pre-stage the SDK and the restore dependencies in a local feed or cache.

Unzip the release and open PowerShell in the extracted folder containing
`packages`. Install the template and pin the new project to the same version:

```powershell
$feed = (Resolve-Path -LiteralPath .\packages).Path
$packages = @(Get-ChildItem -LiteralPath $feed -Filter 'Laniakea.Templates.*.nupkg' -File)
if ($packages.Count -ne 1) { throw 'Expected one Laniakea template package in this release ZIP.' }
$template = $packages[0]
$version = $template.BaseName.Substring('Laniakea.Templates.'.Length)
dotnet new install $template.FullName
if ($LASTEXITCODE -ne 0) { throw 'Template installation failed.' }
dotnet new laniakea -n MyMod --LaniakeaVersion $version
if ($LASTEXITCODE -ne 0) { throw 'Project creation failed.' }
cd MyMod
```

Add this `nuget.config` next to the project file. Replace the example path with
the absolute folder printed by `$feed`. Keep your normal dependency source
enabled unless you have pre-staged the dependencies for an offline build.

```xml
<configuration>
  <packageSources>
    <add key="laniakea-local" value="C:\path\to\packages" />
  </packageSources>
</configuration>
```

Run `dotnet run -c Release`. If another feed also contains this exact version,
use [the source and cache precautions above](#try-the-preview-from-source).

## When restore fails

| Message | Cause |
|---|---|
| `NU1101: Unable to find package Laniakea` | None of the enabled sources offered the package. Check `dotnet nuget list source`, package source mapping, and the package ID. For a local build, check that the feed folder contains the package. |
| `NU1103: Unable to find a stable package Laniakea` | The enabled sources have no stable version that satisfies the request. Add a source that has one, or explicitly pin the prerelease you intend to use. |
| `dotnet new install` finds no package | Check the package ID, version and sources. To install a local template, pass the path to its `.nupkg`. |

## Next

Write your first settings class: [First menu](./first-menu.mdx). When your mod
is ready to hand out, see [Shipping a mod](../features/shipping.mdx).
