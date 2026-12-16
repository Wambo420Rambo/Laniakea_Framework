# Laniakea UI performance

Measured, not estimated: this file is written by `tools/Laniakea.Benchmarks`.
Run it in Release on the machine you want to describe.

Generated: 2026-12-10 23:50:23 +01:00. These historical figures were not remeasured. Bridge offered rates time submissions through the observed final value, not confirmed individual deliveries.

## Test setup

| | |
|---|---|
| CPU | AMD Ryzen 7 7800X3D 8-Core Processor |
| GPU | NVIDIA GeForce RTX 4080 SUPER |
| RAM | 32 GiB |
| Display | 2560 × 1440 @ 180 Hz |
| OS | Microsoft Windows 10.0.26200 |
| Runtime | .NET 10.0.15, X64, 16 logical cores |
| Build | Release |

Run with:

```powershell
dotnet run -c Release --project tools/Laniakea.Benchmarks -- --desktop --seconds 20 --soak 600 --out PERFORMANCE.md --write-readme
```

`--desktop` adds the real overlay scenarios; without it the tool measures the
frame budgets headlessly and the bridge over a real named pipe.

Desktop rows use a real DX11 overlay window. Headless rows draw the same menu into
ImGui at 1920 × 1080 with a fake backend and a 300-frame warm-up. Astra and Wayfinder
run with their real custom layouts and sample code. Bridge rows use a real named pipe
between `LaniakeaBridge` and `LaniakeaLink`.

## Summary

| Area | Metric | Result |
|---|---|---|
| Idle overlay | CPU (process) | 0.23 % |
| Idle overlay | Working set (process) | 108.9 MiB |
| Idle overlay | GPU (3D) | 0 % |
| Idle overlay | Threads (process) | 49 (+41 over baseline) |
| Idle overlay | UI loop ticks (menu hidden) | 54.1 /s |
| Sample menu | UI loop ticks | 180 /s |
| Sample menu | Process CPU | 0.86 % |
| Large menu | UI loop ticks | 180 /s |
| Large menu | Process CPU | 0.45 % |
| Large menu | GPU (3D) | 0.3 % |
| Astra (custom) | UI loop ticks | 180 /s |
| Astra (custom) | Process CPU | 0.61 % |
| Wayfinder (custom) | UI loop ticks | 180 /s |
| Wayfinder (custom) | Process CPU | 0.45 % |
| Sample menu | Frame CPU (worst of 11 pages) | 0.094 ms |
| Sample menu | Allocations (median page) | < 0.1 B/frame |
| Sample menu | Allocations (worst page) | 40.04 B/frame — "Overlay" |
| Astra (custom) | Frame CPU (worst of 3 pages) | 0.109 ms |
| Astra (custom) | Allocations (median page) | 416.04 B/frame |
| Astra (custom) | Allocations (worst page) | 416.5 B/frame — "Loadout" |
| Wayfinder (custom) | Frame CPU (worst of 7 pages) | 0.109 ms |
| Wayfinder (custom) | Allocations (median page) | 1048.04 B/frame |
| Wayfinder (custom) | Allocations (worst page) | 1472.04 B/frame — "Overview" |
| Large menu | Frame CPU (100 active-page rows) | 0.055 ms |
| Large menu | Allocations (static) | 0 B/frame |
| Large menu | GC collections (static) | 0 / 0 / 0 over 2000 frames |
| Large menu | Frame CPU (20 changes/frame) | 0.063 ms |
| Large menu | Allocations (20 changes/frame) | 18680 B/frame |
| Large menu | GC collections (20 changes/frame) | 0 / 0 / 0 over 2000 frames |
| Bridge | Latency P50 | 0.025 ms |
| Bridge | Latency P95 | 0.052 ms |
| Bridge | Latency P99 | 0.091 ms |
| Bridge | Latency max | 13.855 ms |
| Bridge | Historical offered rate (menu→game) | 65,600 msg/s |
| Bridge | Managed heap after 600 s | −1.89 MiB |

## A. Hidden overlay on the desktop

