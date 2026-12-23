# Implementation Plan: S3 per-scenario operator-panel browser E2E tests (Issue #28)

**Branch**: `cursor/s3-per-scenario-ui-tests` | **Date**: 2026-12-23 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/055-s3-per-scenario-ui-tests/spec.md` (locked **Q1=A**, **Q2=A**; **0 open clarify questions**). Issue **#28** Lane A.

**Stage 1**: `plan` + `tasks` + `analyze` only. **STOP before implement.** **NO PR**. **NO product / test / HTML / JS code this push.**

**Base**: `main` `21dc1fe9b23ace90b8f89ce6ca2ca2e3c0aae22a`.

**Request Summary**: Add a Playwright Chromium E2E class that drives all 15 S3 operator-panel scenarios against live `main` with zero `src/**` edits.

## Summary

On base `21dc1fe9`, S3 HTTP acceptance covers all 15 scenarios, but browser E2E covers only S3-03, S3-10, and S3-13 option B. `Pr5OperatorPanelUiFlowTests` is string-presence only.

Stage 3 (after explicit implement approval) will:

1. Add `S3OperatorPanelBrowserE2eTests` that reuses the existing Playwright + `GameClubWebApplicationFactory` routing pattern.
2. Cover every S3 scenario through real panel login and DOM, asserting UI plus DB/audit.
3. Leave `OperatorPanelE2eTests.cs` and `Pr5OperatorPanelUiFlowTests` untouched.
4. Prove the lean test-only gate with exact-SHA `ubuntu net10` CI and reverted RED demos.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# tests — `GameClub.Server.Tests` net10.0 on Linux CI |
| Browser | `Microsoft.Playwright` headless Chromium via `BrowserInstallGate.EnsureChromiumAsync()` |
| Host | `GameClubWebApplicationFactory`, `[Collection("server")]`, `TestMutableClock` |
| Panel origin | `http://panel.test` routed with `page.RouteAsync("**/*", ...)` |
| Storage | Existing PostgreSQL test DB; `S3TestHelpers.ResetAsync` |
| Testing | xUnit via `scripts/agent/test.sh`; full run `scripts/agent/test.sh all` |
| Target | Linux `ubuntu net10` CI (`dotnet test GameClub.slnx -c Release -f net10.0`) |
| Constraints | Stage 1 = specs only; Stage 3 allow-list only; zero `src/**`; zero `Skip=`; zero sleeps; zero source-regex |
| Scale | One new test class (~18 facts) + optional helper; no product files |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **Q1=A** | All 15 scenarios live in new `S3OperatorPanelBrowserE2eTests.cs`; `OperatorPanelE2eTests.cs` untouched | Self-contained S3-03 / S3-10 / S3-13 A+B+reject in the new class; no edits to the old E2E file |
| **Q2=A** | Leave `Pr5OperatorPanelUiFlowTests` untouched | No deletion of the string-presence fact |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Stage 1 = `specs/055-s3-per-scenario-ui-tests/**` only | PASS |
| Planned Stage 3 fence is test-only | PASS — `src/**` forbidden |
| Behavioural tests, zero regex proofs | PASS |
| Q1=A / Q2=A | PASS |
| Stage 1 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

The repository constitution file is an unfilled template. This plan follows the Stage 1 brief, KERNEL-SK, and `AGENTS.md` except where the brief overrides PR handling.

---

## Project structure

### Documentation (this feature)

```text
specs/055-s3-per-scenario-ui-tests/
├── spec.md
├── clarify-questions.md
├── plan.md
├── tasks.md
└── analyze.md
```

### Stage 3 allow-list ONLY

```text
specs/055-s3-per-scenario-ui-tests/**
tests/GameClub.Server.Tests/S3OperatorPanelBrowserE2eTests.cs          # NEW
tests/GameClub.Server.Tests/OperatorPanelPlaywrightHelper.cs           # OPTIONAL NEW helper
```

### Strictly forbidden

