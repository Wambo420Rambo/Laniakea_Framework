---
title: Security
description: What Laniakea UI does to keep the bridge to your own programs, which limits protect it from broken or hostile input, and what it never does.
---

# Security

<p className="ref-header">Namespace <code>Laniakea</code> · <code>src/Laniakea/Bridge/BridgeServer.Security.cs</code>, <code>src/Laniakea/Persistence/FileLimits.cs</code>, <code>src/Laniakea.Bridge/LineFramer.cs</code></p>

Laniakea UI is a menu, not a server: it opens no network port and reads no game
memory. What reaches it from outside is the bridge pipe, the files it reads,
share codes the user pastes, and pictures. Each has a limit, and a broken or
hostile input is refused with a message instead of crashing the menu.

## Anti-cheat and detection

Laniakea UI is recommended only for single-player games without anti-cheat. It
is not designed to be undetected and makes no attempt to evade anti-cheat,
integrity checks or detection systems. Using it in multiplayer games or games
protected by anti-cheat can get your account banned.

## The bridge pipe

| Rule | What it means |
|---|---|
| Current user only | On Windows the pipe's access list allows only the Windows user who runs the menu. Other users on the machine can't open it. |
| No network | Network logons are denied, so the pipe can't be opened from another machine. |
| First instance | The menu creates the pipe as the first instance of its name. If another program already holds the bridge's pipe name (the default is `Laniakea.Bridge.<name>`), the menu doesn't share it. |
| Real process id | The game says its process id in `hello`. The menu asks Windows which process really connected, refuses a mismatch (`"A program said it is process X but is process Y, so it was refused."`) and follows the OS-reported process when available. |
| Off Windows | The pipe uses .NET's `CurrentUserOnly` option. |

A program running as the same Windows user can still connect: the bridge
trusts your own account, as every local tool does. The pipe prefix is part of
the [runtime identity](./runtime-identity.mdx#pipe-prefixes): a neutral prefix
is opt-in and must be passed to both sides.

## Limits on input

| Input | Limit | Past the limit |
|---|---|---|
| One line on the bridge | 1 MB | The connection is dropped; neither side sends such a line. |
| Nesting of a list value on the bridge | 64 levels | The value is not read. |
| Lines waiting for the game / for the menu | 4,096 / 1,024 | Dropped and logged once; the menu sends every setting again once the game reads. |
| Distinct setting, warning and missing names per connection | 10,000 | New names past the cap are ignored. Known settings can still change. |
| Callbacks waiting for `Poll` | 10,000 | Log lines first, then the oldest presses, then the oldest changes; if only connection or visibility transitions remain, the oldest of those go first. The next `Poll` says how many. |
| Settings file | 16 MB | Not read; the defaults are used. If the file cannot be moved aside, it is left untouched and saving is disabled. |
| Config file | 4 MB | Can't be loaded. |
| Theme file | 256 KB | Reported and skipped. |
| Share code | 64 KB of text, 1 MB of JSON | Refused with a message; nothing changes. |
| Picture | 16 MB, local files only | A network path (`\\server\…`, `//…`) or URL (`…://…`) is refused. |
| A game's change request (`link.Set`) | Only settings the game can read, and not while the menu shows them locked (`EnableIf`) | Refused with a reason; `bridge.AllowGameChanges = false` refuses all. |

**Since 1.5.0:** The game also checks that the Windows pipe owner is its own
account and does not permit the server to impersonate it. This is not a
separate identity boundary for programs running as that same account. Each
send queue also caps estimated retained data at 8 MiB; the callback queue
caps retained data at 4 MiB. Received setting values and telemetry each have
an 8 MiB budget on their respective sides. A setting that is rejected at a
limit doesn't trigger `Changed`.

The values are copied from `FileLimits.cs`, `LineFramer.cs`, `ShareCode.cs`
and the bridge code. Random and broken input
for the bridge lines, values, share codes and theme files is tested too
(`FuzzTests`).

## Hiding the overlay from capture

`ExcludeFromCapture = true` sets Windows' documented display-affinity flag
(`SetWindowDisplayAffinity` with `WDA_EXCLUDEFROMCAPTURE`) on the overlay's
own window, right after it is shown. Screenshots, recordings and screen
sharing then leave the overlay out. It needs Windows 10 2004 or later; if
Windows refuses, a notification says so. It changes nothing else.

## What Laniakea UI never does

- Read or write game memory, hook functions, or inject code. Laniakea UI is UI
  only; the game side is your own mod, talking through `Laniakea.Bridge`.
- Open a network connection.
- Run code from a file: settings, configs, themes and share codes are data.

## See also

- [Laniakea.Bridge](../bridge/overview.mdx) · [Wire protocol](../bridge/wire-protocol.mdx)
- [Runtime identity](./runtime-identity.mdx)
- [Saving](./saving.mdx) · [Errors and lifecycle](./errors-and-lifecycle.md)
