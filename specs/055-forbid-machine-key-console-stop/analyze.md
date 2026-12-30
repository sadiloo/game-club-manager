# /speckit.analyze — Forbid machine-key console stop (`specs/055-forbid-machine-key-console-stop`)

**Date:** 2026-12-23  
**Inputs:** `spec.md`, `clarify-questions.md`, `plan.md`, `tasks.md`  
**Clarify lock:** **0 open**; Final Product Decision `t2172s7955` + **Q1–Q6** (2026-12-23 05:47 Tehran, `ask-52jntg` via بن / صادق)  
**Base:** `b9936997f807d2758b4b6577957e952829f4564f`  
**Verdict:** **PASS** — Stage 1 complete (`specify` + `clarify` + `plan` + `tasks` + `analyze`); **STOP before implement**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks match Issue **#23**, Stage 0 AC-1..AC-12, and locked Q1–Q6. Machine-key `POST /api/sessions/{id}/stop` on a Console (Open or Paused, and any later state) returns **403** `machine_console_stop_forbidden` with `{error, code, message}`. Check order is 404, then 403, then existing 409s. Refusal writes no bill and no audit. PC stop, operator `bill/open`, and console `force-logout` stay. Guard lives in `StopFromMachineKeyAsync`; shared `StopAsync` stays unguarded.

Stage 1 fence is **`specs/055-forbid-machine-key-console-stop/**` only**. Planned Stage 3 allow-list has **zero** overlap with Lane A #9: `openapi.json`, `wwwroot/**`, operator auth/logout, `OperatorBillService.cs`, `KioskControllers.cs`, migrations. TDD RED→GREEN, DDD thin controller, and behavioural MI-1..MI-26 killers are present. Existing-test audit lists **10** setup migrations to `bill/open` with original money oracles. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Stage 0 said `StationKind` has only Pc and Console; live enum also has `TimedTable` | **Accepted** — product lock is console; guard `== Console`; TimedTable unchanged (FR-015, MI-21) |
| A2 | LOW | Q1 locked envelope, not English `message` text | **Accepted** — `/api/sessions` returns thrown English; FR-014 pins a non-Persian default; tests assert status+code |
| A3 | LOW | `bill/open` yields `BillOpen` / `console_bill`, not `AwaitingPayment` / `console_stop` | **Accepted** — setup migrations keep money asserts; status may follow `bill/open` |
| A4 | LOW | `ReviewProbes` log console stops without money asserts | **Accepted** — T2.16 updates probes so they do not require forbidden 200 |
| A5 | LOW | `StopAndCollectibleAsync` is unused | **Accepted** — not a live setup test; leave unless a caller appears |
| A6 | LOW | `session_busy` can still fire before row load | **Accepted** — lock helper unchanged; Q6 orders 404 vs 403 vs 409 state |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 Open console 403 envelope | FR-001 US1 SC-001 | Q1 design | T1.1 |
| AC-2 zero side effects; bill/open still works | FR-003 FR-005 US3 SC-002 | Q3 | T1.2 T1.3 |
| AC-3 Paused console 403 | FR-002 US2 | Q2 | T1.4 |
| AC-4 PC stop unchanged | FR-004 US4 SC-003 | PC path | T1.5 |
| AC-5 operator bill/open unchanged | FR-005 US5 | bill/open | T1.3 T1.6 |
| AC-6 force-logout unchanged | FR-006 US6 SC-004 | Q4; StopAsync unguarded | T1.7 |
| AC-7 mixed key+cookie 403 | FR-007 US7 SC-005 | Q5 | T1.8 |
| AC-8 404 then 403 before 409 | FR-008 US8 SC-005 | Q6 | T1.9–T1.12 |
| AC-9 kiosk / sweep unchanged | FR-009 | unchanged callers | T1.5 MI-20 |
| AC-10 setup → bill/open; no weaken | FR-010 US9 SC-006 | §3.1 exact 10 | T2.6–T2.15 |
| AC-11 guard in service; TDD RED | FR-011 SC-007 | §1 | T1.* then P3.1 |
| AC-12 behavioural mutants | FR-012 | MI-1..MI-26 | Phase 4 |
| Lane B fence vs #9 | FR-013 | allow/forbid table | T004 T3.2 |
| Zero Persian | FR-014 | English message | T1.1 |
| Zero migrations | FR-013 | no schema | T3.3 |

## Mutant coverage matrix (MI-1..MI-26)