```text
src/**
installer/**
.github/workflows/**
PackageRemoval*
tests/GameClub.Server.Tests/OperatorPanelE2eTests.cs
tests/GameClub.Server.Tests/Pr5ReviewRound1BlockingTests.cs
```

**Structure Decision**: test-only addition beside the existing Playwright E2E class. Optional helper may copy routing/login helpers into a new file; it MUST NOT edit `OperatorPanelE2eTests.cs`.

---

## 1. Playwright architecture

Reuse the battle-tested `OperatorPanelE2eTests` pattern without modifying that file:

1. Class `[Collection("server")]`, constructor-injected `GameClubWebApplicationFactory`.
2. `IAsyncLifetime`: `BrowserInstallGate.EnsureChromiumAsync()`, `Playwright.CreateAsync()`, `Chromium.LaunchAsync(Headless = true)`. Dispose browser + Playwright.
3. Per fact: `S3TestHelpers.ResetAsync(factory)`, seed stations/clock, then `NewPanelPageAsync` → fresh `IBrowserContext` + `IPage`.
4. Route `**/*` from `http://panel.test` into `factory.CreateClient()` (cookie header forwarded). Login **in the page** with `#username` / `#pin` / `#loginBtn`. Wait `#grid .tile`.
5. After clock changes that affect live amounts, `page.EvaluateAsync("() => refreshGrid()")` (and `refreshManualSettle` / `refreshPendingC2c` when those lists matter), then Playwright waits. Default poll is 10s; do not sleep for it.
6. Waits: `WaitForSelectorAsync`, `WaitForFunctionAsync`, locator assertions. **Zero** `Task.Delay`, **zero** `Skip=`.
7. Modals: `.cp-panel:not(.hidden)`, fields `[data-cp-field='…']`, primary `[data-cp='primary']`. Console start: `#ss14GamePicker:not(.hidden)` then `#ss14GameOkBtn`. **Zero** `page.Dialog`.
8. DB asserts: `factory.Services.CreateScope()` + `AppDbContext`. After UI success, wait for the UI terminal state (`#bill.hidden`, tile `Free`, pending row gone), then read DB. Do not poll DB with sleeps.
9. Machine-only seeds (allowed by FR-019): `POST /api/sessions` start when the scenario is not S3-02; PC checkpoint; `POST /api/sessions/{id}/stop`; `POST /api/internal/dead-pc-sweep`; manager `PUT /api/operator/destination-cards/{id}`.
10. Test host `OperatorSessionLifetime=3650.00:00:00` keeps cookies valid across S3-14's day jump.

Optional helper `OperatorPanelPlaywrightHelper.cs` may hold origin, routing, login, cash/card/C2c modal fillers, and picker confirm. Keep it small.

---

## 2. Shared UI recipes

**Login (operator)**: goto `/operator/index.html`, fill `operator` / `1111`, click `#loginBtn`, wait `#grid .tile`.

**Login (manager)**: same with `manager` / `1234`.

**Console start from Free tile**: click `.tile[data-station-id='…']`, wait `#ss14GamePicker:not(.hidden)`, leave `#ss14GameSelect` on `بدون بازی خاص`, click `#ss14GameOkBtn`, wait tile `data-status=Playing`.

**Open console bill**: click Playing/Paused tile, wait `#sessionActions:not(.hidden)`, click `#openBillBtn`, wait `#bill:not(.hidden)`.

**Cash line**: click `#addCashLineBtn`, wait `.cp-panel:not(.hidden)`, fill `.cp-panel [data-cp-field='amountToman'] input`, click `.cp-panel [data-cp='primary']`, wait panel hidden.

**Card line**: same with `#addCardLineBtn`.

**C2C line**: click `#addC2cLineBtn`, fill amount, wait destination `<select>` options &gt; 1, select `card-a`, fill `.cp-panel [data-cp-field='reference'] input` = `1234`, primary.

**Confirm**: click `#confirmBtn`, wait `#bill.hidden` (and tile `Free` when the scenario frees the station).

**Cancel**: click `#cancelBillBtn`, wait `.cp-panel:not(.hidden)`, click primary `لغو صورتحساب`, wait `#bill.hidden`.

