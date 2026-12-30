# Implementation Plan: Forbid machine-key console stop (Issue #23)

**Branch**: `cursor/forbid-machine-key-console-stop` | **Date**: 2026-12-23 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/055-forbid-machine-key-console-stop/spec.md` (locked Final Product Decision + **Q1–Q6**; **0 open clarify questions**). Issue **#23** Lane B.

**Stage 1**: `plan` + `tasks` + `analyze` only. **STOP before implement.** **NO PR**. **NO product / test / migration code this push.**

**Base**: `main` `b9936997f807d2758b4b6577957e952829f4564f`.

## Summary

On base `b9936997`, `SessionsController.Stop` delegates to `SessionService.StopFromMachineKeyAsync`, which sets ambient `"machine-key"` and calls shared `StopAsync`. For a Console, `StopAsync` takes the non-PC branch, writes a non-cancellable `console_stop` pending bill, and audits `session.stop`. Issue #23: that bill cannot be cancelled back to playing. Owner ruling forbids the machine-key console stop.

Stage 3 (after explicit implement approval) will:

1. In `StopFromMachineKeyAsync` only: load the session; `404 not_found` if missing; if `StationKind.Console`, throw `ApiException(403, "machine_console_stop_forbidden", …)` **before** ambient `"machine-key"` and **before** `StopAsync`.
2. Leave shared `StopAsync`, `OperatorBillService.cs`, `KioskControllers.cs`, PC stop, `bill/open`, kiosk closes, `openapi.json`, and `wwwroot/**` untouched.
3. Add behavioural HTTP+EF tests (TDD RED→GREEN) and migrate/invert the inventoried existing tests.
4. Kill the mutant catalog below with behavioural tests only.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — Server net10.0 |
| Primary types | `SessionService.StopFromMachineKeyAsync`, thin `SessionsController.Stop` |
| Storage | Existing `sessions` / `pending_bills` / `audit_log` — **no migration** |
| Testing | xUnit via `scripts/agent/test.sh`; `GameClubWebApplicationFactory`; `CreateClientWithKey()`; `CreateOperatorClientAsync()` |
| Target | Linux ubuntu net10 CI proves Server tests |
| Constraints | Stage 1 = specs only; Stage 3 allow-list only; Lane B fence vs #9; TDD; DDD; zero regex proofs; zero Persian |
| Scale | One guard in one method; 1 new test file; listed existing test files |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Product | Console machine-key stop forbidden; operator panel only | Guard Console on `StopFromMachineKeyAsync` |
| **Q1** | 403 `machine_console_stop_forbidden`; `{error, code, message}` | Throw `ApiException(403, …)`; middleware already writes the envelope |
| **Q2** | Paused consoles also forbidden | Guard on kind, not on `Open` only |
| **Q3** | No audit row | Throw before `StopAsync` / `AppendAsync` |
| **Q4** | force-logout untouched | Do **not** guard shared `StopAsync`; do **not** edit `KioskControllers.cs` |
| **Q5** | Mixed key+cookie still 403 | Guard keys on route/entry, not on missing cookie |
| **Q6** | 404, then 403, then 409 | Pre-check missing id and Console before `StopAsync` state 409s |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Stage 1 = `specs/055-*/**` only | PASS |
| Planned Stage 3 fence respects Lane B vs #9 | PASS |
| TDD RED→GREEN | PASS — tasks require RED first |
| DDD: guard in service, thin controller | PASS |
| Zero regex/source-text proofs; zero invented Persian | PASS |
| Zero migrations | PASS |
| Stage 1 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/055-forbid-machine-key-console-stop/
├── spec.md
├── clarify-questions.md
├── plan.md
├── tasks.md
└── analyze.md
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/Services/DomainServices.cs
└── SessionService.StopFromMachineKeyAsync — 404 then Console 403, else existing BeginScope + StopAsync

src/GameClub.Server/Controllers/ApiControllers.cs
└── SessionsController.Stop — preferably UNTOUCHED (already a 1-line delegate)

tests/GameClub.Server.Tests/
├── ForbidMachineKeyConsoleStopTests.cs          # NEW behavioural HTTP+EF
├── AuditActorSweepMachineStopTests.cs           # invert console actor test
├── AcceptanceScenarioTests.cs                   # migrate console setup → bill/open
├── WalletLoyaltyFixRound4Tests.cs               # migrate
├── ServerRestartBillingParityTests.cs           # migrate console stop only
├── S51_14_DiscountCapTests.cs                   # migrate
├── ShiftClosePreviewPendingC2cTests.cs          # migrate console setup
├── Pr5ReviewRound1BlockingTests.cs              # invert b5; keep confirm via bill/open
├── Pr5ReviewRound2Tests.cs                      # invert n1 console; keep zero-confirm via bill/open
├── Pr4Review1IntegrationTests.cs                # invert concurrent console stop
├── Pr4Review2IntegrationTests.cs                # invert concurrent console stop + player-count
└── ReviewProbes.cs                              # console stop/cleanup → bill/open or expect 403
```

