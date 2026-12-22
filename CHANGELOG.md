# Changelog

All notable changes to Laniakea UI, Laniakea.Bridge and the Laniakea.Templates
package. Newest first.

## Unreleased (1.7.0)

The last planned release. Laniakea UI is no longer maintained after 1.7.0.

### Check when you update

- **Breaking:** `Icon.Cog` is now `Icon.Gear`. Replace `Icon.Cog` with
  `Icon.Gear` in your code. Nothing else in the public API was removed or
  renamed.
- A single Unity vector or colour sent with `Publish` now arrives as `1,2,3`
  instead of `(1.0, 2.0, 3.0)`. A menu that shows the published text as it is
  shows the new form.
- The menu refuses `NaN` and infinity from the game and keeps the old value.
  Sliders and colours used to turn such a number into a valid one.
- An `OnMigrate` that returns `null` counts as failed: the settings file is kept
  as `settings.bad.json` and the defaults are used.
- The lowest Sidebar opacity is 50 %. A lower saved value is raised to it.

### Bridge

- Fixed: `Set` or `Publish` with a list of structs such as Unity's `Color` or
  `Vector3` could freeze the game and fill its memory (also in 1.6.0). A
  struct property that returns the same kind of struct (`Color.linear`,
  `Vector3.normalized`) is now left out; fields are sent as before.
- Fixed: a single Unity `Vector2`, `Vector3`, `Vector4`, `Color` or `Color32`
  passed to `Set` or `Publish` was sent as Unity's display text, which the menu
  couldn't read. It is now sent like a `System.Numerics` vector (`1,2,3`), which
  a 1.6.0 menu reads too.
- Fixed: `NaN` or infinity sent by the game with `Set` could end up in a setting
  and stop all saving until the value changed. The menu now refuses such a
  number, also inside a vector, list or object. It also refuses a value that is
  too large or can't be saved.
- `Set` and `Publish` no longer throw into the game or build huge messages. A
  value that is over the 1 MB line limit, has a getter that throws, or uses a
  collection as a dictionary key is not sent. The log says so once per name,
  and the connection stays open.
- A menu setting that can't be read or is too large no longer stops the other
  settings from reaching the game. The menu's log names it.
- `link.Problem` says when some settings didn't reach the game, also while
  connected. The menu shows **Incomplete** in its footer and on the log page.
- A menu setter that throws when the game changes its setting no longer stops
  later requests. The game is told the change was refused, without the
  exception's text.
- Hidden `[Saved]` values follow `[NotShared]` and `[NotSaved]` when the game
  connects, on every change and on resync, like other settings.
- `menu.Set(s => s.Fov, value)` and setting handles keep their order with
  `menu.Set(s => { ... })`: a later value no longer runs before it. A change
  made while the menu closes is no longer lost.

### Saving

- A value that can't be read stays in the settings file until its row is edited
  or reset, and the log names its key. Exception: a list or `[Saved]` value with
  `[NotSaved]` fields, or of a type that can't be checked for them, is left out
  on the next save, so its old content is gone.
- `[Saved]` values stored as `object` or another untyped value follow
  `[NotSaved]` and `[NotShared]` like lists do. If that can't be done safely,
  the value is neither shared nor saved, the log names its key, and the other
  settings are still saved.
- A settings file that is locked or that Windows won't let the menu read stays
  in place, and saving is off for that session. A damaged file is still kept as
  `settings.bad.json`.
- A `Saved<T>` value whose JSON converter throws keeps its old JSON, and the
  other values still load.
- An empty `[Text]` field (`null`) keeps its value without a warning at every
  start.
- New `Laniakea.KeepSettingsBackup` switch: keeps the previous settings file as
  `settings.json.laniakea.bak`. See "Saving: limits and recovery".
- A problem with loading the settings is logged even when the menu closes before
  its first frame.
- A theme that is too large to be read again is not saved. If a saved theme
  can't be loaded yet, your edits stay open.

### Configs and share codes

