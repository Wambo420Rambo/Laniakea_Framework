---
title: Threat model
description: What Laniakea UI protects, against whom, and what it deliberately leaves out, with the code and tests behind each answer.
---

# Threat model

Laniakea UI runs on one Windows machine, as one user, next to a game that user
starts. It opens no network port. This page states what it protects and what it
doesn't, so a reviewer can check each claim against code and tests. The limits
themselves are listed on [Security](../features/security.md).

## Assets

| Asset | Where |
|---|---|
| The user's settings and configs | Files under the app's data folder |
| The game process the menu follows | The process id from the bridge hello, checked against the pipe |
| The menu process itself | Must not crash or hang on input it receives |

## Trust boundaries

```mermaid
flowchart LR
    U["Same Windows user\n(trusted)"] --- M["Menu process"]
    G["Game + plugin\n(same user)"] -- "named pipe\n(line protocol)" --> M
    F["Files: settings, configs,\nthemes, pictures"] --> M
    C["Share codes\n(pasted text)"] --> M
    O["Other users, other machines\n(untrusted)"] -. "refused" .-> M
```

## Threats and answers

| Threat | Answer | Evidence |
|---|---|---|
| Another Windows user or another machine opens the bridge | The pipe's access list admits only the current user; network logons are denied | `BridgeServer.Security.cs`, `BridgeRobustnessTests` |
| A program lies about which process it is | The menu asks Windows for the client's real process id and refuses a mismatch | `BridgeServer.cs`, `BridgeRobustnessTests` |
| Broken or hostile lines on the pipe (huge, deeply nested, invalid UTF-8, wrong order) | Line limit 1 MiB, nesting limit 64, startup order checked, a 10 s handshake timeout; the connection is dropped, the menu keeps running | `LineFramer.cs`, `FuzzTests`, `WireConformanceTests` |
| A game that floods or stops reading | Bounded queues and 10,000-name caps on both sides; dropped lines are logged and the settings sent again | `BridgeRobustnessTests`, `BridgeGameSideTests` |
| Oversized or corrupt files | Size limits per file type; an oversized settings file is moved aside, not overwritten | `FileLimits.cs`, `FileLimitsTests`, `SettingsFileTests` |
| A share code that expands into something huge | 64 KB of text, 1 MB of JSON | `ShareCode.cs`, `FuzzTests` |
| A picture from the network | Only local paths are read | `FileLimits.cs` |
| Different elevation on each side | The game reports why it can't connect and sets `link.Problem` | `BridgeRobustnessTests.A_pipe_that_refuses_access_is_reported_once_with_the_reason` |

## Out of scope

- **A program running as the same user.** It can open the pipe, take the pipe
  name before the menu does, or read the settings files. Every local tool trusts
  its own account in the same way.
- **Anti-cheat and detection.** Laniakea UI makes no attempt to hide from them.
  Use it only in single-player games without anti-cheat.
- **Code in the settings class and plugins.** It runs with the user's rights;
  the menu catches its exceptions but doesn't sandbox it.

## Supply chain

- Dependabot keeps NuGet packages, the docs site's npm packages, the .NET SDK
  within .NET 10 and GitHub Actions current (`.github/dependabot.yml`).
- Workflow actions are pinned to their full commit SHA and updated weekly by
  Dependabot (`.github/workflows/`).
- Release packages are pushed with NuGet Trusted Publishing (no stored API key)
  and get a GitHub build-provenance attestation, which can be checked with
  `gh attestation verify <file> --repo Wambo420Rambo/Laniakea_Framework`.
- Release builds are deterministic (`ContinuousIntegrationBuild`) and ship
  SourceLink PDBs.
