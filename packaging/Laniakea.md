# Laniakea UI

**Modding Overlay for Singleplayer Games, built from one C# class.**

[Documentation](https://wambo420rambo.github.io/Laniakea_Framework/) ·
[Components](https://wambo420rambo.github.io/Laniakea_Framework/components/) ·
[API reference](https://wambo420rambo.github.io/Laniakea_Framework/api/laniakea)

> **Recommended only for single-player games without anti-cheat.** Laniakea UI
> is not designed to be undetected and makes no attempt to evade anti-cheat,
> integrity checks or detection systems. Using it in multiplayer games or games
> protected by anti-cheat can get your account banned.

You write a settings class and mark its fields with attributes. Laniakea UI
draws the whole menu: sidebar, pages, cards, more than twenty controls, search,
undo, saving, configs, share codes, themes, HUD panels, notifications and
sounds. You only write the code that does something in your game.

## Get started

```
dotnet new install Laniakea.Templates
dotnet new laniakea -n MyMod
cd MyMod
dotnet run
```

Or add it to an existing `net10.0-windows` project:

```
dotnet add package Laniakea
```

## A menu in one class

Use this as `Program.cs` in an empty app. If you started from the template,
remove its separate `Settings.cs` first.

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
    [Section("Settings")]
    [Toggle(Hotkey = Key.F6)] public bool Enabled;
    [Slider(1, 10, Step = 0.5f)] public float Speed = 1;
    [Keybind] public Bind Fly = new(Key.F, BindMode.Hold);

    [Button("Reset speed")]
    public void ResetSpeed() => Speed = 1;
}
```

Press **Insert** to open the menu. Add `Target = "YourGame.exe"` to follow a
specific game window when you're ready to integrate your game code.

## Three ways to use it

| Your project | How |
|---|---|
| A compatible .NET 10 Windows process | Reference `Laniakea`; no Bridge. In a game plugin, call `Create` and `Start` instead of blocking game startup with `Run`. |
| A separate menu process | Use `Laniakea` for the menu. Add `Laniakea.Bridge` (`netstandard2.0`, no dependencies) to the game plugin only if the two processes need to exchange data or actions. |
| An existing compatible ImGui loop | `menu.Attach(yourBackend)` draws Laniakea UI inside your loop. |

Older Unity/BepInEx runtimes are examples of hosts that cannot load
`net10.0-windows` in-process. The decision depends on runtime and process,
not on which game engine the mod uses.

Laniakea UI is a **UI and transport framework**. It has no memory reading,
offsets, hooks or injection. Your game code stays your own.

## Requirements

- .NET 10 (`net10.0-windows`), Windows x64. Windows 11 is the baseline; see
  [Installation](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/installation#what-you-need) for supported Windows 10 exceptions.
- Drawing: ImGui on DX11, with a software fallback (WARP).
- Exclusive fullscreen hides every overlay: run the game borderless or windowed.

The full documentation, the samples and the changelog are at
<https://wambo420rambo.github.io/Laniakea_Framework/>. MIT licensed; third-party
notices are in `THIRD-PARTY-NOTICES.md` inside the package.
