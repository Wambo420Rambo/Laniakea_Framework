# Changelog

All notable changes to Laniakea UI, Laniakea.Bridge and the Laniakea.Templates
package. Newest first.

## Unreleased

Fixes from the technical audit (phase 1: event delivery between menu and game).

- Fixed: when an `OnChange` handler changed a setting back after it was
  reported (A → B → A), `Changed`, `Watch` and the game kept the earlier value.
  The value a setting ends on is now reported once more at the end (no extra
  `OnChange` call, so a cycle still stops).
- Fixed: a game that wasn't reading yet when it connected, or a menu with more
  shared settings than the bridge's queue holds, could lose the connect
  handshake's `ready` line, and the game never turned connected. `ready` now
  follows the full resync.
- The menu shows a notification when the game stops reading the bridge (button
  presses are lost then), and the resync log line counts the lost presses.
- A game that calls `link.Set` in a tight loop no longer queues one piece of
  menu work per call: the newest value per setting is applied. Game notes are
  shown as at most 5 notifications a second (the rest are logged). Queued work
  runs within a time budget per frame, so a flood can't freeze a frame.
- `LaniakeaLink`: `Poll` reports each setting that changed since the last call
  once, with its newest value. Past 10,000 waiting callbacks, log lines are
  dropped first, then presses, then changes; `MenuConnected`, `MenuLost` and
  `MenuToggled` are never dropped.
- `LaniakeaLink.Heartbeat`: a heartbeat per link. The static
  `HeartbeatInterval` is now only the default for new links, and both are kept
  between 50 ms and 5 s, inside the menu's 15-second timeout.
- Settings and config files are flushed to disk before they replace the old
  file, so a power loss can't leave an empty file. Configs use the same write.
- A config named after a Windows device (`con`, `nul`, `com1`...) gets a
  trailing `_` instead of failing to save.

Phases 2 and 3: robustness, the generator, sound and rendering.

- `LaniakeaLink.Dispose` and the menu's bridge wait up to 2 s for their
  threads to end and free their wait handles, so a hot-reloaded plugin leaves
  nothing behind. Calling `Dispose` twice is fine.
- CI also runs the game side on .NET Framework 4.8, the runtime nearest
  Unity's Mono (`tests/Laniakea.Bridge.FrameworkTests`).
- Source generator: the work per compilation is done once instead of once per
  class, base-class answers are reused, and classes whose base list holds only
  interfaces are skipped. Less IDE latency in big solutions.
- Sound: the sound thread sleeps while nothing plays instead of waking every
  15 ms, and a quieter sound is scaled while mixing instead of copying the clip.
- Overlay renderer: ImGui draw callbacks (`ImDrawList.AddCallback`) and its
  reset-render-state marker now run. The two shaders ship precompiled, so
  `Laniakea` no longer depends on `Vortice.D3DCompiler` or `d3dcompiler_47.dll`
  and doesn't compile shaders at startup.
- New, experimental: `LaniakeaOptions.FlipModelSwapChain` draws Laniakea UI's own
  overlay through a flip-model swap chain (two buffers, FlipDiscard). Off by
  default; the sample turns it on with `--flip`.
- Controls, popups, animations and buttons reach their own app's state through
  the menu they belong to instead of the process-wide current context. No
  public API changed; the static helpers (`Sound`, `Pictures`, `Mouse`...)
  still work as before.

## 1.1.1 - 2026-12-11

- Redo: Ctrl+Y (or Ctrl+Shift+Z) brings back what Ctrl+Z took back, reported
  as the new `ChangeReason.Redo`. A new edit, a reset or a loaded config gives
  the redo steps up. Ctrl+Shift+Z used to undo; it now redoes.
- Fixed: on a screen smaller than 1080 px (720p) the scaled-down menu's right
  and bottom part was cut off and could not be clicked, and so were popups
  there.
- `tools/Laniakea.Benchmarks` and `PERFORMANCE.md`: measured idle, open-menu,
  1,000-row and bridge numbers with the test setup; `--soak` adds a long
  bridge run.
- Tests: screenshot comparison with WARP (`.\run-windows-e2e.ps1 -Visual`),
  start/stop leak checks, a config loaded while the menu runs, undo and redo.

## 1.1.0 - 2026-12-10

- `LaniakeaOptions.DrawSidebar` and `LaniakeaOptions.DrawLayout`: draw your own
  sidebar or the whole menu frame. `MenuShell` and `MenuPage` give you the
  pages, clicks, widgets, search and the standard parts to place.
- `menu.Theme`: change the theme while the menu runs. It becomes the Theme
  page's Default entry; a user's picked theme or accent stays, and the accent
  follows the app theme until the user picks one.
- `menu.Pages.Insert`: put a code page at a place of your choice, including
  first, so the menu can open on it.
- New sample `Laniakea.Customization.Sample` with two menus, Astra and
  Wayfinder, and a docs page for each, with a live copy. The Astra sample's
  default pictures are the Rei Ayanami wallpaper example; the wallpaper is
  third-party art and its rights stay with its owners.
- Fixed: the switch named by a section's `EnableIf` locked itself when the
  section was in a nested settings class, so it could not be turned on.
- Fixed: the search field's "Ctrl K" badge was too narrow for a theme with a
  bigger caption font.

## 1.0.1 - 2026-12-10

Branding and packaging update. No library API or runtime behavior changed.

- New tagline: **Modding Overlay for Singleplayer Games** in the README, NuGet
  package pages, documentation and social preview.
