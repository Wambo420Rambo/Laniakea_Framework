# Repository validation

## 1.7.0 after the thin-line fix - 2026-12-22

Run in the working tree after the last code change, the one-pixel
minimum for scaled square fills in `Painter`.

| Check | Result |
|---|---|
| Release and Debug solution builds | 0 errors |
| Complete .NET 10 suite, Release and Debug | 1,465 discovered: 1,454 passed, 0 failed, 11 opt-in desktop tests skipped; includes the screenshot comparison with unchanged baselines |
| Complete .NET Framework 4.8 suite | 17 passed |
| Packages, template, published frames (framework-dependent, self-contained, single-file, Native AOT) and two-process Bridge | Passed; Native AOT needs `vswhere.exe` on `PATH` |
| Documentation snippets, API generator, `npm ci`, `npm audit`, site build | Passed; generated files unchanged, 0 vulnerabilities |
| Interactive desktop | 12 passed, 0 failed, 0 skipped |
| Native AOT restart, standalone exits, Native AOT two-process Bridge | Passed |
| Version and whitespace | Passed |

Checked by the developer in a real game (Bloodshed) with these 1.7.0 files: a
position and a colour arrived in the menu, the keyboard worked in the game with
the menu closed, values were back after restarting the menu, and the game
connected to a menu started before it. Not checked there: a write-protected
settings file and switching to full screen.

## 1.7.0 complete Windows qualification - 2026-12-22

The developer supplied the complete `repository-check.ps1 -Full -Desktop`
output after the Windows PowerShell compatibility fix. It ended with
`All selected repository checks passed.`

| Check | Result |
|---|---|
| Release solution build and restore | All 15 projects built successfully |
| Complete .NET 10 suite | 1,461 discovered: 1,450 passed, 0 failed, 11 opt-in desktop tests skipped |
| Complete .NET Framework 4.8 suite | 17 passed, 0 failed, 0 skipped |
| Local package/template and published frame probes | Framework-dependent, self-contained, single-file and Native AOT all passed |
| Native AOT restart | Save and restart passed |
| Standalone desktop exit | Normal, newer read-only file and failed-save exit passed |
| Packaged two-process Bridge | Handshake and round trip passed; Native AOT collection/privacy check also passed |
| Documentation snippets and API generator | Passed; zero API documentation gaps, regenerated files unchanged |
| Documentation dependency install | Completed; npm reported **8 high-severity vulnerabilities** and a blocked `core-js` postinstall script |
| Documentation site and Showcase | Passed |
| Headless benchmarks, including real named-pipe Bridge | Passed; Bridge P50 0.021 ms, P95 0.037 ms, P99 0.083 ms |
| Interactive desktop | 12 passed, 0 failed, 0 skipped |
| Version and whitespace | Passed |

All repository runtime and packaging qualification gates passed. The follow-up
npm audit report identified the `parse5` advisory addressed below. The developer
confirmed that the installed dependency tree uses only `parse5` 8.1.1 and that
`npm audit` reports zero vulnerabilities; the patched documentation production
build also passed. Do not blindly apply `npm audit fix --force`. A real
Unity Mono/IL2CPP game session and long-duration soak are not covered by this
repository run. No release has been published, tagged or pushed.

## 1.7.0 unrestricted Windows test run - 2026-12-22

Results reported by the developer from `repository-check.ps1 -Full -Desktop`
outside the restricted agent session:

| Check | Result |
|---|---|
| Release solution build and restore | All 15 projects built successfully |
| Complete .NET 10 suite | 1,461 discovered: 1,450 passed, 0 failed, 11 opt-in desktop tests skipped |
| Complete .NET Framework 4.8 suite | 17 passed, 0 failed, 0 skipped |
| Version and whitespace | Passed |
| Package, template and Native AOT stage | Stopped at script startup: Windows PowerShell 5.1 lacks `Directory.CreateTempSubdirectory` |

The previously environment-blocked Bridge tests now pass on the developer's
Windows session. The package and documentation scripts have been updated to
use Windows PowerShell 5.1-compatible temporary-directory APIs, ZIP loading,
process-tree timeout cleanup and explicit UTF-8 encoding. The updated scripts
parse on PowerShell 5.1; workspace creation, guarded cleanup, ZIP and package
startup probes pass on PowerShell 7. The agent's Windows PowerShell 5.1 script
execution itself is restricted, so the complete package/desktop run must be
repeated in the developer's normal session. This is not a release approval yet.

## 1.7.0 follow-up fixes - 2026-12-22