- **Sampled for:** 20 s
- **CPU:** 0.23 % — whole process, normalized to all logical cores
- **GPU (3D):** 0 % avg, 0 % max — sum of this process's 3D engine instances
- **Working set:** 108.9 MiB
- **Private bytes:** 112.63 MiB
- **Managed heap:** 14.08 MiB
- **Threads:** 49 — median over the sample
- **Threads max:** 49
- **Thread pool threads:** 0 — the rest of the process is the runtime, DX11 and the driver
- **Handles:** 535
- **UI loop ticks:** 54.1 /s — LaniakeaApp.Frame events; includes idle frames that draw nothing
- **Allocations:** 0.62 MiB/s — whole process
- **Threads over baseline:** +41 — baseline 8 before the overlay; the rest is .NET, DX11 and the driver
- **Working set over baseline:** 61.07 MiB

## B. Open sample menu on the desktop

- **Menu:** 11 pages, 142 rows — 32 sections
- **Sampled for:** 20 s
- **CPU:** 0.86 % — whole process, normalized to all logical cores
- **GPU (3D):** 0.5 % avg, 0.5 % max — sum of this process's 3D engine instances
- **Working set:** 126.09 MiB
- **Private bytes:** 128.04 MiB
- **Managed heap:** 26.81 MiB
- **Threads:** 66 — median over the sample
- **Threads max:** 67
- **Thread pool threads:** 0 — the rest of the process is the runtime, DX11 and the driver
- **Handles:** 597
- **UI loop ticks:** 180 /s — LaniakeaApp.Frame events; includes idle frames that draw nothing
- **Allocations:** 0.63 MiB/s — whole process
- **Working set over idle:** 17.19 MiB
- **Managed heap over idle:** 12.73 MiB

## C. Large menu under load on the desktop

- **Menu:** 10 pages, 100 sections, 1000 rows — 4 HUD panels, 20 setting changes per frame (Value 1–20, all on the page on screen, "Load 01": the costly case, since only the open page is drawn), a notification every second
- **UI loop ticks:** 180 /s
- **Sampled for:** 20 s
- **CPU:** 0.45 % — whole process, normalized to all logical cores
- **GPU (3D):** 0.3 % avg, 0.3 % max — sum of this process's 3D engine instances
- **Working set:** 152.92 MiB
- **Private bytes:** 144.37 MiB
- **Managed heap:** 16.85 MiB
- **Threads:** 68 — median over the sample
- **Threads max:** 68
- **Thread pool threads:** 0 — the rest of the process is the runtime, DX11 and the driver
- **Handles:** 636
- **UI loop ticks:** 180 /s — LaniakeaApp.Frame events; includes idle frames that draw nothing
- **Allocations:** 3.83 MiB/s — whole process
- **Threads over baseline:** +57 — baseline 11 before this menu
- **Working set over baseline:** 37.29 MiB

## B2. Astra custom menu on the desktop

- **Menu:** 3 pages, 13 rows — 6 sections, 0 HUD panels
- **Sampled for:** 20 s
- **CPU:** 0.61 % — whole process, normalized to all logical cores
- **GPU (3D):** 0.6 % avg, 0.6 % max — sum of this process's 3D engine instances
- **Working set:** 170.48 MiB
- **Private bytes:** 173.46 MiB
- **Managed heap:** 27.02 MiB
- **Threads:** 69 — median over the sample
- **Threads max:** 70
- **Thread pool threads:** 0 — the rest of the process is the runtime, DX11 and the driver
- **Handles:** 619
- **UI loop ticks:** 180 /s — LaniakeaApp.Frame events; includes idle frames that draw nothing
- **Allocations:** 0.63 MiB/s — whole process

## B3. Wayfinder custom menu on the desktop

- **Menu:** 7 pages, 29 rows — 10 sections, 2 HUD panels
- **Sampled for:** 20 s
- **CPU:** 0.45 % — whole process, normalized to all logical cores
- **GPU (3D):** 0.5 % avg, 2.1 % max — sum of this process's 3D engine instances
- **Working set:** 172.27 MiB
- **Private bytes:** 174.49 MiB
- **Managed heap:** 41.93 MiB
- **Threads:** 69 — median over the sample
- **Threads max:** 70
- **Thread pool threads:** 0 — the rest of the process is the runtime, DX11 and the driver
- **Handles:** 618
- **UI loop ticks:** 180 /s — LaniakeaApp.Frame events; includes idle frames that draw nothing
- **Allocations:** 0.88 MiB/s — whole process