**Normalize money text**: strip spaces; amounts in tile and `#billDetail` are ASCII.

**Accounts**: operator `operator`/`1111`; manager `manager`/`1234`. API-key client: `factory.CreateClientWithKey()`.

---

## 3. Exact 15-scenario blueprint

Calendar: Tehran `2026-06-03` unless noted. Rates: PS5 1p `110000`/h, 2p `125000`/h, 3p `160000`/h; PC normal `80000`/h; PC VIP special `130000`/h.

### S3-01 — Grid

- **Seed**: `RegisterConsole(..., "PS5-1", 1)`, `RegisterPc(..., "PC-FREE", pc-normal)`. Clock `14:00`. `StartSession` PS5-1 player 1. Clock `14:30`.
- **UI**: operator login; `refreshGrid`; wait PS5-1 tile.
- **UI asserts**: PS5-1 `data-status=Playing`, text contains `Playing` and `55000`. PC-FREE `data-status=Free`, text does not contain a toman amount.
- **DB**: session Open; live amount 55000.

### S3-02 — One-tap start

- **Seed**: `RegisterConsole(..., "PS5-1", 2)`. Clock `14:00`. Do **not** start via API.
- **UI**: login; click Free PS5-1; complete `#ss14GamePicker` with `#ss14GameOkBtn`.
- **UI asserts**: tile `Playing`.
- **DB**: one session, `PlayerCount==2`, `StartedAtUtc` = 14:00 Tehran ±1s, `session.start` audit with non-null `ActorUserId`.

### S3-03 — Pause / resume / bill / cash

- **Seed**: `RegisterConsole(..., "PS5-1", 1)`. Clock `14:00`. Start 1p (API seed allowed).
- **UI**: login; refresh; click tile; clock `14:30`; `#pauseBtn`; wait tile `Paused` and `55000`; click tile; clock `14:50`; `#resumeBtn`; wait `Playing`; clock `15:20`; `#openBillBtn`; `#billDetail` contains `110000`; cash line `110000`; `#confirmBtn`.
- **UI asserts**: after confirm `#bill` hidden, tile `Free`.
- **DB**: invoice `CollectibleToman==110000`; session Closed.

### S3-04 — PC no pause

- **Seed**: `RegisterPc(..., "PC-1", pc-normal)`. Clock `14:00`. Start PC. Clock `14:30`.
- **UI**: login; click PC-1 tile; wait `#sessionActions:not(.hidden)`.
- **UI asserts**: `#pauseBtn` has class `hidden`; `#openBillBtn` hidden.
- **API**: operator or machine `POST .../pause` → `409`.
- **Then**: clock `14:40`; `refreshGrid`; tile amount &gt; amount at `14:30`; session still Open.

### S3-05 — Frozen bill

- **Seed**: `RegisterConsole(..., "PS5-1", 2)`. Clock `14:00`. Start 2p. Clock `17:36`.
- **UI**: login; open bill; `#billDetail` contains `450000`; clock `17:40`; cash `450000`; confirm.
- **UI asserts**: tile `Free`; `#bill` hidden.
- **DB**: `CollectibleToman==450000`; `BilledToUtc` = 17:36 Tehran ±1s; session Closed.

### S3-06 — Cancel bill

- **Seed**: PS5-1 1p. Clock `14:00` start. Clock `15:00`.
- **UI**: open bill (`110000`); cancel via `cpConfirm`; wait `#bill` hidden; `refreshGrid`; tile still `Playing`. Clock `15:30`; open bill again.
- **UI asserts**: second `#billDetail` contains `165000`.
- **DB**: session still Open after cancel; exactly one `bill.cancel` audit row.

### S3-07 — Rounding

- **Seed**: PS5-1 1p. Start `14:00`. Clock `14:50`.
- **UI**: open bill; `#billDetail` contains `91667`, `3333`, `95000`; cash `95000`; confirm.
- **DB**: `UnroundedPayableToman==91667`; `CollectibleToman==95000`.

### S3-08 — Double surcharge