The follow-up review closed the dictionary-key recursion bypass, bounded the
UTF-8 writer itself (including custom converter output), bounded incoming
settings validation and escaped wire-line construction, and corrected the
unreadable-value recovery rules. An unreadable `Saved<T>` value whose converter
throws now preserves the token without aborting other loads. No release was
published or tagged.

| Check | Result |
|---|---|
| Final Release solution build | 0 warnings, 0 errors |
| Broad filtered .NET 10 suite | 1,216 passed, 10 interactive desktop tests skipped, 0 failed (1,226 selected); classes with known pipe/host failures from the initial full run excluded |
| Additional disjoint renderer/lifecycle/config/theme selection | 77 passed, 4 pipe-connection timeouts, 1 interactive desktop test skipped (82 selected); no cascading active-app failures |
| Shared game-side serialization/wire regressions | Four passed on each of .NET 10 and .NET Framework 4.8: 12 interconnected objects within one second, huge JSON strings, cyclic dictionary keys, oversized escaped/UTF-8 lines |
| Unity scalar formatting tests | Passed on both runtimes |
| Complete .NET Framework 4.8 suite | 17 discovered: 9 passed, 8 pipe-connection timeouts |
| Raw Windows named-pipe test | `UnauthorizedAccessException` before any protocol message, reproduced again |
| Documentation site and showcase contract | Passed with installed dependencies |
| Generated API reference | 106/106 UI types and 5/5 Bridge types documented, zero gaps, regenerated files byte-identical |
| Local packages | All three 1.7.0 NuGet packages built under `TestResults/review-1.7-packages-final-fixes/`; packaged run and Native AOT restart still require an unrestricted desktop |
| Version and whitespace | Passed |

The earlier complete .NET 10 run remains recorded below; the follow-up filtered
run is not a substitute for a complete unrestricted Windows run. The new
converter test verifies the exact JSON size boundary and a converter that writes
many small tokens without flushing. The output cap cannot limit arbitrary work
done inside a getter or converter before it writes to the JSON writer.

The final release gate still requires the complete unfiltered suites and
interactive/package checks on Windows, including real game connectivity.

## 1.7.0 initial final review - 2026-12-22

The local 1.7.0 working tree was reviewed without publishing, tagging or
changing the intentional `Icon.Cog` to `Icon.Gear` rename. The following
results are from the restricted Windows development session, **not** release
qualification.

| Check | Result |
|---|---|
| Final Release solution build | 0 warnings, 0 errors |
| Broad filtered .NET 10 run on final build | 1,128 passed, 1 interactive clipboard test skipped, 0 failed (1,129 selected) |
| Additional non-pipe .NET 10 selections | 51 performance/review/shutdown/Win32 tests and 35 wire/framing/codec/config tests passed, 0 failed |
| Complete .NET 10 run before final serializer layering and fixture cleanup | 1,449 discovered: 1,286 passed, 152 failed, 11 skipped. Named-pipe failures and resulting fixture failures; one architecture failure corrected and rerun successfully in the filtered suite |
| Complete .NET Framework 4.8 suite | 13 discovered: 5 passed, 8 failed while waiting for real pipe connections |
| Final fixture follow-up (.NET 10) | 54 passed, 4 real-pipe list sync tests timed out, no subsequent process-claim failures |
| Dense graph and oversized JSON strings | Both regressions passed on .NET 10 and .NET Framework 4.8, including the 12 fully interconnected objects within one second |
| Visual comparisons | Passed in the final filtered run at 720p, 1080p and 125% menu scale; native-caption and bounds assertions passed at 1440p (100%, 125%, 150% DPI) |
| Local packages | All three final 1.7.0 packages built. On the preceding build, template and localized template compiled against an isolated cache with cached dependencies; packaged frame execution stalled and was stopped |
| Documentation snippets, API generation, site and showcase | Passed; generated API files unchanged on regeneration: 106 UI types and 5 Bridge types, zero gaps |
| Quick headless benchmarks | Passed using `--no-bridge`; the real-pipe scenario is not qualified |
| Version and whitespace | Passed |

The full suites depend on a working same-account Windows named pipe. A raw
pipe connection in this session failed with `UnauthorizedAccessException`
before the Bridge handshake, independently reproduced without Laniakea.
Consequently, neither successful end-to-end Bridge connectivity nor the
throwing-getter warning/connection and throwing-menu-setter regressions can
be certified here. Test fixtures now clean up the app/link on connection
failure so later tests do not inherit an active single-process claim.
Neither the pipe ACL nor the protocol was relaxed to make tests pass.