## A. Hidden menu (headless)

- **Frame CPU:** 0.0031 ms
- **Wall time:** 0.0031 ms
- **Allocations:** 0 B/frame
- **GC collections:** 0 / 0 / 0 — gen 0/1/2 over 10000 frames
- **One-core load at 60 fps:** ≈ 0.019 % — frame CPU × 60, as a share of one core

## B. Open sample menu (headless)

- **Menu:** 11 pages, 32 sections, 142 rows — 30 sliders, 66 toggles, 13 dropdowns, 33 other
- **Frame CPU, worst page:** 0.0938 ms — page "Aimbot"
- **Frame CPU, median page:** 0.0469 ms
- **Allocations, worst page:** 40.04 B/frame — page "Overlay"
- **Allocations, median page:** < 0.1 B/frame
- **GC collections:** 0 — gen 0/1/2 over 11000 frames
- **Wall time:** 0.0634 ms
- The sample's Overlay page has a label that builds a new string on every read; a small non-zero allocation there is the sample's code, not Laniakea UI's drawing.
- `Aimbot`: 0.094 ms, < 0.1 B/frame
- `Triggerbot`: 0.031 ms, < 0.1 B/frame
- `Recoil`: 0.078 ms, < 0.1 B/frame
- `Players`: 0.078 ms, < 0.1 B/frame
- `Chams`: 0.063 ms, < 0.1 B/frame
- `World`: 0.047 ms, < 0.1 B/frame
- `View`: 0.047 ms, < 0.1 B/frame
- `Radar`: 0.063 ms, < 0.1 B/frame
- `Movement`: 0.047 ms, < 0.1 B/frame
- `Overlay`: 0.031 ms, 40.04 B/frame
- `Profile`: 0.031 ms, < 0.1 B/frame

## B2. Astra custom menu (headless)

- **Menu:** 3 pages, 6 sections, 13 rows — 1 sliders, 2 toggles, 0 dropdowns, 10 other
- **Frame CPU, worst page:** 0.1094 ms — page "Appearance"
- **Frame CPU, median page:** 0.0938 ms
- **Allocations, worst page:** 416.5 B/frame — page "Loadout"
- **Allocations, median page:** 416.04 B/frame
- **GC collections:** 0 — gen 0/1/2 over 3000 frames
- **Wall time:** 0.1056 ms
- Astra replaces the standard window with AstraLayout, draws its own sidebar and controls, and changes its theme from the settings. Its drawing code allocates some strings and lists of its own; the rows are the whole menu.
- The allocations above are mostly the sample's own drawing code; the summary still shows them so nothing is hidden.
- `Overview`: 0.094 ms, 24.5 B/frame
- `Loadout`: 0.063 ms, 416.5 B/frame
- `Appearance`: 0.109 ms, 416.04 B/frame

## B3. Wayfinder custom menu (headless)

- **Menu:** 7 pages, 10 sections, 29 rows — 7 sliders, 14 toggles, 0 dropdowns, 8 other
- **HUD panels:** 2 — drawn with the menu open
- **Frame CPU, worst page:** 0.1094 ms — page "Gameplay"
- **Frame CPU, median page:** 0.0938 ms
- **Allocations, worst page:** 1472.04 B/frame — page "Overview"
- **Allocations, median page:** 1048.04 B/frame
- **GC collections:** 0 — gen 0/1/2 over 7000 frames
- **Wall time:** 0.0927 ms
- Wayfinder mixes attribute pages with hand-drawn pages, a table, a chart, custom controls and HUD panels. Its chart and live values allocate in the sample's own code; the rows are the whole menu.
- The allocations above are mostly the sample's own drawing code; the summary still shows them so nothing is hidden.
- `Overview`: 0.063 ms, 1472.04 B/frame
- `Gameplay`: 0.109 ms, 1048.04 B/frame
- `World & HUD`: 0.109 ms, 888.04 B/frame
- `Controls`: 0.094 ms, 960.04 B/frame
- `Activity Log`: 0.078 ms, 1360.04 B/frame
- `Profiles`: 0.094 ms, 1279.02 B/frame
- `About`: 0.063 ms, 888.04 B/frame

