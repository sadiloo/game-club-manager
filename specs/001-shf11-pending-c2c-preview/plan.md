# Implementation Plan: SHF-11 — Shift-close preview pending card-to-card

**Branch**: `001-shf11-pending-c2c-preview` (Spec Kit) / push target `cursor/shf11-close-preview-staging`  
**Date**: 2026-12-03  
**Spec**: [spec.md](./spec.md) **v1.0.3** (clarifications بن 04:55)

## Summary

Fix shift-close preview so **destination card totals include only Confirmed/Settled card-to-card** (invoice lines and confirmed wallet top-ups), **pending C2C is shown separately** on the UI line «در انتظار تأیید» (per design r12), and **void/stamped-invoice filters** align with daily-report rules—without changing close totals, `expected.*`/`received.*` builders, Billing, or ledger math.

Technical approach: narrow EF filters and wallet union in `DestinationBreakdownAsync`, void exclusion in `ListPendingC2cForPeriodAsync`, and replace the close-preview text block in `refreshClosePreviewSummary` with r12’s three-caption layout (`textContent` only). Eleven API tests plus one jsdom wrapper (+12 Server.Tests).

## Technical Context

**Language/Version**: C# / .NET 10.0.403 (`global.json`); operator panel JavaScript in `app.js`; jsdom self-test (Node 22).

**Primary Dependencies**: ASP.NET Core server, EF Core + Npgsql, existing Scripts `jsdom` (no package.json edits).

**Storage**: PostgreSQL test DB on **localhost:55432**, user `gameclub` / password `gameclub`; connection via `GAMECLUB_TEST_DATABASE` including `Database=gameclub_test_<unique>`.

**Testing**: xUnit (`GameClub.Server.Tests`), `scripts/agent/test.sh`; jsdom via `NodeScriptRunner` pattern (`Shf11ClosePreviewJsTests.cs`).

**Target Platform**: Linux agent compiles net10.0 and jsdom; net48 kiosk compile-only; Windows-only tests CI-only.

**Constraints**: Allowed paths only after implement token; TDD (red-green per task); DDD (logic in `OperatorShiftCloseService`, not controllers); no PR tooling; test DB never port 5432.

**Scale/Scope**: Three functions in two source files, three new test files, +12 Server.Tests.

## Constitution Check

*GATE: Pass (D10 pre-resolved).*

| Check | Result |
|-------|--------|
| `.specify/memory/constitution.md` | Unfilled template on main — **not a rule source** |
| Binding process rules | KERNEL-SK brief Part B, `AGENTS.md`, `src/GameClub.Server/AGENTS.md`, `.cursor/rules/{specs,dotnet-tests}.mdc` |
| Record | **No ratified constitution on main; AGENTS.md and KERNEL-SK used** |

No constitution violations requiring Complexity Tracking.

## Baseline Verification (P3 — agent VM)

Measured on repo **after gate-1 spec commit** `e4f8ddc` (parent **8c188639a340530af7aeb06aa47bce0a35dc2eed**; spec-only delta, no product code change).

| Suite | Configuration | Passed | Failed | Total | Notes |
|-------|---------------|--------|--------|-------|-------|
| `GameClub.Server.Tests` | Release, net10.0 | 692 | 0 | 692 | Log: `/tmp/agent-test-VCvf.log` |
| `GameClub.Server.Tests` | Debug, net10.0 | 692 | 0 | 692 | Log: `/tmp/agent-test-KReu.log` |
| `PackageRemoval*` (filter) | Release, net10.0 | 59 | 0 | 59 | Log: `/tmp/agent-test-wah5.log` |
| `GameClub.Billing.Tests` | Release, net10.0 | 222 | 0 | 222 | Log: `/tmp/agent-test-k5xO.log` |
| `GameClub.Kiosk.Core.Tests` | Release, net10.0 | 228 | 0 | 228 | Log: `/tmp/agent-test-Q8OG.log` |

**VM setup (completed for P3/P4)**:

- .NET SDK **10.0.403** via `.cursor/install.sh` → `~/.dotnet`, symlink `/usr/local/bin/dotnet`
- PostgreSQL **16** on **localhost:55432**, role `gameclub` / `gameclub`
- **pwsh 7.7.0** (Microsoft packages) for `RestoreOldDumpOntoNewerSchemaTests`
- `GAMECLUB_TEST_DATABASE` always includes `Database=`; unique `gameclub_test_shf11_*` per run

If **main moves** before handoff, re-run this table on the coordinator’s new base SHA and update expected totals as **base + 12** (do not hard-code 704).

### Post-implementation test expectation

| Suite | Expected |
|-------|----------|
| `GameClub.Server.Tests` Release | **base + 12** (current base 692 → **704**) |
| `GameClub.Server.Tests` Debug | **same as Release** |
| `PackageRemoval*` | **59/59** (unchanged) |
| `GameClub.Billing.Tests` | **222** (unchanged) |
| `GameClub.Kiosk.Core.Tests` | **228** (unchanged) |