- **Seed**: PS5-1 2p. Start `14:00`. Clock `17:36`. Open bill (`450000`).
- **UI**: click `#surchargeBtn` twice (no modal); `#billDetail` collectible `460000`; cash `460000`; confirm.
- **DB**: `SurchargeToman==10000`; `CollectibleToman==460000`; two `bill.surcharge` audit rows.

### S3-09 — Split payment

- **Seed**: PS5-1 3p. Start `14:00`. Clock `15:45`.
- **UI**: open bill (`280000`); cash `200000`; card `80000`; confirm.
- **DB**: two `PaymentLines` (Cash 200000, CardReader 80000); invoice collectible 280000.

### S3-10 — Card-to-card

- **Seed**: manager login client `PUT /api/operator/destination-cards/card-a` `{ label: "card A" }`. `RegisterPc` `PC-1`. Start `14:00`. Clock `15:00`. Checkpoint 15:00. `POST /api/sessions/{id}/stop`.
- **UI**: operator login; click `Waiting for payment` tile; C2C line 80000 / `card-a` / `1234`; confirm; wait `#pendingC2cList li`; click `تأیید`; wait list empty.
- **UI asserts**: tile `Free` after confirm of the bill; pending row gone after list confirm.
- **DB**: after bill confirm `PaymentConfirmationStatus.Pending`; after list confirm `Confirmed`; audit `payment.card_to_card_confirmed`.

### S3-11 — PC logout

- **Seed**: `PC-N` normal start `14:00`, checkpoint `15:00`, stop. `PC-V` VIP start `02:00`, checkpoint `03:00`, stop.
- **UI**: login at a clock ≥ `15:00` (use `15:00` after both seeds, or confirm Normal at `15:00` then VIP — VIP seed uses morning clock first). Practical order: seed Normal through stop at 15:00; login; confirm Normal 80000; then re-seed is **not** allowed mid-fact. Better: seed both before login by running VIP morning window first, then Normal afternoon, then set clock to `15:00`, login once, confirm both waiting tiles.
- **UI asserts**: each waiting tile amount; `#billDetail` collectible; after each confirm that tile `Free`.
- **DB**: invoices 80000 and 130000.

Recommended seed order for one fact:

1. Reset. Register `PC-V` and `PC-N`.
2. Clock `02:00`, start VIP, clock `03:00`, checkpoint, stop.
3. Clock `14:00`, start Normal, clock `15:00`, checkpoint, stop.
4. Login, confirm both bills in the UI.

### S3-12 — Dead PC auto-close

- **Seed**: `PC-D` start `14:00`, checkpoint `15:00`, clock `15:10`, `POST /api/internal/dead-pc-sweep`.
- **UI**: login; tile `Waiting for payment` + `80000`; click tile; `#billDetail` contains `80000`; cash confirm; tile `Free`.
- **DB**: `PendingBill.StopReason` was `auto-close` before confirm (read after sweep, before UI confirm) **or** invoice/session closed with prior stop reason `auto-close`. Prefer asserting `StopReason` immediately after sweep, then UI confirm.

### S3-13A — Manual settle option A

- **Seed**: `PC-MS1` start `14:00`, checkpoint `15:00`, rejected checkpoint `14:30`. Clock stays ≥ `15:00`.
- **UI**: login; wait `#manualSettleList li`; click `صورتحساب تا چک‌پوینت`; wait `#bill:not(.hidden)`; `#billDetail` contains `80000`.
- **DB**: pending collectible 80000; `session.manual_settle_resolve` audit.

### S3-13B — Manual settle option B

- **Seed**: `PC-MS2` same reject pattern. Clock `15:30`.
- **UI**: fill `datetime-local` `2026-06-03T15:30`; click `Bill to end time`; `#billDetail` contains `120000`.
- **DB**: collectible 120000; resolve audit.

### S3-13C — Future end rejected

- **Seed**: `PC-MS3` same reject pattern. Clock `15:10`.
- **UI**: fill `2026-06-03T15:30`; click `Bill to end time`.
- **UI asserts**: `#error` non-empty; `#bill` still hidden; queue row still present.
- **DB**: no invoice; session still ManualSettle.

