---
title: Installation
description: Install Laniakea UI from nuget.org, create a project with dotnet new laniakea, and build it. The GitHub release zip is the offline alternative.
---

# Installation

Laniakea UI is on [nuget.org](https://www.nuget.org/packages/Laniakea). You
need no download, no `nuget.config` and no local package source. Three
commands — install the template, create a project, run it — are explained in
the steps below.

## What you need

- **.NET 10 SDK** to build. ([download](https://dotnet.microsoft.com/download/dotnet/10.0))
- **.NET 10 Runtime** to run a framework-dependent build, or publish
  self-contained (see [Shipping a mod](../features/shipping.mdx)).
- **Windows 10/11, 64-bit.** Laniakea UI draws with Direct3D 11.

## The packages

| Package | What | For |
|---|---|---|
| [`Laniakea`](https://www.nuget.org/packages/Laniakea) | The menu toolkit (`net10.0-windows`) | The menu app |
| [`Laniakea.Bridge`](https://www.nuget.org/packages/Laniakea.Bridge) | The game side of the bridge (`netstandard2.0`, no dependencies) | A mod or plugin inside the game, optional |
| [`Laniakea.Templates`](https://www.nuget.org/packages/Laniakea.Templates) | The `dotnet new laniakea` template | Starting a new project |

All three always have the same version.

:::note Version
`Laniakea`, `Laniakea.Bridge` and `Laniakea.Templates` are released together.
The verified NuGet version is **1.3.0**. Use matching versions on both sides.
This checkout also documents preview features. The live language and
notification-corner setters require a build from 1.3.1 or later.
:::

## 1. Install the template

```bash
dotnet new install Laniakea.Templates
```

This adds the `laniakea` template. Check it with `dotnet new laniakea --help`.

## 2. Create a project

```bash
dotnet new laniakea -n MyMod
cd MyMod
```

You get a working overlay menu: one settings class, one page and one HUD panel.
The project name becomes the namespace; open `Program.cs` and change
`Title = "Overlay"` to your menu's name.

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
dotnet add package Laniakea
```

For the game side of a [bridge](../bridge/overview.mdx), in your mod or plugin
project (any target that runs `netstandard2.0`):

```bash
dotnet add package Laniakea.Bridge
```

## Updating

Raise the version of every Laniakea package together, so the menu and the
bridge speak the same version:

```bash
dotnet add package Laniakea
dotnet add package Laniakea.Bridge      # in the plugin project
dotnet new update                                    # the template, for new projects
```

`dotnet add package` without a version takes the newest one. What changed is
in the changelog of each release.

## Without nuget.org

On a machine that can't reach nuget.org, use the GitHub release instead. Each
release has a zip, `Laniakea-<version>.zip`, with a `packages` folder holding
`Laniakea`, `Laniakea.Bridge` and `Laniakea.Templates` as `.nupkg` files.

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
