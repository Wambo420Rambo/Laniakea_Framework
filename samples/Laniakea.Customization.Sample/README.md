# Laniakea.Customization.Sample: two menus to copy from

```powershell
dotnet run --project samples/Laniakea.Customization.Sample -- custom     # Astra
dotnet run --project samples/Laniakea.Customization.Sample -- complex    # Wayfinder
```

| Menu | Read it to learn |
|---|---|
| [Astra](Astra/README.md) (`custom`) | your own window, your own controls, a theme that changes while the menu runs |
| [Wayfinder](Wayfinder/README.md) (`complex`) | how to structure a larger menu in a look of its own: generated settings, hand-drawn pages, HUD panels, a table, a chart, profiles |

Insert shows and hides a menu, End closes it. Each menu saves into a folder of
its own next to the exe: `data/astra` and `data/wayfinder`. Any other argument,
or none, prints the two commands.

The two menus share `Program.cs`, `SampleMode.cs`, `SampleFonts.cs`,
`SamplePictures.cs` and `Neon.cs`, the look: each menu's theme gives it other
colours. All game and world values are simulated; there is no game integration.

The docs explain both menus step by step, with a live copy in the browser:
"Custom menu: Astra" and "Complex menu: Wayfinder" under Getting started.

## Pictures

The default pictures in `Assets/` are the sample's Rei Ayanami artwork:
`astra-background.jpg` is the wallpaper, `astra-portrait.jpg` a square crop of
the face, and `astra-character.png` an empty, see-through placeholder because
the character is already in the wallpaper. The wallpaper is third-party fan
art from
[Rei Ayanami (Evangelion) at wallpapercg.com](https://wallpapercg.com/rei-ayanami-evangelion-wallpapers);
the rights stay with its owners. Replace a file with your own under the same
name, or put it into `Assets/Local/`: the sample prefers the files there, and
git ignores the folder. If the character is already in your background picture,
leave `astra-character.png` as an empty, see-through placeholder so she is not
drawn twice. Publish only pictures you have the rights to.
