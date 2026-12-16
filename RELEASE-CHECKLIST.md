# Owner release checklist

A tag run verifies the exact generated NuGet packages and separately runs a Windows
smoke test against an extracted self-contained starter ZIP. The latter uses a
synthetic game host; it does not load Unity or the BepInEx plugin. A manual workflow
run produces test artifacts only. The tag publish job waits for the docs build
without deploying docs. Configure the GitHub `nuget` environment with an
owner or delegate as a required reviewer; YAML alone does not enforce that approval.

Before approving a stable publish, record the candidate tag/commit, the player
ZIP hashes, Windows edition/build, game and BepInEx versions, and the result for
one representative Unity Mono title and one Unity IL2CPP title:

- On clean supported Win11 x64 without a separately installed .NET 10 runtime,
  install the correct working BepInEx loader using its normal installation
  instructions, extract the candidate mod ZIP, and start the game. Confirm the
  real loader loads the plugin and the companion
  starts and connects without copying any DLL separately.
- Open the overlay, change a setting, confirm it reaches the game, then close
  and restart the overlay or game. Verify recovery plus cursor/focus restoration.
- Upgrade from the previous release, preserve player settings, and follow the
  old loose-plugin migration when applicable. Confirm a missing companion gives
  the player a useful message in the actual mod, not just the synthetic host.

Do not approve stable publication while these checks are failing or unrecorded.
Verify all three exact NuGet versions and the GitHub framework ZIP afterwards.
That GitHub ZIP is a local package feed, not the player archive used in this checklist.

### Candidate acceptance record

Keep one record per tested player archive. Include the candidate commit and ZIP
SHA-256, tester/date, Windows build and whether .NET 10 was already installed,
game/Unity backend and BepInEx versions, and the result for each checklist item
above. Use **not tested** for steps not performed. Two Steam startup/reconnect
checks are useful smoke coverage; on their own they do not prove settings round
trips, focus/cursor recovery, clean-runtime installation, upgrade or
missing-companion behavior. Do not assign coverage to Mono or IL2CPP unless the
backend was recorded. For desktop stability sign-off, record an interactive
session with repeat opens/closes, game-to-overlay focus changes, and a sustained
session; retain the duration and any CPU/memory/focus observations separately
from startup success.

### Artifact verification limits

The framework ZIP has normalized entry names, order and timestamps for
identical staged file bytes on the same runtime. The provided hash identifies
that particular download; it does not prove that rebuilding the NuGet
packages on another runner gives identical bytes. The release build compares
all three primary and two local symbol packages against a separate, clean
worktree of the same commit, using the same runner, toolchain and dependency
cache. It compares archive entries and file contents, not raw archive bytes.
Local and GitHub release staging can differ, so use artifacts from the same
tested run for a retry.

The publish workflow checks the three primary package payloads before and
after publishing. NuGet.org exposes individual debug files via its symbol
server, not the uploaded symbol archive through the package feed. A duplicate
symbol push is **not** a byte-for-byte match check. For a symbol upload retry,
keep and reuse the original tested artifacts; if these are unavailable, review
the release rather than inferring that the existing symbol package matches.
