# Tasks: Forbid machine-key console stop (Issue #23)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/forbid-machine-key-console-stop`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD — **RED tests first** on base `b9936997`, then GREEN allow-list only. Fence: plan.md Stage 3 allow-list. **OFF** `openapi.json`, `wwwroot/**`, operator auth/logout, `OperatorBillService.cs`, `KioskControllers.cs`. **ZERO** migrations. Zero regex/source-text proofs. Zero invented Persian. Do **not** guard shared `StopAsync`.

Locked: Final Product Decision `t2172s7955` + **Q1–Q6** (2026-12-23 05:47 Tehran, `ask-52jntg`).

**Frozen tokens**: HTTP **403**; code `machine_console_stop_forbidden`; envelope `{error, code, message}`. English message default: `"Console sessions cannot be stopped with the machine key."`

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/055-forbid-machine-key-console-stop` before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list; working tree has no out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** and Q1–Q6 locks still hold
- [ ] T003 [P] Confirm base SHA `b9936997f807d2758b4b6577957e952829f4564f` ancestry; `StopFromMachineKeyAsync` still `BeginScope` + `StopAsync`; Console stop still 200 + `console_stop`
- [ ] T004 [P] Confirm fence never includes `openapi.json`, `wwwroot/**`, operator auth/logout, `OperatorBillService.cs`, `KioskControllers.cs`, migrations, shared `StopAsync`, `PackageRemoval*`

**Checkpoint**: Implement unlocked. No code yet.

---

## Phase 1 — RED tests (no product green yet)

**Harness**: `GameClubWebApplicationFactory`, `[Collection("server")]`. Machine-key = `CreateClientWithKey()`. Operator = `CreateOperatorClientAsync()`. Assert HTTP + JSON envelope + EF. Never regex source.

**File**: `tests/GameClub.Server.Tests/ForbidMachineKeyConsoleStopTests.cs` (NEW)

### US1 / US2 / US3 — Refuse console stop

- [ ] T1.1 [US1] Open PS5 14:00–15:00 machine-key stop → **403**, `code`/`error` `machine_console_stop_forbidden`, non-empty `message` (**MI-1**, **MI-6**, **MI-7**, **MI-8**, **MI-9**, **MI-10**) — **RED on base**
- [ ] T1.2 [P] [US3] Same refusal: `Status` still `Open`, `EndedAtUtc` null, open segment `EndUtc` null, **0** pending bills, **0** new audit rows (**MI-3**, **MI-4**, **MI-22**, **MI-23**) — **RED on base**
- [ ] T1.3 [P] [US3] After refusal, operator `bill/open` at 15:00 succeeds and collectible is **110,000**; `bill/cancel` restores `Open` (**MI-18**, **MI-19**)
- [ ] T1.4 [US2] Paused PS5 (start 14:00, pause 14:30, stop 15:20) → **403**; still `Paused`; live amount **55,000** (**MI-5**) — **RED on base**

### US4 / US5 / US6 / US7 / US8 — Unchanged paths and order

- [ ] T1.5 [US4] PC Normal 14:00–15:00 machine-key stop → **200**, collectible **80,000**, `session.stop` + `internet.auto_on` `ActorKind="machine-key"` (**MI-11**, **MI-12**)
- [ ] T1.6 [P] [US5] Operator `bill/open` → `bill/cancel` on a fresh PS5 still works with no machine-key stop
- [ ] T1.7 [P] [US6] Operator `force-logout` on an Open PS5 still **204** and creates the existing stop bill (**MI-2**)
- [ ] T1.8 [P] [US7] Operator cookie + `X-Api-Key` on PS5 `/stop` → **403** (**MI-13**)
- [ ] T1.9 [US8] Unknown GUID → **404** `not_found` (**MI-14**)
- [ ] T1.10 [P] [US8] Console in `BillOpen` (after `bill/open`) machine-key stop → **403**, not 409 (**MI-15**)
- [ ] T1.11 [P] [US8] Console `Closed` machine-key stop → **403**, not 409 `closed` (**MI-16**)
- [ ] T1.12 [P] [US8] Console `AwaitingPayment` after force-logout machine-key stop → **403**, not 409 (**MI-17**)
- [ ] T1.13 [P] Direct `StopFromMachineKeyAsync` on a Console throws `ApiException` 403 (**MI-24**)
- [ ] T1.14 [P] After console 403, a later PC machine-key stop in a new request still stamps `"machine-key"` (**MI-25**)

**Checkpoint**: T1.1 / T1.2 / T1.4 fail for the right reasons on base. No Skip. No product guard yet.

---

## Phase 2 — Invert / migrate existing tests (still RED or updated oracles)

Do **not** weaken money asserts. No `Skip=`. No deleted tests without replacement.

### Invert behaviour tests

- [ ] T2.1 Invert `AuditActorSweepMachineStopTests.machine_key_console_stop_stamps_session_stop_as_machine_key` → 403 and **no** `session.stop` row
- [ ] T2.2 Invert `Pr5ReviewRound1BlockingTests.b5_console_machine_stop_creates_pending_bill_not_zero_line_invoice` → 403 / no invoice; if confirm stays, `bill/open` then confirm **110,000**
- [ ] T2.3 Invert `Pr5ReviewRound2Tests.n1_console_machine_stop_at_start_zero_confirm_frees_station` → machine-key stop 403; keep zero-confirm free-station via `bill/open`
- [ ] T2.4 Invert `Pr4Review1IntegrationTests.concurrent_stop_same_session_one_ok_rest_409` → all 403; 0 pending bills
- [ ] T2.5 Invert `Pr4Review2IntegrationTests.concurrent_player_count_change_and_stop_yield_one_invoice_and_rest_409` → `/stop` 403; no machine-key bill

### Setup → `bill/open` (exact 10)

- [ ] T2.6 Migrate `AcceptanceScenarioTests.scenario_07_ps5_two_players_14_00_to_17_36_is_450000` — keep **450,000**
- [ ] T2.7 [P] Migrate `AcceptanceScenarioTests.scenario_08_ps5_three_players_14_00_to_15_45_is_280000` — keep **280,000**
- [ ] T2.8 [P] Migrate `AcceptanceScenarioTests.scenario_09_ps5_pause_resume_stop_audited` — keep **110,000** + pause/resume audit
- [ ] T2.9 [P] Migrate `AcceptanceScenarioTests.scenario_12_started_minute_rounds_to_5000_on_close` — keep **3,667 / 5,000**
- [ ] T2.10 [P] Migrate `AcceptanceScenarioTests.cn_3_changing_controller_count_mid_session_splits_pricing` — keep **235,000**
- [ ] T2.11 [P] Migrate `WalletLoyaltyFixRound4Tests.round4_live_session_bill_exposes_level_and_birthday_discount_lines` — keep 91 / 183 / 1,559 / 1,833
- [ ] T2.12 [P] Migrate `WalletLoyaltyFixRound4Tests.round4_live_session_bill_qa_fixture_discount_oracle` — keep 100,000 / 20,000 / 5,000 / 10,000 / 105,000
- [ ] T2.13 [P] Migrate console leg of `ServerRestartBillingParityTests.short_restart_preserves_console_and_pc_session_charges` — keep bill parity; PC `/stop` unchanged
- [ ] T2.14 [P] Migrate `S51_14_DiscountCapTests.T3_4_cap_enforced_on_member_bill_level_plus_birthday` — keep 100,000 and 15,000 cap
- [ ] T2.15 [P] Migrate `ShiftClosePreviewPendingC2cTests.shf11_shifts_off_destination_cards_exclude_stamped_close_record` — keep C2C **110,000** confirm

### Probes

- [ ] T2.16 Update `ReviewProbes` `P02`/`P03`/`P04`/`P05` PS5/`P08` console stops so they do not require machine-key console close (403 and/or `bill/open` cleanup)

**Checkpoint**: Existing suite compiles; console setup no longer depends on forbidden 200.

---

## Phase 3 — GREEN product (allow-list only)

- [ ] P3.1 `StopFromMachineKeyAsync`: load session; **404** if missing; **403** `machine_console_stop_forbidden` if `StationKind.Console`; else existing `BeginScope("machine-key")` + `StopAsync` (**Q1**, **Q2**, **Q6**)
- [ ] P3.2 Throw **before** audit / bill / `StopAsync` (**Q3**)
- [ ] P3.3 Do **not** edit shared `StopAsync`, `SessionsController.Stop` (unless a one-line delegate is already wrong), `OperatorBillService.cs`, `KioskControllers.cs`, `openapi.json`, wwwroot, operator auth/logout
- [ ] P3.4 Key the guard on `== StationKind.Console` (**FR-015**, **MI-21**)
- [ ] P3.5 All T1.* green; inverted/migrated tests green; PC #14 tests green
- [ ] P3.6 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` + targeted `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~ForbidMachineKeyConsoleStop|FullyQualifiedName~machine_key_console_stop|FullyQualifiedName~scenario_07_ps5"` green
- [ ] P3.7 Diff fence: only allow-list + specs; fenced paths absent; CRLF=0; trailing LF

**Checkpoint**: SC-001..SC-006 green through HTTP/EF; forbidden paths untouched.

---

## Phase 4 — Mutants (MI-1..MI-26)

Apply one mutant at a time on app/product code; confirm named RED behavioural test; restore; confirm GREEN. Zero regex/source-text killers.

- [ ] V1 **MI-1** Guard removed → RED T1.1
- [ ] V2 **MI-2** Guard in shared `StopAsync` → RED T1.7
- [ ] V3 **MI-3** Guard after bill create → RED T1.2
- [ ] V4 **MI-4** Guard after audit → RED T1.2
- [ ] V5 **MI-5** Open-only guard → RED T1.4
- [ ] V6 **MI-6** 409 instead of 403 → RED T1.1
- [ ] V7 **MI-7** 400 instead of 403 → RED T1.1
- [ ] V8 **MI-8** code `forbidden` → RED T1.1
- [ ] V9 **MI-9** code `not_pc` → RED T1.1
- [ ] V10 **MI-10** envelope missing field → RED T1.1
- [ ] V11 **MI-11** PC also 403 → RED T1.5
- [ ] V12 **MI-12** PC actor lost → RED T1.5
- [ ] V13 **MI-13** mixed cookie allowed → RED T1.8
- [ ] V14 **MI-14** unknown id 403 → RED T1.9
- [ ] V15 **MI-15** BillOpen 409 first → RED T1.10
- [ ] V16 **MI-16** Closed 409 first → RED T1.11
- [ ] V17 **MI-17** AwaitingPayment 409 first → RED T1.12
- [ ] V18 **MI-18** `bill/open` broken → RED T1.3
- [ ] V19 **MI-19** `bill/cancel` broken → RED T1.3
- [ ] V20 **MI-20** kiosk logout broken → RED existing kiosk logout test
- [ ] V21 **MI-21** `!= Pc` guard → RED TimedTable/buffet-only stop if a session can start; else record fixture limit
- [ ] V22 **MI-22** refused audit row → RED T1.2
- [ ] V23 **MI-23** EndedAtUtc / segment end set → RED T1.2
- [ ] V24 **MI-24** controller-only guard → RED T1.13
- [ ] V25 **MI-25** ambient kind leak → RED T1.14
- [ ] V26 **MI-26** scenario_07 money drift → RED T2.6
- [ ] V27 Record kill evidence; full `scripts/agent/test.sh all` (net10.0) once at end

**Checkpoint**: reachable mutants killed behaviourally; zero survivors.

---

## Phase 5 — Polish

- [ ] T3.1 [P] Confirm `SessionsController.Stop` stays thin; guard lives in `StopFromMachineKeyAsync`
- [ ] T3.2 [P] Confirm `OperatorBillService.cs`, `KioskControllers.cs`, `openapi.json`, `wwwroot/**` diffs are empty
- [ ] T3.3 [P] Confirm zero migrations; no OpenAPI/wwwroot/Persian
- [ ] T3.4 [P] Confirm no new `Skip=`; CRLF=0; trailing LF
- [ ] T3.5 Do **not** write `APPROVED: implement` from this Stage 1 push
- [ ] T3.6 Stop before PR until parent GO

---

## Dependencies & execution order

- Phase 0 blocks product work.
- Phase 1 RED before Phase 3 GREEN.
- Phase 2 test migration can land with GREEN so the suite stays coherent.
- Phase 4 mutants only after green.

## Implementation strategy

1. Gate → RED console 403 / zero-side-effect / paused tests.
2. Invert + migrate inventoried tests; GREEN guard in `StopFromMachineKeyAsync`.
3. Kill MI-1..MI-26; full test run; wait for implement/PR GO.