| MI | Reachable? | Killer task(s) |
|----|------------|----------------|
| MI-1 | Yes | V1 ← T1.1 |
| MI-2 | Yes | V2 ← T1.7 |
| MI-3 | Yes | V3 ← T1.2 |
| MI-4 | Yes | V4 ← T1.2 |
| MI-5 | Yes | V5 ← T1.4 |
| MI-6 | Yes | V6 ← T1.1 |
| MI-7 | Yes | V7 ← T1.1 |
| MI-8 | Yes | V8 ← T1.1 |
| MI-9 | Yes | V9 ← T1.1 |
| MI-10 | Yes | V10 ← T1.1 |
| MI-11 | Yes | V11 ← T1.5 |
| MI-12 | Yes | V12 ← T1.5 |
| MI-13 | Yes | V13 ← T1.8 |
| MI-14 | Yes | V14 ← T1.9 |
| MI-15 | Yes | V15 ← T1.10 |
| MI-16 | Yes | V16 ← T1.11 |
| MI-17 | Yes | V17 ← T1.12 |
| MI-18 | Yes | V18 ← T1.3 |
| MI-19 | Yes | V19 ← T1.3 |
| MI-20 | Yes | V20 ← existing kiosk logout |
| MI-21 | Yes if TimedTable session can start | V21 ← FR-015 |
| MI-22 | Yes | V22 ← T1.2 |
| MI-23 | Yes | V23 ← T1.2 |
| MI-24 | Yes | V24 ← T1.13 |
| MI-25 | Yes | V25 ← T1.14 |
| MI-26 | Yes | V26 ← T2.6 |

**Zero source-regex killers planned.**

## Ground-truth symbol verification (`b9936997`)

| Symbol / claim | Verified |
|----------------|----------|
| `SessionsController.Stop` → `StopFromMachineKeyAsync` (`ApiControllers.cs:118–123`) | Yes |
| `StopFromMachineKeyAsync` `BeginScope("machine-key")` then `StopAsync` (`DomainServices.cs:858–862`) | Yes |
| Console branch `CreateMachineStopPendingBillAsync` (`:887–891`, `OperatorBillService.cs:913`) | Yes |
| Lock helper 404 then 409 closed (`:1191–1200`) | Yes |
| `OpenConsoleBillAsync` requires Console (`OperatorBillService.cs:565–571`) | Yes |
| force-logout → `StopAsync` (`KioskControllers.cs:175–179`) | Yes |
| Envelope `{error, code, message}` (`ApiMiddleware.cs:185–189`) | Yes |
| `/api/sessions` not operator-mapped (`IsOperatorApi` = `/api/operator`) | Yes |
| `openapi.json:143–163` lists only 200 | Yes |
| `StationKind` includes `TimedTable` (`Catalog.cs:3–8`) | Yes |
| Planned Stage 3 paths disjoint from #9 fence files | Yes |

## Existing-test audit confirmation

Setup → `bill/open` (10):

1. `AcceptanceScenarioTests.scenario_07_ps5_two_players_14_00_to_17_36_is_450000`
2. `AcceptanceScenarioTests.scenario_08_ps5_three_players_14_00_to_15_45_is_280000`
3. `AcceptanceScenarioTests.scenario_09_ps5_pause_resume_stop_audited`
4. `AcceptanceScenarioTests.scenario_12_started_minute_rounds_to_5000_on_close`
5. `AcceptanceScenarioTests.cn_3_changing_controller_count_mid_session_splits_pricing`
6. `WalletLoyaltyFixRound4Tests.round4_live_session_bill_exposes_level_and_birthday_discount_lines`
7. `WalletLoyaltyFixRound4Tests.round4_live_session_bill_qa_fixture_discount_oracle`
8. `ServerRestartBillingParityTests.short_restart_preserves_console_and_pc_session_charges` (console leg)
9. `S51_14_DiscountCapTests.T3_4_cap_enforced_on_member_bill_level_plus_birthday`
10. `ShiftClosePreviewPendingC2cTests.shf11_shifts_off_destination_cards_exclude_stamped_close_record`

Invert (assert console machine-key stop): `AuditActorSweepMachineStopTests.machine_key_console_stop_stamps_session_stop_as_machine_key`; `Pr5ReviewRound1BlockingTests.b5_console_machine_stop_creates_pending_bill_not_zero_line_invoice`; `Pr5ReviewRound2Tests.n1_console_machine_stop_at_start_zero_confirm_frees_station`; `Pr4Review1IntegrationTests.concurrent_stop_same_session_one_ok_rest_409`; `Pr4Review2IntegrationTests.concurrent_player_count_change_and_stop_yield_one_invoice_and_rest_409`.

## Fence confirmation (Stage 3 planned)

Allow-list does **not** include:

- `openapi.json`
- `wwwroot/**`
- operator auth / logout
- `OperatorBillService.cs`
- `KioskControllers.cs`
- migrations
- `PackageRemoval*`

## Stage 1 file list (this push)

- `specs/055-forbid-machine-key-console-stop/spec.md`
- `specs/055-forbid-machine-key-console-stop/clarify-questions.md`
- `specs/055-forbid-machine-key-console-stop/plan.md`
- `specs/055-forbid-machine-key-console-stop/tasks.md`
- `specs/055-forbid-machine-key-console-stop/analyze.md`

## Spec Kit stage table

| Stage | Status |
| --- | --- |
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open**; Q1–Q6 verbatim; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |
| `/speckit.implement` | **NOT STARTED** — awaits explicit `APPROVED: implement specs/055-forbid-machine-key-console-stop` |

## Stop

**PASS.** Stage 1 complete. **STOP before implement.** Do not write `APPROVED: implement specs/055-forbid-machine-key-console-stop`. No PR.
