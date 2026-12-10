# Laniakea UI

<img src="assets/icon.png" alt="Laniakea UI" width="88" align="right" />

**Modding Overlay for Singleplayer Games.**

[Documentation](https://wambo420rambo.github.io/Laniakea_Framework/) ·
[Installation](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/installation) ·
[Samples](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/samples) ·
[Custom](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/sample-astra) ·
[API reference](https://wambo420rambo.github.io/Laniakea_Framework/api/laniakea)

> [!WARNING]
> **Recommended only for single-player games without anti-cheat.**
> Laniakea UI is not designed to be undetected. It makes no attempt to evade
> anti-cheat, integrity checks or detection systems. Using it in multiplayer
> games or games protected by anti-cheat can get your account banned.

[![Laniakea UI sample menu](docs-site/static/img/samples/overlay.png)](https://wambo420rambo.github.io/Laniakea_Framework/)

Write a settings class, mark its fields with attributes, and Laniakea UI draws
the complete menu: pages, cards, more than twenty controls, search, undo,
saving, configs, themes, HUD panels, notifications and sounds. The game-side
`Laniakea.Bridge` package connects a mod to the menu over a named pipe.

## Samples

Two complete menus with their source, and a live copy of each in the browser.

| [Custom menu: Astra](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/sample-astra) | [Complex menu: Wayfinder](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/sample-wayfinder) |
|:---:|:---:|
| [![Astra: the Overview page, with the character between navigation and cards](docs-site/static/img/samples/customization-astra.png)](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/sample-astra) | [![Wayfinder: the World and HUD page with its live preview](docs-site/static/img/samples/customization-wayfinder.png)](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/sample-wayfinder) |

## Install

New project from the template:

```powershell
dotnet new install Laniakea.Templates
dotnet new laniakea -n MyMod
cd MyMod
dotnet run
```

Or add the packages to an existing project:

```powershell
dotnet add package Laniakea
dotnet add package Laniakea.Bridge   # game side only
```

## Quick start

```csharp
using Laniakea;

public sealed class Settings
{
    [Page("Player", Icon = Icon.User)]
    [Section("Cheats")]
    [Toggle(Hotkey = Key.F6)]        public bool  GodMode;
    [Slider(1, 10, Step = 0.5f)]     public float Speed = 1;
    [Keybind]                        public Bind  Fly = new(Key.F, BindMode.Hold);

    [Button("Add 100 gold")]
    public void AddGold() => MyGame.Gold += 100;   // your own game code
}

LaniakeaMenu.Run(new Settings(), new LaniakeaOptions
{
    Title = "My Mod",
    Target = "MyGame.exe",   // sit on the game's window and follow it
    AutoSave = true,         // remember every change
});
```

Press **Insert** to open the menu.

## Three ways to use it

| Your project | How |
|---|---|
| A .NET 10 tool or mod | Reference `Laniakea` and read the settings object directly. |
| A Unity game with BepInEx (Mono or IL2CPP), or an older .NET runtime | Run the menu as its own app. The mod references `Laniakea.Bridge` (`netstandard2.0`, no dependencies) and reads settings over a named pipe. |
| Your own ImGui program | `menu.Attach(yourBackend)` draws Laniakea UI inside your loop. |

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

## Documentation

| Read | For |
|---|---|
| [Getting started](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/installation) | Install Laniakea UI and build the first menu |
| [Components](https://wambo420rambo.github.io/Laniakea_Framework/components/) | Every attribute and control |
| [Options](https://wambo420rambo.github.io/Laniakea_Framework/features/options) | Every `LaniakeaOptions` property |
| [Bridge](https://wambo420rambo.github.io/Laniakea_Framework/bridge/overview) | Connecting a Unity/BepInEx mod |
| [Shipping](https://wambo420rambo.github.io/Laniakea_Framework/features/shipping) | What to give your users |
| [FAQ](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/faq) | Focus, keys, screenshots, files and copies |
| [API reference](https://wambo420rambo.github.io/Laniakea_Framework/api/laniakea) | Generated reference for the public API |
| [Changelog](CHANGELOG.md) | Changes per version |

## Requirements

| | |
|---|---|
| Menu | .NET 10 (`net10.0-windows`), Windows 10 or 11, 64-bit |
| Drawing | ImGui on DX11, with a software fallback (WARP) |
| Game side | `Laniakea.Bridge`, `netstandard2.0` |

Exclusive fullscreen hides every overlay; run the game borderless or windowed.
The game keeps the keyboard until you click into the menu.

## Build from source

```powershell
dotnet build Laniakea.slnx -c Release
dotnet test --project tests/Laniakea.Tests -c Release
.\release.ps1        # tests, then packs the three packages into packages/
```

## License

MIT, see [LICENSE](LICENSE). Third-party notices are in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md); the full license texts are in
[LICENSES](LICENSES).
