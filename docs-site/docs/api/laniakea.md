---
title: Laniakea UI API reference
sidebar_label: Laniakea UI
description: Declared API members and types in the Laniakea package, generated from its XML documentation.
---

# Laniakea API reference

:::note Source reference
This reference is generated from the repository build, not the [stable NuGet packages](../getting-started/installation.md). When `main` is ahead of the published packages, this reference can include unreleased APIs. Regenerate with `dotnet run --project tools/ApiDocs`; don't edit these pages by hand.
:::

Generated from `Laniakea.xml` by `dotnet run --project tools/ApiDocs`.
Entries cover exported types and their declared API, plus offered extension hooks; entries without a hand-written XML
comment are marked as gaps instead of being silently omitted.

## Coverage

| Public types | Types with docs | Public members | Direct XML docs | Generated/implicit | Gaps |
|---:|---:|---:|---:|---:|---:|
| 106 | 106 | 988 | 931 | 57 | 0 |

## Types

## Laniakea.Bind

public sealed class Bind

A key with a mode. Put `[Keybind]` on a `Bind` field and the row
shows the key and a mode button (Hold, Toggle, Always, Off); read
`IsActive` from any thread.

```csharp
[Keybind] public Bind AimKey = new(Key.Mouse5, BindMode.Hold);
            ...
            if (settings.AimKey.IsActive) { ... }
```

Toggle presses are counted by the menu each frame, so a Toggle bind only
works while it is a row in the running menu. No bind is active while the
user types in a text box or sets a keybind, so typing "e" in a name
doesn't fire it. With a `Target` and `KeysOnlyWhenTargetFocused`
(the default), Hold and Toggle binds only react while the game or the
menu is in front, so a held key in another app does nothing; an Always
bind stays on. Read it through your settings object each time: Load,
Reset and configs put a new `Bind` in the field.

### Members

#### `public Bind()`

A bind with no key (None), held mode.

#### `public Bind(Laniakea.Key key, Laniakea.BindMode mode = Hold)`

A bind on `key` that works as `mode` says.

#### `public bool IsActive { get; }`

True when the bind is on right now. Safe from any thread.

#### `public Laniakea.Key Key { get; set; }`

The key or mouse button. None turns the bind off.

#### `public Laniakea.BindMode Mode { get; set; }`

How the key works: hold, toggle, always on or off.

#### `public string ToString()`

_Inherited documentation (`<inheritdoc/>`)._

## Laniakea.BindMode

public enum BindMode

How a `Bind` decides whether it is active.

### Members

#### `public const Laniakea.BindMode Always`

Always active; the key does nothing.

#### `public const Laniakea.BindMode Hold`

Active while the key is held down.

#### `public const Laniakea.BindMode Off`

Never active.

#### `public const Laniakea.BindMode Toggle`

Each press switches it on or off.

## Laniakea.ButtonAttribute

public sealed class ButtonAttribute : Laniakea.ControlAttribute

A button that calls a public method with no parameters. Without a
`Label` the button fills the row; with one,
the label is on the left and the button on the right.

```csharp
[Button("Copy config")] public void CopyConfig() { ... }
[Button("Reload", Label = "Sounds")] public void ReloadSounds() { ... }

```

The method runs on the menu's render thread, so keep it short and hand
longer work to your own thread. If it throws, the menu shows the message
as a notification and keeps running.

### Members

#### `public ButtonAttribute(string text = "", int line = 0, string file = "")`

A button that calls a public method with no parameters. Without a
`Label` the button fills the row; with one,
the label is on the left and the button on the right.

```csharp
[Button("Copy config")] public void CopyConfig() { ... }
[Button("Reload", Label = "Sounds")] public void ReloadSounds() { ... }

```

The method runs on the menu's render thread, so keep it short and hand
longer work to your own thread. If it throws, the menu shows the message
as a notification and keeps running.

#### `public bool Confirm { get; set; }`