### S3-14 Operator — read-only invoice

- **Seed**: PS5-1 1p. Clock `2026-06-02 14:00` start, `15:00` open+confirm cash 110000. Clock `2026-06-03 12:00`.
- **UI**: operator login; fill `#invoiceNumber`; `#loadInvoiceBtn`; wait `#invoiceDetail` non-empty.
- **UI asserts**: `#voidInvoiceBtn` hidden; detail contains `110000`.
- **API**: operator `POST .../void` → `403`. Invoice still not void.

### S3-14 Manager — void

- **Seed**: same yesterday invoice.
- **UI**: manager login; load invoice; `#voidInvoiceBtn` visible. Click void; `.cp-panel` textarea empty; primary → UI error `دلیل باطل را وارد کنید.`; invoice still not void. Re-open void; fill `ثبت اشتباه`; primary; `#invoiceDetail` = `باطل شد.`
- **API**: manager void with `reason=""` → `400` on a fresh yesterday invoice **or** rely on UI required-field plus a direct API 400 before the successful UI void. Prefer: after empty UI reject, direct manager API empty reason `400`, then successful UI void.
- **DB**: `Status=="void"`; `VoidReason=="ثبت اشتباه"`; `invoice.void` audit with before/after.

To keep one Manager fact independent, seed its own yesterday invoice after Reset.

### S3-15 — No-account play

- **Seed**: PS5-1 1p. Start `14:00` with no customer. Clock `15:00`.
- **UI**: login; open bill `110000`; cash `110000`; confirm; **no** customer create/search; tile `Free`.
- **DB**: invoice 110000; session `CustomerId == null`; invoice `CustomerId == null`.

---

## 4. RED demo plan (lean test-only gate)

Stage 3 executes these **locally**, uncommitted, then reverts before the Stage 3 commit. `review` in Stage 2 locks the final set. Each demo MUST make the named browser fact fail, then restore green.

| ID | Temporary fault | Killer fact | Why it is behavioural |
| --- | --- | --- | --- |
| RED-1 | `refreshGrid` omits `amountToman` text on Playing tiles | S3-01 | Tile amount is a rendered DOM value |
| RED-2 | `#pauseBtn` click handler no-ops | S3-03 | Pause never reaches `Paused` / frozen 55000 |
| RED-3 | `#cancelBillBtn` confirm path no-ops | S3-06 | Session would stay BillOpen; reopen 165000 fails |
| RED-4 | `renderBill` prints collectible in place of unrounded | S3-07 | `91667` / `3333` disappear from `#billDetail` |
| RED-5 | `#surchargeBtn` click handler no-ops | S3-08 | Collectible stays 450000 |
| RED-6 | `#addCardLineBtn` does not push a CardReader draft line | S3-09 | Confirm cannot split; DB lacks 2 lines |
| RED-7 | `#pendingC2cList` confirm button no-ops | S3-10 | Payment stays Pending |
| RED-8 | PC stop leaves tile `Playing` | S3-11 | Waiting-for-payment click path never opens |
| RED-9 | Manual-settle future-end client skips POST and opens bill | S3-13C | Future reject UI/DB asserts fail |
| RED-10 | `refreshVoidForRole` always shows `#voidInvoiceBtn` | S3-14 Operator | Hidden-void assert fails |
| RED-11 | Confirm requires a linked customer in the UI | S3-15 | No-account confirm blocks |

Do **not** use source-regex mutants. Faults are temporary behaviour breaks in live handlers or render paths, reverted after the RED run.

---

## 5. Verification commands (Stage 3)

- Iterate: `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~S3OperatorPanelBrowserE2eTests"`
- Full: `scripts/agent/test.sh all`
- Fence: `git diff --name-only origin/main..HEAD` lists only allow-list paths
- Existing S3 HTTP + old E2E remain green in the full run

## Complexity tracking

No constitution violations. Optional helper is a copy of routing, not a new product abstraction.