## C. Large menu under load (headless)

- **Menu:** 10 pages, 100 sections, 1000 rows — 706 sliders, 196 toggles, 98 dropdowns, 0 other
- **HUD panels:** 4 — all visible, drawing every frame
- **Static frame CPU:** 0.0547 ms — 100 active rows on the first of 10 pages (1,000 rows total)
- **Static allocations:** 0 B/frame
- **Static GC collections:** 0 / 0 / 0 over 2000 frames
- **20 changes per frame, CPU:** 0.0625 ms
- **20 changes per frame, allocations:** 18680 B/frame — Value 1–20 on the page on screen ("Load 01"); includes the Set queue's closures, not only drawing
- **20 changes per frame, GC:** 0 / 0 / 0 over 2000 frames
- **Page switch every 30 frames, CPU:** 0.0547 ms
- **Page switch every 30 frames, GC:** 0 / 0 / 0 over 2000 frames

## D. Bridge over a named pipe

- **Latency P50:** 0.025 ms — 2000 changes, Set on the menu to Get on the game side
- **Latency P95:** 0.052 ms
- **Latency P99:** 0.091 ms
- **Latency min / max:** 0.013 / 13.855 ms — the worst single change: Set waits for the next headless frame, and a GC pause or the OS scheduler lands here
- **Menu to game offered rate:** 65,600 msg/s — 20,000 submissions in 305 ms through the observed final value; the first draw ended 15.2 ms after submission started.
- **Menu to game cost:** 2273.6 B/msg — the Set queue plus one frame, not only the pipe
- **Game to menu offered rate:** 59,600 msg/s — 20,000 submissions in 256-line batches, timing each batch through its final value; intermediate delivery was not checked.
- **Working set over baseline:** 18.24 MiB
- **Threads:** 26 (+13 over baseline) — menu, bridge server, bridge send, link, link send
- **Managed heap over baseline:** 1.73 MiB — after every bridge run
- **Long run:** 600 s, 36000 frames — 720,000 changes menu→game and 180,000 values game→menu at 60 frames/s
- **Long run: managed heap after full GC:** 3.7 MiB → 1.81 MiB — −1.89 MiB over the run
- **Long run: working set:** 144.99 MiB → 137.27 MiB — max 147.85 MiB
- **Long run: heap trend:** 124.7 KiB/min — least-squares slope of the heap sampled once a second (garbage between collections included)
- **Full queue (64), 10k changes:** 13.7 ms — 9841.42 KiB allocated; drop logged: yes
- The full-queue run only checks that the bounded queue stays bounded and reports the drop; the resync itself is covered by BridgeRobustnessTests.

## Notes

- Headless frame rows are the best of three runs (the fastest filters a GC pause or another process); allocations are per frame after a 300-frame warm-up.
- Desktop CPU, RAM and thread counts are for the whole process, including .NET, DX11 and the GPU driver. GPU is the process's `engtype_3D` counter and is `n/a` when the driver does not publish it.
- The desktop scenarios run one after another in one process: the working set of a later menu (B2, B3) includes what the earlier ones left in the runtime. Compare the "over baseline" rows, not the absolute numbers, between menus.
- Thread counts vary with the driver and the session; the report shows the median over the sample and the count before the overlay started.



### Search responsiveness on Windows

Run the focused checks with `dotnet test --project tests/Laniakea.Tests -c Release -- -class 'Laniakea.Tests.Search*'`.
For a desktop comparison, use the same Windows 11 machine, menu size and display settings for both builds.
Use several `[ListOf]` collections with hundreds of items and a query that matches many of them.
Capture frame times separately while typing and while leaving a broad query untouched; compare the 95th
and 99th percentiles over repeated runs rather than relying on an idle allocation count. Then select a
result below the first screen, change a setting that reveals a result above it, and verify that the
selected result stays in place. Rename a list item and verify that the existing query updates.
