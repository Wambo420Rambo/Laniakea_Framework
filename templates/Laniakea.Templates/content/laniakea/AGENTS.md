# Build a UI with Laniakea

The user describes their menu in plain language. Use the existing project and
its pinned Laniakea package to build it. This is a standalone Windows menu;
no game, plugin, Bridge, or HUD is required for basic settings.

## Make the menu

- Start in `Settings.cs`: public fields with control attributes become rows.
  Put `[Page("…")]` on the first field for each page and optionally use
  `[Section("…")]` to group rows. Keep consecutive fields in the same page
  until the next `[Page]`. Field initializers are the defaults.
- Ask whether “tabs” means top-level navigation pages (`[Page]`) or tabs
  within one page (`[Tab]`). For top-level pages, these two fields could go in
  the settings class:

```csharp
[Page("General"), Toggle(Label = "Enable timer")]
public bool TimerEnabled = true;

[Page("Audio"), Slider(0, 100, Suffix = "%", Label = "Volume")]
public int VolumePercent = 80;
```

- Keep menu options in `Program.cs`. The starter enables `AutoSave` and
  calls `menu.Run()`. The standalone settings are local; a control doesn't
  change game state by itself. Keep existing setting names and types unless
  the user asks to change them.
- For a settings-only menu you can remove the sample HUD block in
  `Program.cs`. Before deleting or renaming any starter field, update its
  references in `Program.cs`. In particular, keep the keyboard-navigation
  handling if its setting remains, and check references in the optional
  language-switch block if present. For exactly the requested pages, remove the
  sample Settings/Input fields and their handlers and turn off `LogPage`,
  `ConfigsPage`, and `ThemePage` if the user did not request built-in pages.
- If the user asks for live game changes, identify the game and loader first.
  Use the documented Bridge workflow only when separate processes need to
  communicate. Don't guess game APIs or add a loader to a standalone project.

## Check the result

1. Run `dotnet build` with the .NET 10 SDK. On a non-Windows build host,
   `dotnet build -p:EnableWindowsTargeting=true` checks compilation only.
2. On supported Windows x64, run `dotnet run`. Press **Insert** if the menu
   is hidden. Check the requested pages and controls. Change a value, quit
   with **End** and restart; verify the value was saved if AutoSave is on.
3. Tell the user which files changed, how to start the menu, what was tested
   and what still needs Windows or a live game. Don't claim a visual or
   in-game test from a build alone.
