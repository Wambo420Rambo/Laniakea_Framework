# Repository validation

The latest recorded results and open findings are in [VALIDATION.md](VALIDATION.md).

Run from PowerShell on Windows with the SDK selected by `global.json`.
The solution also needs the .NET Framework 4.8 runtime. Full validation needs
Node/npm and the Windows C++/SDK tools required by Native AOT.

```powershell
# Release build, both test suites, version and whitespace checks
./tests/repository-check.ps1

# Also package/template/publish smoke tests, docs and quick benchmarks
./tests/repository-check.ps1 -Full

# Include real mouse, keyboard, clipboard and foreground-window tests
./tests/repository-check.ps1 -Full -Desktop
```

`-Desktop` needs an idle interactive Windows session; do not use the mouse or
keyboard during that stage. The ordinary suite skips the opt-in desktop facts.
The explicit desktop stage fails on skipped tests or an unsuitable session.
The script restores the desktop/visual environment switches after finishing and
does not accept new screenshot baselines.

`-Full` builds and runs consumers of the packed NuGet packages, including
framework-dependent, self-contained, single-file and Native AOT publication,
and a two-process Bridge handshake/settings round trip. It also compiles the
documentation examples, regenerates API pages, installs locked npm dependencies,
builds the documentation site and runs the existing quick headless benchmarks.
The generated API comparison uses the files present at the start of that stage,
so local changes can be checked before committing. A mismatch leaves regenerated
pages available for review and fails the run. CI additionally compares against Git.

Benchmarks write `TestResults/repository-performance.md`. They measure the current
machine; they do not prove a performance improvement over another revision.
Existing CI runs the equivalent checks in separate jobs, plus the Linux template
check. Desktop qualification remains local.

`RepositoryContractTests` covers keybind preservation, generated Bridge aliases,
list edit tracking and numeric boundaries. `RoundTripContractTests` adds 450
deterministic randomized settings cases across persistence, config sharing and
Bridge serialization, plus 800 edits checked through undo/redo sequences.

Passing these checks reduces regression risk; it does not prove that the repository
has no bugs. Live Unity Mono/IL2CPP integrations, other GPU drivers and long-running
real-game sessions still need qualification in their actual environments.
