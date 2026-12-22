---
title: Design decisions
description: The deliberate choices behind Laniakea UI, each with its reason, the alternatives and what would change it.
---

# Design decisions

Short records of choices a reviewer might otherwise read as accidents. Each
says what was chosen, why, and what would reverse it.

## 1. A separate menu for incompatible hosts

**Chosen:** where the game can't load the .NET 10 UI, the menu runs as a
separate process. When it needs to talk to the game, a small `netstandard2.0`
library connects them over a named pipe.
**Why:** older game runtimes can't load the UI package. A separate process
also lets the menu start and stop independently.
**Alternatives:** load the menu directly in a compatible .NET 10 Windows host.
Use `Start` for the separate overlay window in that same process or `Attach` to
draw in an existing ImGui loop. Neither requires the Bridge.

## 2. DirectX 11 with a WARP fallback

**Chosen:** one DX11 renderer; WARP when no GPU device is available.
**Why:** available on every supported Windows, runs in CI without a GPU (the
tests draw with WARP), and is enough for 2D UI.
**Alternatives:** DX12 or Vulkan (more code, no visible gain for a menu), OpenGL
(weaker on Windows composition).

## 3. A line protocol on the bridge

**Chosen:** one message per UTF-8 line, tab-separated, backslash-escaped, with a
1 MiB limit and protocol negotiation in the hello.
**Why:** readable in a log (`link.LogTraffic`), trivial to implement on
netstandard2.0 without dependencies, easy to fuzz; the shared cases in
`tests/Shared/wire-vectors.txt` pin it down for both sides.
**Alternatives:** a binary format or JSON per message (dependencies or more
allocation on the game side, harder to read).

## 4. One menu per process

**Chosen:** `Start` and `Attach` refuse a second running menu in the same process.
**Why:** ImGui's context, the font atlas, textures and the overlay window are
per process; two menus would fight over them.
**Would change if:** `Notifications`, `Textures` and the process claim move fully
onto `LaniakeaContext`.

## 5. The source generator finds settings classes with a syntax provider

**Chosen:** `CreateSyntaxProvider` with a syntax-only predicate, one output per
generated file.
**Why:** a custom control's attribute derives from `ControlAttribute` under a
name only the user's code knows, so `ForAttributeWithMetadataName` (which needs
fixed names) would miss it.
**Evidence:** `GeneratorDriverTests` — an unrelated edit leaves every output
cached; an edit to one settings class re-emits only its file.

## 6. Keyed changes are coalesced, not bounded

**Chosen:** one waiting change per setting for `Set(s => s.X, v)` and its
relatives, within each run of keyed changes; no hard limit on the menu's work
queue. An unkeyed `Set(s => ...)` separates runs so it cannot be jumped by a
later keyed change.
**Why:** a hard limit without coalescing would drop edits; coalescing removes
the real cause of growth (a game loop setting a value every frame) and keeps
every final value.
**Evidence:** `LatestChangeTests`.

## 7. A frame-rate cap instead of relying on vsync alone

**Chosen:** `LaniakeaOptions.MaxFrameRate` (120 by default) waits out the rest
of each frame's time with a high-resolution waitable timer, without spinning.
**Why:** on a 240 Hz or faster screen the overlay would otherwise take GPU and
CPU time the game needs.
**Evidence:** `OverlayLoopTests`.
