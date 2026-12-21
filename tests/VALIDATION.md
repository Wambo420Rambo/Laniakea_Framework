# Repository validation — 2026-12-20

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
