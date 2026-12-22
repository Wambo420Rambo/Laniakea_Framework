---
title: Installation
description: Install Laniakea UI from nuget.org, create a project with dotnet new laniakea, and build it.
---

# Installation

## What you need

- **.NET 10 SDK** to build. The repository's `global.json` pins `10.0.404` and
  rolls forward to the latest patch in that band. ([download](https://dotnet.microsoft.com/download/dotnet/10.0))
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
The install commands pin the published stable release, **1.7.0**. Use the same
version on the menu and the game side.
:::

## 1. Install the template

```bash
dotnet new install Laniakea.Templates@1.7.0
```

This adds the `laniakea` template. Check it with `dotnet new laniakea --help`.

## 2. Create a project

```bash
dotnet new laniakea -n MyMod
cd MyMod
```

You get a working overlay menu, a settings class, and a HUD panel. The project
name becomes the namespace; open `Program.cs` to change the title of your menu.

The template includes **Settings → Input → Keyboard navigation**. It starts
off; search, text entry, key capture and gamepad controls work either way.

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
dotnet add package Laniakea --version 1.7.0
```

For the game side of a [bridge](../bridge/overview.mdx), in your mod or plugin
project (any target that runs `netstandard2.0`):

```bash
dotnet add package Laniakea.Bridge --version 1.7.0
```

## Updating

Choose one released version and update every Laniakea package to it. In
particular, rebuild and ship the menu and plugin together. Installing a newer
template affects new projects only; it does not update package references in
projects you already created. See the [releases](https://github.com/Wambo420Rambo/Laniakea_Framework/releases)
for the available versions and changelogs.

## When restore fails

| Message | Cause |
|---|---|
| `NU1101: Unable to find package Laniakea` | None of the enabled sources offered the package. Check `dotnet nuget list source`, package source mapping, and the package ID. |
| `NU1103: Unable to find a stable package Laniakea` | The enabled sources have no stable version that satisfies the request. Add a source that has one, or explicitly pin the prerelease you intend to use. |
| `dotnet new install` finds no package | Check the package ID, version and sources. |

## Next

Write your first settings class: [First menu](./first-menu.mdx). When your mod
is ready to hand out, see [Shipping a mod](../features/shipping.mdx).