### Stage 3 file fence

| Allow | Forbidden |
| --- | --- |
| Paths in the allow-list above | `src/GameClub.Server/openapi.json` |
| `specs/055-forbid-machine-key-console-stop/**` | `src/GameClub.Server/wwwroot/**` |
| | Operator auth / logout |
| | `src/GameClub.Server/Operator/OperatorBillService.cs` |
| | `src/GameClub.Server/Controllers/KioskControllers.cs` |
| | Any EF migration / snapshot / designer |
| | Shared `StopAsync` body |
| | `PackageRemoval*` |
| | `.github/**`, `.cursor/**`, `scripts/**` |

**Zero overlap with Lane A Issue #9.**

---

## Detailed design (verified against `b9936997`)

### 1. Guard placement (DDD, Q4, Q6)

`SessionsController.Stop` already calls `StopFromMachineKeyAsync`. Prefer **no** controller edit.

`StopFromMachineKeyAsync` today:

```csharp
using var _ = auditActorContext.BeginScope("machine-key");
return await StopAsync(sessionId, ct);
```

Stage 3 shape:

```csharp
public async Task<object> StopFromMachineKeyAsync(Guid sessionId, CancellationToken ct)
{
    var session = await db.Sessions
        .AsNoTracking()
        .Include(s => s.Station)!.ThenInclude(st => st!.Group)
        .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
        ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Session not found.");

    if (session.Station!.Group!.Kind == StationKind.Console)
    {
        throw new ApiException(
            StatusCodes.Status403Forbidden,
            "machine_console_stop_forbidden",
            "Console sessions cannot be stopped with the machine key.");
    }

    using var _ = auditActorContext.BeginScope("machine-key");
    return await StopAsync(sessionId, ct);
}
```

- **404 first**, then Console **403**, then existing `StopAsync` (which still 409s PC state). Matches **Q6**.
- Guard is **kind-only**, so Open, Paused, Closed, BillOpen, AwaitingPayment, ManualSettle Consoles all 403 (**Q2**, **Q6**).
- Throw **before** `BeginScope` and **before** `StopAsync` so no bill and no audit (**Q3**).
- Do **not** take the session write lock in the guard: a refused call must not mutate; `StopAsync` still locks PC stops. A race that bill-opens a console between the read and a hypothetical `StopAsync` cannot happen because Console never reaches `StopAsync`.
- Key on `== StationKind.Console`, **not** `!= Pc` (**FR-015**).
- Do **not** edit `CreateMachineStopPendingBillAsync` (`OperatorBillService.cs` is fenced). Force-logout still reaches that helper through shared `StopAsync`.

`ApiExceptionMiddleware` already serializes `{ error, code, message }`. `/api/sessions` is not operator API, so the English thrown message is returned. No Persian catalog entry.

Unknown-id 404 message stays `"Session not found."` (existing lock helper / FR-008). After Stage 3, unknown id is 404 from the pre-check; `AuditActorSweepMachineStopTests.stop_from_machine_key_clears_ambient_kind_after_not_found` still expects 404 and ambient kind null (guard throws before `BeginScope`).

### 2. Unchanged paths

