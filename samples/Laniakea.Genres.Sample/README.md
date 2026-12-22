# Laniakea.Genres.Sample: four example mod menus

Four complete mod menus for four kinds of game, each with its own theme. They are
UI only: the fields are what a mod would read, nothing here touches a game.

```powershell
dotnet run --project samples/Laniakea.Genres.Sample -- shooter    # or survival, anime, racing
dotnet run --project samples/Laniakea.Genres.Sample               # asks which one
```

| Menu | Theme | Shows |
|---|---|---|
| `shooter` | Arctic Ops: steel blue, icy cyan, sharp corners | tabs per weapon class, zone pickers, ranges, flags dropdowns, OptionsOf gears, a sortable scoreboard with a right-click menu, a kill-feed HUD, an FOV circle drawn on the overlay, a "panic" button answered with `menu.Set` |
| `survival` | Overgrowth: moss green, amber | loot rarity colours, an auto-craft queue (`[ListOf]` with a dropdown fed by code) plus instant-craft options, map markers drawn on a minimap panel, `[Progress]` and `[Label]` rows from code, `menu.Watch` |
| `anime` | Sakura Dusk: plum night, sakura pink, lavender, round corners, a bigger toggle | auto battle with a drag-to-reorder skill rotation, dungeon and daily tabs, a party list with member cards and an HP graph on a code page, a full gacha page (banner picker, free wishes, pity, auto-wish) whose pull buttons move pity through `menu.Set`, a wish-history table, a `[Profile]` card, a code redeemer and falling petals drawn with the painter |
| `racing` | Neon Drift: synthwave, magenta and cyan, wider sliders | engine/handling/paint tabs, engine and handling overrides, handling aids, race and AI controls, ghost and rival settings, a time-of-day picker, live speed/RPM graphs and a lap table, a speedometer HUD panel |

Every menu offers all four themes on its Theme page (`LaniakeaOptions.ExtraThemes`).
The anime look is made from colours and shapes only: no pictures and no
existing characters, so nothing in the repository belongs to someone else.

## Files

- `GenreThemes.cs`: the four themes. Start from `Themes.Dark`, change colours
  and radii with `with`, then `WithAccent` works out every accent tint.
- `<Genre>/<Genre>Settings.cs`: the attribute pages.
- `<Genre>/<Genre>Menu.cs`: options, code pages, panels and overlay drawing.
