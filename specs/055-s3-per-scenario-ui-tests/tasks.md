# Tasks: S3 per-scenario operator-panel browser E2E tests (Issue #28)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s3-per-scenario-ui-tests`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: Lean test-only gate. **Zero** committed `src/**` edits. Q1=A: all scenarios in new `S3OperatorPanelBrowserE2eTests.cs`; `OperatorPanelE2eTests.cs` untouched. Q2=A: `Pr5OperatorPanelUiFlowTests` untouched. Zero regex/source-text proofs. Zero `Skip=`. Zero `Task.Delay`.

**Harness**: `GameClubWebApplicationFactory`, `[Collection("server")]`, `factory.Clock`, Playwright headless Chromium, `http://panel.test` routing.

**Files (Stage 3 allow-list)**:

- `tests/GameClub.Server.Tests/S3OperatorPanelBrowserE2eTests.cs` (NEW)
- `tests/GameClub.Server.Tests/OperatorPanelPlaywrightHelper.cs` (OPTIONAL NEW)
- `specs/055-s3-per-scenario-ui-tests/**`

---

## Phase 0 — Gate (before any test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/055-s3-per-scenario-ui-tests` before writing Stage 3 tests
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list; working tree has no out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** and Q1=A / Q2=A still hold
- [ ] T003 [P] Confirm base SHA `21dc1fe9b23ace90b8f89ce6ca2ca2e3c0aae22a` ancestry
- [ ] T004 [P] Confirm fence never includes `src/**`, `OperatorPanelE2eTests.cs`, `Pr5ReviewRound1BlockingTests.cs`, workflows, installer, `PackageRemoval*`

**Checkpoint**: Implement unlocked. No test code until T000.

---

## Phase 1 — Harness

- [ ] T010 Create `S3OperatorPanelBrowserE2eTests` with `[Collection("server")]`, `IAsyncLifetime` Chromium launch/dispose, fresh context/page per fact (`tests/GameClub.Server.Tests/S3OperatorPanelBrowserE2eTests.cs`)
- [ ] T011 [P] Optional: add `OperatorPanelPlaywrightHelper.cs` with routing, UI login, picker confirm, cash/card/C2C fillers — without editing `OperatorPanelE2eTests.cs`
- [ ] T012 Wire `page.RouteAsync("**/*", ...)` to `GameClubWebApplicationFactory`; login through `#username` `#pin` `#loginBtn`; wait `#grid .tile`
- [ ] T013 Ban `Task.Delay`, `Skip=`, `page.Dialog`, and asset string-presence asserts in the new class

**Checkpoint**: One smoke login fact can load the grid. No scenario claims yet.

---

## Phase 2 — Scenario facts (one behaviour group per fact)

Each fact: `ResetAsync`, seed per `plan.md` §3, UI login, DOM drive, UI asserts, DB/audit asserts.

- [ ] T020 [US1] S3-01 grid Playing `55000` + Free PC with no amount (`S3OperatorPanelBrowserE2eTests.cs`)
- [ ] T021 [US2] S3-02 Free PS5-1 default 2p start via picker `#ss14GameOkBtn`; DB start time + `session.start` actor
- [ ] T022 [US3] S3-03 UI pause `55000`, resume, open bill `110000`, cash confirm, tile Free
- [ ] T023 [US4] S3-04 Playing PC hides `#pauseBtn`; pause API `409`; later live amount increases
- [ ] T024 [US5] S3-05 open `450000` at 17:36; confirm at 17:40; `BilledToUtc` frozen; tile Free; `#bill` hidden
- [ ] T025 [US6] S3-06 cancel keeps Playing; reopen `165000`; one `bill.cancel`
- [ ] T026 [US7] S3-07 `#billDetail` `91667` / `3333` / `95000`; DB stores both amounts
- [ ] T027 [US8] S3-08 two `#surchargeBtn` clicks, no modal; collect `460000`; two `bill.surcharge` rows
- [ ] T028 [US9] S3-09 cash `200000` + card `80000` via cp-layer; two payment lines
- [ ] T029 [US10] S3-10 C2C `card-a` last-4 `1234`; Pending list; UI `تأیید` → Confirmed + audit
- [ ] T030 [US11] S3-11 Normal logout bill `80000` and VIP special `130000`; both confirm to Free
- [ ] T031 [US12] S3-12 sweep auto-close; tile/bill `80000`; DB `StopReason=="auto-close"`; confirm Free
- [ ] T032 [US13] S3-13A option A button `صورتحساب تا چک‌پوینت` → bill `80000` + resolve audit
- [ ] T033 [US13] S3-13B `Bill to end time` `2026-06-03T15:30` → bill `120000` + resolve audit
- [ ] T034 [US13] S3-13C future end at clock 15:10 → `#error` set, `#bill` hidden, no invoice
- [ ] T035 [US14] S3-14 Operator loads yesterday invoice; `#voidInvoiceBtn` hidden; void API `403`
- [ ] T036 [US14] S3-14 Manager void: empty reason rejected; `ثبت اشتباه` → UI `باطل شد.` + DB void audit
- [ ] T037 [US15] S3-15 no customer; bill `110000` cash confirm; `CustomerId == null`

**Checkpoint**: Filter `FullyQualifiedName~S3OperatorPanelBrowserE2eTests` green.

---

## Phase 3 — RED demos (local, reverted)

- [ ] T040 RED-1 tile amount omitted → T020 fails, revert
- [ ] T041 RED-2 pause handler no-op → T022 fails, revert
- [ ] T042 RED-3 cancel no-op → T025 fails, revert
- [ ] T043 RED-4 bill money line wrong → T026 fails, revert
- [ ] T044 RED-5 surcharge no-op → T027 fails, revert
- [ ] T045 RED-6 card line not drafted → T028 fails, revert
- [ ] T046 RED-7 C2C confirm no-op → T029 fails, revert
- [ ] T047 RED-8 PC stop leaves Playing → T030 fails, revert
- [ ] T048 RED-9 future-end opens bill → T034 fails, revert
- [ ] T049 RED-10 Operator sees void button → T035 fails, revert
- [ ] T050 RED-11 confirm requires customer → T037 fails, revert
- [ ] T051 Confirm working tree has **zero** leftover fault injection and **zero** `src/**` in the commit

---

## Phase 4 — Gate close

- [ ] T060 Targeted test filter green
- [ ] T061 `scripts/agent/test.sh all` green (existing S3 HTTP + old E2E included)
- [ ] T062 Release `-warnaserror` 0W/0E on the test project
- [ ] T063 `git diff --name-only` ⊆ Stage 3 allow-list
- [ ] T064 Confirm `OperatorPanelE2eTests.cs` and `Pr5ReviewRound1BlockingTests.cs` unchanged

---

## Dependencies

- Phase 0 before any Stage 3 write
- Phase 1 before Phase 2
- Phase 2 facts are independent after the harness exists; they share one collection and must Reset
- Phase 3 after Phase 2 green
- Phase 4 last

## Implementation strategy

1. Harness + login smoke
2. Facts T020–T037 in scenario order
3. RED demos, each reverted immediately
4. Full test run + fence check

**STOP**: Stage 1 ends here. Do not implement until `APPROVED: implement specs/055-s3-per-scenario-ui-tests`.