New tests: **N = 12** (11 C# + 1 jsdom wrapper). Jsdom: **J1**, **J3**, J2, J4, J5, J7 — no wallet-pending case. `pendingWalletTopUps` list code unchanged (out of scope).

## Project Structure

### Documentation (this feature)

```text
specs/001-shf11-pending-c2c-preview/
├── spec.md      # approved (gate 1)
├── plan.md      # this file (gate 2)
└── tasks.md     # P5 — after plan approval (not written yet)
```

### Source (after implement token only)

```text
src/GameClub.Server/Operator/OperatorShiftCloseService.cs
  └── DestinationBreakdownAsync, ListPendingC2cForPeriodAsync
src/GameClub.Server/wwwroot/operator/app.js
  └── refreshClosePreviewSummary
tests/GameClub.Server.Tests/
  ├── ShiftClosePreviewPendingC2cTests.cs
  ├── Shf11ClosePreviewJsTests.cs
  └── Scripts/shf11-close-preview-selftest.mjs
```

**Structure decision**: Single-server change with co-located acceptance tests; no new projects or migrations.

## Design & Approach

### Server — `DestinationBreakdownAsync`

1. **Status filter (D2)**: Include payment lines where `Method == CardToCard` and `ConfirmationStatus` is **Confirmed** or **Settled** (match `ShiftIncomeMath.IsReceivedPaymentLine`; do not edit that file).
2. **Void filter (D7-b)**: Exclude invoices with `Status == "void"`.
3. **Wallet top-ups (D7-a)**: Union confirmed C2C wallet ledger/top-up rows into per-card totals (read path only; no ledger writes).
4. **Shifts-off (D7-c)**: Add `CloseRecordId == null` alongside existing period filters (mirror pending list / `BuildExpectedAsync`).
5. **D4**: Omit cards with no confirmed/settled C2C amount from `destinationCards`.

### Server — `ListPendingC2cForPeriodAsync`

- Add void-invoice exclusion only (D7-b); shape unchanged.

**Explicit non-touch**: `BuildExpectedAsync`, `BuildReceivedAsync`, `CloseAsync`, **`ListPendingWalletForPeriodAsync` and all wallet-pending server list/query code** (Clarifications Q7 A). UI ignores `pendingWalletTopUps` (Q2 A).

**Preflight (Q4 C)**: On base, for fixture E (and void case if probed), verify `expected.cardToCardPending` equals the sum of `pendingCardToCard` amounts; mismatch → **STOP**.

### Client — `refreshClosePreviewSummary`

Align with **10-shift-close.js r12** (D5):

1. Muted «مورد انتظار» caption — **r12 `previewLine` format** exactly (`textContent`). Fixture E golden (jsdom **J2**): `مورد انتظار: نقد 50,000 | کارت‌خوان 0 | کارت‌به‌کارت تأییدشده 40,000 | مقصد: card-1: 40,000` (r12 :649–652).
2. Muted «در انتظار تأیید» caption — **invoice C2C pending only** (`expected.cardToCardPending`), formatted with **r12 `latNum`** (Latin digits, **U+002C** comma, no unit). Exact caption text only — **no** per-item lines, **no** `|`, **no** wallet strings (صادق 04:38). **«در انتظار تأیید: 20,000»** (fixture E, jsdom **J1**); **«در انتظار تأیید: 0»** when none (jsdom **J3**). Do not use `toLocaleString("fa-IR")` or Persian separators on this caption.
3. Unit note caption — r12 `UNIT_NOTE` string.

Remove user-facing «معلق» / «C2C معلق». Clear pending/unit elements when summary cleared (J5). No `index.html` change.

### Tests (TDD order in tasks.md)

- Red-first per RULE 2a; evidence in future `red-green-log.md`.
- Fixture E and hand oracles from brief A7; jsdom extracts `app.js` slice between `closeBaseExpectedCash` and `recalcCloseExpectedCash`.
- Mutants **M1–M12** at handoff: M1–M8 per brief UI/API; **M9** omit confirmed wallet from `destinationCards` (test 9); **M10** void filter (test 10); **M11** `CloseRecordId` shifts-off (test 11); **M12** wrong pending formatter → **J1/J3**. (Brief **M10** pending-wallet removed — no unapproved wallet top-ups.)

### AC-13 (handoff)

**AC-13 (informational only)**: trial merge vs `17a6aa0d`; record conflict list; do not resolve PR51 conflicts.

## Implementation Phases (preview for tasks.md)

| Phase | Focus |
|-------|--------|
| 0 | Environment: dotnet, PG 55432, pwsh, `GAMECLUB_TEST_DATABASE` (done P3) |
| 1 | Red: `ShiftClosePreviewPendingC2cTests` (tests 1–8 core + confirm/close) |
| 2 | Green: `DestinationBreakdownAsync` + `ListPendingC2cForPeriodAsync` |
| 3 | Red/Green: D7-a/b/c tests (9–11) |
| 4 | Red **T020** (mjs); Green **T021** wrapper, **T022** app.js, **T023** pass (AC-8) |
| 5 | Full verification, mutant table, AC-13, handoff patch (no push until GO) |

## Complexity Tracking

*(empty — no constitution violations)*

## Open Questions

None.