- Added the package icon, documentation navbar logo and favicon.
- Added a single-player/no-anti-cheat warning to the README, NuGet README,
  documentation introduction, FAQ, security page and GitHub release notes.
- GitHub Actions updated to Node.js 24 action versions; the documentation now
  deploys from the repository's GitHub Pages URL.
- Releases publish through NuGet Trusted Publishing (OIDC); no long-lived API
  key is stored.

## 1.0.0 - 2026-12-10

The first stable release. Laniakea UI turns one C# settings class into a complete
overlay menu for Windows games and tools: pages, controls, saving, configs,
themes, HUD panels and a two-way bridge to a game-side mod.

Runs on Windows 10 or 11, 64-bit, with .NET 10. The game side,
`Laniakea.Bridge`, targets `netstandard2.0` and loads in Unity/BepInEx, Mono,
IL2CPP and older .NET runtimes.

### Menu

- Pages, groups, tabs, sections and cards built from attributes on a settings
  class.
- Toggles, sliders, ranges, number boxes, dropdowns, flags, key binds, colours,
  text, dates, times, volume, pictures, lists, a body-zone picker, progress bars,
  labels, buttons and custom controls.
- Search, undo and reset, tooltips and descriptions.
- Per-monitor DPI scaling, UI scale, translations, custom fonts and glyph
  coverage for Latin Extended, Greek, Cyrillic, Japanese, Chinese and Korean.

### Saving and configuration

- Optional settings file with debounced background writes, atomic replacement
  and a `.bad.json` copy when a file cannot be read.
- Versioned migration through `OnMigrate`, named configs, import/export and
  compact `CFG1-` share codes.
- Per-user data folder when the exe folder is not writable, with a marker so the
  choice is remembered. An exe-folder copy is taken along once.
- `DataDirectory` keeps every relative file in one place; `PictureFolder` and
  `StorePickedPictures` control where picked pictures live.
- Safe limits for settings, configs, themes and sound files before they are read
  whole.

### Overlay

- DX11 overlay with a WARP software fallback, optional target-window tracking,
  HUD panels, `OnDraw`, watermark, notifications, sounds and custom icons.
- Click-through while closed; the game gets the keyboard back when the menu
  closes.
- Exclusive-fullscreen detection with a notification, a log warning and the
  `ExclusiveFullscreen` event. Borderless or windowed mode is still required for
  overlays to show.
- One running menu per process by default. `SingleInstance = false` allows
  several copies of an app; `ShowInTaskbar` gives the overlay a taskbar entry.
- The developer decides which parts of the frame exist: Unload, close button,
  search, undo, reset and Laniakea UI's own notices can all be turned off.

### Bridge

- Named-pipe transport between the menu and a game-side mod, with two-way
  settings, buttons, live values, notes and `link.Set`.
- The bridge beats on its own thread, so a paused game loop does not drop a live
  game.
- Bounded callback queues and send queues; a game that stops reading does not
  grow memory without limit.
- Pipe ACL, process-id check and line-size limits; a refused or broken client
  cannot take the menu down.

### Themes and appearance

- Five built-in themes, an accent colour and per-control styling.
- Theme files with inheritance, a live themes folder and an in-app colour editor.
- Background pictures, rounded frames, custom icons and animated GIF support.
- Font files can be replaced; missing files are reported once.

### Extensibility

- Custom controls through `Control<T>` and `ControlAttribute<T>`.
- Code pages with immediate widgets, saved values and typed setting handles.
- Conditions in code (`ShowIf`, `EnableIf`) that combine with attribute
  conditions.
- Typed change events, `Watch`, `Snapshot`, config codes and a documented public
  API.

### Performance and reliability

- Source-generated settings metadata for trimming and Native AOT; the reflection
  fallback is disabled in trimmed and AOT apps.
- Frame-budget tests for hidden and open menus, sliders and code pages.
- Errors in draw handlers, frame handlers, panel bodies, change callbacks and
  Loaded/Closing handlers are reported and survived; an error in `OnClose` is
  reported as fatal.
- A log file that rolls over at its size limit; a throwing log handler does not
  break logging.
- Stress, fuzz, bridge, storage and lifecycle tests, plus opt-in tests against a
  real Windows desktop.

### Packaging

- NuGet packages: `Laniakea`, `Laniakea.Bridge` and `Laniakea.Templates`.
- Portable PDBs in the packages, `.snupkg` symbol packages and SourceLink, so a
  debugger can step into the library source.
- Package icon, README, license expression, third-party notices and the full
  license texts.
- Release builds are deterministic, with source paths mapped to `/_/`.
- GitHub Actions builds and tests every push, publishes tagged releases to
  nuget.org and deploys the documentation site.

### Documentation and samples

- Full documentation site with component pages, live demos, an API reference,
  guides for saving, themes, errors, performance, shipping and the bridge.
- Samples for a full menu, four genre-specific menus, a mock memory hook, a
  bridge-only game, a BepInEx plugin and embedding Laniakea UI in your own ImGui
  loop.
- `dotnet new laniakea` template that creates a working overlay menu.

### Upgrading from a preview

This is the first public stable release. If you used a 1.0.0 preview, note that
optional features are now off by default: `AutoSave`, `ConfigsPage` and
`ThemePage` are `false`, `ThemesFolder` is `null` and `PanicKey` is `Key.None`.
A preview-based menu should set the options it needs explicitly. The sample and
the template show the recommended setup.