- When another program changed a config, saving over it or deleting it asks
  again. A config that changes during the save, or a damaged one, is not
  overwritten.
- If settings changed after the import preview, the menu asks you to paste the
  code again instead of importing it.
- Codes without keybinds also leave out keybinds inside hidden lists and
  dictionaries.
- A code can contain empty (`null`) values where the setting allows them.

### Drawing

- Text, input fields, square fills and dividers line up with screen pixels at
  every menu scale.
- Multi-line text fields are drawn and clicked in the right place when the menu
  isn't at 100 %.
- Thin lines filled as squares, such as a 1 px line in a custom layout, no
  longer disappear when the menu is drawn below 100 %.
- Exit app ignores a second click within 300 ms, so a double click doesn't close
  the app by accident.
- A picture whose size doesn't match its pixels is refused also at very large
  sizes.

### Native AOT and trimming

- `Queue<T>` can be saved.
- New analyzer warning LUI008 for saved types that trimmed and Native AOT builds
  can't handle.
- Saved collections nested more than six levels deep work. If JSON metadata is
  missing, the error names the setting.

### Documentation

- The guides were checked against the code. Saving is split into a main page and
  "Saving: limits and recovery", and a new guide covers share codes.
- The Showcase matches the real menu: working share codes, editable waypoints
  and a sentence on what each page shows.

## 1.6.0 - 2026-12-21

### Bridge protocol 4

The menu now sends `beat` while it is quiet (from its
send thread, so a menu that draws no frames for a while, such as during device
recovery or in a minimized attached host, keeps the game's settings), and a game
that agreed on protocol 4 drops a menu it hasn't heard from for 15 s, which
means its process or pipe is gone or stuck. Protocol 3
is still spoken both ways: a 1.5.x game with a newer menu (or the reverse)
agrees on 3, with no menu beats and no such timeout. The version is 1.6.0 for
this protocol change.

### Fixes

- Config codes without keybinds preserve binds inside dictionaries and omitted
  nested objects instead of resetting them.
- List change tracking retains unreported item replacements, reordering and
  nested sibling edits when settling an item-row change.
- Bridge compatibility aliases also work with generated JSON metadata and
  reflection disabled; serialization continues to use the JSON property name.
- Sliders retain exact integer limits supplied through `Ui.Slider`, clamp a
  rounded step to the upper limit, reach that limit even when it falls between
  grid points, and use double precision for intermediate
  calculations across large finite float ranges. Integer percentage parsing
  rejects overflowing input.
- Bridge (game side): `Set` and `Publish` send a `float` or `double` with every
  digit on .NET Framework and Mono too, where the default number text dropped
  some. Lists, maps and objects nest up to 64 levels, the limit both sides
  read, instead of turning into `null` after 8; an object that contains itself
  is `null` at the repeat. A `[JsonPropertyName]` that repeats another member's
  name no longer writes the key twice.
- Loading a config file without the keys of a list's items (an older file, or
  one edited by hand) keeps that list, as a config code does, instead of
  resetting the items' keybinds.
- The colour picker's Paste keeps the current opacity for a code without one
  (`#RGB`, `#RRGGBB`), as typing it does.
- The docs site needs Node.js 22.12 or newer.
- Settings files and configs: a `version` that isn't a whole number from 1 up
  (`"99"`, `99.5`, `2147483648`) is treated like a newer app's file: the menu
  says so and never overwrites it, instead of reading it as version 1. A
  `settings`, `menu`, `values` or `window` section that isn't a JSON object
  (`"settings": []`) is handled like an unreadable file (kept as
  `settings.bad.json`) instead of being read as empty and overwritten.
- Building an app (`Create`) writes nothing, also no temporary write-test file
  next to the exe; the write test runs when the app starts.
- A nested settings object set to `null` from code no longer breaks
  `Set(s => ...)`, autosave or config export: its rows are skipped until it is
  set again.
- `Snapshot()` called from another thread while the app is starting waits for
  the first copy instead of copying the settings while they load.