| Path | Why unchanged |
| --- | --- |
| PC `POST /api/sessions/{id}/stop` | Pre-check sees `Pc`, then existing `StopAsync` |
| Mixed cookie + key on **PC** | Still operator actor pair (#14); Console mixed is 403 (**Q5**) |
| `POST /api/operator/sessions/{id}/bill/open` | Does not call `StopAsync` |
| `force-logout` | `KioskControllers.cs:179` → shared `StopAsync` |
| Kiosk logout / grace / operator-lock | Call `StopAsync`, not `StopFromMachineKeyAsync` |
| `DeadPcMonitor` | PC-only; no `StopAsync` |

### 3. Existing-tests audit (MANDATORY)

Inspected **every** repo test that posts `/api/sessions/{id}/stop` (Server.Tests + Windows kiosk integration). Billing.Tests / Kiosk.Core.Tests / Shell tests do not call that route.

#### 3.1 Setup migrations → `bill/open` (keep money/invoice asserts)

These tests used machine-key console stop only to freeze a console bill, then asserted money. Stage 3 MUST replace the console `/stop` with operator `POST /api/operator/sessions/{id}/bill/open` and keep the original toman asserts. Read money from the `bill/open` body (or `GET .../bill`). Do **not** weaken amounts. Drop only stop-specific `pending` if `bill/open` does not emit it.

| File | Exact test | Current money / invoice oracle (keep) |
| --- | --- | --- |
| `AcceptanceScenarioTests.cs` | `scenario_07_ps5_two_players_14_00_to_17_36_is_450000` | 450,000 / 450,000 then confirm 450,000 |
| `AcceptanceScenarioTests.cs` | `scenario_08_ps5_three_players_14_00_to_15_45_is_280000` | 280,000 / 280,000 then confirm 280,000 |
| `AcceptanceScenarioTests.cs` | `scenario_09_ps5_pause_resume_stop_audited` | 110,000 / 110,000; pause/resume audit |
| `AcceptanceScenarioTests.cs` | `scenario_12_started_minute_rounds_to_5000_on_close` | 3,667 / 5,000 then confirm 5,000 |
| `AcceptanceScenarioTests.cs` | `cn_3_changing_controller_count_mid_session_splits_pricing` | 235,000 / 235,000 then confirm 235,000 |
| `WalletLoyaltyFixRound4Tests.cs` | `round4_live_session_bill_exposes_level_and_birthday_discount_lines` | level 91, birthday 183, unrounded 1,559, timeGross 1,833 |
| `WalletLoyaltyFixRound4Tests.cs` | `round4_live_session_bill_qa_fixture_discount_oracle` | timeGross 100,000, buffet 20,000, level 5,000, birthday 10,000, collectible 105,000 |
| `ServerRestartBillingParityTests.cs` | `short_restart_preserves_console_and_pc_session_charges` | console bill parity fields; **PC** `/stop` stays |
| `S51_14_DiscountCapTests.cs` | `T3_4_cap_enforced_on_member_bill_level_plus_birthday` | timeGross 100,000; level+birthday = 15,000 |
| `ShiftClosePreviewPendingC2cTests.cs` | `shf11_shifts_off_destination_cards_exclude_stamped_close_record` | confirm C2C 110,000; destination-card preview |

**Exact setup-migration list (10 tests):**

1. `AcceptanceScenarioTests.scenario_07_ps5_two_players_14_00_to_17_36_is_450000`
2. `AcceptanceScenarioTests.scenario_08_ps5_three_players_14_00_to_15_45_is_280000`
3. `AcceptanceScenarioTests.scenario_09_ps5_pause_resume_stop_audited`
4. `AcceptanceScenarioTests.scenario_12_started_minute_rounds_to_5000_on_close`
5. `AcceptanceScenarioTests.cn_3_changing_controller_count_mid_session_splits_pricing`
6. `WalletLoyaltyFixRound4Tests.round4_live_session_bill_exposes_level_and_birthday_discount_lines`
7. `WalletLoyaltyFixRound4Tests.round4_live_session_bill_qa_fixture_discount_oracle`
8. `ServerRestartBillingParityTests.short_restart_preserves_console_and_pc_session_charges` (console leg only)
9. `S51_14_DiscountCapTests.T3_4_cap_enforced_on_member_bill_level_plus_birthday`
10. `ShiftClosePreviewPendingC2cTests.shf11_shifts_off_destination_cards_exclude_stamped_close_record`

Helper: `ServerRestartBillingParityTests.FinishAndBillAsync` currently machine-key stops **both** console and PC. Change only the console call.

`Ss14GameTariffIntegrationTests.StopAndCollectibleAsync` posts console `/stop` but is **unused** (no callers). Do not migrate a dead helper unless a caller appears; do not delete unrelated dead code in Stage 3 unless the helper would fail compile/run. It is private and unused, so it will not fail the suite.

#### 3.2 Behaviour tests that **assert** machine-key console stop (invert to 403)

| File | Exact test | Stage 3 change |
| --- | --- | --- |
| `AuditActorSweepMachineStopTests.cs` | `machine_key_console_stop_stamps_session_stop_as_machine_key` | Invert: 403, **no** `session.stop` row (**Q3**). Keep PC actor tests. |
| `Pr5ReviewRound1BlockingTests.cs` | `b5_console_machine_stop_creates_pending_bill_not_zero_line_invoice` | Invert stop to 403 / no invoice / session still Open. If confirm 110,000 stays, open via `bill/open` (`BillOpen`, not `AwaitingPayment`) without changing 110,000. |
| `Pr5ReviewRound2Tests.cs` | `n1_console_machine_stop_at_start_zero_confirm_frees_station` | Invert machine-key stop to 403. Keep zero-confirm free-station via `bill/open` at start (collectible 0) without weakening that oracle. |
| `Pr4Review1IntegrationTests.cs` | `concurrent_stop_same_session_one_ok_rest_409` | Console: all 403; **0** pending bills; 0 invoices. |
| `Pr4Review2IntegrationTests.cs` | `concurrent_player_count_change_and_stop_yield_one_invoice_and_rest_409` | Console `/stop` is 403; player-count may still 204; no machine-key pending bill. Do not require a stop 200. |

#### 3.3 Probe tests that call console machine-key stop

`ReviewProbes.cs` facts log rather than assert money. They still run. Stage 3 MUST update console `/stop` so probes do not depend on a successful machine-key console close:

- `P02_concurrent_start_same_station` — cleanup stops → `bill/open` (or operator close) so leftover PS5 sessions actually close
- `P03_concurrent_stop_same_session` — expect 403s
- `P04_concurrent_stops_different_sessions` — expect 403s; cleanup via `bill/open` if a closed session is required
- `P05_future_checkpoint_and_backdated_start` — PC stop stays; PS5 stop after backdated start (if start succeeded) → 403
- `P08_scenarios_independent` — PS5 stops → 403; money comments are logs, not invoice asserts

PC probes `P01`, `P05` PC stop, `P10` stay.

#### 3.4 Inspected `/stop` callers that are **PC-only** (no migration)

`AcceptanceScenarioTests` PC scenarios 02–06, 10, 14, 15; `AuditActorSweepMachineStopTests` PC/mixed/force-logout; `CardToCardDestinationValidationTests.OpenPcBillAsync`; `Ds13CheckpointRaceIntegrationTests` (PC register); `KioskAcceptanceTests`; `KioskFixR1AcceptanceTests`; `KioskFixR2AcceptanceTests`; `KioskOpCompletenessTests`; `OperatorPanelE2eTests` (all listed stops are PC); `PcInternetBillOracleTests.BillAfterStopAsync`; `PcInternetBrief103CompletionTests`; `PcInternetMergeBarServerTests`; `PoClarificationIntegrationTests.stop_response_and_db_store_unrounded_and_collectible_amounts` (PC-INV; PS5-LIVE only reads live-amount); `Pr4Review1IntegrationTests.rates_locked_at_session_start_survive_mid_session_rate_change`; `Pr5ReviewRound2Tests` PC n1/b3a; `S3OperatorPanelAcceptanceTests` s3_scenario_10/11; `S51_11_SettlementRoundingWiringTests.e19_…`; `ScopeGapIntegrationTests`; `ShiftClosePreviewPendingC2cTests` other shf11 PC stops; `ShiftReportsAcceptanceTests.sr_scenario_05_…`; `WalletLoyaltyFixRound4Tests` has no other `/stop`; Windows `WindowsKioskServerIntegrationTests` three PC stops.

Other Server.Tests files that mention consoles already use `bill/open` (Shift reports, SS14, wallet rounds 1–3/5, S3 panel, etc.) and do **not** machine-key stop consoles.

### 4. Tests (TDD)

New `ForbidMachineKeyConsoleStopTests.cs`, `[Collection("server")]`:

- Machine-key: `factory.CreateClientWithKey()`
- Operator: `factory.CreateOperatorClientAsync()`
- Assert HTTP status, JSON `error`/`code`/`message`, EF session/bill/audit
- No `Skip=`; no sleeps; no source regex
- RED on base: Open console stop currently 200

Worked PS5 1p rate 110,000/hour from README / S3.

### 5. Mutant intents (reachable; kill behaviourally)

Self-enumerated product mutants. Zero source-regex killers.

| ID | Intent | Killer |
| --- | --- | --- |
| **MI-1** | Guard removed; Open console stop still 200 + bill | US1 403 + no bill |
| **MI-2** | Guard moved into shared `StopAsync` | US6 console `force-logout` still succeeds |
| **MI-3** | Guard after bill creation / after `StopAsync` | US3 no pending bill, status Open |
| **MI-4** | Guard after audit write | US3 no `session.stop` / no audit row |
| **MI-5** | Guard only when `Status == Open` (Paused still stops) | US2 Paused 403 |
| **MI-6** | Wrong status 409 instead of 403 | US1 status 403 |
| **MI-7** | Wrong status 400 | US1 status 403 |
| **MI-8** | Wrong code `forbidden` | US1 `code == machine_console_stop_forbidden` |
| **MI-9** | Wrong code `not_pc` | US1 code |
| **MI-10** | Envelope missing `error` or `message` | US1 `{error, code, message}` |
| **MI-11** | PC stop also 403 | US4 PC 200 + 80,000 |
| **MI-12** | PC `internet.auto_on` / `session.stop` actor lost | US4 #14 PC actor asserts |
| **MI-13** | Mixed key+cookie console allowed as operator | US7 403 |
| **MI-14** | Unknown id returns 403 instead of 404 | US8 404 |
| **MI-15** | Console `BillOpen` returns 409 `awaiting_payment` before guard | US8 403 |
| **MI-16** | Console `Closed` returns 409 `closed` before guard | US8 403 |
| **MI-17** | Console `AwaitingPayment` (force-logout leftover) returns 409 before guard | US8 403 |
| **MI-18** | `bill/open` broken / requires machine key | US3/US5 operator `bill/open` 200 |
| **MI-19** | `bill/cancel` no longer restores play | US3 cancel → `Open` |
| **MI-20** | Kiosk PC logout broken | existing kiosk logout tests |
| **MI-21** | Guard keyed on `!= Pc` (would 403 TimedTable) | FR-015: buffet-only / TimedTable machine-key stop stays on today’s path if a session exists; **not** equivalent on live enum |
| **MI-22** | Refusal writes `session.stop_refused` audit | US3 audit count unchanged |
| **MI-23** | Refusal sets `EndedAtUtc` or closes open segment | US3 segment `EndUtc` still null |
| **MI-24** | Controller grows kind logic; service unguarded | US1 still 403 **and** direct `StopFromMachineKeyAsync` 403 (DDD) |
| **MI-25** | Ambient `"machine-key"` left set after console 403 | follow-up PC audit in same scope stays correct; 053 not-found ambient test |
| **MI-26** | Migrated scenario_07 collectible changed | 450,000 oracle |
| **MI-27** | `openapi.json` edited | fence: file absent from diff (review, not a regex killer of behaviour) |

MI-21 is **not** equivalent on live `main` because `StationKind.TimedTable` exists. Behavioural killer: if a TimedTable session can be started, machine-key stop must **not** start returning `machine_console_stop_forbidden`. If start is impossible in fixture, record that and keep the guard on `== Console`.

MI-27 is a fence check, not a behavioural mutant of the guard.

Zero survivors on app/product code for MI-1..MI-26. Zero source-regex killers.

---

## Complexity tracking

| Item | Why needed |
| --- | --- |
| Pre-check in `StopFromMachineKeyAsync` | Q4: shared `StopAsync` must keep force-logout; Q6: 404 then 403 before 409 |
| `== Console` not `!= Pc` | Product lock is console; live enum has TimedTable |
| Test setup migration | AC-10: existing money tests used the now-forbidden path |

No new projects. No OpenAPI. No UI. No migration.

---

## Implementation phases (Stage 3 — after GO)

| Phase | Goal | Verify |
| --- | --- | --- |
| A | RED behavioural tests on base | Targeted filter fails: console stop still 200 |
| B | GREEN guard in `StopFromMachineKeyAsync` only | Same filter green; fenced files untouched |
| C | Migrate 10 setup tests; invert behaviour tests; update probes | Full Server.Tests green; money asserts unchanged |
| D | Kill MI-1..MI-26 behaviourally | Each mutant RED then restored |
| E | Full `scripts/agent/test.sh all` once; CRLF=0 | Green |

---

## Out of scope (plan)

- Editing `OperatorBillService.cs`, `KioskControllers.cs`, `openapi.json`, wwwroot, operator auth/logout
- Guarding shared `StopAsync`
- Migrations
- TimedTable product policy beyond leaving it unchanged
- Implementing without `APPROVED: implement specs/055-forbid-machine-key-console-stop`
- Opening a PR in Stage 1
