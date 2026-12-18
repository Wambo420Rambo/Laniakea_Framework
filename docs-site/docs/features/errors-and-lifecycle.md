---
title: Errors and lifecycle
description: What happens from Create to Closed, in order; what an error in your code or in Laniakea UI does; message boxes, error.log, ErrorDialog and ErrorReported.
---

# Errors and lifecycle

<p className="ref-header">Namespace <code>Laniakea</code> · <code>src/Laniakea/Api/LaniakeaApp.Lifecycle*.cs</code>, <code>src/Laniakea/Host/ErrorSink.cs</code>, <code>src/Laniakea/Host/ErrorReport.cs</code></p>

After a successful start, an app follows the same closing sequence whether
it stops normally, through the panic key or after a frame error. Setup failures
are handled separately.

## From Create to Closed

```mermaid
flowchart LR
    C["Create<br/>checks class + options"] --> S["Start<br/>files, settings, Loaded"]
    S --> F["Frames<br/>Frame, Changed, OnDraw"]
    F --> X["Closing<br/>last Set is kept"]
    X --> V["Initial save attempt<br/>Flush app log, OnClose<br/>Retire writer and report final outcome"]
    V --> D["Closed completes"]

    classDef core fill:#2a2450,stroke:#8f7dff,color:#f1f0ff
    class C,S,F,X,V,D core
```

| Step | What happens |
|---|---|
| `LaniakeaMenu.Create` | Reads the class and checks the options. Throws for a mistake (naming the member) and writes nothing to disk. |
| `Start`, `Attach` or `Run` | Claims the app (one menu per process, one copy per app), places and copies the files (see [where files go](./saving.mdx#where-the-files-go)), reads the settings file, raises `Loaded`. |
| Frames | Queued `Set` work, `Frame`, input, `OnDraw`, panels, menu, notifications and change reporting. See [Rendering](../architecture/rendering.md#inside-one-laniakea-ui-frame). |
| Closing starts | The user chose **Exit app** (called **Unload** in 1.5.0) or pressed the panic key, your code called `Stop`, the target game closed (`CloseWhenTargetExits`), or an error in Laniakea UI closed it. |
| `Closing` | Raised once. A `Set` here, or one already queued, is applied and included in the final save attempt. |
| Initial save attempt | The app attempts to save pending changes, then flushes earlier app-log entries for up to 2 s before `OnClose`. |
| `OnClose` | Your last code. Runs after the save attempt, on the render thread (with `Attach`: the thread that attached the menu). |
| Closed | The app requests audio shutdown, retires the settings writer, and gives a final save error up to 500 ms of best-effort file logging before completing `Closed`. The static `LaniakeaMenu.Run(...)` returns `0` on success or `1` after a reported failure. |

Don't call `menu.Run()` from the app's startup or render thread: it would
wait for that thread to finish the menu. Call `Stop()` instead. **Since 1.5.0:**
The app throws for that invalid `Run()` call instead of waiting on itself.

In 1.4.0, a `Set` that arrives after the final save waits for it, then is
applied and saved on its own thread. If the log says the final write is still
pending, don't immediately reopen the same settings path.

**Since 1.5.0:** Another app in the same process can take over once `Closed`
completes. The old menu no longer writes after that point. A save still queued
or preparing at shutdown is canceled and reported; reapply unsaved edits
once storage is writable. If the atomic file replacement is already underway,
closing waits for it. A late `Set` can still update the old in-memory object,
but cannot save after the old menu has retired its writer.

**Since 1.5.0:** Late changes to `Translate`, `NotificationCorner`, `Theme` or
`Pages` also wait for the final save. That save checks for `Saved<T>` edits
that didn't reach a frame before closing. Closing discards queued audio and
waits up to one second for sound cleanup; if a device or file call is still
blocked, cleanup continues on the audio thread. With `Attach`, an in-frame
close can wait for the host to [submit or discard its draw data](../architecture/rendering.md#your-own-imgui-program)
before closing the backend and completing `Closed`.

An exception in one event listener is reported and later
listeners still run. A failing button listener suppresses the local button
method. A failing `EnableIf` condition disables its row. Avoid self-posting
callbacks on shutdown. After 100 rounds the app reports and discards the
remaining queue. `Dispose` also releases a bridge opened before `Start`.

## Errors

An exception in your own code (a handler, `[Button]`, `Draw`, a code
condition) is caught, logged and shown as a notification; the menu keeps
running. Every error goes into `menu.Log`. The notification and the stack
trace in `error.log` come at most once every 5 seconds for the same
place, so an error that repeats every frame doesn't flood the screen or the
file.

If Laniakea UI itself fails, the menu closes and `Error` holds the exception.
`error.log` is written where the settings file goes: next to the exe,
or in the per-user folder when that folder can't be written (see
[where files go](./saving.mdx#where-the-files-go)). If even that file can't
be written, it goes to the per-user folder as `error.log`.
Whether a message box
shows the error depends on `LaniakeaOptions.ErrorDialog`:

| `ErrorDialog` | Message box |
|---|---|
| `Auto` (default) | With `Run` and `Start`, not with `Attach` (inside a game the box would block its render thread, and is often hidden behind a fullscreen game). |
| `Always` | Always. |
| `Never` | Never. |

The environment variable `APP_NO_DIALOGS=1` turns every message box off,
whatever `ErrorDialog` says; `Identity.DialogsEnvironmentVariable` names another variable.

### `ErrorReported`

A settings-save failure at shutdown gets a bounded file-log attempt before `Closed`.
Its nonfatal `ErrorReported` event runs on a background thread after `Closed`;
it never opens a dialog or waits for your handler to finish.

`menu.ErrorReported` gets every error as a `LaniakeaError`:

| Member | Meaning |
|---|---|
| `Exception` | The exception. |
| `Message` | The text Laniakea UI shows for it (message box or notification), without the log path. |
| `Where` | The place in your code (`"OnDraw"`, `"Changed handler"`, `"Panel \"Radar\""`), or `null` for an error that closed the menu. |
| `Fatal` | `true` when the error closed the menu. |
| `LogFile` | The `error.log` the details went to, or `null` when it couldn't be written. |

```csharp
menu.ErrorReported += error => MyGameLog.Write(error.Fatal ? "Menu closed: " : "Menu: ", error.Message);
```

Other errors are reported on the originating thread, after the attempt to write `error.log` and before any message box. A standalone process can exit before the asynchronous shutdown callback runs. Caught errors come at most once every 5
seconds per place, like the notification. A handler that throws is ignored.
An error in `LaniakeaMenu.Run` before there is an app (a mistake in the class)
follows `ErrorDialog` but has no event.


## At start-up

| Problem | What you see |
|---|---|
| A mistake in the settings class or options | `Create` throws `InvalidOperationException` naming the member. Inside `LaniakeaMenu.Run` that becomes a message box (following `ErrorDialog`), the details in `error.log`, and exit code `1`. |
| Another Laniakea UI menu runs in this process | `Start`/`Attach` throws `InvalidOperationException`: `Another Laniakea UI menu ("My Menu") is already running in this process. …` |
| The same app (same exe folder and `InstanceKey`, `AppId` or `Title`) runs elsewhere | `"My Menu is already running. Close the other copy first (Exit app or the panic key)."` |
| The settings file can't be read | The defaults are used. The file is moved aside (`.bad.json`) if possible; otherwise saving is disabled. See [Saving](./saving.mdx#when-the-file-cant-be-read). |

## See also

- [The menu app](./menu-app.mdx): events, `Stop`, `Closed`.
- [Log](./log.mdx) · [Options](./options.mdx#errors-and-text)
- [Security](./security.md)
