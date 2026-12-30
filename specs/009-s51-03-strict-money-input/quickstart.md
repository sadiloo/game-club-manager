# Quickstart — developing S51-03 strict money input (agent / dev)

## Preconditions

- Branch: `cursor/s51-03-strict-money` (plan after tip that records clarifications).
- Implement only after coordinator writes `APPROVED: implement specs/009-s51-03-strict-money-input`.
- Read order: `spec.md` § Clarifications → `plan.md` → `data-model.md` → `contracts/strict-money-input.md` → this file.
- Copy locked: Q1 `invalid_money` «مبلغ را درست وارد کنید.»; Q2 B birthday trio; no invented Persian.

## Build & test (Linux / net10)

```bash
export PATH="$HOME/.dotnet:$PATH"
cd /agent/repos/game-club-manager
scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~StrictMoney|FullyQualifiedName~S51_03|FullyQualifiedName~BirthdaySettings"
```

Full gate before handoff:

```bash
scripts/agent/test.sh all   # net10.0 on Linux (matches CI)
```

Confirm `PackageRemoval*` remains 59/59 and untouched.

## net48 note

Linux may compile net48 kiosk/guard via `scripts/agent/build.sh` but must **not** run/test them here (no mono). This slice is server validation only. Windows CI covers net48.

## TDD order (implement)

1. **Red:** domain strict parser tests (string/decimal/>15 digits/MaxToman/negative opening parse); birthday C4 unit tests; one HTTP shape test proving binder is not the reject path.
2. **Green:** parser beside `OperatorMoneyValidation`; service call sites; controllers pass `JsonElement`; rate path stops accepting strings for C1/C2.
3. Expand HTTP matrix per `plan.md` routes; keep calculation characterization greens (C3).
4. Record red→green in `red-green-log.md` (created at implement — not this plan run).

## Rule reminders

- Controllers do not own money rejection.
- Default `long` binding must not be the C1/C2 reject mechanism (C6).
- No UI / kiosk / CI / settlement behaviour edits.
