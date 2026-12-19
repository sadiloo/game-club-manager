# Quickstart — developing S51-09 rounding settings (agent / dev)

## Preconditions

- Branch: `cursor/s51-09-rounding-settings`.
- Implement only after coordinator writes `APPROVED: implement specs/011-s51-09-rounding-settings`.
- Read order: `spec.md` § Clarifications → `plan.md` → `data-model.md` → `contracts/operator-rounding-settings.md` → this file.
- Persian: reuse only `invalid_money`, `invalid_rounding`, `forbidden` (Q8 A). Zero invented copy.

## Build & test (Linux / net10)

```bash
export PATH="$HOME/.dotnet:$PATH"
cd /agent/repos/game-club-manager
scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~RoundingSettings|FullyQualifiedName~S51_09"
```

Full gate before handoff:

```bash
scripts/agent/test.sh all   # net10.0 on Linux (matches CI)
```

Migration/DB-backed tests need PostgreSQL (`GAMECLUB_TEST_DATABASE` or `GAMECLUB_DATABASE`) per `src/GameClub.Server/AGENTS.md`.

## net48 note

This slice is Server-only. Do not edit or run kiosk/guard. Linux may compile net48 elsewhere but must not run it here.

## TDD order (implement)

1. Red: domain parse/range/role/no-op/audit unit tests (no HTTP).
2. Red: HTTP auth matrix + strict rejects + audit integration.
3. Red: migration fresh + upgrade-from-008 + Down; payment regression (defaults + non-default flags).
4. Green: entity + migration `011S51RoundingSettings` + `RoundingSettingsService` + thin controller + DI + seed defaults.
5. Confirm allow-list: no Billing, no wwwroot/operator, no `/api/rates`, no `OperatorBillService` payment wiring.

## Rule 2a (red-green-log)

At implement, record each task’s red then green command summaries in a feature `red-green-log.md` (created then — not this plan run).
