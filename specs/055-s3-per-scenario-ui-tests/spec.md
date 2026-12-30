# Feature Specification: S3 per-scenario operator-panel browser E2E tests (Issue #28)

**Feature Branch**: `cursor/s3-per-scenario-ui-tests` (git); SpecKit dir `specs/055-s3-per-scenario-ui-tests`

**Created**: 2026-12-23

**Status**: Stage 1 Spec Kit — **`specify` + `clarify` + `plan` + `tasks` + `analyze`**. Clarify **Q1=A** and **Q2=A** locked (بن, 2026-12-23 10:08 Tehran, `ask-wz66tq`). **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO product / test / HTML / JS code this push**. Only `develop` writes `APPROVED: implement specs/055-s3-per-scenario-ui-tests`.

**Input**: GitHub Issue **#28** (`[PR5 r2] Full per-scenario browser/e2e UI tests for all 15 S3 scenarios`) — Lane A.

**Base commit (branch root)**: `21dc1fe9b23ace90b8f89ce6ca2ca2e3c0aae22a` (`main`, Merge PR #146).

**Stage 0 criteria**: `/cursor/stores/bot/briefs/s3-per-scenario-ui-tests/stage0/REPORT.md` sha256 `e15924d13c6ff9ec266b6a01ba28a223039302b636de7a330d99633c647c74c9`. Product source: `docs/specs/S3-operator-panel.md` § Acceptance scenarios 1–15. Existing HTTP acceptance: `tests/GameClub.Server.Tests/S3OperatorPanelAcceptanceTests.cs`. Existing partial Playwright coverage: `tests/GameClub.Server.Tests/OperatorPanelE2eTests.cs`.

**Classification (planned Stage 3)**: **Lean test-only gate**. Strictly test-only (`0` edits in `src/**`). Behavioural Playwright Chromium tests. Zero source-regex or string-presence proofs. Zero `Skip=`. Exact-SHA CI green on `ubuntu net10` plus verified RED demos.

**Standing model authorization:** صادق (`t2184u`, 2026-12-23) authorized running remaining issues on plain Auto.

**Scope fence**:

### Stage 1 (this push) — ONLY

- `specs/055-s3-per-scenario-ui-tests/**`

### Stage 3 allow-list (planned; **not implemented this Stage 1 push**)

- `specs/055-s3-per-scenario-ui-tests/**`
- `tests/GameClub.Server.Tests/S3OperatorPanelBrowserE2eTests.cs` (NEW)
- Optional: one small Playwright routing helper under `tests/GameClub.Server.Tests/` (e.g. `OperatorPanelPlaywrightHelper.cs`), WITHOUT touching `OperatorPanelE2eTests.cs`

### Strictly forbidden (Stage 3 committed diff)

- ALL of `src/**` (including `wwwroot/**`, `DomainServices.cs`, `OperatorBillService.cs`, `ApiControllers.cs`, `OperatorControllers.cs`, `openapi.json`, `Data/Migrations/**`)
- `installer/**`, `.github/workflows/**`, `PackageRemoval*`
- `tests/GameClub.Server.Tests/OperatorPanelE2eTests.cs`
- `tests/GameClub.Server.Tests/Pr5ReviewRound1BlockingTests.cs`
- Opening / closing / merging a PR in Stage 1
- Implementation in Stage 1

Temporary uncommitted local fault injection for RED demos is allowed in Stage 3 only, and MUST be fully reverted before the Stage 3 commit. Those temporary edits MUST NOT appear in the committed diff.

---

## Goal

On live `main` (`21dc1fe9`), Issue #28 requires real browser E2E coverage of all 15 S3 operator-panel scenarios. Today:

1. `Pr5OperatorPanelUiFlowTests.operator_ui_assets_expose_frozen_scenario_controls` only fetches `/operator/index.html` and `/operator/app.js` as strings.
2. `OperatorPanelE2eTests` already runs headless Chromium, but covers only S3-03, S3-10, and S3-13 option B (plus unrelated later-slice tests).
3. Twelve scenarios have zero browser E2E coverage: S3-01, S3-02, S3-04, S3-05, S3-06, S3-07, S3-08, S3-09, S3-11, S3-12, S3-13 (option A + future-end rejection), S3-14, S3-15.

After Stage 3 (post-GO), a dedicated class `S3OperatorPanelBrowserE2eTests` drives the live panel in Chromium for every S3 scenario and asserts both rendered UI state and persisted DB/audit truth. `OperatorPanelE2eTests.cs` and `Pr5OperatorPanelUiFlowTests` stay untouched (Q1=A, Q2=A).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `21dc1fe9b23ace90b8f89ce6ca2ca2e3c0aae22a` (`origin/main` after fetch) |
| Stage 0 sha256 | **PASS** — `e15924d13c6ff9ec266b6a01ba28a223039302b636de7a330d99633c647c74c9` |
| Feature dir | **PASS** — `specs/055-s3-per-scenario-ui-tests` |
| Git branch | **PASS** — `cursor/s3-per-scenario-ui-tests` |
| Spec Kit | **PASS** — `.specify/` present; POSIX scripts; constitution is an unfilled template |
| Feature pointer | **PASS** — no `.specify/feature.json` on this checkout; Stage 1 writes only the named feature dir |
| Goal already met on base? | **NO** — 12 scenarios have zero browser E2E; S3-13 is option-B only |
| Clarify | **PASS** — **0 open**; Q1=A and Q2=A locked |
| Lane A fence | **PASS** — planned Stage 3 allow-list has **0** `src/**` edits |

### Observed `main` (`21dc1fe9`) ground truth (read-only)

| Claim | Confirmed on `21dc1fe9` |
| --- | --- |
| Playwright harness | `OperatorPanelE2eTests` uses `Microsoft.Playwright`, `BrowserInstallGate.EnsureChromiumAsync()`, `page.RouteAsync("**/*", ...)` forwarding `http://panel.test` to `GameClubWebApplicationFactory`, `[Collection("server")]` |
| Chromium install | `BrowserInstallGate.EnsureChromiumAsync` (`BrowserInstallGate.cs:8–30`) |
| Clock | `GameClubWebApplicationFactory.Clock` is `TestMutableClock`; host replaces `IClock` |
| Session lifetime in tests | Factory sets `OperatorSessionLifetime` to `3650.00:00:00` so clock jumps (including S3-14 yesterday→today) do not expire the operator cookie (`GameClubWebApplicationFactory.cs:148–150`) |
| Login UI | `#username`, `#pin`, `#loginBtn`; seeded `operator`/`1111`, `manager`/`1234` |
| Grid tile | `.tile[data-station-id]`, `data-status`, amount as ASCII `String(t.amountToman)` (`app.js:1276–1278`) |
| Console Free click | `ss14StartConsoleStation` always opens `#ss14GamePicker` for console tiles (`app.js:4159–4174`), even when `ResetAsync` truncated `game_titles` |
| PC Free click | Non-console start posts `/api/operator/stations/{id}/start` with no picker (`app.js:4160–4162`) |
| Pause / resume / open bill | `#pauseBtn` / `#resumeBtn` / `#openBillBtn`; PC tiles hide pause, resume, player-count, and open-bill (`app.js:1771–1778`) |
| Bill screen | `#bill`, `#billDetail` (`جمع {unrounded} + رند {rounding} = {collectible}`), `#addCashLineBtn`, `#addCardLineBtn`, `#addC2cLineBtn`, `#surchargeBtn`, `#confirmBtn`, `#cancelBillBtn` |
| Cash / card modals | `cpPrompt` → `.cp-panel [data-cp-field='amountToman'] input` then `.cp-panel [data-cp='primary']` |
| C2C modal | `cpForm` fields `amountToman`, `destinationCardId`, `reference` |
| Surcharge | `#surchargeBtn` posts immediately with `{ reason: null }`; **no** `cp-layer` (`app.js:2008–2014`) |
| Confirm with empty draft | If collectible &gt; 0 and `paymentDraft` is empty, confirm auto-adds one Cash line for the full collectible (`app.js:2120–2121`) |
| Cancel | `cpConfirm` title `لغو صورتحساب؟`, primary `لغو صورتحساب` |
| Manual settle | `#manualSettleList`; option A button `صورتحساب تا چک‌پوینت`; option B `Bill to end time` + `input[type=datetime-local]`; empty end shows `Enter an end time.`; POST body `endAt` is `` `${raw}:00+03:30` `` |
| Pending C2C | `#pendingC2cList`; confirm button `تأیید` |
| Invoice | `#invoiceNumber`, `#loadInvoiceBtn`, `#voidInvoiceBtn` (hidden unless Manager/Owner), `#invoiceDetail`; successful void paints `باطل شد.`; empty reason UI error `دلیل باطل را وارد کنید.` |
| Auto-close mark | Bill JSON includes `stopReason`; `renderBill` does **not** paint `stopReason` into `#billDetail`. Existing HTTP acceptance asserts `PendingBill.StopReason == "auto-close"` |
| PC pause API | `SessionService.PauseAsync` throws `409` `pc_pause` for PC stations (`DomainServices.cs:800–803`) |
| Reset / seed | `S3TestHelpers.ResetAsync` truncates `game_titles`; `RegisterConsole` PATCHes default player count; `RegisterPc` registers PC stations |
| Pilot rates | PS5 offline 1p `110000` / 2p `125000` / 3p `160000` toman/hour; PC normal `80000`; PC VIP special-hours `130000` |
| Collection | `[CollectionDefinition("server", DisableParallelization = true)]` |
| Existing E2E sleeps | `OperatorPanelE2eTests` still uses `Task.Delay` polling; new tests MUST NOT copy that |

---

## User scenarios

Each scenario is independently testable after `S3TestHelpers.ResetAsync`. Login is always through the panel UI. Clock dates reuse the existing S3 acceptance calendar (`2026-06-03`, S3-14 invoice on `2026-06-02`) in Tehran time.

### US1 — Grid status and live amount (S3-01) (P1)

PS5-1 started 14:00 with 1 player. At 14:30 the operator opens the panel and sees the PS5-1 tile `Playing` with amount `55000`. A never-used Normal PC tile shows `Free` with no amount.

**Independent test**: seed + login + assert tile `data-status` and text.

### US2 — One-tap console start (S3-02) (P1)

At 14:00 the operator taps a Free PS5-1 tile whose default is 2 players. After the live SS-14 picker confirm (`بدون بازی خاص` / `#ss14GameOkBtn`), the session is Playing, start equals server time 14:00, player count is 2, and the audit row `session.start` carries the operator id.

**Independent test**: UI start + DB session/audit.

### US3 — Console pause, resume, bill, cash confirm (S3-03) (P1)

PS5 1 player, start 14:00, pause 14:30 (tile `Paused`, amount frozen at `55000`), resume 14:50, open bill 15:20 → `110000` → confirm cash `110000`.

**Independent test**: full UI pause/resume/bill/confirm + invoice `CollectibleToman == 110000`.

### US4 — PC has no pause (S3-04) (P1)

Clicking a Playing PC tile does not expose `#pauseBtn`. A direct pause API call returns `409` and time keeps running.

**Independent test**: UI hidden pause + API 409 + later live amount increased.

### US5 — Frozen bill at open (S3-05) (P1)

PS5 2 players, start 14:00, bill opened 17:36 → `450000`. Clock advances to 17:40. Confirm cash `450000`. Invoice billed to 17:36 = `450000`, tile `Free`, `#bill` hidden.

**Independent test**: UI freeze + DB `BilledToUtc` / collectible / station Free.

### US6 — Cancel bill continues play (S3-06) (P1)

PS5 1 player, start 14:00, open bill 15:00 (`110000`), cancel without confirm. Session stays Playing with no gap. Reopen 15:30 → `165000`. Audit holds one `bill.cancel` row.

**Independent test**: UI cancel + reopen + audit count.

### US7 — Counter rounding (S3-07) (P1)

PS5 1 player 14:00–14:50 → `#billDetail` shows unrounded `91667`, rounding `3333`, collect `95000`. Confirm cash `95000`. DB invoice stores both `91667` and `95000`.

**Independent test**: UI money line + DB unrounded/collectible.

### US8 — Double +5,000 surcharge (S3-08) (P1)

On the S3-05 bill (`450000`), the operator presses `#surchargeBtn` twice. Surcharge `10000`, collect `460000`. Confirm cash `460000`. Two `bill.surcharge` audit rows.

**Independent test**: two UI surcharge clicks + DB surcharge/collectible/audit.

### US9 — Split cash + card reader (S3-09) (P1)

PS5 3 players 14:00–15:45 = `280000`. Add cash `200000` and card reader `80000` via `cp-layer`. Confirm succeeds. Invoice has 2 payment lines.

**Independent test**: two payment modals + DB payment-line count/methods/amounts.

### US10 — Card-to-card pending then confirm (S3-10) (P1)

Normal PC 14:00–15:00 = `80000`, paid via `#addC2cLineBtn` to an active destination card with last-4 `1234`. Station `Free`, payment `Pending` in `#pendingC2cList`. Operator confirms in UI → `Confirmed`/`Settled` and audited.

**Independent test**: C2C modal + pending list confirm + DB status.

### US11 — PC logout bills (S3-11) (P1)

Normal PC 14:00–15:00 stopped by logout → tile `Waiting for payment` (`80000`), click opens `#bill` (`80000`), confirm cash → `Free`. VIP PC 02:00–03:00 → `#bill` (`130000`), confirm cash → `Free`.

**Independent test**: machine stop seed + UI bill confirm for both stations.

### US12 — Dead PC auto-close (S3-12) (P1)

Normal PC started 14:00, last checkpoint 15:00, auto-closed 15:10 → tile `Waiting for payment` (`80000`), click opens `#bill` showing `80000`. Confirm cash → `Free`. Persisted pending bill / stop reason is `auto-close`.

**Independent test**: sweep seed + UI bill + DB `StopReason`.

### US13 — Manual-settle queue A / B / future reject (S3-13) (P1)

Normal PC with rejected checkpoint appears in `#manualSettleList`. (A) option A → `#bill` `80000` (audited). (B) second session option B end `15:30` → `#bill` `120000` (audited). (C) future end time → UI error, no bill opened.

**Independent test**: three independent facts, one per option.

### US14 — Invoice permissions and void (S3-14) (P1)

Operator loads yesterday's invoice in `#invoicePanel` → read-only `#invoiceDetail`, `#voidInvoiceBtn` hidden; direct void API → `403`. Manager loads invoice → `#voidInvoiceBtn` visible; empty reason rejected; reason `ثبت اشتباه` → `Void` in UI and DB audit with before/after.

**Independent test**: two independent facts (Operator, Manager).

### US15 — No-account play (S3-15) (P1)

PS5 1 player started with no customer, 14:00–15:00 → open bill `110000`, add cash `110000`, confirm with no customer prompt blocking. Station `Free`, `CustomerId == null`.

**Independent test**: UI confirm + DB customer null.

---

## Functional requirements

- **FR-001 (AC-1, Q1=A)**: Stage 3 MUST add `tests/GameClub.Server.Tests/S3OperatorPanelBrowserE2eTests.cs` with explicit independent `[Fact]` browser E2E tests covering S3-01..S3-15, including S3-13 options A, B, and rejected future end, and S3-14 both Operator and Manager. `OperatorPanelE2eTests.cs` MUST stay untouched.
- **FR-002 (AC-2)**: Every scenario MUST log in through `#username`, `#pin`, `#loginBtn`, drive real DOM controls, and assert rendered UI state AND persisted backend DB/audit truth.
- **FR-003 (AC-3)**: The committed Stage 3 diff MUST touch `0` files under `src/**`.
- **FR-004 (AC-4)**: Tests MUST use `TestMutableClock`, a shared Chromium `IBrowser` via `IAsyncLifetime`, a fresh `IBrowserContext` + `IPage` per scenario, Playwright event-driven waits, zero `Task.Delay` / sleeps, zero `Skip=`, and MUST pass Release `-warnaserror`.
- **FR-005 (AC-5)**: Stage 3 MUST execute and revert representative RED demos listed in `plan.md` before claiming the lean test-only gate.
- **FR-006 (AC-6, Q2=A)**: `OperatorPanelE2eTests` and `S3OperatorPanelAcceptanceTests` MUST stay untouched and green. `Pr5OperatorPanelUiFlowTests` MUST stay untouched.
- **FR-007 (AC-7)**: Committed paths MUST stay inside the Lane A allow-list.
- **FR-008**: Dialogs MUST be driven through live `.cp-panel` / `#ss14GamePicker` DOM. Tests MUST NOT use `window.prompt` / `confirm` / `alert` or `page.Dialog`.
- **FR-009**: Cash scenarios MUST add the cash line through `#addCashLineBtn` and the live money `cpPrompt`, then click `#confirmBtn`. Split MUST also use `#addCardLineBtn`. C2C MUST use `#addC2cLineBtn` and fill destination card + reference `1234`.
- **FR-010**: Console Free-tile starts MUST complete the live `#ss14GamePicker` by leaving `بدون بازی خاص` selected and clicking `#ss14GameOkBtn`. After `ResetAsync`, `game_titles` is empty, so the picker still appears for consoles.
- **FR-011**: UI amount assertions MUST accept the live ASCII rendering of tile amounts and `#billDetail` money figures (`55000`, `91667`, `3333`, `95000`, …). Tests MUST NOT require Persian digits on those nodes.
- **FR-012**: S3-08 MUST click `#surchargeBtn` twice with no `cp-layer` wait. Live surcharge posts immediately with `reason: null`.
- **FR-013**: S3-12 UI MUST assert tile `Waiting for payment`, amount `80000`, and `#billDetail` collectible `80000`. The spec mark `auto-close` MUST be asserted on persisted `PendingBill.StopReason` (and/or bill JSON `stopReason`). `#billDetail` does not currently render `stopReason`; this lane MUST NOT change `src/**` to add that paint.
- **FR-014**: S3-04 MUST assert `#pauseBtn` has class `hidden` after clicking the Playing PC tile, then a direct pause call returns `409`, then after advancing the clock the live amount is greater than the pre-pause amount.
- **FR-015**: S3-13 option B MUST fill `#manualSettleList input[type=datetime-local]` with `2026-06-03T15:30` while the clock is 15:30 Tehran. Future-end MUST use clock 15:10 and end `2026-06-03T15:30`, then assert `#error` is non-empty, `#bill` stays hidden, and no invoice exists.
- **FR-016**: S3-14 Operator MUST assert `#voidInvoiceBtn` is hidden. Manager empty-reason MUST keep the invoice unvoided (UI required-field `دلیل باطل را وارد کنید.` and/or API `400`). Successful Manager void MUST use reason `ثبت اشتباه`, assert `#invoiceDetail` text `باطل شد.`, invoice `Status == "void"`, and `invoice.void` audit with before/after.
- **FR-017**: Tests MUST NOT use source-text, substring-of-asset, or regex proofs of `app.js` / `index.html`.
- **FR-018**: After login or clock changes that affect live amounts, tests MAY call `refreshGrid()` / `refreshManualSettle()` / `refreshPendingC2c()` through `page.EvaluateAsync`, then wait with Playwright locators. Default grid poll is 10s; tests MUST NOT sleep for that poll.
- **FR-019**: PC logout / checkpoint / dead-PC sweep MAY be seeded through the existing machine API (`X-Api-Key`) because the operator panel has no kiosk logout or sweep control. All operator-visible steps after that seed MUST be UI-driven.
- **FR-020**: Stage 1 MUST write only the five files under `specs/055-s3-per-scenario-ui-tests/` and MUST NOT open a PR.

### Worked examples (Tehran, pilot rates, rounding on, 5,000, up, counter amount only)

1. **S3-01**: PS5-1 1p start `2026-06-03 14:00`, observe `14:30` → tile `Playing` + `55000`. PC-FREE never used → `Free`, no amount.
2. **S3-02**: PS5-1 default 2p, tap Free at `14:00`, confirm picker → `SessionStatus.Open`, `PlayerCount == 2`, `StartedAtUtc` = 14:00 Tehran, `session.start` with `ActorUserId`.
3. **S3-03**: pause `14:30` amount `55000`; resume `14:50`; bill `15:20` collect `110000`.
4. **S3-04**: PC-1 Playing; `#pauseBtn` hidden; `POST` pause → `409`; at `14:40` live amount &gt; amount at `14:30`.
5. **S3-05**: PS5 2p `14:00`–`17:36` = `450000`; confirm at `17:40` still `450000`; `BilledToUtc` = 17:36 Tehran.
6. **S3-06**: open `15:00` `110000`; cancel; reopen `15:30` `165000`; one `bill.cancel`.
7. **S3-07**: `14:00`–`14:50` unrounded `91667`, rounding `3333`, collect `95000`.
8. **S3-08**: `450000` + two surcharges → collect `460000`, surcharge `10000`, two `bill.surcharge` rows.
9. **S3-09**: PS5 3p `14:00`–`15:45` = `280000`; Cash `200000` + CardReader `80000`; 2 payment lines.
10. **S3-10**: PC normal `80000` C2C last-4 `1234`; Pending then Confirmed.
11. **S3-11**: PC-N `80000`; PC-V `02:00`–`03:00` special-hours VIP `130000`.
12. **S3-12**: last checkpoint `15:00`, sweep `15:10`, amount `80000`, `StopReason == "auto-close"`.
13. **S3-13**: A `80000`; B `120000`; future end rejected.
14. **S3-14**: yesterday invoice; Operator read-only; Manager void `ثبت اشتباه`.
15. **S3-15**: no customer; cash `110000`; `CustomerId == null`.

---

## Live UI / backend nuances (Stage 3 MUST follow)

1. **SS-14 picker always opens for console Free tiles**, including the empty-catalog case after `ResetAsync`. Stage 0's "starts directly when none" is not what live `ss14StartConsoleStation` does.
2. **Tile amounts and `#billDetail` money figures are ASCII**. `ss14FmtToman` / `fa-IR` apply to other surfaces (segment clocks, some helpers). Do not assert Persian digits on `.tile` amount text or the `جمع … = …` line.
3. **`#surchargeBtn` has no modal**. Stage 0 wording "via cp-layer" does not match live `app.js`.
4. **Confirm auto-cash** exists when the draft is empty. New tests still add cash through `#addCashLineBtn` (FR-009) so the payment UI is actually driven.
5. **`#billDetail` does not render `stopReason`**. S3-12 "marked auto-close" is proven on persisted `StopReason` / bill JSON, matching existing HTTP acceptance.
6. **PR #146 expiry**: test host lifetime is 3650 days, so S3-14's yesterday invoice plus next-day login stays authenticated.
7. **S3-13 option B button label is English** `Bill to end time`; option A is Persian `صورتحساب تا چک‌پوینت`.
8. **datetime-local** values are local Tehran wall times without offset; `app.js` appends `:00+03:30`.
9. **`#invoiceNumber` is `type=number`**. Fill the decimal invoice number from DB.
10. **Manager void success** replaces `#invoiceDetail` with `باطل شد.` and does not reload the JSON dump.
11. **Existing `OperatorPanelE2eTests` S3-03** resumes and opens the bill through the operator HTTP client. New S3-03 MUST resume and open the bill through `#resumeBtn` and `#openBillBtn`.
12. **C2C destination `<select>` options** after the blank row use the card **id** as both value and label (`card-a`), matching `f5C2cCardItems`.
13. **Grid also contains `buffet-only`**. S3-01 assertions MUST target the seeded station ids, not "the only Free tile".
14. **`RegisterConsole` default-player PATCH** uses a live manager client; tests still pass an operator client argument as existing helpers require.

---

## Edge cases

- After pause, `#sessionActions` may still be visible; re-click the tile if a later step needs a fresh status.
- `#openBillBtn` is hidden for PC stations; waiting PC bills open by clicking the `Waiting for payment` tile.
- Manual-settle tile click only refreshes `#manualSettleList`; it does not open `#bill`.
- S3-13 A/B/C MUST use distinct station ids so queue rows do not collide if a fact seeds more than one row.
- Empty C2C destination is rejected by spec 050; S3-10 MUST select the active card.
- Operator `GET /api/operator/invoices/{n}` returns `readOnly: true`.
- Invoice numbers restart at 1 after `ResetAsync`.
- `WaitForSelectorAsync("#grid .tile")` after login is the ready signal; `#app` loses class `hidden`.
- Shared `[Collection("server")]` factory is not parallel; each fact MUST `ResetAsync` first.

---

## Out of scope

- Any `src/**` product change, including painting `stopReason` or skipping the SS-14 picker
- Editing `OperatorPanelE2eTests.cs` or `Pr5ReviewRound1BlockingTests.cs`
- Buffet, wallet, shifts, reports, kiosk, installer, `PackageRemoval*`
- New NuGet/npm packages or CI workflow changes
- Stage 1 implementation or PR

---

## Clarifications

**LOCKED** 2026-12-23 10:08 Tehran, `ask-wz66tq`, بن. **0 open questions.**

- **Standing model authorization:** صادق (`t2184u`, 2026-12-23) authorized running remaining issues on plain Auto.
- **Q1 = A (بن, 2026-12-23 10:08 Tehran, `ask-wz66tq`):** Place all 15 scenarios (`S3-01..S3-15`, including `S3-13` options A + B + future-end rejection, and `S3-14` both Operator read-only/hidden-void and Manager void/empty-reason rejection) together in new `tests/GameClub.Server.Tests/S3OperatorPanelBrowserE2eTests.cs`; leave `OperatorPanelE2eTests.cs` untouched.
- **Q2 = A (بن, 2026-12-23 10:08 Tehran, `ask-wz66tq`):** Leave `Pr5OperatorPanelUiFlowTests` untouched for minimal diff.

Live inspection of `wwwroot/operator/*` and `OperatorControllers.cs` on `21dc1fe9` found implementation nuances (picker, ASCII amounts, surcharge without modal, `stopReason` not painted). None of those require a `src/**` fix for this test-only lane, and none is an open business/product/Persian-copy question.

---

## Success criteria

- **SC-001**: New class contains independent browser facts covering S3-01..S3-15, including S3-13 A/B/future-reject and S3-14 Operator/Manager.
- **SC-002**: Each fact logs in through the panel UI and asserts UI + DB/audit.
- **SC-003**: Committed Stage 3 diff has zero `src/**` paths.
- **SC-004**: Zero `Skip=`, zero `Task.Delay`, Release `-warnaserror` 0W/0E, `ubuntu net10` green.
- **SC-005**: RED demos fail the matching browser fact, then revert cleanly.
- **SC-006**: `OperatorPanelE2eTests`, `S3OperatorPanelAcceptanceTests`, and `Pr5OperatorPanelUiFlowTests` remain untouched.
- **SC-007**: Lane A file fence holds.
- **SC-008**: Stage 1 push contains only the five spec files; no PR.
