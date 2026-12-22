---
title: Laniakea.Bridge API reference
sidebar_label: Laniakea.Bridge
description: Declared API members and types in the Laniakea.Bridge package (the game side), generated from its XML documentation.
---

# Laniakea.Bridge API reference

:::note Source reference
This reference is generated from the repository build, not the [stable NuGet packages](../getting-started/installation.md). When `main` is ahead of the published packages, this reference can include unreleased APIs. Regenerate with `dotnet run --project tools/ApiDocs`; don't edit these pages by hand.
:::

Generated from `Laniakea.Bridge.xml` by `dotnet run --project tools/ApiDocs`.
Entries cover exported types and their declared API, plus offered extension hooks; entries without a hand-written XML
comment are marked as gaps instead of being silently omitted.

## Coverage

| Public types | Types with docs | Public members | Direct XML docs | Generated/implicit | Gaps |
|---:|---:|---:|---:|---:|---:|
| 5 | 5 | 40 | 40 | 0 | 0 |

## Types

## Laniakea.Bridge.LaniakeaLink

public sealed class LaniakeaLink : IDisposable

The game side of a Laniakea UI menu. Connect once when your mod loads, call
`Poll` from the game's update loop, and read the menu's settings.

```csharp
var link = LaniakeaLink.Connect("Bloodshed");
            link.On("AddRevives", () => player.Revives += 3); // a [Button] in the menu
            // every frame, on the game's thread:
            link.Poll();
            if (link.Get("Immortality", false)) player.Health = player.MaxHealth;
            link.Publish("Enemies", enemies.Count);            // shown in the menu
            link.Note("Saved");                                 // a notification in the menu
```

Reconnects on its own: start the game and the menu in any order.

Threads: the pipe is read on a background thread. `Get<T>`,
`Publish` and `Note` work from any thread. Callbacks
(`On`, `Changed`, `MenuConnected`,
`MenuLost`, `MenuToggled`) only run inside `Poll`,
on the thread that calls it, so they can touch game objects safely.

Safe by default: while the menu isn't connected (not started, closed,
crashed) every `Get<T>` returns its fallback, so features that
default to off are off. Use `MenuLost` to undo anything else.

### Members

#### `public event Action<Exception>? CallbackFailed`

Raised in `Poll` when one of the callbacks above throws. The
other callbacks still run; an error in this handler is swallowed too.

#### `public event Action<string, string>? Changed`

Raised in `Poll` when a setting changes in the menu: its name and new value as text.

#### `public static Laniakea.Bridge.LaniakeaLink Connect(string name)`

Starts connecting to the menu whose bridge is called `name` (its `OpenBridge` name). Returns at once.

#### `public static Laniakea.Bridge.LaniakeaLink Connect(string name, string? pipePrefix)`

Starts connecting on a pipe with `pipePrefix`: pass the
same value the menu set as `LaniakeaOptions.Identity.PipePrefix`. Null
or empty: the compatible `Laniakea.Bridge` default.

#### `public bool Connected { get; }`

True while the menu is connected.

#### `public void Dispose()`

Disconnects and stops reconnecting. Waits up to two seconds for the link's
threads to end, so a plugin that is reloaded (hot reload) leaves none behind.
Safe to call twice, and from a callback in `Poll`.

#### `public T? Get<T>(string name, T? fallback = default)`

A setting, converted to `T` (bool, numbers, enums,
strings), or `fallback` when the menu isn't connected,
has no such setting, or it doesn't convert. Nested settings are "Card.Name".

A scalar, vector or string is parsed once per change and kept, so reading it every
frame allocates nothing; a list is parsed on every call, because the caller may
change the list it gets. `Setting<T>` also skips the name lookup.

#### `public string? Get(string name)`

A setting as text ("true", "42.5", "Red"), or null when the menu isn't
connected or has no such setting (reported once to `Log`).

#### `public Laniakea.Bridge.LinkBind GetBind(string name, Laniakea.Bridge.LinkBind fallback = default)`

A `[Keybind]` as its key's name and mode, or `fallback`
while the menu isn't connected or has no such bind.

```csharp
var aim = link.GetBind("AimKey", new LinkBind("None", LinkBindMode.Off));
            if (aim.Mode == LinkBindMode.Always || (aim.Mode == LinkBindMode.Hold && IsDown(aim.Key))) ...
```

#### `public TimeSpan Heartbeat { get; set; }`

How often this connected link says it is still alive (the menu drops a
silent client). Sent from the bridge's own send thread, so a game whose
update loop pauses (loading screen, minimized) stays connected; only a
game process that exits (or a broken pipe) ends the connection; a hung main
thread alone does not. Starts as `HeartbeatInterval`; kept between
50 ms and 5 s, so it can never outlast the menu's 15-second timeout.

#### `public static TimeSpan HeartbeatInterval { get; set; }`

The `Heartbeat` a new link starts with: a second by default.
Changing it doesn't change links that already exist (each plugin's link keeps its own),
and it is kept between 50 ms and 5 s, inside the menu's 15-second timeout.

#### `public event Action<string>? Log`

Raised in `Poll` with a line about what the link did, or why
something didn't work: waiting for the menu, connecting, the menu going
away, a `Get` for a setting the menu doesn't have (with the closest
name, for typos), a value that doesn't convert, a button press with no
`On` for it. Each warning is given once per connection.

```csharp
link.Log += line => Logger.LogInfo(line); // BepInEx
```

#### `public bool LogTraffic { get; set; }`