Asks "Click again" before running (for things that can't be undone).

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public Laniakea.Key Hotkey { get; set; }`

A key that presses the button from anywhere, menu open or not. The row shows the key; the user can rebind it.

#### `public Laniakea.ButtonStyle Style { get; set; }`

Its look; `Auto` is accent when it fills the row, plain beside a label.

#### `public string Text { get; }`

Text on the button. Defaults to the method name in words.

## Laniakea.ButtonPress

public sealed class ButtonPress

A `[Button]` was clicked (or its hotkey pressed). Set `Handled`
to skip the button's own method (for example when a game mod runs it instead).

### Members

#### `public bool Handled { get; set; }`

Set to true to skip the button's method.

#### `public string Label { get; }`

The text on the button.

#### `public string Name { get; }`

The method's name, with its card in front for a nested settings object ("Aim.Reset").

## Laniakea.ButtonStyle

public enum ButtonStyle

How a button looks: `[Button("Delete all", Style = ButtonStyle.Danger)]`.

### Members

#### `public const Laniakea.ButtonStyle Accent`

The main action: accent-tinted.

#### `public const Laniakea.ButtonStyle Auto`

Laniakea picks: accent for a full-width button, plain beside a label.

#### `public const Laniakea.ButtonStyle Danger`

Something that deletes or can't be undone: red.

#### `public const Laniakea.ButtonStyle Plain`

A plain button.

#### `public const Laniakea.ButtonStyle Success`

Something that saves or confirms: green (the theme's Mint, like a success notification).

## Laniakea.ButtonView

public static class ButtonView

The one flat button look, in a `ButtonStyle`.

### Members

#### `public static bool Draw(Laniakea.ControlContext context, Laniakea.Rendering.Rect area, string text, string part, Laniakea.ButtonStyle style)`

Draws the button and returns true on the frame it is clicked.

## Laniakea.ChangeReason

public enum ChangeReason

Where a change to a setting came from.

### Members

#### `public const Laniakea.ChangeReason Code`

Your code changed it with `Set`.

#### `public const Laniakea.ChangeReason Config`

The user loaded or imported a config.

#### `public const Laniakea.ChangeReason Game`

The game changed it through the bridge (`link.Set`, see `AllowGameChanges`).

#### `public const Laniakea.ChangeReason Load`

The settings file was read at start-up.

#### `public const Laniakea.ChangeReason Redo`

The user pressed Ctrl+Y (or Ctrl+Shift+Z) in the menu and got back what Ctrl+Z took back.

#### `public const Laniakea.ChangeReason Reset`

The user pressed Reset, or right-clicked a row to set it back to its default.

#### `public const Laniakea.ChangeReason Undo`

The user pressed Ctrl+Z in the menu.

#### `public const Laniakea.ChangeReason User`

The user edited a row in the menu or pressed a row's hotkey.

## Laniakea.Clipboard

public static class Clipboard

Plain text to and from the Windows clipboard (ImGui's own clipboard elsewhere, for tests). From any thread.

### Members

#### `public static string GetText()`

The clipboard's text, or empty if it holds none.

#### `public static void SetText(string text)`

Puts `text` on the clipboard.

#### `public static bool TrySetText(string text)`

Puts text on the clipboard, or returns false if it could not be written.

## Laniakea.ColorAttribute

public sealed class ColorAttribute : Laniakea.ControlAttribute

Colour swatch and picker for a `Vector4` (RGBA, 0–1).

### Members

#### `public ColorAttribute(int line = 0, string file = "")`

Colour swatch and picker for a `Vector4` (RGBA, 0–1).

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

## Laniakea.ConfigCodes

public sealed class ConfigCodes

Settings as one short code to paste anywhere (Discord, a forum post), the
same codes as the Configs page's Export and Import:
`CFG1-<app>-<data>-<checksum>`. Reach it through
`Config`.

```csharp
var code = menu.Config.ToCode();
            var result = menu.Config.FromCode(text); // result.Applied, or result.Problem
```

### Members

#### `public Laniakea.ConfigResult FromCode(string code)`

Checks `code` and, if it is good, applies it: between
frames while the menu runs, every value kept in range, names this app
doesn't have skipped, then saved. When the code is bad (another app's,
cut off, damaged, over 64 KB), nothing changes and the result says why.
Plain JSON from older versions' Export is read too.

#### `public IReadOnlyList<string> Preview(string code)`

The labels of the settings `code` would change, or an empty list if it is bad or changes nothing.

#### `public string ToCode(bool includeKeys = false)`

The current settings as a code. Rows marked `NotSharedAttribute`
are left out, and key binds too unless `includeKeys`.
Values are read as they are now; call it from a handler for an exact moment.

- `InvalidOperationException`: No settings can be shared or the code would exceed the import limits.

## Laniakea.ConfigResult

public sealed class ConfigResult

What `FromCode` did: applied the code, or why not.

```csharp
var result = menu.Config.FromCode(text);
            if (!result.Applied) LaniakeaMenu.Notify(result.Problem!, NoticeKind.Error);
```

### Members

#### `public bool Applied { get; }`

True for accepted codes, including queued work. ToString reports progress.

#### `public string? Problem { get; }`

What is wrong with the code (another app's, cut off, damaged, too big), or null when accepted.

#### `public string ToString()`

Queued, Unchanged, Applied (including skipped counts), or the failure message.

## Laniakea.Control

public abstract class Control

Draws the control on the right of a row. Derive from `Control<T>`,
where `T` is the type of field the control edits.

### Members

#### `public bool FillsCard { get; }`

For a `Wide` control that is the card's content: as the
first row of a card with a heading, its `Bounds`
start at the heading line, so it can put things beside the heading
(like the Aim point card's profile chip), and the card doesn't fold.
False (the default): it sits under the heading like any row.

#### `public virtual float Height(Laniakea.Theme theme)`

Height of the control in pixels. One row by default.

#### `public bool Hidden { get; }`

Saved but never shown on a page, like `[Saved]`: the row stays in the
settings file and in configs.

#### `public bool ReadOnly { get; }`

True for a control that only reads its member: a get-only property or a
readonly field is then fine.

#### `public bool Saved { get; }`

Written to the settings file and to configs. False for a control that is
only an action or a view (buttons, labels, separators).

#### `public bool Wide { get; }`

True for a control that takes the whole width of the card, with no label.

## Laniakea.ControlAttribute

public abstract class ControlAttribute : Attribute

Base class for every control attribute (`[Toggle]`, `[Slider]`, …).
A member with a control attribute becomes one row: label on the left,
control on the right. Custom controls derive from this too, paired with a
`Control<T>` that draws them.

### Members

#### `public ControlAttribute(int line, string? file = null)`

Base class for every control attribute (`[Toggle]`, `[Slider]`, …).
A member with a control attribute becomes one row: label on the left,
control on the right. Custom controls derive from this too, paired with a
`Control<T>` that draws them.

#### `public abstract Laniakea.Control CreateControl(Type valueType)`

Makes the control that draws this row. Called once per member when the
menu is built; `valueType` is the member's type.
To reject a member, throw a `NotSupportedException` with a
short reason; Laniakea UI adds which member it was and stops at start-up.

#### `public virtual Laniakea.Control CreateControl(Type valueType, object owner)`

Makes the control with the object the member belongs to in reach, for
a control that reads other members (a dropdown whose items come from a
property). By default it calls `CreateControl`.

- `valueType`: The member's type.
- `owner`: The settings object (or nested settings object) the member is on.

#### `public string? Description { get; set; }`

One line of help, shown when the mouse rests on the label, and found by search.

#### `public string? EnableIf { get; set; }`

Like `ShowIf`, but the row stays visible, dimmed and locked, while the member is false.

#### `public string? Label { get; set; }`

Row label. Defaults to the member name in words (`VisibleOnly` → "Visible only").

#### `public int Line { get; }`

Source line, filled in by the compiler. Rows appear in file order.

#### `public string? OnChange { get; set; }`

A method of the settings class to call when this setting changes, from
the menu or anywhere else: `OnChange = nameof(FovChanged)`. It may
take no parameters or the new value (`void FovChanged(float fov)`).
It runs on the menu's thread, so keep it quick.

#### `public string? OptionsOf { get; set; }`

Moves the row under another row's gear (⚙ beside that row's
label): `OptionsOf = nameof(Esp)`. The options show, indented
under it, while the gear is open.

#### `public string? ShowIf { get; set; }`

Shows the row only while a bool member is true: `ShowIf = nameof(Esp)`.
Start with `!` for the opposite: `ShowIf = "!" + nameof(Esp)`.

## Laniakea.ControlAttribute&lt;TControl&gt;

public abstract class ControlAttribute&lt;TControl&gt; : Laniakea.ControlAttribute where TControl : Laniakea.Control, new()

The quickest way to add your own control: one line declares its attribute.

```csharp
public sealed class ColorWheelAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute<ColorWheelControl>(line, file);
            [ColorWheel(Label = "Tint")] public Vector4 Tint = new(1, 0, 0, 1);
```

Each row gets its own control. The member's type must be the control's `T`.

- `TControl`: The control to draw, with a public parameterless constructor.

### Members

#### `public ControlAttribute<TControl>(int line, string? file = null)`

The quickest way to add your own control: one line declares its attribute.

```csharp
public sealed class ColorWheelAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute<ColorWheelControl>(line, file);
            [ColorWheel(Label = "Tint")] public Vector4 Tint = new(1, 0, 0, 1);
```

Each row gets its own control. The member's type must be the control's `T`.

- `TControl`: The control to draw, with a public parameterless constructor.

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

## Laniakea.ControlContext

public struct ControlContext

Everything a `Control<T>` needs to draw one row's control:
where to draw, how to make areas clickable, a popup on top of the menu,
key capture, and a way to report in-place changes.

### Members

#### `public Laniakea.Rendering.Rect Bounds { get; }`

The control's area: right side of the row, `Height` tall.

#### `public bool CapturingKeys { get; }`

True while this control is capturing keys (see `StartKeyCapture`).

#### `public void Changed()`

Reports that the setting changed. Only needed when the control edits
an object in place; a new value passed back through `ref` is
noticed automatically.

#### `public Laniakea.ControlContext Child(Laniakea.Rendering.Rect bounds, string id)`

A context for a part of a composite control, drawn in
`bounds` with its own `id`: a child can
open its own popup, capture keys and type, separately from its parent and
from the other children. Use a different `id` for each part.

#### `public bool Clicked(Laniakea.Rendering.Rect area, out bool hovered, out bool rightClicked, string part = "")`

The same, and `rightClicked` is true on the frame the
right button goes down over `area`.

#### `public bool Clicked(Laniakea.Rendering.Rect area, out bool hovered, string part = "")`

Makes `area` clickable. Returns true on the frame the
left mouse button goes down over it. Pass a different
`part` for each clickable area of one control.
Nothing under an open popup can be clicked.

#### `public void ClosePopup()`

Closes this control's popup if it is open.

#### `public bool Enabled { get; }`

False while the row is locked by its `EnableIf`: the painter draws
dimmed and nothing can be clicked or typed in.

#### `public bool Held(Laniakea.Rendering.Rect area, out bool hovered, string part = "")`

True while the left button, pressed over `area`, is
still held, even when the mouse has moved off it. For sliders.

#### `public string Id { get; }`

Id unique to this row.

#### `public bool IsKeyDown(Laniakea.Key key)`

True while `key` is held, anywhere in Windows.

#### `public bool IsReserved(Laniakea.Key key)`

The menu and panic keys. They can't be bound to settings.

#### `public string Label { get; }`

The row's label (a wide control draws its own), or "" outside a row.

#### `public Vector2 Mouse { get; }`

Mouse position in screen pixels.

#### `public void OpenPopup()`

Opens this control's popup (closing any other). A locked row can't open one.

#### `public Laniakea.Rendering.Painter Painter { get; }`

Draws shapes, text and icons. Text uses the theme fonts (`TextStyle`).

#### `public Laniakea.PopupContext Popup(Laniakea.Rendering.Rect area)`

Draws this control's popup in `area`, on top of the
whole menu. Call it every frame while `PopupOpen`, inside a
`using`, and lay the content out from `Bounds`.
A click outside the popup or Esc closes it.

```csharp
if (context.PopupOpen)
{
    using var popup = context.Popup(area);
    if (popup.Clicked(option, out var hovered, "0")) { value = 0; popup.Close(); }
}

```

#### `public bool PopupOpen { get; }`

True while this control's popup is open. Only one popup is open at a time.
A row disabled by its `EnableIf` reports false, so a popup opened before the
row was locked is not drawn (and so closes) and can't be interacted with while it dims.

#### `public void StartKeyCapture()`

Starts capturing keys for this control. While capturing, the menu key
does not hide the menu. Call `StopKeyCapture` when done.

#### `public void StartTyping(string text, string part = "")`

Opens a click-to-type box holding `text`, all selected.
Draw it with `TypeBox` every frame while `Typing`.

#### `public void StopKeyCapture()`

Stops waiting for a key (started with `StartKeyCapture`).

#### `public bool TextArea(Laniakea.Rendering.Rect area, ref string text, string placeholder = "", int maxLength = 1000, string part = "")`

A text box of several lines filling `area`, in the
theme's field style; Enter starts a new line. Returns true on the
frames the text changed. `maxLength` is the longest
text that can be typed, in characters; a longer value is shown and kept whole.

#### `public bool TextField(Laniakea.Rendering.Rect area, ref string text, string placeholder = "", int maxLength = 64, string part = "")`

A one-line text box in `area`, drawn in the theme's
field style. Returns true on the frames the text changed. While it
has the keyboard the menu key types like any other key (the panic key
still closes the app). `placeholder` shows while empty.
`maxLength` is the longest text that can be typed, in characters;
a longer value is shown and kept whole.

#### `public Laniakea.Theme Theme { get; }`

The theme to draw with.

#### `public void TogglePopup()`

Opens this control's popup, or closes it if it is open (a second click on the field).

#### `public bool TypeBox(Laniakea.Rendering.Rect area, out string typed, string part = "", int maxLength = 32)`

Draws the open click-to-type box in `area`. Returns
true once, with the text, when the user presses Enter or clicks away.
Esc closes it without a result. `maxLength` is the
longest text in characters.

#### `public bool Typing(string part = "")`

True while the click-to-type box `part` is open (see `StartTyping`).

#### `public Laniakea.ControlContext Within(Laniakea.Rendering.Rect bounds)`

The same control with smaller `bounds`, to draw another
control inside part of this one (the Bind row draws a keybind chip and a mode button).

## Laniakea.Control&lt;T&gt;

public abstract class Control&lt;T&gt; : Laniakea.Control

A control that edits a field of type `T`.

### Members

#### `public Control<T>()`

_Implicit parameterless constructor._

#### `public abstract void Draw(Laniakea.ControlContext context, ref T? value)`

Draws the control inside `Bounds` and handles
input. Change `value` to change the setting.

#### `public virtual bool FromJson(System.Text.Json.Nodes.JsonNode json, ref T? value)`

Reads a saved value into `value`. Return false if
`json` doesn't fit; the setting then keeps its default.

#### `public virtual void Sanitize(ref T? value)`

Puts `value` back inside what the control allows (a
slider's range, an offered option). Runs after a value is loaded from a
file, a config or a code, and after your code changes settings with
`Set`. Nothing by default.

#### `public virtual System.Text.Json.Nodes.JsonNode? ToJson(T? value)`

How the value is written to the settings file. The default handles
numbers, bools, strings, enums (by name), `Vector4` and plain
classes or structs with public fields. Override both this and
`FromJson` for a value that can't be saved that way.

## Laniakea.CustomIcons

public static class CustomIcons

Your own icons, by name, from picture files. Give them to pages and cards
with `IconName`, to code pages with `Add`, or draw
them with `Icon`.
Draw them white on a transparent background: they take the colour they
are drawn with, like Laniakea UI's own icons.

```csharp
CustomIcons.Add("skull", "icons/skull.png");
            [Page("Kills", IconName = "skull")]
```

### Members

#### `public static void Add(string name, string picturePath)`

Makes `name` draw `picturePath` (PNG, JPG, BMP or GIF). Adding a name again replaces it.

#### `public static bool Has(string name)`

Whether `name` was added.

#### `public static void Remove(string name)`

Forgets `name`; pages using it show their `Icon` again.

## Laniakea.DateAttribute

public sealed class DateAttribute : Laniakea.ControlAttribute

A date field for a `DateOnly` or `DateTime` that opens a month
calendar. On a `DateTime` the time of day is kept.

```csharp
[Date] public DateOnly Expires = new(2027, 1, 1);
```

### Members

#### `public DateAttribute(int line = 0, string file = "")`

A date field for a `DateOnly` or `DateTime` that opens a month
calendar. On a `DateTime` the time of day is kept.

```csharp
[Date] public DateOnly Expires = new(2027, 1, 1);
```

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

## Laniakea.DrawContext

public struct DrawContext

What `OnDraw` draws with, every frame, on the
full-screen overlay. The common shapes are here; `Painter`
has every one. Mouse input is on `Mouse`.

```csharp
OnDraw = draw =>
            {
                draw.Circle(draw.Screen / 2, 4, Theme.Rgb(0xFFFFFF));
                draw.Picture("logo.gif", new Rect(20, 60, 64, 64)); // GIFs play
            }
```

### Members

#### `public void Box(Laniakea.Rendering.Rect area, Vector4 colour, float radius = 0)`

A rectangle, filled.

#### `public void Circle(Vector2 centre, float radius, Vector4 colour, float thickness = 1)`

A circle outline.

#### `public Laniakea.DrawContext.ClipScope Clip(Laniakea.Rendering.Rect area)`

Only draws inside `area` until the result is disposed.

```csharp
using (draw.Clip(radar)) { ... }
```

#### `public void Dot(Vector2 centre, float radius, Vector4 colour)`

A filled circle.

#### `public void Frame(Laniakea.Rendering.Rect area, Vector4 colour, float radius = 0, float thickness = 1)`

A rectangle outline.

#### `public void Line(Vector2 from, Vector2 to, Vector4 colour, float thickness = 1)`

A straight line.

#### `public void Lines(ReadOnlySpan<Vector2> points, Vector4 colour, float thickness = 1, bool closed = false)`

Lines through `points`; `closed` joins the last to the first.

#### `public Laniakea.Rendering.Painter Painter { get; }`

Every drawing call: fills, borders, arcs, gradients, icons, images.

#### `public void Picture(string path, Laniakea.Rendering.Rect area, float radius = 0, float opacity = 1)`

A picture file (PNG, JPG, BMP, or a GIF, which plays) stretched over `area`. Nothing until it has loaded.

#### `public void Polygon(ReadOnlySpan<Vector2> points, Vector4 colour)`

A filled shape through `points` (any shape, concave too).

#### `public Vector2 Screen { get; }`

The overlay's size in pixels.

#### `public Laniakea.Rendering.Rect Target { get; }`

The game's picture (its window without the title bar), in the same
pixels as everything else here: `draw.Dot(draw.Target.Center, 3, colour)`
marks the middle of the game. The whole overlay when
`Target` isn't set (or the game isn't found yet).

#### `public void Text(Vector2 position, string text, Vector4 colour, float size = 0, Laniakea.Rendering.Align align = Left)`

Text at `position`, with a dark outline so it reads on any background.

#### `public Laniakea.Theme Theme { get; }`

The menu's theme, for matching colours.

## Laniakea.DrawContext.ClipScope

public struct DrawContext.ClipScope : IDisposable

Ends a `Clip` when disposed.

### Members

#### `public void Dispose()`

Ends the clip.

## Laniakea.DropdownAttribute

public sealed class DropdownAttribute : Laniakea.ControlAttribute

Pick one option from a list. Two ways to use it:

-
-
-

C# can't combine `params` with `[CallerLineNumber]`, so there is one
constructor per option count (2–10). For more, pass an array.

### Members

#### `public DropdownAttribute(int line = 0, string file = "")`

Options from the enum field's values.

#### `public DropdownAttribute(string option1, string option2, int line = 0, string file = "")`

A dropdown on an `int` member with these options (the saved value is the option text).

#### `public DropdownAttribute(string option1, string option2, string option3, int line = 0, string file = "")`

A dropdown on an `int` member with these options (the saved value is the option text).

#### `public DropdownAttribute(string option1, string option2, string option3, string option4, int line = 0, string file = "")`

A dropdown on an `int` member with these options (the saved value is the option text).

#### `public DropdownAttribute(string option1, string option2, string option3, string option4, string option5, int line = 0, string file = "")`

A dropdown on an `int` member with these options (the saved value is the option text).

#### `public DropdownAttribute(string option1, string option2, string option3, string option4, string option5, string option6, int line = 0, string file = "")`

A dropdown on an `int` member with these options (the saved value is the option text).

#### `public DropdownAttribute(string option1, string option2, string option3, string option4, string option5, string option6, string option7, int line = 0, string file = "")`

A dropdown on an `int` member with these options (the saved value is the option text).

#### `public DropdownAttribute(string option1, string option2, string option3, string option4, string option5, string option6, string option7, string option8, int line = 0, string file = "")`

A dropdown on an `int` member with these options (the saved value is the option text).

#### `public DropdownAttribute(string option1, string option2, string option3, string option4, string option5, string option6, string option7, string option8, string option9, int line = 0, string file = "")`

A dropdown on an `int` member with these options (the saved value is the option text).

#### `public DropdownAttribute(string option1, string option2, string option3, string option4, string option5, string option6, string option7, string option8, string option9, string option10, int line = 0, string file = "")`

A dropdown on an `int` member with these options (the saved value is the option text).

#### `public DropdownAttribute(string[] options, int line = 0, string file = "")`

A dropdown on an `int` member with these options (the saved value is the option text).

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public Laniakea.Control CreateControl(Type valueType, object owner)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public static IReadOnlyList<object> FlagValues(Type enumType)`

The single-bit values of a [Flags] enum, in declaration order (None and combinations are left out).

#### `public string? ItemsFrom { get; set; }`

The name of a property, field or method on the same class that gives
the items (any `IEnumerable<string>`). It is read again each time
the dropdown opens. The member must be a string; it saves the item's text.

```csharp
[Dropdown(ItemsFrom = nameof(Profiles))] public string Profile = "";
            public IEnumerable<string> Profiles => Directory.GetFiles("profiles");
```

#### `public IReadOnlyList<string>? Options { get; }`

The listed options, or null when they come from an enum.

## Laniakea.DropdownStyle

public sealed class DropdownStyle : IEquatable&lt;Laniakea.DropdownStyle&gt;

Sizes of the dropdown field and its list.

### Members

#### `public DropdownStyle()`

_Implicit parameterless constructor._

#### `public Laniakea.DropdownStyle <Clone>$()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public float ChevronSize { get; init; }`

Size of the open/close arrow, in pixels.

#### `public bool Equals(Laniakea.DropdownStyle? other)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public bool Equals(object? obj)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public int GetHashCode()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public float ListGap { get; init; }`

Space between the field and the list below it.

#### `public float ListPadding { get; init; }`

Inset of the options inside the list.

#### `public float OptionHeight { get; init; }`

Height of one option in the open list.

#### `public float OptionRadius { get; init; }`

Corner radius of an option in the open list, in pixels.

#### `public string ToString()`

_Compiler-generated record member; its value and equality follow the record's parameters._

## Laniakea.DropdownView

public static class DropdownView

The dropdown drawing shared by the int and enum controls (reference
`DrawSelect` + the target-mode popup): a field with the current
option and a chevron; clicking it opens the list below it.

### Members

#### `public static void Draw(Laniakea.ControlContext context, IReadOnlyList<string> options, ref int selected)`

Draws Laniakea UI's dropdown for `options` in the context's bounds; `selected` is the chosen index.

## Laniakea.ErrorDialog

public enum ErrorDialog

When Laniakea UI shows a message box for an error that closes the menu (`ErrorDialog`).

### Members

#### `public const Laniakea.ErrorDialog Always`

Always a message box, also with `Attach`.

#### `public const Laniakea.ErrorDialog Auto`

A message box when the menu runs as its own program (`Run<T>`,
`Start`), none with `Attach`:
inside a game the box would stop the game's render thread and is often hidden behind a full-screen game.

#### `public const Laniakea.ErrorDialog Never`

Never a message box. Handle `ErrorReported` to show errors yourself.

## Laniakea.FontFiles

public sealed class FontFiles

Font files for `Fonts`. A relative path is
next to the exe. A file that is missing is reported once as a
notification, and Laniakea UI's own font is used instead.

```csharp
Fonts = new FontFiles { Regular = "Fonts/MyFont-Regular.ttf", SemiBold = "Fonts/MyFont-Bold.ttf" }
```

### Members

#### `public FontFiles()`

_Implicit parameterless constructor._

#### `public string? Fallback { get; init; }`

A font merged in for the Japanese, Chinese and Korean characters of
`Glyphs` (for example a Noto Sans CJK file you ship).
Null: the font Windows ships for that language (Yu Gothic or Meiryo,
Microsoft YaHei, Malgun Gothic). With only this set, the main font stays Laniakea UI's:

```csharp
Fonts = new FontFiles { Fallback = "Fonts/NotoSansCJK-Regular.ttc" }
```

#### `public string? Medium { get; init; }`

Captions and small labels. Null: `Regular` when that is set, else Laniakea UI's font.

#### `public string? Regular { get; init; }`

Body text. Null: Laniakea UI's font.

#### `public string? SemiBold { get; init; }`

Titles. Null: `Medium`, then `Regular`, else Laniakea UI's font.

## Laniakea.Generated.LaniakeaShapes

public static class LaniakeaShapes

Where generated code registers the members of each settings class.

### Members

#### `public static void Add<T>(int flags, Func<T>? create, Func<Laniakea.Generated.ShapeMember[]> members) where T : class`

The members of `T`, declared in it and its base classes,
made on first use (an attribute that throws then shows as a normal start-up
error); `create` its parameterless constructor (null when it has none).
`flags`: 1 the constructor is public, 2 its JSON is left to reflection.

#### `public static void Constructor(Type type, Func<object?[], object> create, string[] names, Type[] types, object?[] defaults)`

The one public constructor with parameters of `type` (a
positional record), which JSON reads it through: `create`
takes the arguments in order; a parameter without a default has
`Value` in `defaults`.

#### `public static void Items<TCollection, TItem>()`

A collection or nullable type a settings class uses: `List<TItem>`,
`TItem[]`, `Queue<TItem>`, `HashSet<TItem>`, a collection interface of
`TItem`, or `TItem?` (others are ignored).

#### `public static void Map<TKey, TValue>()`

A dictionary type a settings class uses: `Dictionary`, `IDictionary` or `IReadOnlyDictionary<TKey, TValue>`.

## Laniakea.Generated.ShapeMember

public sealed class ShapeMember

One member of a settings class, written by Laniakea UI's source generator at
compile time. Not for hand-written code: the generator emits these so the
menu needs no reflection to read your settings class (trimming and Native AOT).

### Members

#### `public static Laniakea.Generated.ShapeMember Method<TOwner, TArgument>(string name, int flags, Attribute[] attributes, Type returnType, Func<TOwner?, TArgument?, object?> call)`

A method with one parameter.

#### `public static Laniakea.Generated.ShapeMember Method<TOwner>(string name, int flags, Attribute[] attributes, Type returnType, Func<TOwner?, object?> call)`

A method with no parameters; `call` returns its result (null for void).

#### `public static Laniakea.Generated.ShapeMember Other<TOwner>(string name, int flags, Attribute[] attributes, Type returnType, Type[] parameters)`

A method the menu can't call (more parameters): listed so start-up errors can name it.

#### `public static Laniakea.Generated.ShapeMember Value<TOwner, TValue>(string name, bool isField, int flags, Attribute[] attributes, Func<TOwner?, TValue?>? get, Action<TOwner?, TValue?>? set)`

A field or property: `get` null when it can't be read, `set` null when it can't be written.

## Laniakea.Glyphs

public enum Glyphs

Scripts the menu's fonts can draw. See `Glyphs`.

### Members

#### `public const Laniakea.Glyphs Chinese`

Simplified Chinese, the common characters. Merged in from a second font.

#### `public const Laniakea.Glyphs Cyrillic`

Cyrillic: Russian, Ukrainian, Bulgarian, Serbian ...

#### `public const Laniakea.Glyphs Greek`

Greek.

#### `public const Laniakea.Glyphs Japanese`

Japanese: kana and the common kanji. Merged in from a second font.

#### `public const Laniakea.Glyphs Korean`

Korean Hangul. Merged in from a second font.

#### `public const Laniakea.Glyphs Latin`

Western European text: Latin-1, punctuation, arrows. Always included.

#### `public const Laniakea.Glyphs LatinExtended`

Central and Eastern European, Turkish, Baltic and Vietnamese letters (ą ł ő č ş ă ơ ...).

## Laniakea.History

public sealed class History

The last `Capacity` values of something that changes over
time (frame rate, ping), oldest first, for `Graph`.
Adding past the capacity drops the oldest. Safe to add from any thread.

```csharp
var fps = new History(120);  // each frame: fps.Add(ImGui.GetIO().Framerate);
```

### Members

#### `public History(int capacity)`

The last `Capacity` values of something that changes over
time (frame rate, ping), oldest first, for `Graph`.
Adding past the capacity drops the oldest. Safe to add from any thread.

```csharp
var fps = new History(120);  // each frame: fps.Add(ImGui.GetIO().Framerate);
```

#### `public void Add(float value)`

Adds a value at the new end.

#### `public int Capacity { get; }`

The most values kept.

#### `public void Clear()`

Removes every value.

#### `public int CopyTo(Span<float> into)`

Copies the values, oldest first, into `into`; returns how many.

#### `public int Count { get; }`

How many values there are now.

#### `public float this[int index] { get; }`

The value `index` places after the oldest.

#### `public float Latest { get; }`

The newest value (0 while empty).

## Laniakea.ILaniakeaApp

public interface ILaniakeaApp

A running menu, without its settings type: what `ILaniakeaAware`
settings get, so a `[Button]` method or a property can change or watch
a setting, take a snapshot, open a page, ask for confirmation, log, or close
the menu. `LaniakeaApp<T>` is one.

### Members

#### `public Laniakea.LaniakeaBridge? Bridge { get; }`

The link to a game mod, once `OpenBridge` was called; null before.

#### `public event Action<Laniakea.ButtonPress>? ButtonPressed`

Raised on the menu thread when a `[Button]` is clicked (or its hotkey pressed), before its method runs.

#### `public bool CanSnapshot { get; }`

True when the settings class has the public parameterless constructor `Snapshot` needs.

#### `public event Action<Laniakea.SettingChange>? Changed`

Raised for every setting that changes.

#### `public event Action? Closing`

Raised on the menu thread when the menu closes, before the settings are saved.

#### `public Laniakea.ConfigCodes Config { get; }`

Config codes.

#### `public abstract void Confirm(string title, string message, Action onYes, string yes = "Yes", string no = "Cancel")`

A yes/no dialog; `onYes` runs on the menu thread if the user agrees.

#### `public event Action? Frame`

Raised on the menu thread at the start of every frame, before anything draws.

#### `public event Action? Hidden`

Raised when the menu closes.

#### `public bool IsRunning { get; }`

True between Start and the menu closing.

#### `public event Action? Loaded`

Raised once at the start, after the settings file was read (or there was none).

#### `public Laniakea.LaniakeaLog Log { get; }`

The app's log.

#### `public Laniakea.PageList Pages { get; }`

Pages made from code.

#### `public Laniakea.PanelList Panels { get; }`

Floating panels.

#### `public abstract Laniakea.Saved<T?> Saved<T>(string key, T? defaultValue)`

A value saved in the settings file without a field in the settings class.

#### `public abstract void Set(string member, object? value)`

Changes one setting by its member name (nested cards use "Aim.Smooth").

- `ArgumentException`: Not an editable member of the menu, or the value doesn't fit its type.

#### `public abstract void ShowModal(string title, Action<Laniakea.Ui, Action> body)`

A dialog you draw; call the second argument to close it.

#### `public abstract void ShowPage(string page, string? tab = null)`

Opens the menu on a page (and tab).

#### `public event Action? Shown`

Raised when the menu opens.

#### `public abstract object Snapshot()`

A consistent copy of every setting.

- `InvalidOperationException`: The settings class has no public parameterless constructor.

#### `public abstract void Stop()`

Closes the menu (and the overlay).

#### `public event Action? TargetFound`

Raised when the target game's window appears.

#### `public event Action? TargetLost`

Raised when the target game's window goes away.

#### `public long Version { get; }`

Goes up by one for every setting that changes.

#### `public bool Visible { get; set; }`

Whether the menu is showing; setting it opens or closes the menu.

#### `public abstract IDisposable Watch(string member, Action<object?> handler)`

Calls `handler` whenever the named setting changes. Dispose the result to stop.

- `ArgumentException`: Not a saved row in the menu.

## Laniakea.ILaniakeaAware

public interface ILaniakeaAware

Implement it on your settings class (or a nested settings object) to get
the running app, once, on the menu thread, before the first frame. Keep it
in a field; `[Button]` methods and properties can then use it.

```csharp
public sealed class Settings : ILaniakeaAware
             {
                 private ILaniakeaApp? _app;
                 public void Attached(ILaniakeaApp app) => _app = app;

                 [Button] public void Wipe() =>
                     _app?.Confirm("Wipe", "Reset every setting?", () => ...);
             }
```

### Members

#### `public abstract void Attached(Laniakea.ILaniakeaApp app)`

Called once, on the menu thread, at the start of the first frame (before anything draws).

## Laniakea.ILaniakeaBackend

public interface ILaniakeaBackend

What Laniakea UI needs from the program that runs ImGui. Laniakea UI's own overlay
(`Start`) is one; to draw the menu inside
your own ImGui program instead (DX11, DX12, OpenGL, ...), implement this and
use `Attach`.

Every method is called on your render thread, between frames or inside one.
Input comes from ImGui's IO as your backend fills it; keys are also read
from Windows directly, so the menu key works while the menu is hidden.

### Members

#### `public abstract void Close()`

Signals the overlay to stop, for example after Exit app, the panic key, or Stop.

This can be called within the host's frame. Do not destroy the host's ImGui
context, renderer or draw resources here before its current draw data has
been submitted or discarded.

#### `public abstract nint CreateTexture(ReadOnlySpan<byte> rgba, int width, int height)`

Uploads a picture: `rgba` holds `width` ×
`height` pixels, 4 bytes each (red, green, blue, alpha),
rows top to bottom. Returns the ImGui texture id to draw it with.

#### `public abstract void DestroyTexture(nint texture)`

Frees a texture from `CreateTexture` after its draw data has
been consumed or discarded. During attached shutdown
`CompleteFrame` can supply that safe point.

#### `public float DpiScale { get; }`

Windows' scaling of the monitor the menu is drawn on: 1 at 100 %, 1.5 at
150 %. Read every frame, so a window moved to another monitor follows.
Laniakea UI's own overlay returns `GetDpiForWindow / 96`; the default is 1.
The menu takes the larger of this and its screen-height scale.

#### `public abstract bool RebuildFonts(Action addFonts)`

Asks for a new font atlas before the next frame: clear `ImGui.GetIO().Fonts`,
call `addFonts` (it adds Laniakea UI's fonts), then build and
upload the atlas texture as your ImGui backend does. Return false if an
earlier request is still waiting; Laniakea UI asks again later.

## Laniakea.Icon

public enum Icon

The built-in line icons, used for pages and sections.

### Members

#### `public const Laniakea.Icon Aim`

The aim icon.

#### `public const Laniakea.Icon Bolt`

The bolt icon.

#### `public const Laniakea.Icon ChevronDown`

The chevron down icon.

#### `public const Laniakea.Icon ChevronUp`

The chevron up icon.

#### `public const Laniakea.Icon Crosshair`

The crosshair icon.

#### `public const Laniakea.Icon Eye`

The eye icon.

#### `public const Laniakea.Icon Folder`

The folder icon.

#### `public const Laniakea.Icon Gear`

The gear icon.

#### `public const Laniakea.Icon Globe`

The globe icon.

#### `public const Laniakea.Icon Layers`

The layers icon.

#### `public const Laniakea.Icon Monitor`

The monitor icon.

#### `public const Laniakea.Icon Move`

The move icon.

#### `public const Laniakea.Icon None`

The none icon.

#### `public const Laniakea.Icon Palette`

The palette icon.

#### `public const Laniakea.Icon Picture`

The picture icon.

#### `public const Laniakea.Icon Power`

The power icon.

#### `public const Laniakea.Icon Radar`

The radar icon.

#### `public const Laniakea.Icon Search`

The search icon.

#### `public const Laniakea.Icon Shield`

The shield icon.

#### `public const Laniakea.Icon Sliders`

The sliders icon.

#### `public const Laniakea.Icon Sun`

The sun icon.

#### `public const Laniakea.Icon User`

The user icon.

## Laniakea.Key

public enum Key

A keyboard key or mouse button. Each value is its Windows virtual-key code,
so Laniakea UI can poll it directly.

### Members

#### `public const Laniakea.Key A`

The A key.

#### `public const Laniakea.Key Alt`

Alt.

#### `public const Laniakea.Key B`

The B key.

#### `public const Laniakea.Key Backslash`

Backslash.

#### `public const Laniakea.Key Backspace`

Backspace.

#### `public const Laniakea.Key Backtick`

Backtick.

#### `public const Laniakea.Key C`

The C key.

#### `public const Laniakea.Key CapsLock`

Caps lock.

#### `public const Laniakea.Key Comma`

Comma.

#### `public const Laniakea.Key Ctrl`

Ctrl.

#### `public const Laniakea.Key D`

The D key.

#### `public const Laniakea.Key D0`

The 0 key above the letters.

#### `public const Laniakea.Key D1`

The 1 key above the letters.

#### `public const Laniakea.Key D2`

The 2 key above the letters.

#### `public const Laniakea.Key D3`

The 3 key above the letters.

#### `public const Laniakea.Key D4`

The 4 key above the letters.

#### `public const Laniakea.Key D5`

The 5 key above the letters.

#### `public const Laniakea.Key D6`

The 6 key above the letters.

#### `public const Laniakea.Key D7`

The 7 key above the letters.

#### `public const Laniakea.Key D8`

The 8 key above the letters.

#### `public const Laniakea.Key D9`

The 9 key above the letters.

#### `public const Laniakea.Key Delete`

Delete.

#### `public const Laniakea.Key Down`

Down.

#### `public const Laniakea.Key E`

The E key.

#### `public const Laniakea.Key End`

End.

#### `public const Laniakea.Key Enter`

Enter.

#### `public const Laniakea.Key Escape`

Escape.

#### `public const Laniakea.Key F`

The F key.

#### `public const Laniakea.Key F1`

The F1 key.

#### `public const Laniakea.Key F10`

The F10 key.

#### `public const Laniakea.Key F11`

The F11 key.

#### `public const Laniakea.Key F12`

The F12 key.

#### `public const Laniakea.Key F13`

The F13 key.

#### `public const Laniakea.Key F14`

The F14 key.

#### `public const Laniakea.Key F15`

The F15 key.

#### `public const Laniakea.Key F16`

The F16 key.

#### `public const Laniakea.Key F17`

The F17 key.

#### `public const Laniakea.Key F18`

The F18 key.

#### `public const Laniakea.Key F19`

The F19 key.

#### `public const Laniakea.Key F2`

The F2 key.

#### `public const Laniakea.Key F20`

The F20 key.

#### `public const Laniakea.Key F21`

The F21 key.

#### `public const Laniakea.Key F22`

The F22 key.

#### `public const Laniakea.Key F23`

The F23 key.

#### `public const Laniakea.Key F24`

The F24 key.

#### `public const Laniakea.Key F3`

The F3 key.

#### `public const Laniakea.Key F4`

The F4 key.

#### `public const Laniakea.Key F5`

The F5 key.

#### `public const Laniakea.Key F6`

The F6 key.

#### `public const Laniakea.Key F7`

The F7 key.

#### `public const Laniakea.Key F8`

The F8 key.

#### `public const Laniakea.Key F9`

The F9 key.

#### `public const Laniakea.Key G`

The G key.

#### `public const Laniakea.Key H`

The H key.

#### `public const Laniakea.Key Home`

Home.

#### `public const Laniakea.Key I`

The I key.

#### `public const Laniakea.Key Insert`

Insert.

#### `public const Laniakea.Key J`

The J key.

#### `public const Laniakea.Key K`

The K key.

#### `public const Laniakea.Key L`

The L key.

#### `public const Laniakea.Key Left`

Left.

#### `public const Laniakea.Key LeftAlt`

Left alt.

#### `public const Laniakea.Key LeftBracket`

Left bracket.

#### `public const Laniakea.Key LeftCtrl`

Left ctrl.

#### `public const Laniakea.Key LeftShift`

Left shift.

#### `public const Laniakea.Key M`

The M key.

#### `public const Laniakea.Key Minus`

Minus.

#### `public const Laniakea.Key Mouse1`

Mouse button 1.

#### `public const Laniakea.Key Mouse2`

Mouse button 2.

#### `public const Laniakea.Key Mouse3`

Mouse button 3.

#### `public const Laniakea.Key Mouse4`

Mouse button 4.

#### `public const Laniakea.Key Mouse5`

Mouse button 5.

#### `public const Laniakea.Key N`

The N key.

#### `public const Laniakea.Key None`

None.

#### `public const Laniakea.Key NumLock`

Num lock.

#### `public const Laniakea.Key NumPad0`

Numpad 0.

#### `public const Laniakea.Key NumPad1`

Numpad 1.

#### `public const Laniakea.Key NumPad2`

Numpad 2.

#### `public const Laniakea.Key NumPad3`

Numpad 3.

#### `public const Laniakea.Key NumPad4`

Numpad 4.

#### `public const Laniakea.Key NumPad5`

Numpad 5.

#### `public const Laniakea.Key NumPad6`

Numpad 6.

#### `public const Laniakea.Key NumPad7`

Numpad 7.

#### `public const Laniakea.Key NumPad8`

Numpad 8.

#### `public const Laniakea.Key NumPad9`

Numpad 9.

#### `public const Laniakea.Key NumPadAdd`

Num pad add.

#### `public const Laniakea.Key NumPadDecimal`

Num pad decimal.

#### `public const Laniakea.Key NumPadDivide`

Num pad divide.

#### `public const Laniakea.Key NumPadMultiply`

Num pad multiply.

#### `public const Laniakea.Key NumPadSubtract`

Num pad subtract.

#### `public const Laniakea.Key O`

The O key.

#### `public const Laniakea.Key P`

The P key.

#### `public const Laniakea.Key PageDown`

Page down.

#### `public const Laniakea.Key PageUp`

Page up.

#### `public const Laniakea.Key Pause`

Pause.

#### `public const Laniakea.Key Period`

Period.

#### `public const Laniakea.Key Plus`

Plus.

#### `public const Laniakea.Key PrintScreen`

Print screen.

#### `public const Laniakea.Key Q`

The Q key.

#### `public const Laniakea.Key Quote`

Quote.

#### `public const Laniakea.Key R`

The R key.

#### `public const Laniakea.Key Right`

Right.

#### `public const Laniakea.Key RightAlt`

Right alt.

#### `public const Laniakea.Key RightBracket`

Right bracket.

#### `public const Laniakea.Key RightCtrl`

Right ctrl.

#### `public const Laniakea.Key RightShift`

Right shift.

#### `public const Laniakea.Key S`

The S key.

#### `public const Laniakea.Key ScrollLock`

Scroll lock.

#### `public const Laniakea.Key Semicolon`

Semicolon.

#### `public const Laniakea.Key Shift`

Shift.

#### `public const Laniakea.Key Slash`

Slash.

#### `public const Laniakea.Key Space`

Space.

#### `public const Laniakea.Key T`

The T key.

#### `public const Laniakea.Key Tab`

Tab.

#### `public const Laniakea.Key U`

The U key.

#### `public const Laniakea.Key Up`

Up.

#### `public const Laniakea.Key V`

The V key.

#### `public const Laniakea.Key W`

The W key.

#### `public const Laniakea.Key X`

The X key.

#### `public const Laniakea.Key Y`

The Y key.

#### `public const Laniakea.Key Z`

The Z key.

## Laniakea.KeyWatcher

public sealed class KeyWatcher

Reports the moment a key goes down: call `Pressed` once per
tick of your own loop. A key already held when the watcher
is created does not count.

### Members

#### `public KeyWatcher(Laniakea.Key key)`

Reports the moment a key goes down: call `Pressed` once per
tick of your own loop. A key already held when the watcher
is created does not count.

#### `public bool Pressed()`

Call once per frame. True only on the frame the key goes down.

## Laniakea.KeybindAttribute

public sealed class KeybindAttribute : Laniakea.ControlAttribute

A `Bind`: click, then press a key or mouse button; the mode
button beside it picks Hold, Toggle, Always or Off. Read
`IsActive` from any thread.

```csharp
[Keybind] public Bind AimKey = new(Key.Mouse5, BindMode.Hold);
```

For a key that flips a toggle or presses a button, use
`[Toggle(Hotkey = Key.F1)]` or `[Button(Hotkey = Key.F5)]` instead.

### Members

#### `public KeybindAttribute(int line = 0, string file = "")`

A `Bind`: click, then press a key or mouse button; the mode
button beside it picks Hold, Toggle, Always or Off. Read
`IsActive` from any thread.

```csharp
[Keybind] public Bind AimKey = new(Key.Mouse5, BindMode.Hold);
```

For a key that flips a toggle or presses a button, use
`[Toggle(Hotkey = Key.F1)]` or `[Button(Hotkey = Key.F5)]` instead.

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

## Laniakea.Keys

public static class Keys

Key and mouse button state, from anywhere in Windows, focused or not. Safe from any thread.

### Members

#### `public static bool IsDown(Laniakea.Key key)`

True while `key` is held down.

#### `public static string Name(Laniakea.Key key)`

The key's name as the menu shows it ("Mouse 4", "Left Shift", "None"). Cached: no allocation.

## Laniakea.LabelAttribute

public sealed class LabelAttribute : Laniakea.ControlAttribute

A read-only row that shows a member's value as text, for status lines
your code updates: `[Label] public string Status => _status;`.
Works on any type (`ToString()`), including get-only properties.
Not saved.

### Members

#### `public LabelAttribute(int line = 0, string file = "")`

A read-only row that shows a member's value as text, for status lines
your code updates: `[Label] public string Status => _status;`.
Works on any type (`ToString()`), including get-only properties.
Not saved.

#### `public bool Accent { get; set; }`

Shows the text in the accent colour.

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public string? Format { get; set; }`

.NET format for numbers and dates, e.g. `"0.0"` or `"HH:mm"`.

## Laniakea.LaniakeaApp&lt;TSettings&gt;

public sealed class LaniakeaApp&lt;TSettings&gt; : Laniakea.ILaniakeaApp, IDisposable where TSettings : class

A menu you control from your own code. Make one with
`Create<T>`, subscribe to its events, then
`Start` it. `Run<T>` is the
one-line version.

```csharp
using var menu = LaniakeaMenu.Create(settings, options);
            menu.Loaded  += () => StartMyWork(settings);
            menu.Changed += change => Log(change.Name, change.NewValue, change.Reason);
            menu.Start();                // returns at once; the menu runs on its own thread
            menu.Set(s => s.Fov = 60);   // safe from any thread: applied between frames, kept in range, saved
            var copy = menu.Snapshot();  // one consistent copy of every setting
            menu.Closed.Wait();
```

`Changed`, `Shown` and `Hidden` are
raised on the menu's render thread (on the thread that calls
`Start` for `Load`): keep handlers
quick and hand longer work to your own thread. An exception in a handler
is logged (with its stack trace, in `Log` and `error.log`),
shown as a red notification, and the menu carries on.

### Members

#### `public Laniakea.LaniakeaFrame Attach(Laniakea.ILaniakeaBackend backend)`

Runs the menu inside your own ImGui program instead of Laniakea UI's overlay.
Loads the saved settings and raises `Loaded`; then call
`Draw` once per frame, on your render thread,
between ImGui's `NewFrame` and `Render`. Laniakea UI calls
`Close` when the user confirms Exit app, presses the
panic key or your code calls `Stop`; `Closed`
completes after the final save attempt. Use `CompleteFrame`
after your backend submits or discards draw data so an in-frame close can free its pictures.
Like `Start`, only one Laniakea UI menu may run per process.

- `InvalidOperationException`: Already started, another menu runs in this process, or the same title runs elsewhere.

#### `public Laniakea.LaniakeaBridge? Bridge { get; }`

The bridge from `OpenBridge`, or null.

#### `public event Action<Laniakea.ButtonPress>? ButtonPressed`

Raised on the menu's thread when a `[Button]` is clicked (or its
hotkey pressed), before its method runs. Set `Handled`
to skip the method.

```csharp
menu.ButtonPressed += press => Log(press.Name);
```

#### `public bool CanSnapshot { get; }`

True when the settings class has the public parameterless constructor `Snapshot` needs.

#### `public event Action<Laniakea.SettingChange>? Changed`

Raised for every setting that changes, whatever changed it.

#### `public System.Threading.Tasks.Task Closed { get; }`

Completes when the menu has closed (Exit app, panic key, `Stop` or an error), after the final save attempt for a running menu and a bounded wait for sound shutdown. Write failures are logged.

#### `public event Action? Closing`

Raised once on the menu's thread when it is closing (Exit app, panic key,
`Stop` or an error), before the settings are saved and
`OnClose` runs. A last `Set` here is saved.

#### `public Laniakea.ConfigCodes Config { get; }`

Config codes: the same short codes as the Configs page's Export and Import.

#### `public void Confirm(string title, string message, Action onYes, string yes = "Yes", string no = "Cancel")`

Asks a yes/no question on top of the menu; `onYes` runs
on the menu's thread if the user agrees (Esc or `no` just closes it).
Dialogs show one at a time, in order, while the menu is open. Safe from any thread.

```csharp
menu.Confirm("Delete config?", "\"Legit\" will be gone for good.", () => Delete("Legit"), yes: "Delete");
```

#### `public void Dispose()`

Stops the menu and waits for it to close and save. On the menu's own
thread this requests shutdown without waiting. Before startup, disposal
closes the app without starting it or saving settings.
With `Attach`, dispose on the host render thread after submitting
or discarding outstanding draw data, before destroying the renderer. If
called from inside Draw, finish the frame with `CompleteFrame`
to complete a deferred close. From another thread, use `Stop`
and keep the host drawing until `Closed` completes.

- `InvalidOperationException`: An attached menu is still running
and disposal was requested from outside its host render thread.

#### `public void EnableIf<TValue>(System.Linq.Expressions.Expression<Func<TSettings, TValue?>> setting, Func<TSettings, bool> condition)`

Like `ShowIf<T>`, but the row stays visible, dimmed and locked,
while `condition` is false.

- `ArgumentException`: Not a row in the menu.

#### `public Exception? Error { get; }`

The error that closed the menu, a final settings-save failure, or null.

#### `public event Action<Laniakea.LaniakeaError>? ErrorReported`

Raised for every error Laniakea UI reports: one that closes the menu
(`Fatal`), and one in your own code that the menu
caught (a handler, `OnDraw`, a panel; at most once every 5 seconds
for the same place). Raised on the thread where the error happened, after
`error.log` was written and before any message box. Use it to
show errors yourself, for example with `Never`
or inside a game (`Attach`). A final settings-save failure is
reported on a background thread after `Closed`. A handler that throws is ignored.

#### `public event Action<bool>? ExclusiveFullscreen`

Raised on the menu's thread when a game goes into exclusive fullscreen
(true) and when it leaves it (false). Windows draws no other window
over exclusive fullscreen, so Laniakea UI's overlay can't be seen then; a
notification asks the user to switch the game to borderless or windowed,
and the log says so too. Use it to tell the user your own way (through
the bridge, say). With a target, only while the target is in front.
Only for Laniakea UI's own overlay: with `Attach` your program draws.

#### `public event Action? Frame`

Raised on the menu's thread at the start of every frame, before the menu
draws: the place for per-frame work that must not race the menu. Keep it quick.

#### `public event Action? Hidden`

Raised when the menu closes (menu key, X or `Visible`). The overlay keeps running.

#### `public bool IsRunning { get; }`

True between `Start` and the menu closing.

#### `public bool KeyboardNavigation { get; set; }`

General keyboard navigation, initially `KeyboardNavigation`
(off by default). Read or set from any thread. The getter returns the requested
value immediately; the menu applies it at the next frame boundary.
Search, text entry, key capture, configured shortcuts and gamepad input are unchanged.
With `Attach`, the host still owns its ImGui navigation flags and key events.
This property is not saved by the framework.

#### `public event Action? Loaded`

Raised once in `Start`, after the settings file was read (or there was none).

#### `public Laniakea.LaniakeaLog Log { get; }`

The app's log: Info, Warn and Error lines, kept in memory, on the Log page and in a file if asked (see `LogPage`).

#### `public Laniakea.ScreenCorner NotificationCorner { get; set; }`

Where notifications show: `NotificationCorner` until you set another
corner, which shows from the next frame, without a restart. From any thread. With the Theme page it
sets the page's own "Corner" choice, as if the user had picked it.

#### `public Laniakea.LaniakeaBridge OpenBridge(string name)`

Opens a link a mod inside the game connects to with
`LaniakeaLink.Connect(name)` (the `Laniakea.Bridge` package). Call it
once, before or after `Start`. Without a
`Target` the overlay follows the connected game's window.

```csharp
var bridge = menu.OpenBridge("Bloodshed");
            bridge.GameConnected += () => LaniakeaMenu.Notify("Game connected");
```

See `LaniakeaBridge` for what goes over it. The pipe prefix is
`PipePrefix`; the compatible default is
`Laniakea.Bridge`, which already-compiled plugins use.

#### `public Laniakea.LaniakeaBridge OpenBridge(string name, string? pipePrefix)`

The same as `OpenBridge`, on a pipe with
`pipePrefix`. The game side has to pass the same value
to `LaniakeaLink.Connect(name, pipePrefix)`. Null or empty: the
compatible `Laniakea.Bridge` default.

#### `public Laniakea.PageList Pages { get; }`

Pages made from code: add and remove them at any time.

#### `public Laniakea.PanelList Panels { get; }`

Panels on the overlay (HUDs): add and remove them at any time.

#### `public void Run()`

Starts the menu (if it isn't running) and waits until it has closed and attempted its final save.

#### `public Laniakea.Saved<T?> Saved<T>(string key, T? defaultValue)`

A value saved in the settings file without a field in the settings class
(the file's `values` section), for immediate widgets and code pages.
The same key always gives the same object. Saved values are read from
the file when the menu starts; until then `Value` is the default.

- `InvalidOperationException`: The key is already used for a value of another type.
- `NotSupportedException`: Reflection is disabled and the saved type has no JSON metadata.

#### `public void Set(Action<TSettings> change)`

Changes settings from your code. While the menu runs, `change`
runs on its thread between frames, so it never races the user. Sliders
are put back in range, `Changed` fires with
`Code`, and the settings are saved.
Every row is checked afterwards, so for a value you change every frame use
`Set<T>` or `Setting<T>`; more than 120
calls in a second write one WARN line to the log.

#### `public void Set(string member, object? value)`

Changes one setting by its member name, without the settings type:
`app.Set("Fov", 60f)` or `app.Set("Aim.Smooth", true)` for a
nested settings card. Same rules as `Set`:
kept in range, reported as `Code`, then saved. A display row that isn't
saved (a `[Progress]` field) is only written: it isn't reported, kept in history or saved.

- `ArgumentException`: Not an editable member of the menu, or the value doesn't fit its type.

#### `public void Set<TValue>(System.Linq.Expressions.Expression<Func<TSettings, TValue?>> setting, TValue? value)`

Changes one setting from your code: like `Set`,
but only that setting is checked for the change, so it stays cheap when
called every frame from a game loop on a big menu. While a change waits for the
menu thread, a newer one to the same setting replaces it (the newest value wins,
and `Changed` fires once for it), unless a whole-settings
`Set` was queued in between.

```csharp
menu.Set(s => s.Fov, 60);
            menu.Set(s => s.Aim.Smooth, true); // a nested settings card
```

Each call builds the expression and a closure; in a loop that runs every frame,
make a `menu.Setting(s => s.X)`
handle once and call its `Set` instead.

- `ArgumentException`: Not a member of the settings object, or not a row in the menu.

#### `public Laniakea.Setting<TValue?> Setting<TValue>(System.Linq.Expressions.Expression<Func<TSettings, TValue?>> setting)`

A handle to one setting: read it, change it and watch it without the
lookup `Set(s => s.Fov, …)` does on every call. Get it once and keep it.

```csharp
var fov = menu.Setting(s => s.Fov);
            fov.Set(60);
```

- `ArgumentException`: Not a row in the menu, or `TValue` isn't the member's own type.

#### `public TSettings Settings { get; }`

The settings object the menu edits.

The menu changes it on its own thread (the render thread, or yours with `Attach`).
Read and write it there, or inside `Set` and `OnChange`. From any other thread,
reading or writing its members races the menu: use `Snapshot` for related
values, a `menu.Setting(s => s.X)`
handle for one value, and `Set` to change it.

#### `public void ShowIf<TValue>(System.Linq.Expressions.Expression<Func<TSettings, TValue?>> setting, Func<TSettings, bool> condition)`

Shows the row of `setting` only while `condition`
is true. Unlike the `ShowIf` attribute property, the condition can be anything:

```csharp
menu.ShowIf(s => s.Range, s => s.Esp && s.Mode == Mode.Far);
```

It runs on the menu's thread every frame the row could show, so keep it quick.
With a `ShowIf` on the attribute too, both must be true. One that throws
is reported like an error in a handler, and the row shows.

- `ArgumentException`: Not a row in the menu.

#### `public void ShowModal(string title, Action<Laniakea.Ui, Action> body)`

Shows your own dialog on top of the menu: `body` draws
it each frame with the same widgets as code pages, and calls the
second argument to close it. The screen behind is dimmed and takes no clicks.

```csharp
menu.ShowModal("Rename", (ui, close) => { ui.TextBox("Name", ref name); if (ui.Button("Done")) close(); });
```

#### `public void ShowPage(string page, string? tab = null)`

Opens the menu on `page` (and `tab`, if the page has tabs). From any thread.

#### `public event Action? Shown`

Raised when the menu opens (menu key or `Visible`).

#### `public TSettings Snapshot()`

A copy of every setting in the menu, taken between frames, so the values
belong together. Safe from any thread; the same copy comes back until
something changes. Needs a public parameterless constructor on the settings class.
Treat it as read-only: it is shared, so writing to it changes what every
later caller gets. Use `Set` to change settings.

It never waits for your code: while the app starts and loads its file, other
threads get the copy from before the start; before the start, while a `Set`
runs your change, they get the copy from before that change. Only if there is no copy
at all (the first one failed) does it wait for that change, at most 2 s.

- `InvalidOperationException`: The settings class has no public parameterless constructor,
or there is no copy yet and a `Set` on another thread kept the settings for over 2 s.

#### `public void Start()`

Loads the saved settings, raises `Loaded`, then opens the
overlay on its own thread and returns. Throws if this app is already
running, or if another Laniakea UI menu runs in this process (one per process).

- `InvalidOperationException`: Already started, another menu runs in this process, or the same title runs elsewhere.

#### `public void Stop()`

Closes the menu and the overlay (like Exit app). Returns at once; wait on
`Closed`. Does nothing while the menu isn't running (before
`Start` or `Attach`, or after it closed).

#### `public event Action? TargetFound`

Raised on the menu's thread when `Target`'s
window appears: at start if the game is already running, or once it
starts. A game that only recreates its window (a new resolution) raises nothing.

#### `public event Action? TargetLost`

Raised on the menu's thread when the target's window goes away (the game
closed or crashed). The menu then closes, unless
`CloseWhenTargetExits` is false: then it keeps
running and finds the game again if it restarts.

#### `public Laniakea.Theme Theme { get; set; }`

The app's own theme: `Theme` until you set another one, which the menu
shows from the next frame. From any thread. With the Theme page it is the "Default" entry: a user who
picked another theme or accent keeps it. The accent follows the app theme until the user picks one;
the Theme page then saves the accent that is showing.

```csharp
menu.Watch(s => s.Accent, colour => menu.Theme = MyTheme.WithAccent(colour));
```

#### `public Func<string, string?>? Translate { get; set; }`

The translation of the text the menu draws: `Translate` until you set
another one (or `null` for none). The menu draws the new language from the next frame, without
a restart; earlier translations are forgotten. From any thread.

```csharp
menu.Watch(s => s.Language, lang => menu.Translate = Lang.For(lang));
```

#### `public long Version { get; }`

Counts setting changes. While running with snapshot support, advances when the frame publishes its snapshot.

#### `public bool Visible { get; set; }`

Whether the menu is showing. Setting it opens or closes the menu (from any thread).

#### `public IDisposable Watch(string member, Action<object?> handler)`

Calls `handler` with the new value each time the named
setting changes. The member-name form of
`Watch<T>`.
Dispose the result to stop.

- `ArgumentException`: Not a saved row in the menu.

#### `public IDisposable Watch<TValue>(System.Linq.Expressions.Expression<Func<TSettings, TValue?>> setting, Action<TValue?> handler)`

Calls `handler` with the new value each time that one
setting changes, whatever changed it. Runs on the menu's thread, like
`Changed`. Dispose the result to stop.

```csharp
menu.Watch(s => s.Immortality, on => LaniakeaMenu.Notify(on ? "Immortality" : "Mortal"));
```

- `ArgumentException`: Not a saved row in the menu, or its value cannot be passed to the handler without conversion.

## Laniakea.LaniakeaBridge

public sealed class LaniakeaBridge : IDisposable

The menu's side of a game mod link, from `OpenBridge`.
A mod in the game (any loader) connects with the `Laniakea.Bridge`
package: `LaniakeaLink.Connect("Bloodshed")`. The bridge then sends it
every setting, and each change after; tells it when a `[Button]` is
pressed and when the menu opens or closes; and receives the values it
publishes (`Value<T>`) and its notes (shown as notifications).

Threads: the pipe is read on a background thread. Notes and the
`GameConnected` / `GameDisconnected` events are
handed to the menu thread; `Value<T>` works from any thread.

Only programs of the same Windows user can connect.

What happens is written to the app's `menu.Log`: the game
connecting and leaving, its notes, the names it publishes, and a
`Value` for a name the game never published (with the
closest name, for typos). To see every line on the pipe, turn on
`LogTraffic` (or the game side's `link.LogTraffic`).

### Members

#### `public bool AllowGameChanges { get; set; }`

True (the default): the game may change settings with `link.Set(name, value)`
on a compatible bridge. The change is applied on the menu
thread like `menu.Set`: kept in range, reported as `Game`,
saved, and sent back to the game. A setting the menu shows as locked
(its `EnableIf` is false) is refused like the user's own click would be.
False: every such request is refused. A refusal is a WARN line in
`menu.Log` and in the game's log, with the reason.

#### `public bool CloseWhenGameExits { get; set; }`

True (the default): when the game leaves (it quit or crashed) and
doesn't come back within `GracePeriod`, the menu closes.
A restart inside the grace period reconnects and keeps the menu.
False: the menu stays open between game sessions.

#### `public bool Connected { get; }`

True while a game is connected (from its hello until it leaves).

#### `public void Dispose()`

Closes the pipe; the game's `MenuLost` fires. Done for you when the menu closes.

#### `public event Action? GameConnected`

Raised on the menu thread once the initial settings and the ready marker
are queued in order. This does not acknowledge receipt by the game.

#### `public event Action? GameDisconnected`

Raised on the menu thread when a game that completed menu-side startup leaves.

#### `public TimeSpan GracePeriod { get; set; }`

How long a game that left may take to reconnect before the menu closes. 3 seconds by default.

#### `public bool LogTraffic { get; set; }`

When true, `menu.Log` also gets every line sent ("→") and received
("←") on the pipe, heartbeats left out, at INFO. Off by default: turn it
on while debugging, it writes a line for every change.

```csharp
#if DEBUG
            bridge.LogTraffic = true;
            #endif
```

#### `public string Name { get; }`

The name the game connects with.

#### `public T? Value<T>(string name, T? fallback = default)`

A value the game published, converted (bool, numbers, enums, strings),
or `fallback`. For a label row:

```csharp
[Label] public string Enemies => $"{_app?.Bridge?.Value("Enemies", 0)} enemies";
```

#### `public string? Value(string name)`

A value the game published, as text, or null (none yet, or no game
connected). A name the game still hasn't published 3 seconds after it
connected is reported once to `menu.Log`.

## Laniakea.LaniakeaError

public sealed class LaniakeaError

An error Laniakea UI reported (`ErrorReported`): one that closed
the menu, or one in your own code that the menu caught and survived.

### Members

#### `public Exception Exception { get; }`

The exception.

#### `public bool Fatal { get; }`

True when the error closed the menu; false when the menu caught it and goes on.

#### `public string? LogFile { get; }`

The `error.log` the details were written to, or null when it couldn't be written (or wasn't, see `ErrorReported`).

#### `public string Message { get; }`

The text Laniakea UI shows for it (in the message box, or the notification), without the log path.

#### `public string ToString()`

_Inherited documentation (`<inheritdoc/>`)._

#### `public string? Where { get; }`

The place in your code that failed ("OnDraw", "Changed handler", "Panel \"Radar\""), or null for an error that closed the menu.

## Laniakea.LaniakeaFrame

public sealed class LaniakeaFrame

The menu running inside your own ImGui program, from
`Attach`. Call `Draw` once per frame.

```csharp
var frame = menu.Attach(myBackend);   // on your render thread, before the first frame
// After ImGui.NewFrame():
frame.Draw();
// After your backend has consumed ImGui's draw data:
frame.CompleteFrame();

```

### Members

#### `public void CompleteFrame()`

Call on the host render thread once it has submitted or discarded this frame's draw data.
An in-frame close may leave pictures referenced by that data; this call completes the
close and safely releases them. If omitted, `Draw` in a later ImGui frame
assumes the previous data has already been consumed and completes the close before drawing.

Available in Laniakea 1.5.0 and later.

#### `public void Draw()`

Draws one frame of Laniakea UI (your OnDraw, the menu, notifications) into the current ImGui frame.

#### `public bool IsRunning { get; }`

False once the menu has closed; `Draw` then does nothing.

## Laniakea.LaniakeaLog

public sealed class LaniakeaLog

The app's log: `menu.Log.Info("Connected")`. Keeps the last
`LogSize` lines in memory, shows them on a Log
page when `LogPage` is on, and appends them to
`LogFile` when set. Safe from any thread; writing
never waits for the disk. (Crashes still go to error.log as before.)

### Members

#### `public void Clear()`

Forgets the lines kept in memory (the file keeps them).

#### `public IReadOnlyList<Laniakea.LogEntry> Entries { get; }`

The lines kept, oldest first.

#### `public void Error(string text, Exception? error = null)`

Writes an error, with the exception's type and message when given; its
stack trace is kept in `Details` and written to the log file.

#### `public void Info(string text)`

Writes an information line.

#### `public void Warn(string text)`

Writes a warning.

#### `public void Write(Laniakea.LogLevel level, string text)`

Writes a line.

#### `public event Action<Laniakea.LogEntry>? Written`

Runs on the thread that writes the line: often the menu thread, but the bridge writes
from its pipe threads and a `Set` from yours, so a handler that touches the UI
must hand the work over itself. The final settings-save failure during shutdown is
logged without calling subscribers.

## Laniakea.LaniakeaMenu

public static class LaniakeaMenu

The entry point: one call opens the overlay menu for a settings object.

### Members

#### `public static Laniakea.LaniakeaApp<TSettings> Create<TSettings>(TSettings settings, Laniakea.LaniakeaOptions? options = null) where TSettings : class`

Builds the menu for `settings` without opening it.
Subscribe to its events, then call `Start`
(returns at once), `Run` (waits) or
`Attach` (your own ImGui program).

- `InvalidOperationException`: A mistake in the settings class (the message names the member) or in `options`.
- `ArgumentNullException`: `settings` or `Theme` is null.

#### `public static void Notify(string message, Laniakea.NoticeKind kind = Info)`

Shows a short message in a corner of the screen for a few seconds
("Config saved"). Safe to call from any thread, before or while the
menu runs. The Theme page sets the corner, time and size, and can turn
them off (errors still show).

#### `public static int Run<TSettings>(TSettings settings, Laniakea.LaniakeaOptions? options = null) where TSettings : class`

The one-line version of `Create<T>`: builds the menu,
opens the overlay and waits until it is closed (Exit app button, panic key
or an error). The final settings save has been attempted and
`OnClose` has run when it returns. Returns 0, or 1 after an error: return it from `Main`.

Start your own work (on another thread) **before** calling it,
and stop it in `OnClose`. For events, writes from
code or snapshots, use `Create<T>`; Run is exactly
`Create`, then `Run`.

The menu writes the settings object on its own render thread.
Reading `bool`, `int`, `float`, enum and `Key`
fields from other threads does not tear, but separate reads do not give
a consistent group of values. Larger values such as a `Vector4` colour
can tear even when copied into a local. Use `Create<T>`
and `Snapshot` for a consistent read of
menu settings. Treat the returned snapshot as read-only.

Mistakes in the settings class or options show a message box that
names the member (details go to `error.log` next to the exe) and return 1.

## Laniakea.LaniakeaOptions

public sealed class LaniakeaOptions

How the menu window behaves. Every property has a sensible default.

### Members

#### `public LaniakeaOptions()`

_Implicit parameterless constructor._

#### `public bool AutoSave { get; init; }`

Saves the settings to `SettingsFile` whenever they change,
and loads them at start-up. Off (the default): every start uses the class's defaults.

#### `public bool BindsWhileMenuOpen { get; init; }`

True (the default): `Bind`s work while the menu is open.
False: no bind is active while the menu is showing.

#### `public bool CloseWhenTargetExits { get; init; }`

True (the default): when the target game closes, the menu closes too
(and saves), and it doesn't wait for the game to start again. False:
the menu keeps running and follows the game when it starts again.
No effect without a target.

#### `public string ConfigsFolder { get; init; }`

Folder for saved configs. A plain name is put next to the exe, or in
the per-user folder when that folder isn't writable (like `SettingsFile`).

#### `public bool ConfigsPage { get; init; }`

Adds Laniakea UI's Configs page under the "Settings" group: save, load and delete
named configs, and share them through the clipboard. Off by default.

#### `public string? DataDirectory { get; init; }`

One folder for everything the app writes: settings, configs, themes,
logs, the error log, markers and pictures. Null (the default): the
current behaviour, next to the exe or in the per-user folder.

A relative path is placed next to the exe; an absolute path is
used as given. With this set, Laniakea UI does not check or write the exe
folder, so it is the choice for a menu that runs inside another
program.

#### `public Action<Laniakea.MenuShell>? DrawLayout { get; init; }`

Draws the menu's whole frame: you decide where the navigation, the top bar and the
open page go. Only the window's background and border are drawn for you, and the
top edge (`DragStripHeight`) still drags the window.
Null (the default): the standard layout, which also stands in when this throws.

```csharp
DrawLayout = shell =>
            {
                var (bar, page) = (shell.Area with { H = 56 }, shell.Area);
                MyTabs.Draw(shell, bar);
                shell.DrawPage(new Rect(page.X, bar.Bottom, page.W, page.H - bar.H));
            }
```

#### `public Action<Laniakea.MenuShell>? DrawSidebar { get; init; }`

Draws your own sidebar instead of Laniakea UI's, every frame the menu is open.
The sidebar's background is already drawn, `SidebarWidth` wide;
the top bar and the pages stay Laniakea UI's. Null (the default): the standard sidebar.
If it throws, the error is reported and the standard sidebar shows until the menu
is opened again. Set this or `DrawLayout`, not both.

```csharp
DrawSidebar = shell => MySidebar.Draw(shell)
```

#### `public Laniakea.ErrorDialog ErrorDialog { get; init; }`

Whether an error that closes the menu shows a message box. `Auto`
(the default): yes when the menu runs as its own program, no with
`Attach`. The details always go to `error.log`
and to `ErrorReported`. The environment variable
`APP_NO_DIALOGS=1` turns every message box off,
whatever this says.

#### `public bool ExcludeFromCapture { get; init; }`

False (the default): the overlay shows in screenshots and recordings
like any window. True: Windows leaves Laniakea UI's overlay out of screen
capture (OBS display capture, screenshots, screen sharing), the way
password managers hide their windows. Needs Windows 10 version 2004 or
later; on older Windows a notification says it couldn't be turned on.
Applies to Laniakea UI's own overlay; with `Attach`
your program owns its window.

#### `public IReadOnlyDictionary<string, Laniakea.Theme>? ExtraThemes { get; init; }`

More themes for the Theme page's list, by name, next to Laniakea UI's presets.
Build them in code (`Themes.Dark with { ... }`) or ship JSON files in
`ThemesFolder` instead.

#### `public bool FlipModelSwapChain { get; init; }`

Experimental, false by default. True: Laniakea UI's own overlay draws through a
flip-model swap chain that DirectComposition puts on the window, instead of the
classic one: the compositor copies less each frame. Check on your machines that
the overlay stays see-through and click-through before you ship with it.
Ignored with `Attach`.

#### `public Laniakea.FontFiles? Fonts { get; init; }`

Your own font files instead of Inter (shipped in `Fonts/` next to
the exe) and Segoe UI. Null (the default): Laniakea UI's fonts.

#### `public Laniakea.Glyphs Glyphs { get; init; }`

The scripts the menu's fonts can draw, on top of Western European
text (Latin-1 and common punctuation), which is always there. A
character outside them shows as a box. Turn on what your
`Translate` or your own labels need:

```csharp
Glyphs = Glyphs.LatinExtended | Glyphs.Cyrillic
```

`LatinExtended`, `Greek` and
`Cyrillic` come from the menu's own font.
`Japanese`, `Chinese` and
`Korean` are merged in from `Fallback`,
or from the font Windows ships for that language; they make the font
atlas much bigger, so text drawn larger than the theme's sizes is then
scaled up instead of baked twice. Default: `Latin`.

#### `public Laniakea.RuntimeIdentity Identity { get; init; }`

Technical names an app leaves on the machine: window class, mutex,
bridge pipe, marker files and the per-user folder. `Title`
stays the name people see. Set this before the menu is created.

#### `public bool KeyboardNavigation { get; init; }`

Enables general keyboard navigation of menu controls: Tab, arrows, page scrolling,
and focused control activation. Off by default. Search, text entry, key capture,
configured shortcuts and gamepad input are unchanged. This is the start value;
set `menu.KeyboardNavigation` while the menu runs. With `Attach`, this
controls Laniakea UI's own navigation shortcuts; the host owns ImGui's flags.

#### `public bool KeysOnlyWhenTargetFocused { get; init; }`

True (the default): with a target set, the menu key, binds, hotkeys and
config keys only work while the game or the menu is in front, so typing
in another program doesn't trigger them. The panic key always works.
No effect without a target.

#### `public bool LiveScale { get; init; }`

False (the default): a new UI scale snaps in when the slider is let go.
True: the menu resizes live while the slider is dragged.

#### `public string? LogFile { get; init; }`

A file every log line is appended to, or null for none. Relative paths
are next to the exe, or in the per-user folder when that folder isn't writable. Can't be empty.

#### `public bool LogPage { get; init; }`

Adds a Log page (under Settings) showing `Log`, newest first.

#### `public int LogSize { get; init; }`

How many lines `Log` keeps in memory.

#### `public int MaxFrameRate { get; init; }`

The most frames a second Laniakea UI's own overlay draws: 120 by default. The
overlay waits for the monitor's refresh too, so on a 60 Hz or 120 Hz screen this
changes nothing; on a faster screen it keeps the overlay from taking GPU and CPU
time from the game. 0: no cap beyond the monitor's refresh. Otherwise 15 to 1000.
Ignored with `Attach`, where your program draws.

#### `public Laniakea.Key MenuKey { get; init; }`

Shows and hides the menu. Can't be `None`: it is the only way to bring a hidden menu back.

#### `public Laniakea.MenuParts MenuParts { get; init; }`

Which parts of Laniakea UI's menu frame show: the Exit app button, the X, search,
undo, right-click reset and Laniakea UI's own notifications. All by default.

```csharp
MenuParts = MenuParts.All & ~(MenuParts.UnloadButton | MenuParts.Notices)
```

#### `public Laniakea.ScreenCorner NotificationCorner { get; init; }`

Where notifications show. Bottom right by default. A start value, like `Notifications`;
`menu.NotificationCorner` changes it while the menu runs.

#### `public float NotificationSeconds { get; init; }`

How long each notification stays, in seconds (0.5 to 60). 3.5 by default. A start value, like `Notifications`.

#### `public bool Notifications { get; init; }`

True (the default): notifications show. False: only errors show.
A start value: with the Theme page's Overlay card, the user can change it.

#### `public Action? OnClose { get; init; }`

Runs once when the app closes (Exit app, the panic key, `Stop` or an
error), after the final save attempt, on Laniakea UI's render thread (with
`Attach`: the thread that draws the closing frame). The process
keeps running afterwards. If the menu can't start inside
`Run<T>`, it runs there, on the caller's thread.
Use it to stop your own work cleanly.

#### `public Action<Laniakea.DrawContext>? OnDraw { get; init; }`

Runs every frame, menu open or not, to draw your own things on the
full-screen overlay (behind the menu): a crosshair, a counter, a label.
It runs on the render thread, so keep it quick. Coordinates are screen pixels.

```csharp
OnDraw = draw => draw.Circle(draw.Screen / 2, 4, Theme.Rgb(0xFFFFFF))
```

#### `public Func<System.Text.Json.Nodes.JsonObject, int, System.Text.Json.Nodes.JsonObject>? OnMigrate { get; init; }`

Called when the settings file was written by an older
`SettingsVersion`, before anything is read from it. Gets the
whole file and the version it was written with; return it changed (or
a new object). The `settings` section holds your class's values.

```csharp
OnMigrate = (file, from) =>
            {
                if (from < 2 && file["settings"] is JsonObject s && s["Fov"] is { } fov)
                    s["Aim.Fov"] = fov.DeepClone(); // Fov moved into the Aim card
                return file;
            }
```

#### `public Laniakea.Key PanicKey { get; init; }`

Closes the whole app immediately, with no confirmation. `None` (the default) = no panic key;
`End` is a good one. Can't be `Delete` or `Backspace`:
they delete text and are too easy to hit.

#### `public string? PictureFolder { get; init; }`

Where picked pictures are copied. Null: `DataDirectory`,
or next to the exe when that is null. A relative path is placed under
`DataDirectory` (or next to the exe).

#### `public string SettingsFile { get; init; }`

The settings file. A plain name is put next to the exe; when that folder
isn't writable (installed under Program Files) it goes to the per-user
folder instead (see `Identity`). Defaults to
`SettingsFileName`. A rooted path is used as given.

#### `public int SettingsVersion { get; init; }`

The version of your settings class, written to the settings file. Raise
it when you change the class in a way `SavedAsAttribute`
can't cover, and handle the old shape in `OnMigrate`.

#### `public bool ShowInTaskbar { get; init; }`

False (the default): the overlay has no taskbar button and no Alt+Tab entry.
True: it gets both, so users can find the app. Applies to Laniakea UI's own overlay;
with `Attach` your program owns its window.

#### `public bool SingleInstance { get; init; }`

True (the default): a second copy of the app from the same folder doesn't start
(see `InstanceKey`). False: every copy starts. They
then share the settings and config files, so give each copy its own
`SettingsFile` or `DataDirectory`.

#### `public bool StartHidden { get; init; }`

Starts with the menu closed: the overlay (OnDraw, HUD panels) runs, and
the menu key or `menu.Visible = true` opens it. No Shown or Hidden
event fires for the starting state.

#### `public bool StorePickedPictures { get; init; }`

True (the default): a picked picture is copied and the settings store
only its file name. False: the picked file's full path is stored and
nothing is copied.

#### `public string? Target { get; init; }`

The game the overlay belongs to, by process name: `"Bloodshed.exe"`
or `"Bloodshed"`. Null (the default): the overlay covers the main
screen, as before. With a target the overlay sits exactly on the game's
picture (any monitor), moves and resizes with it, draws nothing while
it is minimized or not running, and gives it the keyboard back when the
menu closes. See `KeysOnlyWhenTargetFocused`,
`TargetFound` and `Target`.
Exclusive fullscreen games hide every overlay: use borderless or windowed.

#### `public int TargetProcessId { get; init; }`

The target by process id instead of by name (0 = not used).

#### `public nint TargetWindow { get; init; }`

The target by window handle instead of by name (zero = not used).

#### `public string? TargetWindowClass { get; init; }`

The class name of the game's window (Spy++ shows it, for example
`"UnityWndClass"` or `"UnrealWindow"`). Null (the default): the
target's largest visible window. Set it when the game has more than one
window and the wrong one is picked.

#### `public Laniakea.Theme Theme { get; init; }`

Colours, sizes and fonts. See `Themes`.

#### `public bool ThemePage { get; init; }`

Adds Laniakea UI's Theme page under the "Settings" group: preset, accent colour,
background picture, opacity, UI scale, watermark and notifications.
The choices are saved with the settings. Off by default. Show only some of
its cards with `ThemePageParts`; `UiScale`,
`Watermark` and the notification options are its start values.

#### `public Laniakea.ThemePageParts ThemePageParts { get; init; }`

Which cards the Theme page shows when `ThemePage` is on. All by
default. A card left out keeps the values from these options.

```csharp
ThemePage = true, ThemePageParts = ThemePageParts.Colours | ThemePageParts.Size
```

#### `public string? ThemesFolder { get; init; }`

Where theme files (`*.json`) are read from, live: yours and the
user's. A plain name is placed like `SettingsFile`: next to the
exe, or in the per-user folder (theme files shipped next to the
exe are copied there once). The Theme page's editor saves there. Null (the default) turns theme files,
the editor and "Open themes folder" off; `"themes"` is the usual name. Can't be empty.

#### `public string Title { get; init; }`

Name shown at the top of the sidebar and in the window title.

#### `public Func<string, string?>? Translate { get; init; }`

Translates the text the menu draws: the built-in Configs and Theme pages,
buttons, notices, and your own labels too. Called with the English (or
your) text; return the translation, or `null` to keep it. Each text
is asked for once and remembered, so a lookup in a dictionary is enough.
`menu.Translate` switches the language while the menu runs, without a restart.
Text you draw on the game (`Painter.TextAt`), text being typed and
Windows message boxes are not translated. An exception counts as `null`.

```csharp
Translate = text => German.TryGetValue(text, out var de) ? de : null,
```

#### `public int UiScale { get; init; }`

The menu's size in percent (50 to 200). 100 by default; the menu already grows
with the screen's resolution. A start value: with the Theme page's Size card,
the user picks between 80 and 150 %.

#### `public bool Watermark { get; init; }`

Shows the watermark: a small bar with the title, FPS and time. Off by default.
A start value: with the Theme page's Overlay card, the user can change it.

## Laniakea.ListOfAttribute

public sealed class ListOfAttribute : Laniakea.ControlAttribute

An editable list: add, remove, drag to reorder, and an inline editor for
each item made from the item class's own attributes. The member must be a
`List<T>` of that class, which needs a parameterless constructor.

```csharp
[ListOf(typeof(Waypoint))] public List<Waypoint> Points = [];

             public class Waypoint
             {
                 [Text] public string Name = "New point";
                 [Slider(0, 100)] public float X, Y;
             }
```

### Members

#### `public ListOfAttribute(Type itemType, int line = 0, string file = "")`

- `itemType`: The class each item is.
- `line`: Filled in by the compiler.

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public Type ItemType { get; }`

The class each item is.

#### `public int Max { get; set; }`

Most items the user can add (0: no limit).

#### `public string? TitleFrom { get; set; }`

A string member of the item shown as its title in the list. When not
set, a member called Name or Title is used, else "Item 1", "Item 2"...

## Laniakea.LogEntry

public sealed class LogEntry

One line of the log.

- `time`: When it was written (local time).
- `level`: How serious it is.
- `text`: What was written.

### Members

#### `public LogEntry(DateTime time, Laniakea.LogLevel level, string text)`

One line of the log.

- `time`: When it was written (local time).
- `level`: How serious it is.
- `text`: What was written.

#### `public string? Details { get; init; }`

The exception behind an `Error` line (type, message and stack trace), or null. The log file gets it under the line.

#### `public Laniakea.LogLevel Level { get; init; }`

How serious it is.

#### `public string Line { get; }`

"14:03:52  WARN  text", made once.

#### `public string Text { get; init; }`

What was written.

#### `public DateTime Time { get; init; }`

When it was written (local time).

#### `public string ToString()`

The same as `Line`.

## Laniakea.LogLevel

public enum LogLevel

How serious a `LaniakeaLog` line is.

### Members

#### `public const Laniakea.LogLevel Error`

Something failed.

#### `public const Laniakea.LogLevel Info`

Something happened.

#### `public const Laniakea.LogLevel Warn`

Something looks wrong but the app goes on.

## Laniakea.MenuPage

public sealed class MenuPage

One page of the menu, for your own navigation (`Pages`).
The same page is always the same object, so compare with `==`.

### Members

#### `public string? Group { get; }`

The heading the page belongs under, or null.

#### `public Laniakea.Icon Icon { get; }`

The page's icon.

#### `public string? IconName { get; }`

A `CustomIcons` name to draw instead of `Icon`, or null.

#### `public string Name { get; }`

The page's name, as in `[Page("Name")]` or `Add`.

#### `public IReadOnlyList<string> Tabs { get; }`

The page's tabs in order; empty for a page without `[Tab]`.

## Laniakea.MenuParts

public enum MenuParts

The parts of Laniakea UI's menu frame around your pages (`MenuParts`).
All are on by default; leave one out to turn it off.

```csharp
MenuParts = MenuParts.All & ~MenuParts.UnloadButton
```

### Members

#### `public const Laniakea.MenuParts All`

Every part (the default).

#### `public const Laniakea.MenuParts CloseButton`

The X in the top bar, which hides the menu. The menu key always works.

#### `public const Laniakea.MenuParts None`

None of them.

#### `public const Laniakea.MenuParts Notices`

Laniakea UI's own notifications: "Fov on" when a hotkey flips a toggle, "Undid …",
"… is back to its default", "Nothing to undo" and "Loaded config …".
Errors always show, and your own `Notify` calls are not affected.

#### `public const Laniakea.MenuParts ResetOnRightClick`

A right-click on a row's label puts its value back to the default.

#### `public const Laniakea.MenuParts Search`

The search field in the sidebar and Ctrl+K.

#### `public const Laniakea.MenuParts Undo`

Ctrl+Z undoes the last change; Ctrl+Y (or Ctrl+Shift+Z) redoes it.

#### `public const Laniakea.MenuParts UnloadButton`

The Exit app button at the bottom of the sidebar; a second click after 300 ms, within three seconds, confirms exit.
Without it, the app closes through the panic key, `Stop` or your own button.

## Laniakea.MenuShell

public sealed class MenuShell

The menu's frame, handed to your own sidebar (`DrawSidebar`)
or your own layout (`DrawLayout`) every frame the menu is open.
You draw and place things; Laniakea UI keeps the pages, controls, saving, undo,
configs, popups, window dragging and resizing.

```csharp
DrawSidebar = shell =>
            {
                var row = new Rect(shell.Area.X + 12, shell.Area.Y + 60, shell.Area.W - 24, 32);
                foreach (var page in shell.Pages)
                {
                    if (shell.Clicked(row, page.Name, out var hovered)) shell.Open(page);
                    shell.Painter.Text(TextStyle.Body, row, page.Name,
                        page == shell.Page ? shell.Theme.Accent : hovered ? shell.Theme.Ink : shell.Theme.Ink2);
                    row = row with { Y = row.Bottom + 4 };
                }
            }
```

Use it only inside the callback, on the menu's thread. Coordinates are layout
pixels: the UI scale is applied for you.

### Members

#### `public Laniakea.Rendering.Rect Area { get; }`

The part that is yours: the sidebar in `DrawSidebar`, the whole window in `DrawLayout`.

#### `public bool Clicked(Laniakea.Rendering.Rect area, string id, out bool hovered)`

True on the frame the left button goes down over `area`. Shows the hand
cursor while hovered, and ignores the mouse while a popup is open.

- `area`: Where it can be clicked.
- `id`: Tells it apart from your other clickable areas: use each one once a frame.
- `hovered`: The mouse is over it.

#### `public void DrawPage(Laniakea.Rendering.Rect area)`

Draws the open page in `area`: its cards and controls, or your code page. It scrolls
when it doesn't fit. Only in `DrawLayout`; with your own sidebar Laniakea UI does it.

- `InvalidOperationException`: It was already drawn this frame.

#### `public bool DrawSearch(Laniakea.Rendering.Rect field, Laniakea.Rendering.Rect results)`

Draws Laniakea UI's search (Ctrl+K). While something is typed, the matches fill
`results` and it returns true: leave your page list out then.

- `InvalidOperationException`: The search was already drawn this frame (the standard sidebar has one).

#### `public void DrawSidebar(Laniakea.Rendering.Rect area)`

Draws Laniakea UI's own sidebar in `area`. Its outer corners are rounded for the window's left edge.

- `InvalidOperationException`: It was already drawn this frame.

#### `public void DrawTopBar(Laniakea.Rendering.Rect area)`

Draws Laniakea UI's own top bar in `area`: breadcrumb, title, tabs and the X. Only in `DrawLayout`.

- `InvalidOperationException`: It was already drawn this frame.

#### `public void Hide()`

Closes the menu, like the X. The menu key opens it again.

#### `public void Open(Laniakea.MenuPage page, string? tab = null)`

Opens `page`, on `tab` if given (else on the tab it was left on).
The tab is found as by `ShowPage`: its exact name first, else the one tab that differs only in capitalization.

- `ArgumentException`: The page does not belong to this menu, has no tab with that name, or two tabs match it.
- `InvalidOperationException`: Called outside the callback.

#### `public Laniakea.MenuPage Page { get; }`

The open page.

#### `public IReadOnlyList<Laniakea.MenuPage> Pages { get; }`

Every page in menu order: yours, code pages, then Laniakea UI's own (Configs, Theme).

#### `public Laniakea.Rendering.Painter Painter { get; }`

Draws shapes, text, icons and pictures.

#### `public string? Tab { get; }`

The open tab of `Page`, or null when it has no tabs.

#### `public Laniakea.Theme Theme { get; }`

The theme to draw with: the app's, with the user's choices from the Theme page.

#### `public string Title { get; }`

The app's name (`Title`).

#### `public void Unload()`

Closes the whole app at once, like a confirmed Exit app. Ask the user first.

#### `public void Widgets(string id, Laniakea.Rendering.Rect area, Action<Laniakea.Ui> body)`

Fills `area` with the same widgets a code page has (`Ui`), cut off at its edges.

- `id`: Names the place: its widgets keep their state under it.
- `area`: Where the widgets go.
- `body`: Draws them.

#### `public Laniakea.Rendering.Rect Window { get; }`

The whole menu window.

## Laniakea.Mouse

public static class Mouse

The mouse, from anywhere: OnDraw, panels, code pages and controls.
Buttons are seen even while the menu is closed and clicks go to the game
(read from Windows directly), so a HUD can react to them. Positions are
overlay pixels, the same as screen pixels.

```csharp
if (Mouse.Hovered(box)) draw.Painter.Border(box, Theme.Rgb(0xFFFFFF));
```

### Members

#### `public static bool Clicked(Laniakea.MouseButton button = Left)`

True on the frame `button` went down.

#### `public static Vector2 Delta { get; }`

How far it moved since the last frame.

#### `public static bool Down(Laniakea.MouseButton button = Left)`

True while `button` is held.

#### `public static bool Hovered(Laniakea.Rendering.Rect area)`

True while the mouse is over `area`.

#### `public static Vector2 Position { get; }`

Where the mouse is.

#### `public static bool Released(Laniakea.MouseButton button = Left)`

True on the frame `button` was let go.

#### `public static float Wheel { get; }`

Wheel turns this frame: positive away from you. Only when Laniakea UI's
overlay receives the wheel, which it does while the menu takes the
mouse. While the menu is closed and click-through, Windows gives the
wheel to the game under the cursor, so this is 0; Laniakea UI installs no
global mouse hook. With `Attach`, your
program's own mouse handling decides.

## Laniakea.MouseButton

public enum MouseButton

A mouse button, for `Mouse`.

### Members

#### `public const Laniakea.MouseButton Back`

The back side button.

#### `public const Laniakea.MouseButton Forward`

The forward side button.

#### `public const Laniakea.MouseButton Left`

The left button.

#### `public const Laniakea.MouseButton Middle`

The middle button (the wheel).

#### `public const Laniakea.MouseButton Right`

The right button.

## Laniakea.NotSavedAttribute

public sealed class NotSavedAttribute : Attribute

A setting that lives for this session only: the row works as usual (and
raises `Changed`), but its value is never written to the settings file,
saved configs or config codes, so every launch starts from the class
default. For switches that should never come back on by themselves.
Its hotkey, if it has one, is still saved.

```csharp
[Toggle, NotSaved] public bool Immortality;
```

### Members

#### `public NotSavedAttribute()`

_Implicit parameterless constructor._

## Laniakea.NotSharedAttribute

public sealed class NotSharedAttribute : Attribute

Keeps a setting out of config codes (Export and `app.Config.ToCode`):
things that belong to one machine, such as a file path or a monitor number.
It is still saved in the settings file and in saved configs.

```csharp
[Text, NotShared] public string LogFolder = "";
```

### Members

#### `public NotSharedAttribute()`

_Implicit parameterless constructor._

## Laniakea.NoticeKind

public enum NoticeKind

The colour of a notification's marker: `LaniakeaMenu.Notify("Saved", NoticeKind.Success)`.

### Members

#### `public const Laniakea.NoticeKind Error`

Red. Shown even when the Theme page turns notifications off.

#### `public const Laniakea.NoticeKind Info`

Accent colour.

#### `public const Laniakea.NoticeKind Success`

Green.

## Laniakea.NumberAttribute

public sealed class NumberAttribute : Laniakea.ControlAttribute

A number box for an `int`, `float` or `double`: type the
value, or step it with − and +. Typed values outside
`Min`…`Max` are pulled back in.

```csharp
[Number(0, 10000, Step = 50, Suffix = " ms")] public int Delay = 250;
```

### Members

#### `public NumberAttribute(double min, double max, int line = 0, string file = "")`

A box between `min` and `max`.

#### `public NumberAttribute(int line = 0, string file = "")`

A number box for an `int`, `float` or `double`: type the
value, or step it with − and +. Typed values outside
`Min`…`Max` are pulled back in.

```csharp
[Number(0, 10000, Step = 50, Suffix = " ms")] public int Delay = 250;
```

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public string? Format { get; set; }`

.NET number format for the shown value, e.g. `"0.00"`. Default: as typed.

#### `public double Max { get; }`

The largest value (default: no limit).

#### `public double Min { get; }`

The smallest value (default: no limit).

#### `public double Step { get; set; }`

What − and + add or take away. Default 1.

#### `public string? Suffix { get; set; }`

Text after the value, e.g. `" ms"` (shown, not typed).

## Laniakea.PageAttribute

public sealed class PageAttribute : Attribute

Starts a new page in the sidebar. The member it sits on, and every member
after it, belong to this page until the next `[Page]`.

### Members

#### `public PageAttribute(string name, int line = 0, string file = "")`

Starts a new page in the sidebar. The member it sits on, and every member
after it, belong to this page until the next `[Page]`.

#### `public string? Group { get; set; }`

Sidebar heading this page is listed under, e.g. "Combat".

#### `public Laniakea.Icon Icon { get; set; }`

Icon next to the page name in the sidebar.

#### `public string? IconName { get; set; }`

A `CustomIcons` name, drawn instead of `Icon` once it is added.

#### `public int Line { get; }`

Source line, filled in by the compiler. Pages appear in file order.

#### `public string Name { get; }`

Text in the sidebar and the page title.

## Laniakea.PageList

public sealed class PageList

Pages made from code, next to the ones made from attributes. Reach it through
`Pages`. Safe from any thread: while the menu
runs, changes are applied between frames.

```csharp
menu.Pages.Add("Playground", ui => ui.Toggle("Immortality", ref immortality), Icon.Bolt);
```

### Members

#### `public void Add(string name, Action<Laniakea.Ui> draw, Laniakea.Icon icon = Sliders, string? group = null, string? iconName = null)`

Adds a page that `draw` fills every frame with immediate
widgets (`Ui`). It goes after the attribute pages, under
`group` in the sidebar (null: no heading).

- `name`: The page's name in the sidebar.
- `draw`: Fills the page every frame.
- `icon`: Its icon.
- `group`: The sidebar heading it goes under, or null.
- `iconName`: A `CustomIcons` name to draw instead of `icon`.


- `ArgumentException`: There is already a page with that name.

#### `public void Insert(int index, string name, Action<Laniakea.Ui> draw, Laniakea.Icon icon = Sliders, string? group = null, string? iconName = null)`

Like `Add`, but at a place of your choice: 0 is before your first page, and
the menu opens on the page that is first when it starts. A number past your last page
puts it there, before Laniakea UI's own pages (Configs, Theme).

```csharp
menu.Pages.Insert(0, "Overview", DrawOverview, Icon.Monitor);
```

- `index`: How many pages come before it.
- `name`: The page's name in the sidebar.
- `draw`: Fills the page every frame.
- `icon`: Its icon.
- `group`: The sidebar heading it goes under, or null.
- `iconName`: A `CustomIcons` name to draw instead of `icon`.


- `ArgumentException`: There is already a page with that name.
- `ArgumentOutOfRangeException`: `index` is negative.

#### `public IReadOnlyList<string> Names { get; }`

The names of every page, in sidebar order.

#### `public void Remove(string name)`

Removes a page made with `Add`. Pages from attributes stay.

## Laniakea.Panel

public sealed class Panel

A themed window on the overlay for a HUD: a radar, a list of keys, a
spectator list. Drawn with the same immediate widgets as code pages.
While the menu is open the user drags it by its title and resizes it
from the corner; where they put it is saved. Made by
`Panels`. Safe to change from any thread.

### Members

#### `public bool Background { get; set; }`

Draws a background and border. Off for a panel that draws everything itself.

#### `public void BringToFront()`

Puts it in front of the menu and the other panels (also what a click on it does).

#### `public bool ClickThrough { get; set; }`

While the menu is closed, clicks go through it to the game (the
default). Off: its widgets stay clickable, and the game gets no clicks
over it.

#### `public bool Closable { get; set; }`

Shows a ✕ in the title bar while the menu is open; clicking it hides the panel and calls `Closed`.

#### `public Action? Closed { get; set; }`

Called after the user closed it with its ✕ (to turn off the row that shows it, say).

#### `public bool FrameWhenClosed { get; set; }`

While the menu is closed, still draw the box and title (the default).
Off: only what the panel draws shows over the game, and the box comes
back when the menu opens so the user can move it (a radar that is just its circle).

#### `public bool Locked { get; set; }`

Can't be dragged or resized (saved).

#### `public string Name { get; }`

Its title, also the key it is saved under.

#### `public Vector2 Position { get; set; }`

Top-left corner, in overlay pixels (saved).

#### `public bool Resizable { get; set; }`

The user can resize it from its bottom-right corner while the menu is open.

#### `public bool ShowTitle { get; set; }`

Draws the title bar (the part it is dragged by). Without it the top edge drags while the menu is open.

#### `public bool ShowsWhenClosed { get; set; }`

Also shown while the menu is closed, like a HUD. Off: only with the menu.

#### `public Vector2 Size { get; set; }`

Width and height, in overlay pixels (saved).

#### `public bool Visible { get; set; }`

Shown at all (saved). Showing a hidden panel brings it to the front.
The user can only hide it with its ✕ when `Closable`.

## Laniakea.PanelList

public sealed class PanelList

The app's panels. Reach it through `Panels`.

```csharp
var radar = menu.Panels.Add("Radar", ui => DrawRadar(ui), new(20, 200), new(220, 220));
            radar.ShowsWhenClosed = true;
```

### Members

#### `public Laniakea.Panel Add(string name, Action<Laniakea.Ui> draw, Vector2? position = null, Vector2? size = null)`

Adds a panel that `draw` fills every frame. It starts at
`position` with `size` until the user moves it.

- `ArgumentException`: There is already a panel with that name.

#### `public Laniakea.Panel? this[string name] { get; }`

The panel called `name`, or null.

#### `public IReadOnlyList<string> Names { get; }`

Every panel's name, in the order they were added (later ones draw on top).

#### `public void Remove(string name)`

Removes a panel. Where it was stays saved, for when it is added again.

## Laniakea.PictureAttribute

public sealed class PictureAttribute : Laniakea.ControlAttribute

Picks a picture file for a `string` member: a thumbnail, "Choose" and
a remove button. The picked file is copied next to the exe as
`app-<member>.<ext>` and the member holds that file name
(null when there is no picture). PNG, JPG, BMP or GIF up to 16 MB.

### Members

#### `public PictureAttribute(int line = 0, string file = "")`

Picks a picture file for a `string` member: a thumbnail, "Choose" and
a remove button. The picked file is copied next to the exe as
`app-<member>.<ext>` and the member holds that file name
(null when there is no picture). PNG, JPG, BMP or GIF up to 16 MB.

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

## Laniakea.Pictures

public static class Pictures

Pictures for your own controls, pages and drawing: PNG, JPG, BMP and GIF
(animated GIFs play by themselves), loaded once and kept on the GPU, the
file dialog the built-in picture controls use, and the files picked with it.
Use on the menu's thread (inside a control, a page or OnDraw).

```csharp
if (Pictures.TryGet(path, out var texture, out var size))
                painter.Image(rect, texture, size, radius: 6f);
```

### Members

#### `public static void Choose(Laniakea.ControlContext context)`

Opens Windows' picture dialog for `context`'s control. Collect the result with `TryTakeChosen`.

#### `public static void Delete(string? saved, string baseName)`

Deletes the copy `Keep` made for `saved` (a full path to elsewhere is left alone).

#### `public static void Forget(string? path)`

Drops the picture at `path` from the GPU (it was replaced or removed). Freed next frame.

#### `public static string Keep(string pickedPath, string baseName)`

Copies a picked picture into the picture folder as `baseName`
(plus its extension) and returns what to save: just that file name, so
the settings hold no personal paths. With `StorePickedPictures`
off, the picked path is returned unchanged. If copying fails, the full path is returned.

#### `public static string Keep(string pickedPath, string targetFolder, string baseName)`

The same as `Keep`, into `targetFolder`
instead of the configured picture folder.

#### `public static string? PathOf(string? saved)`

The full path for a value `Keep` returned (a full path stays as it is), or null for none.

#### `public static bool TryGet(string? path, out nint texture, out Vector2 size)`

The picture at `path` as a texture to draw with
`Image`, or false if there is none or it can't be read.
Loaded once and kept until `Forget`; a file that couldn't be
read is retried when it changes on disk. Up to 16 MB.

#### `public static bool TryTakeChosen(Laniakea.ControlContext context, out string? path)`

True once, on the frame after the dialog opened by `Choose`
closed. `path` is the picked file, or null if it was cancelled.

## Laniakea.PopupContext

public struct PopupContext

A control's popup while it is being drawn: a panel on top of the whole
menu. Get one from `Popup` inside a `using`.

### Members

#### `public Laniakea.Rendering.Rect Bounds { get; }`

The popup's area. Lay the content out from this: it may have moved above the control to stay on screen.

#### `public bool Clicked(Laniakea.Rendering.Rect area, out bool hovered, string part = "")`

Like `Clicked`, for areas inside the popup.

#### `public void Close()`

Closes the popup (after the user picked something).

#### `public void Dispose()`

Ends the popup. A click outside it, or Esc, closes it.

#### `public bool Held(Laniakea.Rendering.Rect area, out bool hovered, string part = "")`

Like `Held`, for areas inside the popup (dragging).

#### `public Vector2 Mouse { get; }`

Mouse position in screen pixels.

#### `public Laniakea.Rendering.Painter Painter { get; }`

Draws inside the popup.

#### `public Laniakea.Theme Theme { get; }`

The theme to draw with.

## Laniakea.ProfileAttribute

public sealed class ProfileAttribute : Laniakea.ControlAttribute

The profile editor (name, tagline, picture) for a `UserProfile`
member. It takes the whole card, so put it first in its own section. The
first `[Profile]` in the settings class is also shown at the bottom of
the sidebar; clicking that card opens the editor.

### Members

#### `public ProfileAttribute(int line = 0, string file = "")`

The profile editor (name, tagline, picture) for a `UserProfile`
member. It takes the whole card, so put it first in its own section. The
first `[Profile]` in the settings class is also shown at the bottom of
the sidebar; clicking that card opens the editor.

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

## Laniakea.ProgressAttribute

public sealed class ProgressAttribute : Laniakea.ControlAttribute

A read-only bar for a `float` or `int` between
`min` and `max`, with the value beside it.
Your code sets the member; the user can't drag it. Not saved.

### Members

#### `public ProgressAttribute(float min, float max, int line = 0, string file = "")`

A read-only bar for a `float` or `int` between
`min` and `max`, with the value beside it.
Your code sets the member; the user can't drag it. Not saved.

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public string? Format { get; set; }`

.NET number format for the value, e.g. `"0%"` (0–1 shown as a percentage).

#### `public float Max { get; }`

The value of a full bar.

#### `public float Min { get; }`

The value of an empty bar.

#### `public string? Suffix { get; set; }`

Text after the value, e.g. `" ms"`.

## Laniakea.Rendering.Align

public enum Align

Horizontal placement of text in its box.

### Members

#### `public const Laniakea.Rendering.Align Center`

In the middle.

#### `public const Laniakea.Rendering.Align Left`

Against the left edge.

#### `public const Laniakea.Rendering.Align Right`

Against the right edge.

## Laniakea.Rendering.Anim

public static class Anim

Smooth values for your own controls, remembered by id between frames:
a hover glow that fades in and out, a knob that slides, a panel that opens.
Frame-rate independent. Use on the menu's thread.

```csharp
var glow = Anim.Toward(context.Id + ".hover", hovered ? 1f : 0f);
            painter.Fill(rect, Painter.WithAlpha(theme.Accent, 0.2f * glow));
```

### Members

#### `public const float DefaultSpeed`

How fast values move when the theme doesn't say: about 95 % of the way in a fifth of a second.

#### `public static float Hover(Laniakea.ControlContext context, bool hovered, string part = "")`

0 to 1: how far the hover fade for `context`'s control (or its `part`) has come.

#### `public static float On(Laniakea.ControlContext context, bool on, string part = "")`

0 to 1: the fade for a control that is pressed (or on): eases toward 1 while `on`.

#### `public static float Toward(string id, float target, float speed = 0)`

Moves the value for `id` toward `target`
and returns it. The first call returns `target` (nothing
animates in on the first frame). A higher `speed` is
snappier; 0 uses the theme's `AnimationSpeed`.

## Laniakea.Rendering.Corners

public enum Corners

Which corners of a rectangle are rounded.

### Members

#### `public const Laniakea.Rendering.Corners All`

All.

#### `public const Laniakea.Rendering.Corners Bottom`

Bottom.

#### `public const Laniakea.Rendering.Corners BottomLeft`

Bottom left.

#### `public const Laniakea.Rendering.Corners BottomRight`

Bottom right.

#### `public const Laniakea.Rendering.Corners Left`

Left.

#### `public const Laniakea.Rendering.Corners None`

None.

#### `public const Laniakea.Rendering.Corners Right`

Right.

#### `public const Laniakea.Rendering.Corners Top`

Top.

#### `public const Laniakea.Rendering.Corners TopLeft`

Top left.

#### `public const Laniakea.Rendering.Corners TopRight`

Top right.

## Laniakea.Rendering.Direction

public enum Direction

Which way a `Chevron` points.

### Members

#### `public const Laniakea.Rendering.Direction Down`

Down.

#### `public const Laniakea.Rendering.Direction Left`

‹

#### `public const Laniakea.Rendering.Direction Right`

›

#### `public const Laniakea.Rendering.Direction Up`

Up.

## Laniakea.Rendering.Painter

public struct Painter

Thin drawing layer over an ImGui draw list. Text is always drawn at the
size its font was baked at and on whole pixels, which keeps it crisp.
Controls get one through `Painter`.

### Members

#### `public void Arc(Vector2 centre, float radius, float from, float to, Vector4 colour, float thickness = 1, int segments = 24)`

Arc of a circle, angles in radians, 0 = right, clockwise.

#### `public void Border(Laniakea.Rendering.Rect r, Vector4 colour, float radius = 0, float thickness = 1, Laniakea.Rendering.Corners corners = All)`

Outlines a rectangle, with rounded corners if `radius` is above 0.

#### `public void Capsule(Vector2 a, Vector2 b, float width, Vector4 colour)`

Thick line with round ends, like a stroked SVG line with round caps.

#### `public void Chevron(Vector2 centre, float size, Laniakea.Rendering.Direction direction, Vector4 colour)`

A small chevron `size` pixels across, centred on `centre`.

#### `public void Circle(Vector2 centre, float radius, Vector4 colour, float thickness = 1, int segments = 32)`

Outlines a circle.

#### `public void CircleFill(Vector2 centre, float radius, Vector4 colour, int segments = 32)`

Fills a circle.

#### `public void ConvexFill(ReadOnlySpan<Vector2> points, Vector4 colour)`

The same, from a span (a `[..]` list of points passed here is made on the stack).

#### `public void ConvexFill(Vector2[] points, Vector4 colour)`

Filled convex shape through `points`.

#### `public void Diamond(Vector2 centre, float radius, Vector4 colour)`

Fills a diamond (a square turned 45 degrees).

#### `public void Ellipse(Vector2 centre, Vector2 radius, Vector4 colour, float thickness = 1, int segments = 32)`

Outlines an ellipse.

#### `public void EllipseFill(Vector2 centre, Vector2 radius, Vector4 colour, int segments = 32)`

Fills an ellipse.

#### `public Laniakea.Rendering.Painter Faded(float opacity)`

A painter that draws everything at `opacity` (0–1) of
its normal strength. Laniakea UI uses it to dim rows that are turned off.

#### `public void Fill(Laniakea.Rendering.Rect r, Vector4 colour, float radius = 0, Laniakea.Rendering.Corners corners = All)`

Fills a rectangle, with rounded corners if `radius` is above 0.

#### `public void GradientFill(Laniakea.Rendering.Rect r, Vector4 topLeft, Vector4 topRight, Vector4 bottomRight, Vector4 bottomLeft)`

Rectangle with a colour per corner, blended across (no rounding).

#### `public bool Icon(string name, Laniakea.Rendering.Rect box, Vector4 colour)`

Draws a `CustomIcons` icon in `box`, tinted
`colour`. False (and nothing drawn) when there is no
icon by that name or its picture hasn't loaded yet.

#### `public void Icon(Laniakea.Icon icon, Laniakea.Rendering.Rect box, Vector4 colour)`

Draws one of Laniakea UI's icons in `box`.

#### `public void Image(Laniakea.Rendering.Rect r, nint texture, Vector2 textureSize, float radius = 0, float opacity = 1, Laniakea.Rendering.Corners corners = All)`

Draws a GPU texture into `r`, cropped to fill it
(the middle of a picture of another shape is kept), with rounded corners.

#### `public void Line(Vector2 a, Vector2 b, Vector4 colour, float thickness = 1)`

Draws a line.

#### `public static Vector2 Measure(Laniakea.Rendering.TextStyle style, string text)`

Size of `text` in the given font.

#### `public static Vector2 MeasureAt(string text, float size = 0)`

Size of `text` drawn by `TextAt` at `size` pixels (0 = body size).

#### `public void PolygonFill(ReadOnlySpan<Vector2> points, Vector4 colour)`

The same, from a span (a stackalloc'd or moved copy of a shape, with no allocation).

#### `public void PolygonFill(Vector2[] points, Vector4 colour)`

Filled shape through `points`, convex or not (no self-crossing).

#### `public void Polyline(ReadOnlySpan<Vector2> points, Vector4 colour, float thickness = 1, bool closed = false)`

Lines through `points`, from a span.

#### `public void Polyline(Vector2[] points, Vector4 colour, float thickness = 1, bool closed = false)`

Line through `points`; `closed` joins the last point to the first.

#### `public void PopClip()`

Ends the clip started by `PushClip`.

#### `public void PushClip(Laniakea.Rendering.Rect area)`

Only draws inside `area` until `PopClip`.

#### `public static Vector2 ScreenSize { get; }`

Size of the screen the overlay covers, in pixels (for drawing in `OnDraw`).

#### `public void Text(Laniakea.Rendering.TextStyle style, Laniakea.Rendering.Rect box, string text, Vector4 colour, Laniakea.Rendering.Align align = Left)`

Draws text vertically centred in `box`. Text wider
than the box is cut off at its right edge.

#### `public void TextAt(Vector2 position, string text, Vector4 colour, float size = 0, Laniakea.Rendering.Align align = Left, bool outline = true)`

Draws `text` with its top edge at `position`.
`align` says which part of the text sits on the point
(`Align.Center` to centre a name over a box). `size`
is in pixels (0 = the theme's body size). With `outline`,
a thin black edge keeps it readable over bright scenes.

```csharp
painter.TextAt(new(box.Center.X, box.Y - 16), "Target", colour, align: Align.Center);
```

#### `public void VerticalGradientLeftRounded(Laniakea.Rendering.Rect r, Vector4 top, Vector4 middle, Vector4 bottom, float radius, float middleAt = 0.6, int strips = 40)`

Three-stop vertical gradient with rounded left corners. ImGui has no
rounded gradient, so it is drawn as thin strips.

#### `public static Vector4 WithAlpha(Vector4 colour, float alpha)`

Colour with a different opacity, e.g. `Painter.WithAlpha(theme.Accent, 0.16f)`.

## Laniakea.Rendering.Rect

public struct Rect : IEquatable&lt;Laniakea.Rendering.Rect&gt;

An axis-aligned rectangle in screen pixels.

### Members

#### `public Rect(float X, float Y, float W, float H)`

An axis-aligned rectangle in screen pixels.

#### `public float Bottom { get; }`

Y + H.

#### `public Vector2 Center { get; }`

The middle point.

#### `public bool Contains(Vector2 point)`

True if the point is inside (edges included).

#### `public void Deconstruct(out float X, out float Y, out float W, out float H)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public bool Equals(Laniakea.Rendering.Rect other)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public bool Equals(object obj)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public static Laniakea.Rendering.Rect FromPoints(Vector2 a, Vector2 b)`

The rectangle between two corners, in either order: `Rect.FromPoints(head, feet)`.

#### `public int GetHashCode()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public float H { get; init; }`

_The positional record property for this parameter; the record type documents its meaning._

#### `public Laniakea.Rendering.Rect Inset(float amount)`

Shrinks every side by `amount` (negative grows).

#### `public Laniakea.Rendering.Rect Intersect(Laniakea.Rendering.Rect other)`

The part of this rectangle inside `other` (empty if none).

#### `public bool IsEmpty { get; }`

True if the width or height is 0 or less.

#### `public Vector2 Max { get; }`

The bottom-right corner.

#### `public Vector2 Min { get; }`

The top-left corner.

#### `public Laniakea.Rendering.Rect Offset(float x, float y)`

The same rectangle moved by (`x`, `y`).

#### `public float Right { get; }`

X + W.

#### `public Vector2 Size { get; }`

(W, H).

#### `public string ToString()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public float W { get; init; }`

_The positional record property for this parameter; the record type documents its meaning._

#### `public float X { get; init; }`

_The positional record property for this parameter; the record type documents its meaning._

#### `public float Y { get; init; }`

_The positional record property for this parameter; the record type documents its meaning._

## Laniakea.Rendering.TextCache&lt;T&gt;

public sealed class TextCache&lt;T&gt;

Remembers the text made for the last value, so a control that draws the
same value every frame makes no new string. Keep one per control.

### Members

#### `public TextCache<T>(Func<T?, string> make)`

Remembers the text made for the last value, so a control that draws the
same value every frame makes no new string. Keep one per control.

#### `public string Get(T? value)`

The text for `value`: made the first time, then reused while the value stays the same.

## Laniakea.Rendering.TextStyle

public enum TextStyle

The theme's three fonts.

### Members

#### `public const Laniakea.Rendering.TextStyle Body`

Labels and values (Regular, `BodyFontSize`).

#### `public const Laniakea.Rendering.TextStyle Caption`

Headings, hints and badges (Medium, `CaptionFontSize`).

#### `public const Laniakea.Rendering.TextStyle Title`

Page titles and the app name (SemiBold, `TitleFontSize`).

## Laniakea.Rendering.Tooltip

public static class Tooltip

Hover help in the theme's popup colours (set each frame by `Apply`),
wrapped to a readable width.

### Members

#### `public static void Show(string text)`

Shows `text` as a themed tooltip at the mouse this frame.

## Laniakea.RuntimeIdentity

public sealed class RuntimeIdentity

The technical names a Laniakea UI app leaves on the machine: window class, mutex,
pipe, marker files and the per-user folder. They are separate from
`Title`, which is the name people see.

A default app uses neutral names (`local.app`, `.app-data`,
`settings.json`) and needs no configuration. Set values here when two
apps must not share a name, or when an app has to keep the names an older
version used. Values are fixed once the app is built: set them on the
options before `Create<T>`.

### Members

#### `public RuntimeIdentity()`

_Implicit parameterless constructor._

#### `public string? AppId { get; init; }`

Stable app id used in share codes and, when set, as the per-user folder
name: 1-32 letters or digits. Null: derived from `Title`,
or from the exe when the title is the neutral default `"Overlay"`.

#### `public string DataMarkerName { get; init; }`

Marker that keeps the per-user folder in use once it was chosen.

#### `public string DialogsEnvironmentVariable { get; init; }`

Environment variable that turns message boxes off when it is `1`.

#### `public string ErrorLogFileName { get; init; }`

Name of the crash log written next to the settings file.

#### `public string? InstanceKey { get; init; }`

Stable key for the one-copy-per-app lock. Null: the app id, else the title (plus the exe folder).

#### `public string? LocalAppDataFolder { get; init; }`

The per-user folder name under `%LOCALAPPDATA%`. Null: the app id,
the title, or the exe identity for the neutral default title.

#### `public string MutexPrefix { get; init; }`

Prefix of the one-copy-per-app mutex. Must stay the same across runs.

#### `public string PicturePrefix { get; init; }`

Prefix of pictures copied next to the exe (`app-avatar.png`).

#### `public string? PipePrefix { get; init; }`

Prefix both sides of a bridge pipe must agree on. Null: `Laniakea.Bridge`,
the name older game plugins already use. A neutral prefix is opt-in and
has to be passed to `LaniakeaLink.Connect(name, pipePrefix)` too.

#### `public string SettingsFileName { get; init; }`

The settings file's default name. `SettingsFile` overrides it.

#### `public string ShippedManifestName { get; init; }`

Manifest of the files copied from the exe folder to the per-user folder.

#### `public string? WindowClassPrefix { get; init; }`

Prefix of the overlay window's class. Null: `wnd` plus a random id.

#### `public string WriteProbePrefix { get; init; }`

Prefix of the temporary file that checks whether a folder is writable.

## Laniakea.SavedAsAttribute

public sealed class SavedAsAttribute : Attribute

The name a setting is saved under in the settings file and in configs,
instead of the member's own name. Rename a field and keep its old name here,
and users keep their setting:

```csharp
[Toggle, SavedAs("immortal")] public bool Immortality;
```

A file that still has the setting under the member's own name is read too.

### Members

#### `public SavedAsAttribute(string name)`

The name a setting is saved under in the settings file and in configs,
instead of the member's own name. Rename a field and keep its old name here,
and users keep their setting:

```csharp
[Toggle, SavedAs("immortal")] public bool Immortality;
```

A file that still has the setting under the member's own name is read too.

#### `public string Name { get; }`

The name in the file.

## Laniakea.SavedAttribute

public sealed class SavedAttribute : Laniakea.ControlAttribute

Saves a field or property in the settings file and in configs without
showing a row for it: lists, dictionaries, records, anything
System.Text.Json can write.

```csharp
[Saved] public List<Waypoint> Points = [];
```

### Members

#### `public SavedAttribute(int line = 0, string file = "")`

Saves a field or property in the settings file and in configs without
showing a row for it: lists, dictionaries, records, anything
System.Text.Json can write.

```csharp
[Saved] public List<Waypoint> Points = [];
```

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

## Laniakea.Saved&lt;T&gt;

public sealed class Saved&lt;T&gt;

A value saved in the settings file without a field in your settings class,
for immediate widgets and code pages. Make one with
`Saved<T>`; a widget that takes it saves
what the user picks, and setting `Value` from code saves too.

```csharp
var volume = menu.Saved("volume", 0.8f);
            menu.Pages.Add("Sound", ui => ui.Slider("Volume", volume, 0f, 1f));
```

- `T`: Anything System.Text.Json can write: numbers, bools, strings, enums, lists, records.

### Members

#### `public T? Default { get; }`

The value it starts with when nothing was saved.

#### `public string Key { get; }`

The name it is saved under, in the settings file's `values` section.

#### `public T? Value { get; set; }`

The value. Setting it marks the settings file to be saved.

#### `public static implicit operator T(Laniakea.Saved<T?> saved)`

Shorthand for `Value`.

## Laniakea.ScreenCorner

public enum ScreenCorner

Where notifications show (`NotificationCorner`).

### Members

#### `public const Laniakea.ScreenCorner BottomLeft`

Bottom left.

#### `public const Laniakea.ScreenCorner BottomRight`

Bottom right (the default).

#### `public const Laniakea.ScreenCorner Custom`

Wherever the user drags the box that shows while the menu is open. Starts bottom right.

#### `public const Laniakea.ScreenCorner TopLeft`

Top left of the screen, or of the game's picture with a target.

#### `public const Laniakea.ScreenCorner TopRight`

Top right.

## Laniakea.SectionAttribute

public sealed class SectionAttribute : Attribute

Starts a card on the current page. The member it sits on, and every member
after it, are rows in this card until the next `[Section]` or `[Page]`.

### Members

#### `public SectionAttribute(string title, int line = 0, string file = "")`

Starts a card on the current page. The member it sits on, and every member
after it, are rows in this card until the next `[Section]` or `[Page]`.

#### `public bool Collapsed { get; set; }`

The card starts folded to its heading. Any card with a heading can be
folded and unfolded by clicking the heading.

#### `public int Column { get; set; }`

0 = left column (default), 1 = right column.

#### `public string? EnableIf { get; set; }`

Dims and locks every row of the card while a bool member is false
(`"!Name"` for the opposite). The member's own row, if it is in
the card, stays usable so it can turn the card back on.

#### `public Laniakea.Icon Icon { get; set; }`

Icon before the heading.

#### `public string? IconName { get; set; }`

A `CustomIcons` name, drawn instead of `Icon` once it is added.

#### `public int Line { get; }`

Source line, filled in by the compiler. Cards appear in file order.

#### `public string? ShowIf { get; set; }`

Shows the whole card only while a bool member is true (`"!Name"` for false).

#### `public string Title { get; }`

Card heading, shown in capitals.

## Laniakea.SeparatorAttribute

public sealed class SeparatorAttribute : Attribute

A thin line inside a card, before this member's row. With a title it is a
small sub-heading instead: `[Separator("Advanced")]`.

### Members

#### `public SeparatorAttribute(string title = "", int line = 0, string file = "")`

A thin line inside a card, before this member's row. With a title it is a
small sub-heading instead: `[Separator("Advanced")]`.

#### `public int Line { get; }`

Source line, filled in by the compiler.

#### `public string Title { get; }`

The text on the line, or empty for a plain line.

## Laniakea.SettingChange

public sealed class SettingChange

One setting that changed. `Name` is the member's name in your
settings class. `OldValue` is a copy of the value before the
change; `NewValue` is the value now in your settings object.

### Members

#### `public SettingChange(string name, object? oldValue, object? newValue, Laniakea.ChangeReason reason)`

One setting that changed. `Name` is the member's name in your
settings class. `OldValue` is a copy of the value before the
change; `NewValue` is the value now in your settings object.

#### `public string Name { get; init; }`

The member's name in your settings class (a hotkey rebind is `Member.hotkey`).

#### `public object? NewValue { get; init; }`

The value now in your settings object.

#### `public object? OldValue { get; init; }`

A copy of the value before the change, or null if its custom codec couldn't reconstruct it.

#### `public Laniakea.ChangeReason Reason { get; init; }`

Where the change came from.

#### `public string ToString()`

"Name: old -&gt; new (Reason)", for logs.

## Laniakea.Setting&lt;TValue&gt;

public sealed class Setting&lt;TValue&gt;

One setting, looked up once: read it, change it and watch it without naming
it again. Get one with `Setting<T>`, keep it,
and use it from a game loop: it costs no lookup and allocates no expression per call.

```csharp
var fov = menu.Setting(s => s.Fov);
            fov.Set(60);                         // safe from any thread, like menu.Set
            float now = fov.Value;               // the current value
            using var watch = fov.Watch(v => Apply(v));
```

- `TValue`: The member's type.

### Members

#### `public string Name { get; }`

The setting's name: `"Fov"`, or `"Aim.Fov"` in a nested settings card.

#### `public void Set(TValue? value)`

Changes the setting: like `menu.Set(s => s.Fov, value)`. Safe from any
thread; kept in range, reported as `Code`, saved.
While a nested settings object is `null`, it does nothing. While a change
waits for the menu thread, a newer one replaces it: the newest value wins,
unless a whole-settings `menu.Set(s => ...)` was queued in between.

- `ArgumentException`: The member can't be written (a get-only property or a readonly field).

#### `public string ToString()`

_Inherited documentation (`<inheritdoc/>`)._

#### `public TValue? Value { get; }`

The current value, read from the settings object. The same thread rules
as reading the field. For composite values, lists or a group of settings,
read the app's Snapshot instead. Copying a reference does not copy a list.

#### `public IDisposable Watch(Action<TValue?> handler)`

Calls `handler` with the new value each time the setting changes, on the menu's thread. Dispose the result to stop.

## Laniakea.Shared&lt;T&gt;

public sealed class Shared&lt;T&gt; where T : class

Hands data from your own thread to `OnDraw` without
locks. Your thread builds a new object and publishes it; the draw reads the
latest one. Swapping one reference is atomic, so the draw never sees half
of an update.

```csharp
var targets = new Shared<List<Target>>([]);
// your thread, each tick:
targets.Publish(FindTargets());           // a NEW list each time
// OnDraw:
foreach (var t in targets.Latest) painter.Circle(t.Screen, 4, colour);

```

Don't change an object after publishing it: the draw may be reading it.
Build the next one instead. Use `Age` to hide data that has gone
stale (your thread stopped or fell behind).

### Members

#### `public Shared<T>(T initial)`

Hands data from your own thread to `OnDraw` without
locks. Your thread builds a new object and publishes it; the draw reads the
latest one. Swapping one reference is atomic, so the draw never sees half
of an update.

```csharp
var targets = new Shared<List<Target>>([]);
// your thread, each tick:
targets.Publish(FindTargets());           // a NEW list each time
// OnDraw:
foreach (var t in targets.Latest) painter.Circle(t.Screen, 4, colour);

```

Don't change an object after publishing it: the draw may be reading it.
Build the next one instead. Use `Age` to hide data that has gone
stale (your thread stopped or fell behind).

#### `public TimeSpan Age { get; }`

Time since the last `Publish` (or since this was made).

#### `public T Latest { get; }`

The last object published (or the initial one). Safe from any thread.

#### `public void Publish(T value)`

Makes `value` the latest. Safe from any thread.

## Laniakea.SliderAttribute

public sealed class SliderAttribute : Laniakea.ControlAttribute

Slider for a `float` or `int` between `min` and
`max`. On a `Vector2` it is a range slider with two
handles: `X` is the low end, `Y` the high end.

```csharp
[Slider(0, 300, Suffix = " m")] public Vector2 Distance = new(10, 120);
```

### Members

#### `public SliderAttribute(float min, float max, int line = 0, string file = "")`

Slider for a `float` or `int` between `min` and
`max`. On a `Vector2` it is a range slider with two
handles: `X` is the low end, `Y` the high end.

```csharp
[Slider(0, 300, Suffix = " m")] public Vector2 Distance = new(10, 120);
```

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public string? Format { get; set; }`

.NET number format for the value text, e.g. `"0°"` or `"0.00"`.
Default: whole numbers for ints; as many decimals as `Step`
has for floats (two if there is no step).

#### `public float Max { get; }`

The largest value.

#### `public float Min { get; }`

The smallest value.

#### `public float Step { get; set; }`

Value snaps to multiples of this. 0 = 1 for ints, free for floats.

#### `public string? Suffix { get; set; }`

Text after the value, e.g. `" ms"`.

## Laniakea.SliderRange

public sealed class SliderRange : IEquatable&lt;Laniakea.SliderRange&gt;

What a `[Slider]` allows: range, step and how the value is shown.

### Members

#### `public SliderRange(float Min, float Max, float Step, string? Format, string Suffix)`

What a `[Slider]` allows: range, step and how the value is shown.

#### `public Laniakea.SliderRange <Clone>$()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public void Deconstruct(out float Min, out float Max, out float Step, out string? Format, out string Suffix)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public bool Equals(Laniakea.SliderRange? other)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public bool Equals(object? obj)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public string? Format { get; init; }`

_The positional record property for this parameter; the record type documents its meaning._

#### `public int GetHashCode()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public float Max { get; init; }`

_The positional record property for this parameter; the record type documents its meaning._

#### `public float Min { get; init; }`

_The positional record property for this parameter; the record type documents its meaning._

#### `public string Number(float value)`

The bare number for typing, e.g. "42" or "0.65" (no suffix; a "%" format shows 0.65 as "65").

#### `public float Snap(float value)`

The value moved onto the step grid and into the range.

#### `public float Step { get; init; }`

_The positional record property for this parameter; the record type documents its meaning._

#### `public string Suffix { get; init; }`

_The positional record property for this parameter; the record type documents its meaning._

#### `public string Text(float value)`

Value text, e.g. "42°", "0.65", "12 ms".

#### `public string ToString()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public bool TryParse(string text, out float value)`

Reads a typed number (comma or point, an optional suffix or %). False if it isn't one.

## Laniakea.SliderStyle

public sealed class SliderStyle : IEquatable&lt;Laniakea.SliderStyle&gt;

Sizes of the slider: a rail on the left, the value text on the right.

### Members

#### `public SliderStyle()`

_Implicit parameterless constructor._

#### `public Laniakea.SliderStyle <Clone>$()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public bool Equals(Laniakea.SliderStyle? other)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public bool Equals(object? obj)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public int GetHashCode()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public float RailHeight { get; init; }`

Height of the rail, in pixels.

#### `public float ThumbGlowRadius { get; init; }`

Soft circle around the thumb while hovered or dragged.

#### `public float ThumbHoverRadius { get; init; }`

Thumb radius while hovered or dragged, in pixels.

#### `public float ThumbRadius { get; init; }`

Thumb radius, in pixels.

#### `public string ToString()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public float TrackWidth { get; init; }`

Width of the draggable track (the rest of the slot shows the value).

## Laniakea.SliderView

public static class SliderView

The one slider drawing shared by the float and int controls (reference
`DrawFloatSlider`): rail and thumb on the left, the value on the right.
Clicking the value opens a box to type an exact number (Enter applies, Esc cancels).

### Members

#### `public static void Draw(Laniakea.ControlContext context, Laniakea.SliderRange range, ref float value, Laniakea.Rendering.TextCache<float> text)`

Draws Laniakea UI's slider in the context's bounds: rail and thumb, with the value (from `text`) on the right; clicking the value lets the user type one.

## Laniakea.Sound

public static class Sound

Short sounds from anywhere: a click, a hit, an alert. WAV and OGG files are
read once and kept; playing never waits, and sounds overlap. Silent off
Windows and when no audio device is there.

```csharp
if (ui.Button("Test")) Sound.Play("sounds/hit.wav", 0.8f);
```

### Members

#### `public static float Master { get; set; }`

The volume every sound is multiplied by, 0 to 1. A `VolumeAttribute`
row sets it; so can your code.

#### `public static void Play(string path, float volume = 1)`

Plays `path` at `volume` (0 to 1) times `Master`. A file that can't be read shows a notification once.

#### `public static void Preload(string path)`

Reads and decodes `path` now, in the background, so its first `Play` starts at once.

#### `public static void StopAll()`

Stops every sound that is playing.

## Laniakea.TabAttribute

public sealed class TabAttribute : Attribute

Starts a tab on the current page: the cards after it, up to the next
`[Tab]` or `[Page]`, show only while that tab is picked. The tabs
sit in the top bar, beside the page title.

```csharp
[Page("Aimbot")]
[Tab("Rifle")]  [Section("Targeting")] ...
[Tab("Pistol")] [Section("Targeting")] ...

```

Put it on the same member as the first `[Section]` of the tab.

### Members

#### `public TabAttribute(string name, int line = 0, string file = "")`

Starts a tab on the current page: the cards after it, up to the next
`[Tab]` or `[Page]`, show only while that tab is picked. The tabs
sit in the top bar, beside the page title.

```csharp
[Page("Aimbot")]
[Tab("Rifle")]  [Section("Targeting")] ...
[Tab("Pistol")] [Section("Targeting")] ...

```

Put it on the same member as the first `[Section]` of the tab.

#### `public int Line { get; }`

Source line, filled in by the compiler.

#### `public string Name { get; }`

The tab's name.

## Laniakea.TableColumn&lt;T&gt;

public sealed class TableColumn&lt;T&gt;

One column of `Table<T>`: its title and the text each row
shows in it. Clicking the title sorts by `SortBy` (or the text).

```csharp
new TableColumn<Player>("Name", p => p.Name) { Width = 140 }
```

### Members

#### `public TableColumn<T>(string title, Func<T?, string> text)`

One column of `Table<T>`: its title and the text each row
shows in it. Clicking the title sorts by `SortBy` (or the text).

```csharp
new TableColumn<Player>("Name", p => p.Name) { Width = 140 }
```

#### `public bool AlignRight { get; init; }`

Text lines up on the right (numbers).

#### `public Func<T?, IComparable?>? SortBy { get; init; }`

What the column sorts by (a number sorts as a number). Default: its text.

#### `public Func<T?, string> Text { get; init; }`

The text a row shows in this column.

#### `public string Title { get; init; }`

The column's title.

#### `public float Width { get; init; }`

Width in pixels; 0 shares the space left with the other 0-width columns.

## Laniakea.TextAttribute

public sealed class TextAttribute : Laniakea.ControlAttribute

A text box for a `string`: `[Text(Placeholder = "My menu")] public string Watermark = "";`
With `Lines` above 1 it is a box of several lines (notes, a message):
`[Text(Lines = 4, MaxLength = 500)] public string Notes = "";`

### Members

#### `public TextAttribute(int line = 0, string file = "")`

A text box for a `string`: `[Text(Placeholder = "My menu")] public string Watermark = "";`
With `Lines` above 1 it is a box of several lines (notes, a message):
`[Text(Lines = 4, MaxLength = 500)] public string Notes = "";`

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public int Lines { get; set; }`

How many lines tall the box is. 1 = a one-line box; more = Enter starts a new line.

#### `public int MaxLength { get; set; }`

Longest text that can be typed, in characters.

#### `public string Placeholder { get; set; }`

Grey hint shown while the box is empty.

## Laniakea.TextListAttribute

public sealed class TextListAttribute : Laniakea.ControlAttribute

A list of short texts for a `List<string>`: the row shows the
entries ("Alice, Bob +2"); clicking it opens a list where each entry has
a remove button and "+ Add" opens a box to type a new one (Enter adds).

```csharp
[TextList(Placeholder = "Player name")] public List<string> Friends = [];
```

### Members

#### `public TextListAttribute(int line = 0, string file = "")`

A list of short texts for a `List<string>`: the row shows the
entries ("Alice, Bob +2"); clicking it opens a list where each entry has
a remove button and "+ Add" opens a box to type a new one (Enter adds).

```csharp
[TextList(Placeholder = "Player name")] public List<string> Friends = [];
```

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public int MaxItems { get; set; }`

Most entries the list can hold.

#### `public int MaxLength { get; set; }`

Longest entry, in characters.

#### `public string Placeholder { get; set; }`

Grey hint in the box for a new entry.

## Laniakea.Theme

public sealed class Theme : IEquatable&lt;Laniakea.Theme&gt;

Every colour, radius, size and font size the menu uses. Swap the whole
theme, or change a few values: `Themes.Dark with { Accent = ... }`.
Sizes are in pixels. Sizes that belong to one control are grouped in a
style record of their own (`Toggle`); a custom control can
follow the same pattern and use the palette below for its colours.

### Members

#### `public Theme()`

_Implicit parameterless constructor._

#### `public Laniakea.Theme <Clone>$()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public Vector4 Accent { get; init; }`

Colour: accent.

#### `public Vector4 Accent2 { get; init; }`

Colour: accent2.

#### `public Vector4 Accent2Line { get; init; }`

Border of an accent-filled control.

#### `public Vector4 AccentGlow { get; init; }`

Soft glow around an active control (toggle that is on).

#### `public Vector4 AccentLine { get; init; }`

Colour: accent line.

#### `public Vector4 AccentTint { get; init; }`

Colour: accent tint.

#### `public Vector4 AccentTintStrong { get; init; }`

Colour: accent tint strong.

#### `public float AnimationSpeed { get; init; }`

How fast animations settle (`Anim`): higher is snappier, 15 is about a fifth of a second.

#### `public float BadgeHeight { get; init; }`

Size in pixels: badge height.

#### `public float BadgeRadius { get; init; }`

Size in pixels: badge radius.

#### `public Vector4 Base { get; init; }`

Colour: base.

#### `public float BodyFontSize { get; init; }`

Labels and sidebar items (Regular).

#### `public float BrandHeight { get; init; }`

Size in pixels: brand height.

#### `public float BreadcrumbTop { get; init; }`

Breadcrumb top, from the window top.

#### `public float ButtonHeight { get; init; }`

Size in pixels: button height.

#### `public float CaptionFontSize { get; init; }`

Headings, hints and badges (Medium).

#### `public float CardHeaderHeight { get; init; }`

Card top to the first row (heading lives in here).

#### `public Vector4 CardHighlight { get; init; }`

Colour: card highlight.

#### `public float CardIconSize { get; init; }`

Size in pixels: card icon size.

#### `public float CardPaddingBottom { get; init; }`

Space below the last row.

#### `public float CardPaddingX { get; init; }`

Inset of card content from the card's left and right edges.

#### `public float CardRadius { get; init; }`

Size in pixels: card radius.

#### `public float CloseButtonMargin { get; init; }`

Distance from the window's right edge to the close button.

#### `public float CloseButtonSize { get; init; }`

Size in pixels: close button size.

#### `public float ColumnGap { get; init; }`

Size in pixels: column gap.

#### `public float CompactHeadingHeight { get; init; }`

Heading height in a card whose first row is a wide control (the reference's Aim point card).

#### `public float ControlWidth { get; init; }`

Width of the control on the right of a row; the label gets the rest.

#### `public Vector4 Danger { get; init; }`

Colour: danger.

#### `public float DragStripHeight { get; init; }`

Height of the strip along the top edge that drags the window.

#### `public Laniakea.DropdownStyle Dropdown { get; init; }`

Look: dropdown.

#### `public bool Equals(Laniakea.Theme? other)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public bool Equals(object? obj)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public Vector4 FrameHighlight { get; init; }`

Colour: frame highlight.

#### `public float FrameRadius { get; init; }`

Size in pixels: frame radius.

#### `public int GetHashCode()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public float GroupGap { get; init; }`

Extra space between two sidebar groups.

#### `public float GroupLabelGap { get; init; }`

Size in pixels: group label gap.

#### `public float GroupLabelHeight { get; init; }`

Size in pixels: group label height.

#### `public Vector4 Hover { get; init; }`

Colour: hover.

#### `public Vector4 HoverStrong { get; init; }`

Colour: hover strong.

#### `public Vector4 Ink { get; init; }`

Primary text.

#### `public Vector4 Ink2 { get; init; }`

Secondary text and idle icons.

#### `public Vector4 Ink3 { get; init; }`

Muted text: headings, hints.

#### `public float ItemInset { get; init; }`

Inset of icons and text inside sidebar items and buttons, and the gap between them.

#### `public float LeftColumnWidth { get; init; }`

Width of the left column (column 0). The right column fills the rest.

#### `public Vector4 Line { get; init; }`

Colour: line.

#### `public Vector4 Line2 { get; init; }`

Colour: line2.

#### `public float ListIndent { get; init; }`

Size in pixels: how far an editable list's item editors are indented.

#### `public Vector4 Mint { get; init; }`

Colour: mint.

#### `public float NavIconSize { get; init; }`

Size in pixels: nav icon size.

#### `public float NavItemGap { get; init; }`

Size in pixels: nav item gap.

#### `public float NavItemHeight { get; init; }`

Size in pixels: nav item height.

#### `public float NavTop { get; init; }`

Distance from the window top to the first sidebar group.

#### `public float PageTitleTop { get; init; }`

Page title top, from the window top.

#### `public float PanelPadding { get; init; }`

Size in pixels: space inside a panel's edges.

#### `public float PanelTitleHeight { get; init; }`

Size in pixels: a panel's title bar (what it is dragged by).

#### `public Vector4 Popup { get; init; }`

Colour: popup.

#### `public float ProfileCardHeight { get; init; }`

Height of the profile card at the bottom of the sidebar (shown when the settings have a `[Profile]`).

#### `public Vector4 Rail { get; init; }`

Empty part of a slider rail.

#### `public Vector4 RailHover { get; init; }`

Colour: rail hover.

#### `public static Vector4 Rgb(uint rgb, float alpha = 1)`

Colour from a hex RGB value, e.g. `Theme.Rgb(0x7C6BFF)`.

#### `public float RowGap { get; init; }`

Space between two rows.

#### `public float RowHeight { get; init; }`

Size in pixels: row height.

#### `public Vector4 Scrim { get; init; }`

Dims the screen behind a dialog (`Confirm`).

#### `public float ScrollBarWidth { get; init; }`

Width of the thin bar shown when a page or the sidebar scrolls.

#### `public float ScrollStep { get; init; }`

Pixels scrolled per mouse-wheel notch, in the workspace and the sidebar.

#### `public float SearchHeight { get; init; }`

Size in pixels: search height.

#### `public float SearchTop { get; init; }`

Top of the search field, from the window top.

#### `public float SectionGap { get; init; }`

Vertical space between two cards in a column.

#### `public Vector4 Sidebar { get; init; }`

Colour: sidebar.

#### `public Vector4 SidebarBottom { get; init; }`

Colour: sidebar bottom.

#### `public float SidebarPadding { get; init; }`

Inset of sidebar content from the sidebar edges.

#### `public float SidebarPaddingY { get; init; }`

Space above the app name and below the Exit app button.

#### `public Vector4 SidebarTop { get; init; }`

Colour: sidebar top.

#### `public float SidebarWidth { get; init; }`

Size in pixels: sidebar width.

#### `public Laniakea.SliderStyle Slider { get; init; }`

Look: slider.

#### `public float SmallIconSize { get; init; }`

Size in pixels: small icon size.

#### `public Vector4 Surface { get; init; }`

Colour: surface.

#### `public Vector4 Surface2 { get; init; }`

Colour: surface2.

#### `public Vector4 Surface3 { get; init; }`

Colour: surface3.

#### `public float TitleFontSize { get; init; }`

Page titles and the app name (SemiBold).

#### `public string ToString()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public Laniakea.ToggleStyle Toggle { get; init; }`

Look: toggle.

#### `public float TopBarHeight { get; init; }`

Size in pixels: top bar height.

#### `public float WindowHeight { get; init; }`

Size in pixels: window height.

#### `public float WindowRadius { get; init; }`

Size in pixels: window radius.

#### `public float WindowWidth { get; init; }`

Size in pixels: window width.

#### `public Laniakea.Theme WithAccent(Vector4 accent)`

This theme with `accent` as its accent colour, and the
tints made from it (hover glow, lines, the lighter second accent) so
nothing of the old accent is left: `Themes.Dark.WithAccent(new(1f, 0.25f, 0.3f, 1f))`.

#### `public float WorkspacePaddingBottom { get; init; }`

Size in pixels: workspace padding bottom.

#### `public float WorkspacePaddingTop { get; init; }`

Size in pixels: workspace padding top.

#### `public float WorkspacePaddingX { get; init; }`

Size in pixels: workspace padding x.

#### `public Laniakea.ZonePickerStyle ZonePicker { get; init; }`

Look: zone picker.

## Laniakea.ThemePageParts

public enum ThemePageParts

The cards of Laniakea UI's Theme page (`ThemePageParts`), used
when `ThemePage` is on. Cards left out are not shown;
their values come from `LaniakeaOptions` instead.

### Members

#### `public const Laniakea.ThemePageParts All`

Every card (the default).

#### `public const Laniakea.ThemePageParts Background`

The background picture.

#### `public const Laniakea.ThemePageParts Colours`

Preset, accent colour, opacity, reset and share.

#### `public const Laniakea.ThemePageParts None`

No card: the same as `ThemePage` off.

#### `public const Laniakea.ThemePageParts Overlay`

Watermark and notifications.

#### `public const Laniakea.ThemePageParts Size`

The UI scale.

## Laniakea.Themes

public static class Themes

Ready-made themes.

### Members

#### `public static Laniakea.Theme Dark { get; }`

The Laniakea UI look.

## Laniakea.TimeAttribute

public sealed class TimeAttribute : Laniakea.ControlAttribute

A time box for a `TimeOnly` or `TimeSpan`: the user types "14:30"
(or "14:30:15" with `Seconds`).

```csharp
[Time] public TimeOnly Reminder = new(20, 0);
```

### Members

#### `public TimeAttribute(int line = 0, string file = "")`

A time box for a `TimeOnly` or `TimeSpan`: the user types "14:30"
(or "14:30:15" with `Seconds`).

```csharp
[Time] public TimeOnly Reminder = new(20, 0);
```

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public bool Seconds { get; set; }`

Shows and takes seconds too.

## Laniakea.ToggleAttribute

public sealed class ToggleAttribute : Laniakea.ControlAttribute

On/off switch for a `bool`.

### Members

#### `public ToggleAttribute(int line = 0, string file = "")`

On/off switch for a `bool`.

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public Laniakea.Key Hotkey { get; set; }`

A key that flips the toggle from anywhere, menu open or not, with a
notice ("Immortality on"). The row shows the key; the user can rebind it.

## Laniakea.ToggleStyle

public sealed class ToggleStyle : IEquatable&lt;Laniakea.ToggleStyle&gt;

Sizes of the on/off switch. Colours come from the theme's palette.
Change with `Themes.Dark with { Toggle = new() { Width = 36 } }`.

### Members

#### `public ToggleStyle()`

_Implicit parameterless constructor._

#### `public Laniakea.ToggleStyle <Clone>$()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public bool Equals(Laniakea.ToggleStyle? other)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public bool Equals(object? obj)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public int GetHashCode()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public float GlowSize { get; init; }`

How far the glow of a switch that is on extends past the track.

#### `public float Height { get; init; }`

Height of the switch, in pixels.

#### `public float KnobRadius { get; init; }`

Radius of the knob, in pixels.

#### `public string ToString()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public float Width { get; init; }`

Width of the switch, in pixels.

## Laniakea.Ui

public sealed class Ui

Immediate widgets: describe the screen every frame from your own state, and
each widget returns true on the frame the user changes it. Used by code pages
(`Add`). The widgets are the same controls the attributes
use, with the same theme, and small functions that draw widgets compose like components.

```csharp
menu.Pages.Add("Playground", ui =>
            {
                ui.Toggle("Immortality", ref immortality);
                if (ui.Button("Reset")) immortality = false;
            });
```

Widgets are told apart by their label; give two widgets with the same label an `id`.

### Members

#### `public bool Button(string text, Action onClick, string? id = null)`

A button that runs `onClick` when clicked, for a code page
(attributes use a `[Button]` method). True on the frame it is clicked.

#### `public bool Button(string text, Laniakea.ButtonStyle style, string? id = null)`

A button in `style` (`Danger` for a delete, say).

#### `public bool Button(string text, string? id = null)`

A button as wide as its text (put several on a line with `Same`). True on the frame it is clicked.

#### `public void Card(string title, Action<Laniakea.Ui> body, string? id = null)`

A themed card with `title` around what `body` draws.

#### `public bool Color(string label, ref Vector4 value, string? id = null)`

A colour swatch that opens a picker.

#### `public void Columns(Action<Laniakea.Ui> left, Action<Laniakea.Ui> right)`

Draws `left` and `right` side by side, each in half the width.

#### `public int ContextMenu(string id, IReadOnlyList<string> items)`

A menu that opens where the user right-clicks the last widget drawn.
Returns the index of the item they pick, on that frame; otherwise -1.
`id` names the menu (unique on the page).

```csharp
ui.Text(player.Name);
            switch (ui.ContextMenu("player", PlayerActions)) { case 0: ...; case 1: ...; }
```

#### `public Vector2 Cursor { get; }`

Where the next widget goes.

#### `public bool Date(string label, ref DateOnly value, string? id = null)`

A date field that opens a calendar.

#### `public bool Dropdown(string label, ref int selected, IReadOnlyList<string> options, string? id = null)`

A dropdown of `options`; `selected` is the chosen index.

#### `public bool Dropdown<TEnum>(string label, ref TEnum value, string? id = null) where TEnum : struct, Enum`

A dropdown of an enum's values (shown as words: `LowestHealth` is "Lowest health").

#### `public void Graph(string label, Laniakea.History values, float min = NaN, float max = NaN, float height = 60, string format = "0", string suffix = "", string? id = null)`

A line graph of `values` (oldest left), with the newest value at the top right. Give two same-label graphs different `id`s.

#### `public void Graph(string label, ReadOnlySpan<float> values, float min = NaN, float max = NaN, float height = 60, string format = "0", string suffix = "", string? id = null)`

A line graph of `values`. Min and max default to the values' own.

#### `public bool Keybind(string label, ref Laniakea.Key value, string? id = null)`

A key or mouse button chip: click, then press a key.

#### `public Laniakea.Rendering.Rect Next(float height)`

Reserves the next line, `height` tall, and returns it to draw in yourself.
After `Same`, the rest of the last line instead.

#### `public bool Number(string label, ref float value, float min = -3.4028235E+38, float max = 3.4028235E+38, float step = 1, string? format = null, string suffix = "", string? id = null)`

A number box: type it, or step it with − and +. True on the frames it changes.

#### `public bool Number(string label, ref int value, int min = -2147483648, int max = 2147483647, int step = 1, string suffix = "", string? id = null)`

A number box for whole numbers.

#### `public Laniakea.Rendering.Painter Painter { get; }`

Draws anything, anywhere: rectangles, text, pictures.

#### `public void Picture(string path, float height, float radius = 6)`

A picture `height` tall (PNG, JPG, BMP or an animated GIF),
cropped to the width. Nothing is drawn while it can't be read.

#### `public Laniakea.Rendering.Rect Row(string label, float height = 0)`

A line with `label` on the left; returns the slot on the right for your own drawing.

#### `public void Same()`

Puts the next widget to the right of the last one, on the same line.

#### `public bool Slider(string label, Laniakea.Saved<float> value, float min, float max, float step = 0, string? format = null, string suffix = "", string? id = null)`

A slider that saves itself. A saved value outside the range is pulled in and saved that way too.

#### `public bool Slider(string label, ref float value, float min, float max, float step = 0, string? format = null, string suffix = "", string? id = null)`

A slider from `min` to `max`. True while it moves.

#### `public bool Slider(string label, ref int value, int min, int max, string suffix = "", string? id = null)`

A slider for whole numbers.

#### `public void Spacer(float height = 8)`

Empty space before the next widget.

#### `public bool Table<T>(string id, IReadOnlyList<T?> rows, IReadOnlyList<Laniakea.TableColumn<T?>> columns, ref int selected, int visibleRows = 8)`

A table of `rows`: click a title to sort by it (again
to reverse), click a row to select it, scroll with the wheel past
`visibleRows`. `selected` is the
index in `rows` (-1 for none). True when the selection changes.

#### `public void Text(string text, Laniakea.Rendering.TextStyle style = Body, Vector4? colour = null)`

A line of text.

#### `public bool TextArea(string label, ref string value, int lines = 4, string placeholder = "", int maxLength = 1000, string? id = null)`

A text box of `lines` lines under its label; Enter starts a new line.

#### `public bool TextBox(string label, ref string value, string placeholder = "", int maxLength = 64, string? id = null)`

A one-line text box.

#### `public Laniakea.Theme Theme { get; }`

The theme to draw with.

#### `public bool Time(string label, ref TimeOnly value, string? id = null)`

A time box: type "14:30".

#### `public bool Toggle(string label, Laniakea.Saved<bool> value, string? id = null)`

A switch that saves itself.

#### `public bool Toggle(string label, ref bool value, string? id = null)`

A switch. True on the frame it is flipped.

#### `public bool Tree(string label, bool openAtFirst = false, string? id = null)`

A tree node that opens and closes on click. While it is open, draw its
children and then call `TreeEnd`; they are indented under it.

```csharp
if (ui.Tree("Players")) { ui.Text("Alice"); ui.TreeEnd(); }
```

#### `public void TreeEnd()`

Ends the children of the last open `Tree` node.

#### `public float Width { get; }`

The width widgets get at the current place (a column's or a card's, inside its padding).

## Laniakea.UserProfile

public sealed class UserProfile

Who is using the menu: a name, a short line under it, and a picture.
Edited with `[Profile]` and shown at the bottom of the sidebar.

```csharp
[Profile] public UserProfile Profile = new() { Name = "operator" };

```

### Members

#### `public UserProfile()`

_Implicit parameterless constructor._

#### `public string Name { get; set; }`

The user's name.

#### `public string? Picture { get; set; }`

The picture: a file name next to the exe (a picked picture is copied
there as `app-avatar.png`), a full path, or null for the default avatar.

#### `public string Tagline { get; set; }`

The smaller line under the name.

## Laniakea.VolumeAttribute

public sealed class VolumeAttribute : Laniakea.ControlAttribute

A master volume slider (0 to 100 %) on a float member from 0 to 1. Whatever
it is set to, loaded from the file or a config, becomes `Master`.

```csharp
[Volume] public float Volume = 0.8f;
```

### Members

#### `public VolumeAttribute(int line = 0, string file = "")`

A master volume slider (0 to 100 %) on a float member from 0 to 1. Whatever
it is set to, loaded from the file or a config, becomes `Master`.

```csharp
[Volume] public float Volume = 0.8f;
```

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

## Laniakea.Zone

public enum Zone

A body part the zone picker offers (`[ZonePicker] public Zone Target = Zone.Head;`).

### Members

#### `public const Laniakea.Zone Arms`

Arms.

#### `public const Laniakea.Zone Chest`

Chest.

#### `public const Laniakea.Zone Head`

Head.

#### `public const Laniakea.Zone Legs`

Legs.

#### `public const Laniakea.Zone Neck`

Neck.

#### `public const Laniakea.Zone Pelvis`

Pelvis.

#### `public const Laniakea.Zone Stomach`

Stomach.

## Laniakea.ZonePickerAttribute

public sealed class ZonePickerAttribute : Laniakea.ControlAttribute

A body model and a list of body parts for a `Zone` field:
click a part or a row to pick it. `Zones` names the parts to
offer (all seven if left out). It fills its card's width, so give it a
section of its own.

```csharp
[Section("Target", Column = 1)]
[ZonePicker(Zones = [Zone.Head, Zone.Chest, Zone.Arms, Zone.Legs])] public Zone Target = Zone.Head;

```

### Members

#### `public ZonePickerAttribute(int line = 0, string file = "")`

A body model and a list of body parts for a `Zone` field:
click a part or a row to pick it. `Zones` names the parts to
offer (all seven if left out). It fills its card's width, so give it a
section of its own.

```csharp
[Section("Target", Column = 1)]
[ZonePicker(Zones = [Zone.Head, Zone.Chest, Zone.Arms, Zone.Legs])] public Zone Target = Zone.Head;

```

#### `public Laniakea.Control CreateControl(Type valueType)`

_Inherited documentation (`<inheritdoc/>`)._

#### `public Laniakea.Zone[]? Zones { get; set; }`

The parts offered. Order doesn't matter; the list runs head to legs.

## Laniakea.ZonePickerStyle

public sealed class ZonePickerStyle : IEquatable&lt;Laniakea.ZonePickerStyle&gt;

Colours of the zone picker's body model.

### Members

#### `public ZonePickerStyle()`

_Implicit parameterless constructor._

#### `public Laniakea.ZonePickerStyle <Clone>$()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public Vector4 BodyFill { get; init; }`

Fill of the body outline.

#### `public Vector4 BodyLine { get; init; }`

Line of the body outline.

#### `public bool Equals(Laniakea.ZonePickerStyle? other)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public bool Equals(object? obj)`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public Vector4 Frame { get; init; }`

Background of the model frame.

#### `public int GetHashCode()`

_Compiler-generated record member; its value and equality follow the record's parameters._

#### `public Vector4 Ground { get; init; }`

Shadow under the feet.

#### `public Vector4 Guide { get; init; }`

Dashed centre line and measuring lines.

#### `public Vector4 LimbFill { get; init; }`

Fill of a zone.

#### `public Vector4 LimbHot { get; init; }`

Fill of a hovered zone.

#### `public Vector4 LimbSelected { get; init; }`

Fill of a selected zone.

#### `public Vector4 PlateHot { get; init; }`

Fill of a hovered row plate.

#### `public Vector4 PlateSelected { get; init; }`

Fill of a selected row plate.

#### `public string ToString()`

_Compiler-generated record member; its value and equality follow the record's parameters._
