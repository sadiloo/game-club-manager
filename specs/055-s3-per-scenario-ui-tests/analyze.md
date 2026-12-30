# /speckit.analyze — S3 per-scenario operator-panel browser E2E tests (`specs/055-s3-per-scenario-ui-tests`)

**Date:** 2026-12-23  
**Inputs:** `spec.md`, `clarify-questions.md`, `plan.md`, `tasks.md`  
**Clarify lock:** **0 open**; Q1=A; Q2=A (بن, 2026-12-23 10:08 Tehran, `ask-wz66tq`)  
**Base:** `21dc1fe9b23ace90b8f89ce6ca2ca2e3c0aae22a`  
**Stage 0 sha256:** `e15924d13c6ff9ec266b6a01ba28a223039302b636de7a330d99633c647c74c9`  
**Verdict:** **PASS** — Stage 1 complete (`specify` + `clarify` + `plan` + `tasks` + `analyze`); **STOP before implement**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks match Issue **#28** Lane A, Stage 0 AC-1..AC-7, S3 scenarios 1–15, and locked Q1=A / Q2=A. Stage 3 will add a Playwright Chromium class that logs in through the live panel and asserts UI plus DB/audit for every scenario, including S3-13 A/B/future-reject and S3-14 Operator/Manager.

Live inspection corrected four Stage 0 driving assumptions without opening product questions: console Free taps always show `#ss14GamePicker`; tile and `#billDetail` amounts are ASCII; `#surchargeBtn` has no modal; `#billDetail` does not paint `stopReason`. Those are Stage 3 test-driving rules. This lane stays test-only, so they do not require `src/**` fixes.

Stage 1 fence is **`specs/055-s3-per-scenario-ui-tests/**` only**. Planned Stage 3 allow-list is the new test class, optional helper, and this spec dir. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Stage 0 said SS-14 picker appears only when games are configured | **Accepted** — live `ss14StartConsoleStation` always opens `#ss14GamePicker` for consoles; plan T021 confirms `#ss14GameOkBtn` |
| A2 | LOW | Stage 0 said S3-08 surcharge goes through `cp-layer` | **Accepted** — live `#surchargeBtn` posts immediately; FR-012 / T027 click twice with no modal |
| A3 | LOW | Stage 0 said S3-12 `#bill` shows `auto_close` | **Accepted** — live `renderBill` omits `stopReason`; FR-013 asserts UI `80000` and DB `StopReason=="auto-close"` |
| A4 | LOW | Existing `OperatorPanelE2eTests` uses `Task.Delay` and HTTP resume/open on S3-03 | **Accepted** — new class forbids sleeps and drives `#resumeBtn` / `#openBillBtn`; old file stays untouched (Q1=A) |
| A5 | LOW | S3-13 option B button label is English `Bill to end time` | **Accepted** — live copy; tests use that accessible name |
| A6 | LOW | Optional helper filename is not mandatory | **Accepted** — plan allows inline helpers inside the new class |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 15/15 browser facts | FR-001 US1–US15 SC-001 | §3 blueprint | T020–T037 |
| AC-2 UI login + DOM + DB | FR-002 FR-009 SC-002 | §1–2 recipes | T012 T020–T037 |
| AC-3 zero `src/**` | FR-003 SC-003 | Forbidden list | T004 T051 T063 |
| AC-4 deterministic waits | FR-004 SC-004 | §1 waits | T013 T061 T062 |
| AC-5 RED demos | FR-005 SC-005 | §4 RED-1..RED-11 | T040–T051 |
| AC-6 existing tests untouched | FR-006 Q1 Q2 SC-006 | Allow-list | T064 |
| AC-7 Lane A fence | FR-007 SC-007 | Allow-list | T001 T063 |
| S3-13 A+B+reject | FR-015 | §3 S3-13A/B/C | T032 T033 T034 |
| S3-14 Operator+Manager | FR-016 | §3 S3-14 | T035 T036 |
| Live nuances | FR-010–FR-013 FR-018 FR-019 | § Live notes in spec + plan §2–3 | T021 T027 T031 |

## Ground-truth symbol verification (`21dc1fe9`)

| Symbol / claim | Verified |
|----------------|----------|
| Playwright route harness in `OperatorPanelE2eTests.cs` | Yes |
| `BrowserInstallGate.EnsureChromiumAsync` | Yes |
| Factory `OperatorSessionLifetime=3650.00:00:00` (`GameClubWebApplicationFactory.cs:148–150`) | Yes |
| `#username` `#pin` `#loginBtn` `#pauseBtn` `#resumeBtn` `#openBillBtn` `#bill` `#billDetail` payment buttons `#surchargeBtn` `#confirmBtn` `#cancelBillBtn` `#manualSettleList` `#pendingC2cList` `#invoicePanel` controls | Yes |
| Console start always uses `#ss14GamePicker` / `#ss14GameOkBtn` (`app.js:4159–4174`) | Yes |
| Tile amount `String(t.amountToman)` ASCII (`app.js:1276–1278`) | Yes |
| `#billDetail` money line ASCII interpolations (`app.js:1595–1598`) | Yes |
| `#surchargeBtn` posts with no modal (`app.js:2008–2014`) | Yes |
| Confirm auto-cash when draft empty (`app.js:2120–2121`) | Yes |
| Manual settle buttons `صورتحساب تا چک‌پوینت` / `Bill to end time` (`app.js:1508–1520`) | Yes |
| `#voidInvoiceBtn` hidden unless Manager/Owner (`app.js:4051–4056`) | Yes |
| Void success paints `باطل شد.` (`app.js:2211`) | Yes |
| PC pause `409` (`DomainServices.cs:800–803`) | Yes |
| Auto-close `StopReason` `"auto-close"` (`DomainServices.cs:1287`) | Yes |
| `renderBill` does not read `stopReason` | Yes |
| `ResetAsync` truncates `game_titles` | Yes |
| Pilot rates PS5 110/125/160k; PC 80k; VIP special 130k | Yes |
| `[Collection("server")]` disables parallelization | Yes |
| Stage 0 hash match | Yes |

## Fence confirmation (Stage 3 planned)

Allow-list does **not** include:

- `src/**`
- `installer/**`, `.github/workflows/**`, `PackageRemoval*`
- `tests/GameClub.Server.Tests/OperatorPanelE2eTests.cs`
- `tests/GameClub.Server.Tests/Pr5ReviewRound1BlockingTests.cs`

RED demos may temporarily edit live handlers **locally** and MUST revert before commit.

## Stage 1 file list (this push)

- `specs/055-s3-per-scenario-ui-tests/spec.md`
- `specs/055-s3-per-scenario-ui-tests/clarify-questions.md`
- `specs/055-s3-per-scenario-ui-tests/plan.md`
- `specs/055-s3-per-scenario-ui-tests/tasks.md`
- `specs/055-s3-per-scenario-ui-tests/analyze.md`

## Stop

**PASS.** Stage 1 complete. **STOP before implement.** Do not write `APPROVED: implement specs/055-s3-per-scenario-ui-tests`. No PR.
