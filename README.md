<!-- Laniakea UI -->
<div align="center">
  <img src="assets/icon.png" alt="Laniakea UI logo" width="104" />
  <h1>Laniakea UI</h1>
  <p><strong>Build the mod. Not the UI.</strong></p>
  <p>An attribute-driven C# UI framework for custom mod menus, settings interfaces and overlays in single-player Windows games.</p>
  <p>
    <a href="https://github.com/Wambo420Rambo/Laniakea_Framework/releases/tag/v1.7.0"><img alt="Release 1.7.0" src="https://img.shields.io/badge/release-1.7.0-5965D8?style=flat-square"/></a>
    <a href="https://www.nuget.org/packages/Laniakea/1.7.0"><img alt="NuGet Laniakea" src="https://img.shields.io/badge/NuGet-Laniakea-004880?style=flat-square&amp;logo=nuget"/></a>
    <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&amp;logo=dotnet"/></a>
    <img alt="Windows x64" src="https://img.shields.io/badge/platform-Windows%20x64-1677B6?style=flat-square"/>
    <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-3A936A?style=flat-square"/></a>
  </p>
  <p>
    <a href="https://wambo420rambo.github.io/Laniakea_Framework/getting-started/sample-astra"><strong>Try live preview</strong></a> &nbsp;·&nbsp;
    <a href="#quickstart"><strong>Quickstart</strong></a> &nbsp;·&nbsp;
    <a href="https://wambo420rambo.github.io/Laniakea_Framework/">Documentation</a> &nbsp;·&nbsp;
    <a href="#made-with-laniakea-ui">Made with Laniakea</a>
  </p>
</div>

[![Astra - a custom game mod menu with character overview, navigation and settings](docs-site/static/img/samples/customization-astra.png)](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/sample-astra)

<p align="center"><em>Astra interactive browser demo — a UI simulation, not a native overlay test.</em></p>

## Why Laniakea?

Laniakea turns a C# settings model into a working menu. Annotate fields with
attributes, then choose a generated layout or draw your own. The framework
handles common UI infrastructure so you can focus on the mod itself.

| Define | Customize | Connect |
|---|---|---|
| 20+ controls, pages, search, undo and saving | Themes, custom layouts, HUD panels, fonts and notifications | Optional two-way Bridge for data and commands between a separate menu and a game plugin |

**Best suited to:** developers building a richer single-player game mod menu
with custom navigation, persistent settings, presets or HUDs; especially those
who do not want to implement the UI infrastructure themselves.

**Project status:** 1.7.0 is the final planned release. No active maintenance,
support or future releases are planned; feedback is welcome through GitHub issues.

> [!WARNING]
> Use only with single-player games without anti-cheat. Laniakea does not
> bypass anti-cheat or integrity systems, and it does not read game memory,
> inject code or supply gameplay modifications. Your mod's game integration
> is your responsibility.

## Quickstart

Requires the .NET 10 SDK and Windows x64 (Windows 11 baseline).

```powershell
dotnet new install Laniakea.Templates@1.7.0
dotnet new laniakea -n MyMod
cd MyMod
dotnet run -c Release
```

The template opens a working overlay with sample settings and a HUD. Press
**Insert** to show or hide it. No game or mod loader is required for this step.

### Describe the UI in C#

For a minimal menu in a `net10.0-windows` project, install the main package:

```powershell
dotnet add package Laniakea --version 1.7.0
```

```csharp
using Laniakea;

return LaniakeaMenu.Run(new Settings(), new LaniakeaOptions
{
    Title = "Practice Timer",
    AutoSave = true,
});

public sealed class Settings
{
    [Page("Practice", Icon = Icon.User)]
    [Section("Timer")]
    [Toggle] public bool Enabled;
    [Slider(1, 60, Step = 1)] public float Duration = 15;
}
```

This creates a settings interface without hand-writing each widget.
The controls store values; they do not implement timer or game logic.

[First UI tutorial](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/first-menu) ·
[Installation and version pins](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/installation)

## Pick the right approach

Laniakea is not the best tool for every UI. Choose based on what your project needs.