The broad review also added a capped menu-side JSON stream while preserving
declared/generated metadata and privacy filtering; incomplete sync is reported
when a setting cannot be read. The cap bounds written output rather than the
implementation of arbitrary user getters, enumerators or converters. A
keyed-set coalescing barrier preserves queued whole-settings edits, including
late calls after a bounded shutdown drain. DX11 uploads now check pixel counts
without overflow. The scaled screenshot baselines at 720p and 125% were updated
only after comparing the actual/diff images: the changes were text rasterization
and the intended Exit app label; geometry and pixel tolerances were unchanged.

Fresh NuGet restore and audit could not reach NuGet.org. Builds used cached
dependencies and a session-only `NuGetAudit=false`; no repository audit or
security settings were disabled. The offline package smoke attempt used a
temporary copy of the test script with its dependency source redirected to the
existing cache, not a change to the checked-in smoke test. Fresh npm install
and audit, real interactive desktop inputs, packaged Native AOT restart,
two-process Bridge testing and real Unity Mono/IL2CPP sessions remain open.

Logs are in ignored `TestResults/review-1.7-*.log`, with benchmark output in
`TestResults/review-1.7-performance.md`. The final packages are local under
`TestResults/review-1.7-packages-final/`; they have not been released. Repeat
`./tests/repository-check.ps1 -Full -Desktop` on an idle, unrestricted Windows
desktop before approving a release.

## Earlier review — 2026-12-20

This records a repository-wide build/test pass over the modified working tree,
plus targeted review and fixes. It is not a proof that every source path or
integration is bug-free. Existing local changes were retained.

| Check | Result |
|---|---|
| Release solution build | Passed with 0 warnings; `Laniakea` and `Laniakea.Bridge` now build with warnings as errors |
| Main suite after the second review round | 1,376 discovered: 1,365 passed, 11 desktop facts skipped, 0 failed, in four consecutive runs |
| Explicit desktop qualification (`run-windows-e2e.ps1 -Desktop`) | 12 of 12 passed after the first review round. After the second round, 11 passed and the focus-return test failed twice because a full-screen game on the desktop took the foreground; not rerun on an idle desktop |
| .NET Framework 4.8 Bridge suite | 10 passed, 0 failed |
| Package/template smoke | Passed, including framework-dependent, self-contained, single-file and Native AOT execution (Native AOT needs `vswhere.exe` on `PATH`) |
| Packaged two-process Bridge | Handshake and settings round trip passed |
| Documentation examples | Compiled successfully |
| Generated API reference | Stable; 106 UI types and 5 Bridge types, zero documentation gaps |
| Documentation site | Production build on Node 22.24.0 and showcase contract test passed |
| Quick headless/Bridge benchmarks | Completed successfully; no before/after performance comparison was performed |
| Release version / whitespace | Passed |
| npm dependency audit after patched parser override | 0 vulnerabilities (previously 30 moderate dependency entries) |

The suite grew by 26 test cases during this pass and the follow-up review. Randomized round-trip and
undo/redo tests use fixed seeds so failures can be reproduced. Fixes cover
keybind preservation in config imports, list membership/nested change tracking,
generated Bridge aliases, slider precision/limits/overflow, and desktop test
message processing. See the unreleased changelog for details.

A follow-up review found that sliders with an uneven step grid (for example
0–10 in steps of 4) still stopped below the maximum at the right edge. The
integer and float paths now accept the exact endpoint. This correction was
rebuilt and checked with 35 targeted contract/control tests and the full suite.

A later desktop rerun caught an intermittent clipboard round-trip failure. The
clipboard test now distinguishes a write failure from a temporarily empty read
and waits for the Unicode text before asserting. The desktop suite then passed
four consecutive runs. The product clipboard API was not changed.

Documentation consistency review aligned the stable install commands and the
BepInEx example with the published 1.5.1 packages, updated the current button
label in the README and FAQ, and removed a README claim about installation
sections that are no longer present.

## Review fixes

Two reviews of the 1.6.0 working tree were addressed after the first pass:
settings and config files with a non-integer `version` or a section of the
wrong JSON type are no longer read as version 1 or as empty and overwritten;
building an app writes no probe file; rows of a nested settings object set to
`null` are skipped; `Snapshot()` during startup no longer copies on the
caller's thread; queued work (the bridge handshake) runs while the GPU device
is rebuilt; a taken bridge name is retried; slider snapping rounds midpoints
away from zero; the game-side JSON writer honours `[JsonIgnore(Condition)]`;
`release.ps1` releases an already-set untagged version and dates the
CHANGELOG heading, which a test now checks. New tests cover the file shapes,
nested `null`, `JsonIgnore` conditions and queued work during recovery. The
quick benchmarks and the npm audit were not repeated for these fixes.