- While the overlay rebuilds its GPU device, queued work still runs, so a game
  connecting at that moment finishes the bridge handshake.
- A bridge name still held by a menu that is just closing (reported by Windows
  as in use or as access denied) is tried again five times, a second apart,
  before the bridge reports that it couldn't open.
- Sliders and whole-number `[Number]` rows round a value exactly between two
  steps up (away from zero), not to the even step.
- `Snapshot()` never waits for your code: during the start it returns the copy
  from before the start, and before the start, while a `Set` runs your change,
  the copy from before that change.
- `menu.Panels` is one list also when two threads use it first.
- A range slider with both handles on one spot keeps moving the handle the
  first `+`/`-` picked.
- `MenuShell.Open` finds a tab the way `ShowPage` does: the exact name, else
  the one tab that differs only in capitalization.
- Bridge (menu side): a `required` member with `[JsonPropertyName]` is read
  under either name from an older game; with neither it is still refused.
- Bridge (game side): `[JsonIgnore(Condition = ...)]` counts as it does in
  System.Text.Json (`WhenWritingNull`, `WhenWritingDefault`, `Never`). A list
  value that can't be built (under IL2CPP, a list type the game doesn't
  contain) names the reason in the link's warning.
- Bridge: a refused client (bad hello, wrong version or process id) gets its
  `error` line with a 1 s limit, so a client that never reads it no longer
  holds the listener. A send thread that outlived its 1 s join releases its
  queue when its blocked write ends (menu and game side). The game's 10 s
  startup limit and the 15 s silence limit also end the connection on .NET
  Framework, where a pipe read ignored its cancellation and waited forever.
- Bridge values: `[JsonPropertyName]` is honoured in both directions on the
  game side; dictionaries inside list items and `HashSet<T>`/`ISet<T>` cross
  the bridge; `byte[]` is a JSON array of numbers on both sides (the game
  still reads Base64 from an older menu); `link.Set` can change a `[Keybind]`
  as `"Key:Mode"` text or a `LinkBind`. A dictionary value that doesn't convert
  is refused instead of read as empty. The menu still reads member names from
  a 1.5.x game for members with `[JsonPropertyName]`.
- Code-page widgets: `ui.Slider` and `ui.Number` accept an empty or inverted
  range (`max` becomes `min`), so a `ref` value lands on `min` instead of
  throwing every frame. A `Saved<T>` slider writes a value it had to correct
  back and reports the change. `Ui.Dropdown` keeps `[Flags]` combinations.
- Sliders: a narrow track no longer throws; an `int` slider keeps whole numbers
  above 2^24 exact and refuses limits with no whole number between them (a
  row error, not a start-up crash). `[Number]` on `int` stays inside fractional
  limits; `NaN`/`Infinity` aren't accepted as typed numbers and a non-finite
  `Step` is refused. Range sliders with both handles on one spot can be
  dragged, and they move with `+`/`-` like the plain slider.
