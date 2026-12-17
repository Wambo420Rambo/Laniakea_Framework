# Architecture

A map for reviewers: the parts of the repository, the rules between them, and
the tests that hold each rule. The full pages are in `docs-site/docs/architecture/`.

## Two processes

| Process | Code | Runtime |
|---|---|---|
| The menu | `src/Laniakea` | .NET 10, Windows, ImGui.NET, DirectX 11 |
| The game side | `src/Laniakea.Bridge` | netstandard2.0, no dependencies (Unity Mono/IL2CPP, .NET Framework, .NET) |

They talk over a named pipe with a line protocol
(`docs-site/docs/bridge/wire-protocol.mdx`). Both sides read the same
conformance cases (`tests/Shared/wire-vectors.txt`).

## Subsystems of the menu

| Folder | Job | Typical dependencies and intended limits |
|---|---|---|
| `Api` | The public app: `LaniakeaMenu`, `LaniakeaApp<T>`, `Set`, `Setting`, events | everything below |
| `Host` | Lifecycle, the menu runtime, frames, posted work | Model, Persistence, Rendering, Overlay, Audio, Input, Shell |
| `Overlay` | Win32 window, DX11 device, input, frame loop and cap | Rendering, Host |
| `Shell`, `Layout`, `Panels`, `Builtin`, `Configs`, `Controls` | What the menu draws | Model, Rendering, Persistence |
| `Model`, `Lists`, `Generated` | Rows, controls and values of the settings class | Persistence (not Host, Overlay, Shell, Bridge) |
| `Persistence` | Settings and config files, background writer | Model (not Host, Overlay, Rendering) |
| `Rendering`, `Drawing`, `Input`, `Audio` | Painting, input mapping, sound | lower-level code; see shared utilities below |
| `Bridge` | The menu's end of the pipe | Host, Model, Persistence (not Overlay, Shell, Rendering) |

`ArchitectureTests` checks selected rules for Rendering, Audio, Input,
Persistence, Model, Lists and Bridge, plus references to Overlay across the
menu. It uses resolved source symbols, including aliases and linked files,
in a standalone Roslyn compilation, not a full SDK build with generated code.

Exceptions name the exact folder-relative file and type: shared app state
for rendering, input and search; the model's bridge value parser; sound
notices; the bounded reader shared by sound and pictures; and the public
overlay and clipboard entry points. The compiled game-side assembly is
checked separately: it references only `netstandard`.

## Rules and where they are checked

| Rule | Tests |
|---|---|
| The lifecycle moves only along `LifeTransitions` | `LifeTransitionTests`, `LifecycleTests` |
| Settings change on the menu thread, between frames; keyed changes coalesce | `LatestChangeTests`, `SetFastTests` |
| A flush waits only for writes queued before it | `BackgroundWriterTests` |
| The overlay draws at most `MaxFrameRate` frames a second | `OverlayLoopTests` |
| The game side's per-frame reads allocate nothing | `BridgeGameSideTests` |
| Wire format is the same on both sides | `WireConformanceTests` (.NET 10 and .NET Framework 4.8) |
| Broken input never crashes the menu or the game side | `FuzzTests`, `BridgeRobustnessTests` |
| The generator re-emits only what changed | `GeneratorDriverTests` |
| The public API changes only on purpose | `PublicApiTests`, `PublicApiBudgetTests` |
| Comments carry no review tags or dates | `CommentRulesTests` |

## Further reading

- Threads and lock order: `docs-site/docs/architecture/thread-model.md`
- Threat model: `docs-site/docs/architecture/threat-model.md`
- Design decisions: `docs-site/docs/architecture/decisions.md`
- Performance numbers: `PERFORMANCE.md` (desktop) and the `Headless benchmarks` CI job's report