A second review round added: `Snapshot()` never waits on a `Set` before the
start (a first copy is taken at Create; without any copy it waits at most 2 s
and then throws); one published panel list per app; a range slider keeps the
handle the first key picked; a required member with `[JsonPropertyName]` reads
under either name, in classes and structs, and is still refused when both are
missing; the bridge retries a pipe name refused as access denied;
`MenuShell.Open` matches tabs like `ShowPage`; the release workflow runs the
version check, which now rejects a release candidate of a published version.
Two racy tests were fixed: the silent-menu test no longer flushes into a broken
pipe on dispose, and the sound-thread test waits for the Collect that follows
its last job. An allocation test (`AudioMixerTests`) failed once under full
parallel load and passed in every later run.

## Patched documentation dependency

The npm entries trace to `css-what@6.2.2`, reached through Docusaurus, SVGO,
Cheerio and the local-search build tooling. They represent three underlying
advisories, with npm also reporting dependent packages:

- [CSS selector escaping](https://github.com/advisories/GHSA-4x64-245j-54h4)
- [Parser stack exhaustion](https://github.com/advisories/GHSA-2xp8-p559-r942)
- [Serializer stack exhaustion](https://github.com/advisories/GHSA-9j36-46c5-8qff)

The upstream fix is in 8.1.0. The documentation project now overrides
`css-what` to that version in `package.json` and its lockfile. Version 8 is
[ESM-only](https://github.com/fb55/css-what/releases/tag/v8.0.0), while installed
consumers require `^6.1.0` and load it with CommonJS `require`. This override
therefore crosses their declared version range. On Node 26 and Node 22.24.0,
the parser, `css-select`, `cheerio-select`, `renderkid` and `svgo` loaded through
those CommonJS paths. Fresh `npm ci` and `npm audit` report zero vulnerabilities;
the Docusaurus production build passed on Node 26 and Node 22.24.0. The project
and CI require Node 22.12 or newer. The override
should be revisited when the consumers support the patched parser directly.
The audit does not establish that the generated static site exposed these issues
at runtime before the update.

## 1.7.0 documentation parser security follow-up

The developer supplied a later npm audit report with six high-severity entries
tracing to [GHSA-wp8c-jm64-5g84](https://github.com/advisories/GHSA-wp8c-jm64-5g84).
The advisory affects `parse5` from 7.0.0 through 8.1.0; 8.1.1 contains the fix.
The documentation project's override and lockfile now select only 8.1.1, and
the previously tested local-search plugin version 0.55.3 is restored (0.44.4
does not declare React 19 support). No other dependency upgrades were made.
The parser override crosses the older Cheerio and tree-adapter version ranges;
revisit it when upstream dependencies support the patched version directly.
CommonJS Cheerio HTML parsing, selection, manipulation and serialization with
the patched parser passed on Node 22.24.0 and 26.12.1. Offline npm lockfile
resolution and a clean-install dry run passed. A lockfile regression test runs
before the documentation build. After installing the patched dependency tree,
the developer supplied `npm ls parse5 --all` (all paths resolved to 8.1.1, with
local search at 0.55.3) and `npm audit` (`found 0 vulnerabilities`). Both prebuild
tests and the Docusaurus production build passed on Node 26.12.1 and 22.24.0
(the CI major version). The npm
`allowScripts` warning reports that the project-specific settings take priority
over the npmrc setting; it did not fail the audit. The advisory affects
the documentation build dependency tree, not the Laniakea .NET runtime packages;
the site is generated as static files.

## Remaining qualification

Live Unity Mono/IL2CPP integrations, other GPU/driver combinations and long
real-game sessions were not exercised, so the IL2CPP limit on list types
built by reflection is documented rather than tested in a game. Quick
benchmarks are measurements on this Windows machine, not a long-duration soak.

Reproduce the checks using [README.md](README.md). Local evidence is in ignored
`TestResults/repository-final.log`, `repository-desktop.log`,
`repository-check.log`, `recheck-full.log`, `recheck-desktop-2.log`,
`repository-performance.md` and `repository-npm-audit.json`. The complete
repository checks were rerun after the slider correction and documentation
edits; the final desktop-test diagnostic change was rebuilt and verified in
four desktop runs, without repeating unrelated package and documentation checks.
