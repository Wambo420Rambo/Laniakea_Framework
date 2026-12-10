# Wayfinder: a complex menu

A comfort menu for a single-player exploration game, with seven pages. It shows
how to

- draw a window with a sidebar, tabs and a bar of its own (`LaniakeaOptions.DrawLayout`),
- offer Apply and Cancel although every change works at once (`menu.Config`),
- split the settings into one class per page,
- put hand-drawn pages next to generated ones (`menu.Pages.Insert` and `Add`),
- give both kinds of page the same switches and buttons,
- use one drawing for a preview, the profiles and the HUD panels,
- feed a table and a chart from one list,
- apply several settings at once as a profile (`menu.Set`).

All game and world values are simulated and no game integration is included:
settings a real mod would act on say so in their help text. It is a program of
its own, not a BepInEx plugin.

## Run it

Needs 64-bit Windows 10 or 11 and the .NET 10 SDK (the project targets
`net10.0-windows`). From the repository's root:

```powershell
dotnet run --project samples/Laniakea.Customization.Sample -- complex
```

Insert shows and hides the menu, End closes it. Settings are saved in
`data/wayfinder/wayfinder.json` next to the exe; delete the folder to start over.

## Start here

1. [WayfinderMenu.cs](WayfinderMenu.cs): options, pages and panels put together.
2. [WayfinderSettings.cs](WayfinderSettings.cs): everything that is saved.
3. [GameplaySettings.cs](GameplaySettings.cs): a generated page.
4. [OverviewPage.cs](OverviewPage.cs): a hand-drawn page.
5. [WayfinderLayout.cs](WayfinderLayout.cs): the window.
6. [HudView.cs](HudView.cs): one drawing, used in three places.

## Files

```text
Wayfinder/
├─ WayfinderMenu.cs          puts everything together
├─ WayfinderSettings.cs      the settings object, one member per page
├─ GameplaySettings.cs       Gameplay page
├─ WorldSettings.cs          World & HUD page
├─ ControlSettings.cs        Controls page
├─ OverviewPage.cs           Overview page
├─ ActivityLogPage.cs        Activity Log page
├─ ActivityLog.cs            the pickups
├─ CategoryChart.cs          the bars below the table
├─ ProfilesPage.cs           Profiles page
├─ Profile.cs                the three profiles
├─ AboutPage.cs              About page
├─ HudView.cs                draws compass, stamina bar and marker
├─ HudPanels.cs              shows them in panels
├─ SampleWorld.cs            the simulated values
├─ WayfinderTheme.cs         colours, and high contrast
├─ WayfinderLayout.cs        the window: tabs, search, page, Apply and Cancel
├─ WayfinderLayout.Widgets.cs  switch and button for hand-drawn pages
├─ WayfinderSidebar.cs       the sidebar
├─ KeptSettings.cs           what Cancel goes back to
├─ WayfinderShapes.cs        frame, sheet and compass rose
└─ Controls/
   ├─ WayfinderToggle.cs     the switch for attribute pages
   ├─ WayfinderSlider.cs     the slider
   ├─ Keycap.cs              the key setting
   ├─ LivePreview.cs         Gameplay page's picture
   ├─ HudPreview.cs          World & HUD page's picture
   └─ KeyMap.cs              Controls page's picture
```

## What you can copy

| Part | Needs |
|---|---|
| `GameplaySettings.cs`, `ControlSettings.cs` | `Controls/`, and the `ForYourMod` text from `WayfinderSettings.cs`; replace it with your own help texts |
| `ActivityLog.cs`, `ActivityLogPage.cs`, `CategoryChart.cs` | each other, `WayfinderShapes.cs`, `WayfinderLayout.cs`, `Neon.cs` |
| `Controls/WayfinderToggle.cs`, `WayfinderSlider.cs`, `Keycap.cs` | `Neon.cs` |
| `KeptSettings.cs` | nothing else: put your settings class in place of `WayfinderSettings` |
| `WayfinderLayout.cs`, `WayfinderSidebar.cs` | `KeptSettings.cs`, `WayfinderShapes.cs`, `Neon.cs`, `SamplePictures.cs`; change the page names that get the bar |
| `HudView.cs`, `Controls/HudPreview.cs`, `HudPanels.cs` | `WorldSettings.cs`, `WayfinderShapes.cs`, `Neon.cs`, `SamplePictures.cs`; replace `SampleWorld` with your game's values |
| `Profile.cs`, `ProfilesPage.cs` | the settings classes |
| `OverviewPage.cs` | the settings classes, `Profile.cs` and `SampleWorld.cs` |
| `WayfinderMenu.cs` | everything here, and `SampleMode.DataDirectory` for the data folder |

In a project of your own, reference the `Laniakea` package instead of the
project references in the `.csproj`.

## Limits

- The three profiles are fixed in code. For profiles the user saves, turn on
  the built-in Configs page (`LaniakeaOptions.ConfigsPage`).
- Two actions on the Controls page can have the same key; nothing warns about it.
- The log starts fresh every time.
- A hand-drawn page (`Ui`) can't show a custom control, and has no method for a
  click on something you drew. This sample asks the window instead:
  `WayfinderLayout.Clicked` works because the pages are drawn inside
  `shell.DrawPage`.
- Laniakea UI draws the line "Saved … Reset" under the left column of every
  attribute page; a menu can't hide or replace it.

## Assets

Three pictures in [Assets](../Assets): `wayfinder-background.jpg`,
`wayfinder-character.png` and `wayfinder-view.jpg`. They were made for this
sample; the [sample's README](../README.md#pictures) says how to use your own.
Without the files the menu still works, with plain colours. The wordmark's font
is Segoe UI Bold Italic, which comes with Windows ([SampleFonts.cs](../SampleFonts.cs)).
