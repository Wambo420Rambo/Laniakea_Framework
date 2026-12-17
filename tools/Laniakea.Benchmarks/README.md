# Laniakea UI benchmarks

Measures what Laniakea UI costs. The output is written to `PERFORMANCE.md` and,
with `--write-readme`, into the generated block in the repository README. The
numbers are measurements of this repository on the machine that ran them, not
targets.

## Run

```powershell
# Headless A/B/C and the bridge (D). No window, suited for CI.
dotnet run -c Release --project tools/Laniakea.Benchmarks

# Add the real overlay: idle/open/large on the desktop, with CPU, RAM, GPU and threads.
dotnet run -c Release --project tools/Laniakea.Benchmarks -- --desktop --seconds 10

# Write the full report and update the README block.
dotnet run -c Release --project tools/Laniakea.Benchmarks -- --desktop --out PERFORMANCE.md --write-readme
```

Use `Release`. A Debug build prints `Debug (numbers are not representative)` in
the report and should not be quoted.

## What the scenarios contain

| Scenario | What runs | What is measured |
|---|---|---|
| A, headless | Small hidden menu, fake backend | Thread CPU per frame, allocations, GC, working set |
| A, desktop | Real DX11 overlay, hidden, no target | Process CPU, GPU 3D, working set, private bytes, threads, handles |
| B, headless | The sample menu (11 pages, 32 sections, 142 rows) | Per-page frame CPU and allocations, GC, page-by-page worst/median |
| B, desktop | The same menu, open on the real overlay | Process CPU, GPU, RAM, threads, UI loop ticks per second |
| B2, headless | Astra (3 pages, custom layout and controls) | Per-page frame CPU and allocations; the custom layout's own drawing code is included |
| B2, desktop | Astra, open on the real overlay | Process CPU, GPU, RAM, threads, UI loop ticks |
| B3, headless | Wayfinder (7 pages, hand-drawn pages, table, chart, 2 HUD panels) | Per-page frame CPU and allocations; the sample's chart/live-value code is included |
| B3, desktop | Wayfinder, open on the real overlay | Process CPU, GPU, RAM, threads, UI loop ticks |
| C, headless | `LargeSettings` (1,000 rows, 100 sections, 10 pages), 4 HUD panels, 20 changes per frame, notifications | Static frame CPU/allocations, change cost, page-switch cost, GC |
| C2, headless | 100 or 1,000 active-page rows, one card versus 10 cards | Frame wall-time p50/p95/p99, thread allocations and mean submitted vertices at a fixed 1280×720 |
| C, desktop | The same large menu on the real overlay | Process CPU, GPU, RAM, threads, UI loop ticks per second |
| D | Real named pipe between `LaniakeaBridge` and `LaniakeaLink` | Latency P50/P95/P99, offered rates both directions, heap, bounded-queue drop |

`LargeSettings.cs` is generated; change the counts with
`generate-large-settings.ps1` if the load should differ.

## What the numbers mean

- **Frame CPU (headless)** is the current thread's CPU time for `ImGui.NewFrame`,
  the menu, and `ImGui.Render`, divided by the frame count. It excludes the GPU,
  the swap chain and the desktop compositor.
- **Allocations (headless)** are `GC.GetAllocatedBytesForCurrentThread` per frame
  after a 300-frame warm-up. The large menu's "20 changes per frame" row includes
  the `Setting.Set` queue's closures, not only drawing. The Astra and Wayfinder
  rows are the whole menu: their sample layouts, charts and live values allocate
  some strings and lists of their own, and the report says so next to them.
- **Process CPU (desktop)** is the whole process, normalized to all logical
  cores (Task Manager's scale). The overlay spends most of a vsynced frame
  waiting for the display.
- **UI loop ticks (desktop)** counts `LaniakeaApp.Frame` events. The overlay loop
  also runs frames where the menu draws nothing, so this is not a presented-frame
  counter.
- **GPU (desktop)** is the sum of this process's `engtype_3D` instances from the
  Windows `GPU Engine` counters. WARP or a driver that does not publish them
  gives `n/a`.
- **Threads (desktop)** is the whole process. The report also shows the count
  before the overlay started, because a DX11 process includes runtime and driver
  threads that are not Laniakea's own.

## Notes

- Desktop results depend on the display's refresh rate (the sample was measured
  on a 180 Hz display; a 60 Hz display caps the loop ticks at about 60).
- The headless frame numbers are useful for regressions and for comparing pages.
  The desktop numbers are the ones a user feels.
- The bridge numbers include one headless frame when they are measured through
  `Setting.Set`, because the menu applies changes between frames. The report says
  so next to the latency row.

### Interpreting bridge load

The offered rates divide producer submissions by elapsed time through the final
observed value (or each batch's final value). They do not measure verified
delivery of every submission. The first draw measurement includes the producer
loop; later draws may continue draining it. Soak traffic counts likewise track
submissions, and 60 frames/s is a pacing target, not a result. The menu-to-game
burst also counts distinct submission IDs observed by the public game-side
Changed callback. This is application callback delivery; unobserved values may
have been coalesced and are not proven wire losses.

### Active-page comparison limits

The built-in C2 replay draws identical settings at a fixed viewport, at the
top of each page, and excludes desktop, GPU, and compositor costs. It compares
the same active row counts across section layouts. It does not claim
virtualization: off-screen rows in an on-screen card still execute the regular
layout and control path, preserving custom control callbacks and interaction
state. Interactive scrolling, fold/reveal and higher refresh remain part of the
extended protocol below.

### Repeatable extended performance checks

For regression testing, use Release builds, fixed seeds and viewport geometry,
the same Windows machine/runtime/power settings, five seconds of warmup and at
least five independent 30-second samples per configuration. Keep headless CPU
results separate from desktop GPU/present measurements.

- Run 100 and 1,000 **active-page** rows, both split across sections and in one
  large section. Exercise idle, scrolling, fold/reveal, broad-to-narrow and
  no-match searches, list renames, and 20 setting submissions per frame. Use
  60 Hz and 144 Hz pacing; record frame p50/p95/p99, allocations and draw counts.
- Exercise each bridge direction below, near and above configured queue limits.
  Test one repeated key versus distinct keys, with normal/slow polling and a
  paused receiver. Record offered, delivered, coalesced and dropped messages
  separately, plus queue high-water mark, drain time and apply/ack latency.
- Restart each endpoint in turn during idle and under load. Measure time to
  reconnect, ready and latest-state convergence; check ordering and expected
  action loss separately. Repeat with bursts and reconnects in a 10-minute
  smoke check and a one-hour soak. Track post-GC heap, private bytes, handles
  and threads against a pre-run baseline.

These are procedures for an extended run, not coverage claims about the built-in
scenarios above.
