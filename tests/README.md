# Repository validation

The latest recorded results and open findings are in [VALIDATION.md](VALIDATION.md).

The 1440p WARP test compares a caption with native atlas output at 100%,
125% and 150% desktop DPI. The summed red-channel difference must stay
below 2% of the reference ink signal. This runs even without a baseline.
On an idle Windows desktop, check selection, caret placement, scrolling
and clicks in multiline fields after moving between displays. Confirm
divider thickness at 720p, 1440p and 150% scale.

For the 1.7 rendering check, inspect `TestResults/visual/sample-aimbot-1440p-*.actual.png`
at native size after the local visual run. Compare two runs of the same test
with and without the change to `Painter.Text.cs`. Copy the first PNGs outside
TestResults before the second run. Keep DPI, font, theme and menu scale fixed.
Check small labels, clipped text, input caret, hover targets and popup edges
on the real desktop too. Review 720p and 125% diffs before updating any baselines.

Run from PowerShell on Windows (Windows PowerShell 5.1 or PowerShell 7) with the SDK selected by `global.json`.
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

With `-Full -Desktop` the local package smoke test also starts the Native AOT
executable twice, first to save and then to verify a toggle, queued records
and a dictionary stored through `menu.Saved`. The two launches share only an
isolated test directory. To run the package checks with this probe alone,
use `./tests/package-smoke.ps1 -AotRestartCheck`. Public-feed checks omit it.
The same local probe republishes the menu as Native AOT and connects a
separate packaged game client. It checks a declared read-only collection
backed first by a list and then an array, plus filtered hidden settings on
initial sync and after an edit. Run this with the exact release ZIP using
`./tests/package-smoke.ps1 -ReleaseZip <zip> -AotRestartCheck -DesktopExitCheck`.

The full local desktop run also checks the template's exit code on a
normal save (0), a newer read-only file (0 with a log entry) and a failed
final save (1 with the original intact). The default local release script repeats both checks on
the final ZIP. Passing `-NoDesktopTests` omits both probes at that stage.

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