- Text: `maxLength` counts characters, not UTF-8 bytes, and limits what is
  typed: a longer value from code, a file or a config is shown and kept whole
  (typing can't make it longer) instead of being cut when it is drawn. Locked text areas,
  progress text, graph values and table cells are no longer translated.
  `[Progress]` on `int`/`double` keeps its precision; a graph of large constant
  values draws.
- Lists: values inside `[ListOf]` items are kept in range on load, `Set` and
  config codes; Reset on an item row works; a full check after an item edit
  doesn't report the list again, also for an item member with
  `[JsonPropertyName]` (unless code also changed the list directly: that change
  is still reported); `TitleFrom` must name a readable member
  (also LUI005). `[Saved]` lists of objects apply `[NotSaved]`/`[NotShared]`.
- Settings and configs: an explicit `null` loads and resets where it is a value
  (nullable numbers and `[Picture]`); a `string`, `Bind`, list or `[Saved]`
  object keeps its value, also against a config code; a
  code without keys keeps list-item keybinds; hotkeys of `[NotSaved]` rows are
  saved; `OnChange` follow-ups of a load settle in the same load; `values`
  entries without a registered `Saved<T>` survive a save. `Set`/`Setting`
  refuse read-only rows with an `ArgumentException`, and `Set("Name", 1)`
  converts into nullable numbers.
- Keys: a cleared Toggle bind turns off; the menu and panic keys never become
  a bind's key through a settings file, `Set` or a config code, also inside
  list items.
- Themes: `accent` is read in any case (two spellings are reported); an accent
  edited in the colour editor is the one drawn, and "Undo changes" puts the
  previous accent back. A dynamic dropdown opens with
  its highlight on the selected item.
- Pictures: a path like `/\server\share\x.png` is refused as a network path.
- Overlay: a fallback from a failed GPU to software rendering (WARP) is
  reported once per app, with its HRESULT in the log. A window handle reused by
  another process after the game closed is no longer followed.
- Audio: an OGG longer than about 23 minutes (48 kHz stereo; the message gives the file's own limit) is refused like a broken file
  instead of exhausting memory, and the length a file claims no longer decides
  how much is reserved up front; a failing audio device is reported once and
  stops its sounds instead of ending the process; the sound thread then waits
  for the next request instead of retrying every 15 ms.
- Docs: the thread contract of `menu.Settings`, `Setting` handles for hot
  loops, the order of bridge events, the thread `Log.Written` runs on, and
  the bridge's thousands separators.

## 1.5.1 - 2026-12-19

- Report the final settings write only after the writer retires: a timeout is
  not a disk error, and a newer settings schema remains a load-only warning.
- Separate a safe support summary from explicit full-path and raw-log copies,
  and show the actual Bridge connection state while waiting.

- Select an exact tab name before falling back to an unambiguous case-insensitive match.
- Preserve the previous settings file if a snapshot cannot be serialized, and surface
  load and save failures in the app log and in overlay notifications.
- Clarify window resizing versus UI scaling, hiding versus exiting, and the behavior
  of the BepInEx example when the game restarts.
- Live startup and Bridge connection verified with `1.5.1-rc.3` in CloverPit
  (Mono) and Bloodshed (IL2CPP). Individual setting changes were not tested.


## 1.5.0 - 2026-12-17

### Audit hardening

- Retire the settings writer before a closed menu releases its ownership. Late
  edits to that closed instance remain local. Preserve the selected on-disk
  config identity, explicit saved nulls and recover gracefully from invalid JSON.
- Keep host-owned ImGui state intact, retry initial fonts and finish attached
  frames safely before releasing textures referenced by their draw data.
- Reject recursive list schemas with a diagnostic; keep undo snapshots in the
  control's codec and disambiguate UI/Bridge identities for hidden members.
- Find rows in unopened nested `[ListOf]` editors and reveal their owning
  items on selection. Shared item edits, Undo and Redo send the outer list
  to the connected game.
- Honor `[NotShared]` and `[NotSaved]` inside list items, and prevent imports
  or game requests from overwriting protected lists with mismatched items.
- When following a process by name, ID or Bridge, follow a replacement visible
  window of that process if the tracked window becomes hidden. A minimised
  window waits for restore; a fixed `TargetWindow` stays fixed.
- Align generated JSON and callbacks with supported inheritance and attribute
  visibility; fix callback selection across referenced assemblies.
- Bound Bridge, file-log and audio backlogs, and keep queued callbacks scoped
  to their peer. The wire protocol version is unchanged.
- Verify exact package bytes from isolated feeds, a separate process Bridge
  round trip and the extracted ZIP; correct package and integration docs.

- Runtime `Translate`, `NotificationCorner`, `Theme` and `Pages` changes wait
  for the final save when they arrive late, like late `Set` calls.
- Translation callbacks run outside the translation cache lock, and a result
  from the old translator is not cached after a translator change.
- Closing drops queued audio requests and rejects new work for that menu. If
  the device stalls, closing stops waiting and the audio worker cleans up when
  the device returns.
- Theme updates are applied in menu-thread order, and dirty `Saved<T>` values
  are included in the final save even when no render frame runs after the edit.
- The Bridge reports changes only for settings it accepted. JSON collections
  preserve 64-bit integer values and setting handles do not reuse mutable reads.
- The docs explain when a Bridge is needed, how to build a Mono plugin and ship
  a menu, and how to keep local candidate packages separate from stable NuGet.
- The game side caps distinct setting, warning and missing-setting names per
  connection at 10,000, matching the menu side.
- Recovery idle frames no longer inflate the next frame's delta time.
- A picture picker that throws reports the error instead of crashing its
  background thread.
- `global.json` stays on .NET 10, and the
  documentation matches the measured allocation numbers, `link.Problem`, the
  two value codecs, the source-build SDK and the overlay loop order.

## 1.4.0 - 2026-12-17

Replaces the unpublished 1.3.1: it adds public API (`KeyboardNavigation`,
`Clipboard.TrySetText`, runtime `Translate` and `NotificationCorner`), so it is a minor release.

- The overlay draws at most `LaniakeaOptions.MaxFrameRate` frames a second (120 by
  default, 0 for no cap), so a 240 Hz or faster screen doesn't make it take more time from the game.
  The cap waits with a high-resolution timer instead of spinning.
- The game side says once why it can't connect when Windows refuses access to the
  menu's pipe (one of the two runs as administrator) or the pipe fails another way,
  and sets `link.Problem`, instead of retrying silently.
- `link.Dispose()` ends a connected link's read through cancellation too, not only by
  closing the pipe, so a plugin reload leaves no thread behind on runtimes where closing doesn't end a blocked read.
- A settings flush waits only for the writes queued before it, not for writes queued later.
- `link.Get<T>` parses a number, bool, enum, vector or string once per change and keeps it, so
  reading a setting every frame allocates nothing. `link.Setting<T>(name, fallback)` returns a
  handle whose `Value` also skips the name lookup. Lists are still parsed on every read.
- Settings that don't convert no longer throw and catch an exception on the way, on either side;
  enums backed by `ulong` also accept names and numbers above `long.MaxValue`.
- `Publish`, `Set` and `Note` build their warning texts only when there is something to warn about,
  and lines with nothing to escape are joined without a builder.
- The game and menu agree on the highest wire format both speak. Both speak only format 3 today, so
  nothing changes for 1.4 pairs; a later release can keep talking to this one.
- `tests/Shared/wire-vectors.txt` holds wire cases that the menu's and the game side's tests both check.
- The source generator emits one output per generated file, so an edit to one settings class
  re-emits only that class's file instead of every file.
- `menu.Set(s => s.Fov, v)`, `menu.Set("Fov", v)` and `Setting(...).Set(v)` keep one waiting change
  per setting: a newer value replaces the waiting one, so a game loop that sets a value every frame
  never grows the menu's queue. `Set(s => ...)` still queues every call.
- The app's lifecycle moves only along a fixed table (`LifeTransitions`); any other move, such as
  closing an app that never started, throws instead of passing silently.
- Architecture tests keep the overlay behind the host and keep persistence, the model, rendering,
  audio and the bridge from reaching up; the game-side assembly references only `netstandard`.
- New documentation pages: thread model (owners and lock order), threat model and design decisions;
  `ARCHITECTURE.md` maps every rule to the tests that hold it.
- Releases attest build provenance for the packages and the zip; Dependabot keeps NuGet packages,
  the docs' npm packages, the .NET SDK and Actions current (actions pinned by commit SHA); CI runs
  the headless benchmarks, the package/template smoke check and keeps the report.
- Protect newer settings and config files from being overwritten. Reject
  oversized exports and show pending or failed writes in the footer.
- Undo imports, config loads and dependent changes together with hotkeys.
  Import previews compare normalized values and include shortcut changes.
- Isolate event listeners, publish snapshots at frame boundaries and bound
  shutdown work. Dispose releases a bridge even before startup.
- Search translated text and list entries, navigate beyond eight matches
  and open collapsed options. Keep the keyboard selection when live results
  change. Long labels keep space for the options button.
- Improve muted text contrast, keyboard focus and controller navigation.
  Show conflicting shortcuts and bridge diagnostics on the Log page, with
  a copyable connection summary that omits settings and traffic.
- Use one Bridge format. Install the game plugin and menu from the same mod release;
  outdated combinations get a plain-language message. Built-in menu actions stay local.
- General keyboard navigation is off by default. Enable it under **Settings → Input**
  when available, or through the app's keyboard navigation option. Text entry and
  search still use arrow keys while focused.
- Check NuGet templates and Windows publish outputs in CI and the release build, and
  documentation examples in CI. The stable installation guide remains pinned to the public release.
- Add a standalone first-UI walkthrough and a runnable BepInEx Mono starter.
  An attached menu must be disposed on its render thread, or closed with
  `Stop()` while the host continues drawing.

- New: `menu.Translate` and `menu.NotificationCorner` change the translation
  and the notification corner while the menu runs, from any thread, without a
  restart. Until now both were `LaniakeaOptions` start values only.

## 1.3.0 - 2026-12-11

The first release on nuget.org since 1.0.1: it carries everything from 1.1.x,
1.2.0 and 1.2.1 below (none of those reached nuget.org), plus:

- New, experimental: `LaniakeaOptions.FlipModelSwapChain`. Laniakea UI's own
  overlay draws through a flip-model swap chain that DirectComposition puts on
  the window (premultiplied alpha), so the compositor copies less each frame.
  Off by default; the sample turns it on with `--flip`. New dependency:
  Vortice.DirectComposition 3.5.0 (MIT).
- Hotkeys, binds and config keys: a key tapped between two frames (down and up
  before the next frame) now counts instead of being missed. `Keys.IsDown`
  reports such a tap as down once.
- Tests: the bridge's pause-Poll test waits until the game has settled on the
  menu's last value, so a slow runner can't fail it.

## 1.2.1 - 2026-12-11

Local patch release. The first NuGet publication containing these changes was 1.3.0.

- Tests: the open-menu allocation test takes the best of three measurements,
  so a second ticking over in the sample's Uptime label can't fail it.
- MockMemory sample: the hook loop runs at its real tick rate (1 ms timer
  resolution and a steady clock instead of `Sleep(16)`), so the aimbot and the
  ESP reach circle move smoothly instead of in ~32 jumps a second; no recoil
  writes the stock recoil back when it is turned off.

## 1.2.0 - 2026-12-11

Reliability release for the bridge, saving and rendering.

- Bridge: a setting changed again by its `OnChange` handler now reports the
  value it ends on, the connect handshake's `ready` line survives a full queue,
  and the menu warns when the game stops reading, with the number of dropped
  presses. `Poll` coalesces changes per setting, each link has its own clamped
  heartbeat, `link.Set` floods are coalesced, notes are capped at 5 per second,
  and queued work runs on a frame budget. Past 10,000 pending callbacks, log
  lines and presses are dropped before changes; lifecycle callbacks are never
  dropped.
- Robustness: `Dispose` joins its threads and is safe to call twice, settings
  and configs are flushed before replacing the old file, configs named after a
  Windows device save with a trailing `_`, and CI covers .NET Framework 4.8.
- Performance: the source generator works once per compilation, sound sleeps
  while silent and applies volume while mixing, and the overlay shaders ship
  precompiled (no `Vortice.D3DCompiler` or `d3dcompiler_47.dll` needed).
- Overlay: ImGui draw callbacks and the reset-render-state marker now run, and
  a HUD panel with `FrameWhenClosed = false` no longer jumps when the menu
  closes.
- Compatibility: controls, popups, animations and buttons use their own menu's
  context. No public API changed.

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
