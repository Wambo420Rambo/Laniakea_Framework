---
title: Search, undo and reset
description: The menu's search box (Ctrl+K), Ctrl+Z and Ctrl+Y and their history, and setting one row or every row back to its default.
---

# Search, undo and reset

<p className="ref-header">Namespace <code>Laniakea</code> · <code>src/Laniakea/Model/SearchIndex.cs</code>, <code>src/Laniakea/Model/UndoHistory.cs</code>, <code>src/Laniakea/Model/ChangeTracker.cs</code></p>

Every Laniakea UI menu has a search box, Ctrl+Z, Ctrl+Y and reset, with nothing to set up.
They work on every row the settings class makes, nested cards, `[ListOf]`
items and custom controls included. Each can be turned off with
[`LaniakeaOptions.MenuParts`](./options.mdx#menu-frame) (`Search`, `Undo`,
`ResetOnRightClick`).

## Search

Press **Ctrl+K** (or click the search box in the sidebar) and type.

| What is searched | How it ranks |
|---|---|
| Page names | Scored like labels, plus a small bonus: a page wins over a setting with the same kind of match, but a setting whose label *starts with* the text still comes before a page that only *contains* it. |
| Setting labels, options under a cog included | The whole label starting with the text ranks highest, then a word starting with it, then a match inside a word. |
| Card titles | "filters" finds every row of the *Filters* card. |
| `Description` texts | From 3 characters on, below label matches. |

- Matches ignore case. Ties keep menu order.
- Search follows the active language, including translated
  descriptions. Scroll with the wheel or arrow keys to reach later matches.
  Selecting a result expands its parent options and list entry.
- **Since 1.5.0:** Search finds rows in nested `[ListOf]` editors before the
  list has been opened. Selecting a result opens all containing items and
  the option cogs needed to bring the row into view.
- Rows and cards hidden by `ShowIf` are left out. A nested list result is also
  left out when a containing row or item is hidden by a condition.
- **Up**/**Down** pick a result, **Enter** jumps to it (page, tab and card),
  **Esc** clears the box.
- Pages added or removed at run time are found at once.

## Undo and redo

**Ctrl+Z** takes back the last change while the menu is open and you are not
typing or setting a key. A notification says what was undone ("Undid Fov",
or "Nothing to undo").

**Ctrl+Y** (or **Ctrl+Shift+Z**) brings back what Ctrl+Z took back, one step
at a time, newest first ("Redid Fov", or "Nothing to redo"). A redone step can
be undone again.

| Goes into the history | Doesn't |
|---|---|
| Your edits in the menu (`ChangeReason.User`) | Loading the settings file |
| A reset, of one row or of everything (`Reset`) | Startup autoload |
| Named config loads and accepted imports | `menu.Set` and `Setting.Set` from code |
| | Changes from the game (`link.Set`) |

- The history keeps the last **32** entries.
- Changes to the same single row less than a second apart (a slider drag) are
  one entry, which goes back to the value before the first one.
- A reset is always its own entry, so Ctrl+Z after a reset brings back just
  what the reset changed.
- A change an `OnChange` method makes in reaction is part of the same entry
  as well. An import is one step that restores the original values and hotkeys.
- Undone values go through the usual path: `Changed` fires with
  `ChangeReason.Undo`, and the file is saved. Redone values fire with
  `ChangeReason.Redo`.
- What can be redone is given up by your next edit, a reset or a loaded
  config, as in any editor. `menu.Set` and changes from the game keep it, so a
  game loop that sets a value every frame doesn't break redo.
- `MenuParts.Undo` turns both keys on or off.

## Keyboard and controller

General keyboard navigation is off by default, so game input doesn't navigate the
overlay. Set `KeyboardNavigation = true` in `LaniakeaOptions` to start opted in,
or set `menu.KeyboardNavigation` at runtime to apply the choice on the next
frame. The runtime flag isn't saved automatically. To offer an in-app
switch, save a boolean in your app settings (if you want it remembered) and
apply both its initial value and changes to `menu.KeyboardNavigation`. With the
standalone overlay open, use Tab or the arrow keys to move focus, Space to
activate a focused button and Page Up or Page Down to scroll a page.
On a focused slider track use the numeric keypad plus and minus keys.
An XInput controller can move focus with the D-pad, activate with A, cancel
a popup with B and adjust a focused slider with the shoulder buttons.
Text entry, Ctrl+K and search-result arrows, key capture and configured shortcuts
still work when general keyboard navigation is off. With `Attach`, the option
controls Laniakea UI's own navigation shortcuts; the host owns ImGui's navigation
flags and supplies input events.

## Reset

| Action | Effect |
|---|---|
| Right-click a row's **label** | That row goes back to its default. A notification says "*Fov* is back to its default (Ctrl+Z to undo)". |
| **Reset** in the footer, then **Confirm** within 3 s | Every saved setting and every row hotkey goes back to its default. |

- The default is the value a new settings object has: the field initialiser.
  Resetting needs a public parameterless constructor on the settings class.
- Only saved rows of your settings class can be reset by right-click, and
  only while they are enabled. Laniakea UI's own Theme and Configs rows have their
  own **Reset theme**.
- `Changed` fires with `ChangeReason.Reset`.

## See also

- [The menu app](./menu-app.mdx#events): `ChangeReason`.
- [Saving](./saving.mdx) · [Components](../components/index.mdx)
