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
build the framework and template from the same checkout and use those local
packages together. The preview-only APIs include live language, notification
corner and keyboard navigation setters.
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

## Without nuget.org

The GitHub release ZIP is a local feed for the three Laniakea packages, not a fully
offline installer. It includes `Laniakea`, `Laniakea.Bridge` and
`Laniakea.Templates` as `.nupkg` files in the `packages` folder. For an offline
build, pre-stage the SDK and the restore dependencies in a local feed or cache.

1. Unzip it and install the template from the file:

   ```bash
   dotnet new install path\to\packages\Laniakea.Templates.<version>.nupkg
   ```

2. Create the project as above, then add a `nuget.config` next to the
   `.csproj` that points at the `packages` folder:

   ```xml
   <configuration>
     <packageSources>
       <add key="laniakea-local" value="C:\path\to\packages" />
     </packageSources>
   </configuration>
   ```

   `value` is the folder that holds the `.nupkg` files, not a single file.
   Laniakea's own dependencies (ImGui.NET, Vortice, NVorbis, StbImageSharp)
   still come from nuget.org or your company's mirror.

## When restore fails

| Message | Cause |
|---|---|
| `NU1101: Unable to find package Laniakea` | nuget.org isn't a package source. Check with `dotnet nuget list source`; on a locked-down machine use the release zip. |
| `NU1103: Unable to find a stable package Laniakea` | The feed has only an older preview. Pin the version you use, or add a feed that has it. |
| `dotnet new install` finds no package | Same cause as `NU1101`. To pin a version: `dotnet new install Laniakea.Templates@<version>`. |

## Next

Write your first settings class: [First menu](./first-menu.mdx). When your mod
is ready to hand out, see [Shipping a mod](../features/shipping.mdx).
