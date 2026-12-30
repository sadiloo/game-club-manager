# Quickstart — developing S51 show-error-code (agent / dev)

## Preconditions

- Branch: `cursor/s51-show-code` (plan base commit on tip after plan commit).
- Implement only after coordinator writes `APPROVED: implement specs/008-s51-show-error-code`.
- Read order: `spec.md` § Clarifications → `plan.md` → `data-model.md` → `contracts/shift-settings-show-error-code.md` → this file.
- Copy locked: ON format `message + " (کد: " + code + ")"`; label `نمایش کد خطا` (no helper).

## Build & test (Linux / net10)

```bash
export PATH="$HOME/.dotnet:$PATH"
cd /agent/repos/game-club-manager
scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~ShowErrorCode|FullyQualifiedName~S51_Show"
```

Full gate before handoff:

```bash
scripts/agent/test.sh all   # net10.0 on Linux (matches CI)
```

## net48 note

Linux may compile net48 kiosk/guard via `scripts/agent/build.sh` but must **not** run/test them here (no mono). This slice does not change kiosk/guard. Windows CI covers net48.

## TDD order (implement)

1. Red: domain default OFF, auth, format helper (C2/C3 example/C7), BT-C2 / BT-C3 / BT-C4 / BT-C7.
2. Green: entity + migration + service + controller DTO + `api()` + `#cafeSettings` checkbox.
3. Confirm `PackageRemoval*` 59/59; no money/middleware edits; free-idle fetch untouched.

## Rule 2a (red-green-log)

At implement, record each task’s red then green command summaries in a feature `red-green-log.md` (created then — not this plan run).
