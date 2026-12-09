# Laniakea UI

**Overlay menus for Windows games and tools, built from one C# class.**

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

Or add it to an existing .NET 10 project:

```
dotnet add package Laniakea
```

## A menu in one class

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

Press **Insert** and the menu opens over the game.

## Three ways to use it

| Your project | How |
|---|---|
| A .NET 10 tool or mod | Reference `Laniakea` and read the settings object directly. |
| A Unity game with BepInEx (Mono or IL2CPP), or any older .NET | The menu runs as its own small app. Your plugin references **Laniakea.Bridge** (`netstandard2.0`, no dependencies) and reads the settings over a named pipe. |
| Your own ImGui program | `menu.Attach(yourBackend)` draws Laniakea UI inside your loop. |

Laniakea UI is a **UI and transport framework**. It has no memory reading,
offsets, hooks or injection. Your game code stays your own.

## Requirements

- .NET 10 (`net10.0-windows`), Windows 10 or 11, 64-bit.
- Drawing: ImGui on DX11, with a software fallback (WARP).
- Exclusive fullscreen hides every overlay: run the game borderless or windowed.

The full documentation, the samples and the changelog are at
<https://wambo420rambo.github.io/Laniakea_Framework/>. MIT licensed; third-party
notices are in `THIRD-PARTY-NOTICES.md` inside the package.