When true, `Log` also gets every line sent ("→") and received
("←") on the pipe, heartbeats left out. Off by default: a menu with many
settings sends one line each when it connects.

#### `public event Action? MenuConnected`

Raised in `Poll` when the menu reaches ready. Check `Problem` for skipped settings.

#### `public event Action? MenuLost`

Raised in `Poll` when the menu goes away (closed, panic key, crashed).
Restore the game here. The callback reports the loss in order, even if a new menu
connects before you poll; check Connected for the current state. Get returns its fallback while disconnected or when the setting is missing or cannot convert.

#### `public bool MenuOpen { get; }`

True while the menu is showing.

#### `public event Action<bool>? MenuToggled`

Raised in `Poll` when the menu opens (true) or closes (false).

#### `public void Note(string text, Laniakea.Bridge.LinkNotice kind = Info)`

Shows a notification in the menu. Dropped while not connected, and when the text is over 1 MB.

#### `public IDisposable On(string name, Action action)`

Runs `action` (inside `Poll`) when the menu's button
`name` is pressed. Dispose the result to stop.

#### `public void Poll()`

Runs a batch of at most 256 waiting callbacks on this thread. Each poll
starts at least one callback if work is queued, then yields once about
4 ms have elapsed; a running callback is never preempted. Call every frame
from the game's update loop. A callback that throws is
reported to `CallbackFailed` and never breaks the poll loop.
A setting that changed several times since the last call is reported once,
with its newest value. At most 10,000 callbacks wait between calls; past that
log lines are dropped first, then the oldest button presses, then the oldest
changes. If only connection and visibility transitions remain, the oldest
transitions go first, keeping the latest state. The next call says how
many were dropped to `Log`. Pending (not already dequeued) button and change callbacks from a disconnected menu are discarded.
Settings are eventually consistent: `Get<T>` ends on the menu's newest value, but an
intermediate value may be skipped. A button press runs at most once; one lost with the connection
is not run later.

#### `public string? Problem { get; }`

Connection failure or incomplete settings sync, otherwise null.
Check this even while connected. `Log` may include technical details.

#### `public void Publish(string name, object? value)`

Sends a live value to the menu (read there with `menu.Bridge.Value`). Dropped while not connected.
A value that cannot be formatted, or exceeds the 1 MB line limit, is not sent;
`Log` says so once per name. The connection stays open.

#### `public void Set(string name, object? value)`

Asks the menu to change a setting. The menu applies it like its own code would
(kept in range, saved). If the value changes, the menu sends it back asynchronously.
`Get<T>` returns the latest received value; `Poll` dispatches
`Changed` callbacks. Setting the current value is not acknowledged separately.
Dropped while not connected. A refusal (no such setting, a value that doesn't
fit, or the menu turned this off) is written to `Log` once per name.
A value that cannot be formatted, or exceeds the line limit, is not sent.

#### `public Laniakea.Bridge.LinkSetting<T?> Setting<T>(string name, T? fallback = default)`

A handle to one setting, for code that reads it every frame:

```csharp
var fov = link.Setting("Aim.Fov", 90f);
            // every frame:
            camera.fieldOfView = fov.Value;
```

`Value` follows the menu like `Get<T>` (the
fallback while disconnected, missing or not convertible), but finds the setting once
per connection. Scalars, vectors and strings parse once per change; collections are fresh
copies on each read. Create handles once, not per frame.

## Laniakea.Bridge.LinkBind

public struct LinkBind

A `[Keybind]` value the menu sent: the key's name ("F", "Mouse4")
and its mode. Read one with `GetBind`.

### Members

#### `public LinkBind(string key, Laniakea.Bridge.LinkBindMode mode)`

A bind with `key` and `mode`.

#### `public string Key { get; }`

The key's name on the wire ("F", "Mouse4"); compare it, or map it to the game's own key type.

#### `public Laniakea.Bridge.LinkBindMode Mode { get; }`

How the bind works.

#### `public string ToString()`

_Inherited documentation (`<inheritdoc/>`)._

#### `public static bool TryParse(string? text, out Laniakea.Bridge.LinkBind bind)`

Reads "Key:Mode" (or a key-only value from before modes were sent, as Hold).

## Laniakea.Bridge.LinkBindMode

public enum LinkBindMode

How a bind works, as the menu sends it.

### Members

#### `public const Laniakea.Bridge.LinkBindMode Always`

Always active.

#### `public const Laniakea.Bridge.LinkBindMode Hold`

Active while the key is held.

#### `public const Laniakea.Bridge.LinkBindMode Off`

Never active.

#### `public const Laniakea.Bridge.LinkBindMode Toggle`

Each press switches it on or off.

## Laniakea.Bridge.LinkNotice

public enum LinkNotice

The colour of a `Note` in the menu.

### Members

#### `public const Laniakea.Bridge.LinkNotice Error`

Red.

#### `public const Laniakea.Bridge.LinkNotice Info`

Neutral.

#### `public const Laniakea.Bridge.LinkNotice Success`

Green.

## Laniakea.Bridge.LinkSetting&lt;T&gt;

public sealed class LinkSetting&lt;T&gt;

One of the menu's settings, read through `Setting<T>`.
Safe to read from any thread.

### Members

#### `public T? Fallback { get; }`

What `Value` returns while the menu isn't connected, or when it has no such setting or the value doesn't convert.

#### `public string Name { get; }`

The setting's name in the menu, "Card.Name" for a nested one.

#### `public string ToString()`

_Inherited documentation (`<inheritdoc/>`)._

#### `public T? Value { get; }`

The menu's current value, or `Fallback`.
