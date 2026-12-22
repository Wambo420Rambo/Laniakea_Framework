# Laniakea UI

<img src="assets/icon.png" alt="Laniakea UI" width="88" align="right" />

**Modding Overlay for Singleplayer Games.**

> **Project status** · 1.7.0 is the "last" version. I'm not actively maintaining this project anymore. What started as a fun vacation project came from my interest in learning game modding and cheating. Having to build a new UI every single time wasn't exactly enjoyable (I hate writing UIs), so I decided to build something fun instead, and this is the result.
>
> My goal was to create an easy-to-use UI framework that lets you build interfaces quickly without overthinking the design, while still giving you the freedom to be creative. I've tried to fix as many bugs as possible before going into "maintenance mode."
>
> Did I actually make a good and easy-to-use framework? I don't know, since this is my first time building one. AI helped me achieve this goal, which would otherwise have taken me months or even years to accomplish without major bugs.
>
> I hope you enjoy it! I'm open to any feedback, so feel free to create a GitHub issue. Thanks!

[Documentation](https://wambo420rambo.github.io/Laniakea_Framework/) ·
[Installation](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/installation) ·
[Samples](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/samples) ·
[Custom layouts](https://wambo420rambo.github.io/Laniakea_Framework/features/custom-layouts) ·
[Made with Laniakea UI](#made-with-laniakea-ui) ·
[API reference](https://wambo420rambo.github.io/Laniakea_Framework/api/laniakea)

> [!WARNING]
> **Recommended only for single-player games without anti-cheat.**
> Laniakea UI is not designed to be undetected. It makes no attempt to evade
> anti-cheat, integrity checks or detection systems. Using it in multiplayer
> games or games protected by anti-cheat can get your account banned.

[![Laniakea UI sample menu](docs-site/static/img/samples/overlay.png)](https://wambo420rambo.github.io/Laniakea_Framework/)

Write a settings class, mark its fields with attributes, and Laniakea UI draws
the complete menu: pages, cards, more than twenty controls, search, undo,
saving, configs, themes, HUD panels, notifications and sounds. If the menu
runs separately, the optional `Laniakea.Bridge` package connects a mod to it.

- **Try it in your browser:** [Wayfinder preview](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/sample-wayfinder). It is a UI preview, not a native overlay test.
- **Build a menu:** [Stable installation and version pins](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/installation) and [First UI](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/first-menu). The menu targets Windows x64; use the .NET 10 SDK to build it.
- **Play a mod:** Follow that mod's install instructions. The framework release ZIP supplies a NuGet package feed; it is not a mod installer.

If a BepInEx plugin already has a few settings and doesn't need a custom menu,
[BepInEx ConfigurationManager](https://github.com/BepInEx/BepInEx.ConfigurationManager)
is the simpler way to display them. Laniakea is for a menu with its own
navigation, presets, or HUD.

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

## Install

Start with the template (.NET 10 SDK on Windows):

```powershell
dotnet new install Laniakea.Templates
dotnet new laniakea -n MyMod
cd MyMod
dotnet run -c Release
```

For an existing `net10.0-windows` menu or host project:

```powershell
dotnet add package Laniakea
```

Only if a **separate** menu needs to talk to the game, add the companion
package to the **game plugin** project:

```powershell
dotnet add package Laniakea.Bridge
```

See [Installation](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/installation) for the current stable version pins and project setup. When using the Bridge, use matching versions for the menu and game plugin.

## Quick start

```csharp
using Laniakea;

return LaniakeaMenu.Run(new Settings(), new LaniakeaOptions
{
    Title = "My Mod",
    AutoSave = true,
});

public sealed class Settings
{
    [Page("Player", Icon = Icon.User)]
    [Section("Movement")]
    [Toggle] public bool Enabled;
    [Slider(1, 10, Step = 0.5f)] public float Speed = 1;
}
```

Press **Insert** to show or hide the menu. Without a target, shortcuts are global.
For a game, set `Target` to its executable name to scope input to that window.
The X hides the menu. The sidebar action exits the app (**Exit app** since 1.5.1, **Unload** in 1.5.0).

## Three ways to use it

| Your project | How |
|---|---|
| A compatible .NET 10 Windows host that can load the menu in its process | Reference `Laniakea` only. In a game plugin, keep the menu from `LaniakeaMenu.Create` and call `Start()` so you don't block waiting for it to close. |
| A standalone menu in a separate process | Use `Laniakea` for the menu. If it needs data or actions from the game, add `Laniakea.Bridge` (`netstandard2.0`, no dependencies) to the game plugin, even if both use .NET 10. |
| An existing compatible ImGui loop | `menu.Attach(yourBackend)` draws Laniakea UI in your loop. |

Older runtimes used by many Unity/BepInEx games can't load the .NET 10 menu
in-process. Use the separate menu for those hosts; add the Bridge only for
game communication. `Target` tracks the game window, not game data.

Laniakea UI is a **UI and transport framework**. It has no memory reading,
offsets, hooks or injection. Your game code stays your own.

## What you get

- **Controls:** toggles, sliders, ranges, numbers, dropdowns, flags, key binds,
  colours, text, dates, times, volume, pictures, lists, a body-zone picker,
  progress bars, labels, buttons and your own controls.
- **Saving:** settings file, versioned migration, named configs, share codes,
  per-user storage when the exe folder is read-only.
- **Look:** five themes, theme files, a live editor, background pictures, custom
  fonts and per-monitor DPI.
- **Over the game:** HUD panels, `OnDraw`, watermark, notifications, sounds,
  target-window tracking and exclusive-fullscreen detection.
- **Bridge:** two-way settings, buttons, live values and notes between the menu
  and a game-side mod.
- **Ready for trimming and Native AOT:** a source generator describes settings
  classes at compile time; the public API is documented and tested.

## Performance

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

## License

MIT, see [LICENSE](LICENSE). Third-party notices are in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md); the full license texts are in
[LICENSES](LICENSES).
