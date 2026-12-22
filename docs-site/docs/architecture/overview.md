---
title: Architecture and dependencies
description: Laniakea UI's process model, layers, source folders, third-party dependencies and threading rules.
---

# Architecture and dependencies

## Standalone Bridge process model

```mermaid
flowchart LR
    subgraph App["Your menu app · .NET 10"]
        direction TB
        S["Your settings class"] -->|"read at start"| M["Pages, cards, rows"]
        M --> R["Changes, saving, input"]
        R --> O["DX11 window"]
    end
    subgraph Game["Your game process"]
        direction TB
        P["Your plugin"] <--> L["Laniakea.Bridge"]
    end
    R <-->|"named pipe<br/>same user"| L

    classDef you fill:#3a1c2e,stroke:#ff7eb6,color:#ffe9f3
    classDef core fill:#2a2450,stroke:#8f7dff,color:#f1f0ff
    classDef gpu fill:#173a33,stroke:#4fd6a4,color:#e9fff8
    classDef game fill:#3a3418,stroke:#ffcb6b,color:#fff6d8
    class S,P you
    class M,R core
    class O gpu
    class L game
```

In this setup the menu process owns the settings object. The game receives
values, sends values and notes back, and can ask the menu to change a setting
(`link.Set`); the menu checks and applies the change. A compatible .NET 10
Windows host can instead load the UI in the same process without the Bridge.
See [When to use it](../bridge/overview.mdx#when-to-use-it).

## Layers and folders

| Folder | Layer | Public? |
|---|---|---|
| `src/Laniakea/LaniakeaMenu.cs`, `LaniakeaOptions*.cs` | Entry point and options | yes |
| `src/Laniakea/Control.cs`, `ControlAttribute.cs`, `ControlContext*.cs` | Extension surface for controls | yes |
| `src/Laniakea/Api/` | App surface: `LaniakeaApp<T>`, `Ui`, `Saved<T>`, panels, pages, configs, log | yes |
| `src/Laniakea/Controls/` | Built-in attributes (public) and their controls (internal) | attributes only |
| `src/Laniakea/Model/` | Generated shapes (reflection as fallback), member order, rows, change tracker, search, undo | no |
| `src/Laniakea/Host/` | `MenuRuntime`, lifecycle, target tracking, faults, notifications | no |
| `src/Laniakea/Overlay/` | DX11 window, device, input, frame loop, WARP fallback | no |
| `src/Laniakea/Shell/`, `Layout/`, `Panels/` | Menu chrome, cards, rows, panels, modals | no |
| `src/Laniakea/Rendering/` | `Painter`, `Rect`, text styles (public); skin, textures, text cache (internal) | partly |
| `src/Laniakea/Persistence/`, `Configs/`, `Theming/` | Settings file, configs and share codes, themes | no |
| `src/Laniakea.Bridge/` | Game side: `LaniakeaLink`, `LinkBind` | yes |
| `src/Laniakea.Analyzers/` | Compile-time checks (`LUI001`–`LUI008`) and the source generator that describes settings classes (trimming, Native AOT), shipped inside the `Laniakea` package | no API |

The public surface is frozen in `tests/Laniakea.Tests/PublicApi.txt`.

## Dependencies

| Package | Version | Used for | Licence |
|---|---|---|---|
| ImGui.NET | 1.91.6.1 | Immediate-mode UI and draw lists | MIT |
| Vortice.Direct3D11, Vortice.DirectComposition | 3.5.0 | The DX11 overlay window (its two shaders ship precompiled, so no d3dcompiler_47.dll is needed); DirectComposition only for the opt-in flip-model swap chain | MIT |
| StbImageSharp | 2.30.16 | Decoding pictures and GIFs | public domain / MIT |
| NVorbis | 0.10.5 | Decoding OGG sounds (WAV needs nothing) | MIT |
| Inter font | bundled | All text; copied next to your exe | SIL OFL |

`Laniakea.Bridge` has **no** dependencies and targets `netstandard2.0`, so it
loads inside Mono and IL2CPP game runtimes. The overlay window code is adapted
from ClickableTransparentOverlay (Apache-2.0).

## Threads

The menu edits the settings object on its own render thread. Which callbacks
run there and which members are safe from any thread is the table in
[The menu app → Threads](../features/menu-app.mdx#threads). `Loaded` and the
load's `Changed` events run on the thread that calls `Start` or `Attach`,
before the render thread starts.

One Laniakea UI menu runs per process: the notification, sound, font and ImGui
state are process-wide, so a second `Start` or `Attach` throws while another
menu runs. See [One menu per process](../features/menu-app.mdx#one-menu-per-process).

Starting, running and closing are one state machine (`AppLifecycle` in
`src/Laniakea/Host/`): Created, then Running, then Closed. A failed start goes
back to Created. It also holds the queue of changes for the menu thread.

## Change and save flow

1. A control writes a new value and the row reports it.
2. The change tracker compares old and new, bumps `Version`, calls `OnChange`, raises `Changed`.
3. If an `OnChange` changed another setting, up to four extra passes report it in the same frame.
4. The change is recorded for Ctrl+Z (and, once undone, Ctrl+Y) when the user made it in the menu (`ChangeReason.User`) or reset it (`Reset`). Named config loads and accepted imports also get an undo step. Startup load, undo itself, game changes and `menu.Set` do not. Follow-up changes from `OnChange` keep the original change reason.
5. 500 ms after the last change, the JSON is built on the render thread and written on a background thread. Continuous edits stop delaying the save once the 5 s debounce cap is reached; frame timing and file I/O still determine when it completes. A failed write is retried after 2 s.

`menu.Set` and `Setting.Set` run the same pipeline with `ChangeReason.Code`;
a change from the game runs it with `ChangeReason.Game`.

## Invariants

- Laniakea UI stays UI only: no game memory, hooks or cheat logic in `src/`.
- The BepInEx integration uses a separate .NET 10 menu process. A .NET 10 host can instead [attach the menu to its own ImGui renderer](./rendering.md#your-own-imgui-program).
- The render thread owns the settings object.
- The bridge sends developer settings only: no Theme/Configs rows, no `[NotShared]`. The game can change only what it can read.
- The game side calls `link.Poll()` every frame; callbacks run only there.

## See also

- [Laniakea.Bridge](../bridge/overview.mdx)
- [Rendering](./rendering.md)
