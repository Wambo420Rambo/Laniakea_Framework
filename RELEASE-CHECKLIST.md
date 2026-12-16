# Owner release checklist

A tag run verifies the exact generated NuGet packages and separately runs a Windows
smoke test against an extracted self-contained starter ZIP. The latter uses a
synthetic game host; it does not load Unity or the BepInEx plugin. A manual workflow
run produces test artifacts only. Configure the GitHub `nuget` environment with an
owner or delegate as a required reviewer; YAML alone does not enforce that approval.

Before approving a stable publish, record the candidate tag/commit, the player
ZIP hashes, Windows edition/build, game and BepInEx versions, and the result for
one representative Unity Mono title and one Unity IL2CPP title:

- On clean supported Win11 x64 without a separately installed .NET 10 runtime,
  install the correct working BepInEx loader, extract the candidate mod ZIP,
  start the game, and confirm the real loader loads the plugin and the companion
  starts and connects without copying any DLL separately.
- Open the overlay, change a setting, confirm it reaches the game, then close
  and restart the overlay or game. Verify recovery plus cursor/focus restoration.
- Upgrade from the previous release, preserve player settings, and follow the
  old loose-plugin migration when applicable. Confirm a missing companion gives
  the player a useful message in the actual mod, not just the synthetic host.

Do not approve stable publication while these checks are failing or unrecorded.
Verify all three exact NuGet versions and the GitHub framework ZIP afterwards.
That GitHub ZIP is a local package feed, not the player archive used in this checklist.
