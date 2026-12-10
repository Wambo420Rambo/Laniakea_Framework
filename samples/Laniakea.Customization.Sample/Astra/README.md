# Astra: a custom menu

An offline loadout menu with three pages. It shows how to

- draw the whole window yourself (`LaniakeaOptions.DrawLayout`),
- write a set of controls that belong together: a switch, a slider, a stepper,
  a button, pickers and pictures,
- change the theme while the menu runs (`menu.Theme`).

All values are simulated and no game integration is included. It is a program
of its own, not a BepInEx plugin.

## Run it

Needs 64-bit Windows 10 or 11 and the .NET 10 SDK (the project targets
`net10.0-windows`). From the repository's root:

```powershell
dotnet run --project samples/Laniakea.Customization.Sample -- custom
```

Insert shows and hides the menu, End closes it. Settings are saved in
`data/astra/astra.json` next to the exe; delete the folder to start over.

## Start here

1. [AstraMenu.cs](AstraMenu.cs): options, window and theme put together.
2. [AstraSettings.cs](AstraSettings.cs): the three pages.
3. [AstraLayout.cs](AstraLayout.cs) and [AstraSidebar.cs](AstraSidebar.cs): the window.
4. [Neon.cs](../Neon.cs): the look everything shares.
5. [Controls/AstraToggle.cs](Controls/AstraToggle.cs): the simplest control.
6. [AstraTheme.cs](AstraTheme.cs): how settings become a theme.

## Files

```text
Astra/
├─ AstraMenu.cs                     puts everything together
├─ AstraSettings.cs                 Overview page, and the other two as members
├─ Loadout.cs                       Loadout page: slots and presets
├─ Appearance.cs                    Appearance page
├─ SaveStatus.cs                    the "Last saved" text
├─ AstraLayout.cs                   the window: picture, header, page
├─ AstraSidebar.cs                  the sidebar
├─ AstraTheme.cs                    Appearance to Theme
├─ AstraScene.cs                    the picture, the character, the portrait, the star
├─ EquipmentArt.cs                  a silhouette per item
└─ Controls/
   ├─ AstraToggle.cs                a switch
   ├─ AstraSlider.cs                a glowing rail with its value
   ├─ AstraStepper.cs               instead of a dropdown
   ├─ AstraButton.cs                a button for use in a control
   ├─ AccentPicker.cs               five lights
   ├─ ArtworkPicker.cs              three small scenes
   ├─ PresetSelector.cs             three plates
   ├─ LoadoutSlotSelector.cs        three tiles
   ├─ LoadoutOrbit.cs               the Overview page's picture
   ├─ OperatorCard.cs               the Overview page's text
   └─ AppearancePreview.cs          a small copy of the window
```

## What you can copy

| Part | Needs |
|---|---|
| `Neon.cs` | nothing else |
| `Controls/AstraStepper.cs`, `AccentPicker.cs` | nothing else |
| `Controls/AstraToggle.cs`, `AstraSlider.cs`, `AstraButton.cs` | `Neon.cs` |
| `EquipmentArt.cs` | nothing else: replace the points with your own items |
| `Controls/PresetSelector.cs`, `LoadoutSlotSelector.cs` | `Loadout.cs`, `EquipmentArt.cs`, `Neon.cs` |
| `AstraLayout.cs`, `AstraSidebar.cs` | `AstraTheme.cs`, `AstraScene.cs`, `Neon.cs`, `SamplePictures.cs`, `Appearance.cs` |
| `AstraMenu.cs` | everything here, and `SampleMode.DataDirectory` for the data folder |

In a project of your own, reference the `Laniakea` package instead of the
project references in the `.csproj`.

## Limits

- Laniakea UI draws the line "Saved … Reset" under the left column of every
  attribute page. It takes the theme's colours and font, but a menu can't hide
  or replace it.

## Assets

Three pictures in [Assets](../Assets): `astra-background.jpg`,
`astra-character.png` and `astra-portrait.jpg`. The default set is the Rei
Ayanami wallpaper example: the character is already in the background, so
`astra-character.png` is an empty, see-through placeholder. The
[sample's README](../README.md#pictures) names the wallpaper's source and says
how to use your own. Without the files the menu still works, with a plain
background. The wordmark's font is Segoe UI Bold Italic, which comes with
Windows ([SampleFonts.cs](../SampleFonts.cs)).
