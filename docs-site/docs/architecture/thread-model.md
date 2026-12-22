---
title: Thread model
description: Which thread owns what in Laniakea UI and Laniakea.Bridge, how work crosses between them, and the order locks are taken in.
---

# Thread model

Every piece of state has one owner thread. Other threads hand work to the owner
through a queue instead of touching the state themselves. This page lists the
threads, what each one owns, and the tests that check each rule.

## Menu process (Laniakea UI)

| Thread | Started by | Owns | Hands work to others through |
|---|---|---|---|
| `render` (or your thread with `Attach`) | `Start` / `Attach` | The settings object while the menu runs, ImGui, the DX11 device, every row and control, `Changed` handlers | — |
| `bridge server` | `OpenBridge` | Accepting the game's pipe, the hello, reading lines from the game | `AppLifecycle.Post` → runs on `render` between frames |
| `bridge server send` | One per connected game | Writing lines to the game | Its own bounded queue (4,096 lines) |
| Background writer (a pool task) | The first save | Writing settings and config files to disk | `BackgroundWriter.Flush` waits for writes queued before it |
| `sound` | The first sound | The audio device and decoded sounds | Its own queue |
| `picture dialog` | Picking a picture | The Windows file dialog | Posts the result back to `render` |

Your code may call `menu.Set` and `menu.Setting(...).Set` from any thread. A
change is queued for `render` and runs between two frames, so it never races a
user edit. A keyed change (`Set(s => s.Fov, v)`, `Set("Fov", v)`,
`Setting(...).Set(v)`) keeps one waiting change per setting: a newer value
replaces the waiting one, unless an unkeyed change was queued in between.
`Set(s => ...)` queues every call and splits the keyed coalescing window, so
the action sees the earlier value and later keyed changes run after it.
`menu.Setting(...).Value` reads the live member with the same thread rules as
reading the field directly; use `menu.Snapshot()` for related values.

`menu.Settings` itself belongs to `render`: read and write its members there,
in `Set` or in `OnChange`. From any other thread that is a data race with the
menu: read with `menu.Snapshot()` and change with `Set` or a `menu.Setting(...)`
handle's `Set`. A handle's `Value` is a live read, not a safe one. In a loop
that runs every frame, make the `Setting` handle once: `Set(s => s.X, v)` builds
an expression and a closure on each call.

`menu.Log.Written` runs on the thread that writes the line: the bridge logs from
its pipe thread (`bridge server`), so a handler hands UI work to `render`
itself.

**Tests:** `LatestChangeTests`, `LifecycleTests`, `BackgroundWriterTests`,
`BridgeRobustnessTests`.

### Lifecycle

`AppLifecycle` moves only along the table in `LifeTransitions`:

```mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Running: Begin
    Created --> RunningAttached: Begin (Attach)
    Running --> Created: Abandon (start failed)
    RunningAttached --> Created: Abandon (start failed)
    Created --> Closed: TryCloseBeforeStart
    Running --> Closed: Close
    RunningAttached --> Closed: Close
    Closed --> Closed: Close
```

Any other move throws. **Tests:** `LifeTransitionTests` checks all 16 pairs of
states against the table and makes each allowed move through the real calls.

### Lock order

Take locks only in this order. User callbacks run without a lock, except the
late `Set` path: after the shutdown drain, its callback runs under `LateGate`
so it cannot overlap the final save.

1. `AppLifecycle.LateGate`: held by the closing app while it writes the final
   save, and by a late change while it applies and saves.
2. `LaniakeaApp._pendingGate`: the waiting keyed changes and their ordering
   relative to unkeyed changes. Queue insertion is ordered under this lock;
   callbacks release it before running user code.
3. `AppLifecycle._queueGate`: the work queue and the lifecycle state.
4. `LaniakeaContext._translated`: the translation cache and current translator.
   The user translator runs outside it.

## Game process (Laniakea.Bridge)

| Thread | Owns | Hands work to others through |
|---|---|---|
| `bridge` | Connecting, the hello, reading lines, the received settings | Callbacks queued for `Poll` |
| `bridge send` | Writing lines and the heartbeat | Its own bounded queue (1,024 lines) |
| The thread that calls `Poll` (the game's) | Running every callback: `On`, `Changed`, `MenuConnected`, `MenuLost`, `MenuToggled`, `Log` | — |

`Get`, `Get<T>`, `Setting<T>().Value`, `Publish`, `Set` and `Note` work from any
thread. Received settings are read under `_gate`. `Publish` and `Set` format
values on the caller's thread, outside the connection lock, so call them on the
thread allowed to read the supplied object and avoid passing live, mutable game
graphs. A formatting failure or oversized value is skipped and reported in
`Log` inside `Poll`, without dropping the connection. **Tests:**
`BridgeGameSideTests` (reads cost 0 bytes, handles follow reconnects),
`LinkOnFrameworkTests` (callbacks run only in `Poll`), `BridgeQueueTests`,
`BridgeSerializationLimitTests` (both runtimes).

Lock order on the game side: `_gate` (settings, warnings, ready session), then
`_queueGate` (callbacks for `Poll`). `Poll` runs callbacks without holding
either.
