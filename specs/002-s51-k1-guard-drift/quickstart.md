# Quickstart — developing S51-K1 (agent / dev)

## Preconditions

- Branch: implement only after `APPROVED: implement specs/002-s51-k1-guard-drift`.
- Base: `8c188639` → staging `cursor/s51-k1-guard-drift-staging`.
- Read order: `design-note.md` → `spec.md` § Clarifications → this plan.
- Drift pass: **capture → compare → (if drift) repair → verify**; noop ends after compare (`result=noop`, zero mutating cmdlets).

## Build & test (Linux)

```bash
export PATH="$HOME/.dotnet:$PATH"
cd /agent/repos/game-club-manager
scripts/agent/build.sh src/GameClub.Kiosk.Core/GameClub.Kiosk.Core.csproj
scripts/agent/build.sh src/GameClub.Kiosk.Guard/GameClub.Kiosk.Guard.csproj
scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj --filter "FullyQualifiedName~InternetFirewallDrift"
```

Full gate before handoff:

```bash
scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj
scripts/agent/test.sh all   # once at end
```

Windows integration (`Category=PcInternetFirewall`): **CI only** — report NOT RUN locally.

## Rule 2a (red-green-log)

For each task in `tasks.md`, record in `specs/002-s51-k1-guard-drift/red-green-log.md` (created at implement):

- Task id, test names
- Red: command + failing summary **before** code
- Green: command + pass summary **after** code

## Docs

Same commit as implement: add `docs/specs/S51-k1-pc-internet-guard-drift.md` with numbered rules mirroring R1–R7 and worked example (server IP `203.0.113.10`, port `5225`).

## PR51 reference

```bash
git fetch origin cursor/pr51-r5-staging
git show origin/cursor/pr51-r5-staging:<path>   # read only
```

Do not cherry-pick or merge PR51.