| If you need… | Consider… |
|---|---|
| A generated mod menu with saving, navigation, presets and a custom HUD | **Laniakea UI** |
| A simple editor for existing BepInEx configuration entries | [BepInEx ConfigurationManager](https://github.com/BepInEx/BepInEx.ConfigurationManager) |
| Full control of a low-level immediate-mode UI and your own rendering integration | [ImGui.NET](https://github.com/ImGuiNET/ImGui.NET) |
| Native Unity runtime interfaces built around Unity's UI system | [Unity UI Toolkit](https://docs.unity3d.com/Manual/UIElements.html) |

## Compatibility and integration

| Scenario | Approach |
|---|---|
| Standalone Windows overlay | `Laniakea` (`net10.0-windows`) |
| Compatible .NET 10 Windows game host | Reference `Laniakea`; create the menu and call `Start()` without blocking the host |
| Unity / BepInEx Mono or IL2CPP plugin | Separate .NET 10 menu plus optional `Laniakea.Bridge` on the game side |
| Existing compatible ImGui render loop | Attach a compatible backend with `menu.Attach(yourBackend)` |

The Bridge targets `netstandard2.0` and has no additional dependencies.
Actual game/plugin compatibility depends on the loader, runtime and integration.
The menu does not need to be loaded into older Unity runtimes.

### NuGet packages

| Package | Purpose |
|---|---|
| [Laniakea](https://www.nuget.org/packages/Laniakea/1.7.0) | Generated and custom menus |
| [Laniakea.Bridge](https://www.nuget.org/packages/Laniakea.Bridge/1.7.0) | Optional game-side communication |
| [Laniakea.Templates](https://www.nuget.org/packages/Laniakea.Templates/1.7.0) | Starter project template |

Install the Bridge in the game plugin, not as a replacement for the main menu package:

```powershell
dotnet add package Laniakea.Bridge --version 1.7.0
```

Use matching menu and Bridge versions. See the [Bridge guide](https://wambo420rambo.github.io/Laniakea_Framework/bridge/overview).

## Samples

Two complete menus with their source, and a live copy of each in the browser.

| [Custom menu: Astra](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/sample-astra) | [Complex menu: Wayfinder](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/sample-wayfinder) |
|:---:|:---:|
| [![Astra: the Overview page, with the character between navigation and cards](docs-site/static/img/samples/customization-astra.png)](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/sample-astra) | [![Wayfinder: the World and HUD page with its live preview](docs-site/static/img/samples/customization-wayfinder.png)](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/sample-wayfinder) |

## Made with Laniakea UI

In CloverPit you pick a tab on a terminal. In Bloodshed you turn the pages of a book.
Both mods use `DrawLayout` for navigation and `Laniakea.Bridge` for live game data.
The previews show sample runs.

| [CloverMod for CloverPit](https://github.com/Wambo420Rambo/Clover_Mod) | [Bloodshed Mod Menu · Codex of the Cult](https://github.com/Wambo420Rambo/Bloodshed_Mod_Menu) |
|:---:|:---:|
| [![CloverMod charm browser with the equipped charm selected](docs-site/static/img/made-with/clovermod.png)](https://github.com/Wambo420Rambo/Clover_Mod) | [![The Codex dashboard with a chapter wheel and a graph of kills per minute](docs-site/static/img/made-with/bloodshed.png)](https://github.com/Wambo420Rambo/Bloodshed_Mod_Menu) |
| BepInEx 5 · Mono<br>[Terminal layout](https://github.com/Wambo420Rambo/Clover_Mod/blob/main/Menu/Layout/PitLayout.cs) · [Tab preview](https://github.com/Wambo420Rambo/Clover_Mod/blob/main/docs/images/clovermod.gif) | BepInEx 6 · IL2CPP<br>[Book layout](https://github.com/Wambo420Rambo/Bloodshed_Mod_Menu/blob/master/Menu/Codex/CodexLayout.cs) · [Page turn preview](https://github.com/Wambo420Rambo/Bloodshed_Mod_Menu/blob/master/docs/images/codex.gif) |

[How both mods draw their menus](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/made-with)

## What's included

| Area | Features |
|---|---|
| UI controls | Toggles, sliders, ranges, selectors, key binds, colours, numbers, text, lists, buttons, images, progress bars and custom controls |
| Settings | Search, undo/reset, optional automatic saving, named configurations, share codes and versioned settings migration |
| Styling | Five themes, theme editor, custom fonts, backgrounds and per-monitor DPI handling |
| Overlay & HUD | Custom panels, drawing callbacks, window tracking, notifications, sounds and watermark |
| Integration | Two-way settings, actions, live values and notes over the optional Bridge |
| Deployment | Source-generated settings metadata, trimming and Native AOT support, with documented supported shapes |

## Frequently asked questions

**Can I use Laniakea with BepInEx or Unity?**<br>
Yes, using the separate menu and Bridge approach where appropriate. The
CloverPit and Bloodshed examples demonstrate Mono and IL2CPP integrations.
Laniakea is not a mod loader.

**Do I need to write ImGui code?**<br>
Not for an attribute-generated settings menu. Custom controls and layouts are
available when you need more control over the design.

**Does Laniakea access game memory or automatically modify a game?**<br>
No. It generates interfaces and optionally transports data between cooperating
processes. Implement your own game logic through the appropriate mod APIs.

**Can I distribute a menu without asking players to install .NET 10?**<br>
Yes, when publishing the Windows menu as self-contained. See
[Shipping a mod](https://wambo420rambo.github.io/Laniakea_Framework/features/shipping).
Players should follow the individual mod's installation instructions; the
framework release ZIP is a NuGet package feed, not a ready-to-play mod.

**Why isn't my overlay visible?**<br>
Run the game borderless or windowed, not in exclusive fullscreen. Press Insert
to toggle the menu. For a targeted overlay, configure `Target` with the game
executable name. See the [FAQ](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/faq).

## Performance

<details>
<summary>Historical benchmark results and reproduction commands</summary>

<!-- performance:start -->

### Measured performance

Historical measurements from **December 10, 2026**, before the current default
120 FPS cap. They are not measurements of the current commit or targets. Run
`tools/Laniakea.Benchmarks` on your machine for a current comparison.

| Area | Metric | Result |
|---|---|---|
| Idle overlay | CPU (process) | 0.23 % |
| Idle overlay | Working set (process) | 108.9 MiB |
| Idle overlay | GPU (3D) | 0 % |
| Idle overlay | Threads (process) | 49 (+41 over baseline) |
| Idle overlay | UI loop ticks (menu hidden) | 54.1 /s |
| Sample menu | UI loop ticks | 180 /s |
| Sample menu | Process CPU | 0.86 % |
| Large menu | UI loop ticks | 180 /s |
| Large menu | Process CPU | 0.45 % |
| Large menu | GPU (3D) | 0.3 % |
| Astra (custom) | UI loop ticks | 180 /s |
| Astra (custom) | Process CPU | 0.61 % |
| Wayfinder (custom) | UI loop ticks | 180 /s |
| Wayfinder (custom) | Process CPU | 0.45 % |
| Sample menu | Frame CPU (worst of 11 pages) | 0.094 ms |
| Sample menu | Allocations (median page) | < 0.1 B/frame |
| Sample menu | Allocations (worst page) | 40.04 B/frame — "Overlay" |
| Astra (custom) | Frame CPU (worst of 3 pages) | 0.109 ms |
| Astra (custom) | Allocations (median page) | 416.04 B/frame |
| Astra (custom) | Allocations (worst page) | 416.5 B/frame — "Loadout" |
| Wayfinder (custom) | Frame CPU (worst of 7 pages) | 0.109 ms |
| Wayfinder (custom) | Allocations (median page) | 1048.04 B/frame |
| Wayfinder (custom) | Allocations (worst page) | 1472.04 B/frame — "Overview" |
| Large menu | Frame CPU (100 active-page rows) | 0.055 ms |
| Large menu | Allocations (static) | 0 B/frame |
| Large menu | GC collections (static) | 0 / 0 / 0 over 2000 frames |
| Large menu | Frame CPU (20 changes/frame) | 0.063 ms |
| Large menu | Allocations (20 changes/frame) | 18680 B/frame |
| Large menu | GC collections (20 changes/frame) | 0 / 0 / 0 over 2000 frames |
| Bridge | Latency P50 | 0.025 ms |
| Bridge | Latency P95 | 0.052 ms |
| Bridge | Latency P99 | 0.091 ms |
| Bridge | Latency max | 13.855 ms |
| Bridge | Historical offered rate (menu→game) | 65,600 msg/s |
| Bridge | Managed heap after 600 s | −1.89 MiB |

Process CPU, RAM and thread counts cover the whole process (runtime, DX11 and the
driver included). The historical runs above used the display's refresh limit;
current builds also honor `MaxFrameRate` (120 by default).
Desktop rows use a real DX11 overlay; frame rows are headless at 1920 × 1080 with a
300-frame warm-up. Astra and Wayfinder run with their own layouts and sample code.
The bridge rows use a real named pipe.
The 1,000-row menu draws one page (100 rows) at a time, as a real menu does; the model holds all 1,000.
Allocation rows show the worst page and the 20-changes-per-frame load next to the quiet numbers;
the custom samples (Astra, Wayfinder) allocate in their own drawing code, not in Laniakea UI's.

<details>
<summary>Test setup</summary>

| | |
|---|---|
| CPU | AMD Ryzen 7 7800X3D 8-Core Processor |
| GPU | NVIDIA GeForce RTX 4080 SUPER |
| RAM | 32 GiB |
| Display | 2560 × 1440 @ 180 Hz |
| OS | Microsoft Windows 10.0.26200 |
| Runtime | .NET 10.0.15, X64, 16 logical cores |
| Build | Release |

</details>

Reproduce with `dotnet run -c Release --project tools/Laniakea.Benchmarks -- --desktop --seconds 20 --soak 600 --out PERFORMANCE.md --write-readme`.
The full run, including every scenario and its notes, is in [PERFORMANCE.md](PERFORMANCE.md).

<!-- performance:end -->

</details>

## Documentation

| Read | For |
|---|---|
| [Getting started](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/installation) | Install Laniakea UI and build the first menu |
| [Components](https://wambo420rambo.github.io/Laniakea_Framework/components/) | Every attribute and control |
| [Options](https://wambo420rambo.github.io/Laniakea_Framework/features/options) | Every `LaniakeaOptions` property |
| [Bridge](https://wambo420rambo.github.io/Laniakea_Framework/bridge/overview) | Connecting a mod to a menu in a separate process |
| [Shipping](https://wambo420rambo.github.io/Laniakea_Framework/features/shipping) | What to give your users |
| [FAQ](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/faq) | Focus, keys, screenshots, files and copies |
| [API reference](https://wambo420rambo.github.io/Laniakea_Framework/api/laniakea) | Generated reference for the public API |
| [Changelog](CHANGELOG.md) | Changes per version |

## Requirements

| | |
|---|---|
| Menu | .NET 10 (`net10.0-windows`) and Windows x64; Windows 11 baseline. For Windows 10 LTSC/Enterprise exceptions, see [Installation](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/installation#what-you-need). |
| Drawing | ImGui on DX11, with a software fallback (WARP) |
| Game side | `Laniakea.Bridge`, `netstandard2.0` |

Exclusive fullscreen hides every overlay; run the game borderless or windowed.
The game keeps the keyboard until you click into the menu.

## Build from source

```powershell
dotnet build Laniakea.slnx -c Release
dotnet test --project tests/Laniakea.Tests -c Release
```

`.\release.ps1` is for maintainers preparing a release:
by default it creates a version commit and a local Git tag, not just packages.
It does not push or publish them.

## About the project

Laniakea started as a vacation project, driven by my interest in game modding.
I wanted a way to create interfaces quickly without rewriting the same UI
infrastructure for every mod, while still having the freedom to design
something unique.

This is my first framework, and AI helped me build it. I've tried to address
as many issues as possible before the final planned release, 1.7.0.
I'm no longer actively developing or maintaining it, but I hope you find it
useful. Feedback via GitHub issues is welcome.

Thanks for checking it out!

## License

MIT, see [LICENSE](LICENSE). Third-party notices are in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md); the full license texts are in
[LICENSES](LICENSES).
