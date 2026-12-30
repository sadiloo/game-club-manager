# Feature Specification: WebView2 Reports Verification Tests (MVP Step 3)

**Feature Branch**: `cursor/webview2-reports-test` (git); SpecKit dir `specs/023-webview2-reports-test`

**Created**: 2026-12-20

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Specs committed + pushed; **NO PR**.

**Input**: Locked Pre-Spec Behavioural Criteria (`/cursor/stores/bot/webview2-reports-test/criteria.md`, sha256 `844b951a596108698139c2efe092b2676161807293a3761c1b90357f821d010e`) — **G1..G4**, **AC-1..AC-6** verbatim. Lane 2 / MVP Step 3.

**Base commit**: `e3cd3ffc30c1567ebc7c1eb26def7420e8990304` (`main`)

**Scope fence (test-only — ZERO overlap with PR #113)**:
- **Allow**: `tests/GameClub.Shell.Windows.IntegrationTests/**`; this `specs/023-webview2-reports-test/**`.
- **Forbidden**: **0 `src/**`** (unless a genuine WebView2 rendering/JS defect is discovered and explicitly escalated & approved); **0 EF migrations**; **0** `src/GameClub.Server/wwwroot/operator/**`; **0** `src/GameClub.Billing/**`; **0** edits to `scripts/windows/ci-shell.ps1` or `.github/workflows/ci.yml` (new tests auto-discovered via `[Trait("Category", "WindowsShell")]` under existing filter `Category=WindowsShell&Category!=ShellBlankRaceCiProof`).
- **Out of scope**: Printing / print preview / `Ctrl+P` report printing (owner ruling 2026-12-01). PR #113 (`Wallet-Rounding Removal + PC Overshoot Write-Off Cap`) paths are never touched.

**Product / UX**: No new operator-facing copy, panels, or screens. This lane only **verifies** already-shipped Manager reports + shift-close preview behaviour inside real Shell WebView2 against live `CheckpointServer`.

---

## Goal

Prove, on Windows CI (`windows-2022 shell`), that the live WPF Shell `PanelWebView` / `CoreWebView2` operator panel correctly renders Manager daily/monthly income reports and shift-close preview (pending card-to-card + gift separation), enforces Operator role boundaries (UI + HTTP 403), stays Persian/RTL with zero console/JS/native-dialog noise, and tears down cleanly — using behavioural DOM/API assertions only (no regex/source-text “proofs”, no Skip/fake-green).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `e3cd3ffc30c1567ebc7c1eb26def7420e8990304` |
| Criteria hash | **PASS** — sha256 `844b951a596108698139c2efe092b2676161807293a3761c1b90357f821d010e` |
| Feature dir | **PASS** — `specs/023-webview2-reports-test` |
| Git branch | **PASS** — `cursor/webview2-reports-test` |
| Goal already met on base? | **NO** — no WebView2 reports DOM verification suite under `tests/GameClub.Shell.Windows.IntegrationTests/**` |
| PR #113 overlap | **PASS** — allow-list is tests + this specs dir only |

### Observed `main` (`e3cd3ffc`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Operator UI selectors | `src/GameClub.Server/wwwroot/operator/index.html` — `#login`, `#username`, `#pin`, `#loginBtn`, `#app`, `#error`, `#shiftPanel`, `#closePreviewBtn`, `#closePreviewSummary`, `#reportsPanel` (heading `گزارش‌های مدیریتی`), `#repJy`, `#repJm`, `#repJd`, `#dailyIncomeBtn` (`درآمد روزانه`), `#monthlyIncomeBtn` (`درآمد ماهانه (شمسی)`), `#reportsOut` |
| Close-preview captions | `app.js` `closePreviewMutedCaptionLines` → `#closePreviewPreviewLine`, `#closePreviewPendingCaption` (`در انتظار تأیید: …`), `#closePreviewReceivedCaption` (includes `هدیه داده‌شده`) |
| Daily render | `app.js` `renderIncomeSummary` → RTL table title `ستون‌های درآمد` + breakdowns `بر اساس ایستگاه` / `بر اساس اپراتور` / `کارت مقصد` |
| Monthly day table | `app.js` `im11aLoadMonthlyIncomeReports` / `im11aRenderIncomeMonthDayTable` → `.im11a-income-month-wrap`, heading `درآمد روزبه‌روز ماه`, 13 columns incl. `کارت‌به‌کارت در انتظار`, `جمع` row |
| Role gate UI | `app.js` toggles `#reportsPanel` `.hidden` when not Manager/Owner |
| APIs | `GET /api/operator/reports/income/daily` (`OperatorReportsController`); `GET /api/operator/reports/income/monthly-days` (`OperatorIncomeMonthDaysController` → `IncomeMonthDayTable`); `GET /api/operator/shift/close/preview`; role 403 via `OperatorReportingService` / `IncomeMonthDayTable.EnsureAggregateReportAccess` |
| CI harness | `.github/workflows/ci.yml` job `windows-shell` / name `windows-2022 shell` → `scripts/windows/ci-shell.ps1`; filter from `scripts/windows/ci-shell-integration-filter.ps1` (`Get-CiShellIntegrationTestFilter` = `Category=WindowsShell&Category!=ShellBlankRaceCiProof`); inventory via `scripts/windows/shell-windowshell-inventory.ps1`; gate `Invoke-CiPhaseInventoryGate` (`scripts/ci/WinHarnessPhaseInventoryGate.ps1`) phase `dotnet-test-windows-shell` |
| CI users | `ci-shell.ps1` writes `InitialUsers` `manager`/`1234` (Manager) and `operator`/`1111` (Operator); `CHECKPOINT_SERVER_URL=http://127.0.0.1:5000`; `GAMECLUB_API_KEY` default `ci-test-key` |
| STA fixture | `Wpf/WpfStaApplicationCollection.cs` `[CollectionDefinition("windows-shell-sta")]`; `Wpf/WpfStaApplicationFixture.cs` `RunAsync` (closes windows; forbids `Application.Shutdown` / `MainWindow.ExitShell` for later tests) |
| Existing WebView2 patterns | `ShellWebViewChromeTests`, `ShellPlanAIntegrationTests`, `ShellPanelNavigationFailureTests` (`ExecuteScriptAsync`, `FindName("PanelWebView")`, `PanelCoreWebView2ForTests`, `AfterWirePanelWebViewForTests`); `Shell/ShellCiHttp.cs` live HTTP helper |
| No reports WebView2 suite yet | Confirmed — current WindowsShell tests cover chrome, navigation, poller, tray, placement — not reports DOM parity |

---

## Clarifications

### `/speckit.clarify` — 2026-12-20

**0 open ambiguities** (business / technical / Persian UI copy).

Rationale: Locked `criteria.md` already pins every selector, Persian label, role boundary, API contract, pending caption (`در انتظار تأیید`), gift separation (`هدیه داده‌شده`), CI filter/gate, teardown rules, RED-demo shape (`t1566`), and printing out-of-scope. No `[NEEDS CLARIFICATION]` markers remain.

No `clarify-questions.md` produced. Proceed to `/speckit.plan`.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G1** | Exact-SHA CI must stay 5/5 green including `windows-2022 shell` inventory gate | **G1** + **SC-001** — new tests Trait `WindowsShell`; `Invoke-CiPhaseInventoryGate` `Executed == Discovered`, `Failed == 0`, `Skipped == 0` |
| **G2** | Assertions must be able to fail RED (no fake-green) | **G2** — one verified RED demo (perturb DOM parity / inject console error / break role gate); no app-code mutant matrix; no 20× soak |
| **G3** | Regex/source-text tests are not behavioural proof | **G3** / **FR-011** — live `CheckpointServer` + real `MainWindow` DOM only |
| **G4** | Skip / missing-WebView2 soft pass / swallowed failures | **G4** / **FR-012** — hard fail; try/finally teardown; no `Skip=` |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Manager reports access & Operator boundary (Priority: P1)

As CI / QA, logging into the real Shell WebView2 as `manager`/`1234` must reveal `#reportsPanel` and interactive report controls; logging in as `operator`/`1111` must keep reports hidden and HTTP report fetches from that session must return **403**.

**Why this priority**: Role boundary is the first safety gate for managerial financial data.

**Independent Test**: New `[Collection("windows-shell-sta")]` `[Trait("Category", "WindowsShell")]` facts using `WpfStaApplicationFixture.RunAsync` + live `CHECKPOINT_SERVER_URL` (default `http://127.0.0.1:5000`).

**Acceptance Scenarios**:

1. **Given** Shell panel navigated to operator UI, **When** Manager submits `#username`/`#pin`/`#loginBtn`, **Then** `#app` is visible and `#reportsPanel` loses `.hidden`, with `#dailyIncomeBtn`, `#monthlyIncomeBtn`, `#repJy`, `#repJm`, `#repJd`, `#reportsOut` interactive (**AC-1**).
2. **Given** Operator login in real WebView2, **When** UI is inspected, **Then** `#reportsPanel` stays hidden (`.hidden` / non-visible computed display) (**AC-1**).
3. **Given** Operator WebView2 session cookies, **When** `fetch('/api/operator/reports/income/daily?...')` or `fetch('/api/operator/reports/income/monthly-days?...')` runs inside the page, **Then** HTTP **403** (**AC-1**).

---

### User Story 2 — Daily income DOM numeric parity (Priority: P1)

As Manager, clicking `درآمد روزانه` for a seeded Jalali working day must render the RTL `ستون‌های درآمد` table (11 columns) with **exact integer Toman parity** vs seeded/API ground truth, including breakdown tables.

**Why this priority**: Core financial proof; fake numbers are unacceptable.

**Independent Test**: Seed via live HTTP APIs; Manager WebView2 flow; assert `#reportsOut` cells vs `GET /api/operator/reports/income/daily` (Gregorian query as UI/`jalaliToGregorian` does).

**Acceptance Scenarios**:

1. **Given** deterministic seeded play/buffet/cash/card-reader/card-to-card/gift-credit amounts on a known Jalali day plus API ground truth, **When** Manager sets `#repJy`/`#repJm`/`#repJd` and clicks `#dailyIncomeBtn`, **Then** `#reportsOut` shows `<table dir="rtl">` titled `ستون‌های درآمد` with headers `بازی`, `بوفه`, `خدمات`, `گرد کردن`, `خدمت ویژه`, `هدیه داده‌شده`, `شارژ کیف`, `دریافتی`, `نقد`, `کارتخوان`, `کارت‌به‌کارت` and every numeric cell matches API/seed (including zeros) (**AC-2**).
2. **Given** the same render, **When** breakdown tables are read, **Then** `بر اساس ایستگاه`, `بر اساس اپراتور`, and `کارت مقصد` reflect seeded station/operator/card totals (**AC-2**).

---

### User Story 3 — Monthly day-by-day table & filter switching (Priority: P1)

As Manager, monthly income must show summary + `.im11a-income-month-wrap` day table (13 columns) matching `monthly-days` API, and changing Jalali month must replace stale rows.

**Why this priority**: Ships the income-11a UI contract under real WebView2.

**Independent Test**: Same fixture; `#monthlyIncomeBtn`; switch empty month then back.

**Acceptance Scenarios**:

1. **Given** seeded Jalali month, **When** Manager clicks `#monthlyIncomeBtn`, **Then** `#reportsOut` shows monthly summary (`ستون‌های درآمد` matching `monthlyIncome`) plus `.im11a-income-month-wrap` / `درآمد روزبه‌روز ماه` / 13-column RTL table; seeded `{jy}/{jm}/{jd}` row and `جمع` match API cell-for-cell including `pendingCardToCardToman` when seeded (**AC-3**).
2. **Given** a different empty Jalali month, **When** Manager reloads monthly, **Then** `#reportsOut` updates to that month’s zero totals with **no stale prior-month rows**; switching back restores seeded day + `جمع` (**AC-3**).

---

### User Story 4 — Shift-close preview pending C2C & gift separation (Priority: P1)

As an operator/manager with an active shift containing cash/card-reader, pending card-to-card, and gift credit, `پیش‌نمایش بستن` must render the three muted caption lines with pending excluded from confirmed C2C and gift separated from cash/card received.

**Why this priority**: SHF-11 / gift accounting regressions are high-cost.

**Independent Test**: Seed shift payments; click `#closePreviewBtn` in `#shiftPanel`; assert `#closePreviewSummary` lines vs `GET /api/operator/shift/close/preview`.

**Acceptance Scenarios**:

1. **Given** seeded pending C2C (non-zero) and gift issued, **When** `#closePreviewBtn` is clicked, **Then** `#closePreviewPreviewLine`, `#closePreviewPendingCaption` (`در انتظار تأیید: {pending}`), and `#closePreviewReceivedCaption` (`هدیه داده‌شده` separated) match preview API (**AC-4**).

---

### User Story 5 — Persian/RTL + zero console/dialog noise (Priority: P2)

Across the full login → daily → monthly → filter switch → close-preview flow, document lang/dir and report tables stay `fa`/`rtl` with non-empty Persian headers (no mojibake), and installed WebView2 probes count zero `onerror` / `unhandledrejection` / `console.error` / `alert|prompt|confirm`; `#error` stays empty on valid Manager flows.

**Why this priority**: Catches silent JS breakage that green HTML snapshots miss.

**Independent Test**: `AddScriptToExecuteOnDocumentCreatedAsync` probe registered before navigation/login (via `AfterWirePanelWebViewForTests` / core before Navigate); assert counters == 0 (**AC-5**).

---

### User Story 6 — Clean teardown (Priority: P2)

Every test must leave the shared `windows-shell-sta` fixture healthy: close `MainWindow` only (never `Application.Shutdown` / `ExitShell`), release WebView2 children, and isolate seed data so later WindowsShell tests see a healthy `CheckpointServer`.

**Why this priority**: One toxic teardown fails the whole `windows-2022 shell` job.

**Independent Test**: `try/finally` + fixture `RunAsync` contract; unique station IDs / working dates (**AC-6**).

---

### Edge Cases

- Operator role: UI hidden **and** HTTP 403 (both required).
- Untouched income columns must render exact `0` (not blank / not omitted).
- Empty Jalali month after filter switch: zero totals, no stale seeded day row.
- Pending C2C must appear in pending caption and monthly pending column, never inflate confirmed C2C / cash / card-reader received.
- Gift credit must appear as `هدیه داده‌شده`, never folded into `cashReceived` / `cardReaderReceived`.
- Missing WebView2 runtime or server → hard failure (throw), never Skip / soft pass.
- Printing / Ctrl+P explicitly not asserted here.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1 Manager)**: Tests MUST log in as `manager`/`1234` inside real `PanelWebView` and assert `#reportsPanel` visible (no `.hidden`) with interactive report controls listed in AC-1.
- **FR-002 (AC-1 Operator)**: Tests MUST log in as `operator`/`1111` and assert `#reportsPanel` remains hidden; in-page `fetch` to daily and monthly-days MUST observe HTTP 403.
- **FR-003 (AC-2 Daily)**: Tests MUST seed deterministic financial data via live server HTTP APIs, obtain Manager API ground truth from `GET /api/operator/reports/income/daily`, drive `#dailyIncomeBtn`, and assert exact integer DOM parity for all 11 income columns plus breakdown tables.
- **FR-004 (AC-3 Monthly)**: Tests MUST drive `#monthlyIncomeBtn`, assert summary + `.im11a-income-month-wrap` 13-column day table + `جمع` vs `GET /api/operator/reports/income/monthly-days?year={jy}&month={jm}`, and prove empty-month filter switch then restore.
- **FR-005 (AC-4 Close preview)**: Tests MUST seed cash/card-reader + pending C2C + gift, click `#closePreviewBtn`, and assert the three `#closePreview*` muted lines match `GET /api/operator/shift/close/preview` semantics (pending excluded from confirmed; gift separated).
- **FR-006 (AC-5 RTL/JS)**: Tests MUST assert `document.documentElement.lang === "fa"` and `dir === "rtl"`, every report `<table dir="rtl">` with non-empty Persian headers (no `�`), and probe counters strictly 0 across the full flow; `#error` empty on valid Manager flows.
- **FR-007 (AC-6 Teardown)**: Every test MUST use `try/finally` under `WpfStaApplicationFixture.RunAsync`, close `MainWindow` only, never call `Application.Shutdown` or `MainWindow.ExitShell`, and isolate seeds (unique station IDs / working dates).
- **FR-008 (G1 CI)**: New tests MUST carry `[Collection("windows-shell-sta")]` and `[Trait("Category", "WindowsShell")]` so `ci-shell.ps1` discovers them via `Get-CiShellIntegrationTestFilterForExecution` and `Invoke-CiPhaseInventoryGate` for phase `dotnet-test-windows-shell` reports `Executed == Discovered`, `Failed == 0`, `Skipped == 0` on exact HEAD SHA (all 5 CI jobs green).
- **FR-009 (G2 RED demo)**: Implement stage MUST produce one verified RED demo proving a broken DOM/value/role/console contract fails the new assertions (ephemeral scratch or pre-final commit); no app-code mutation matrix; no 20× soak loops.
- **FR-010 (Harness)**: Tests MUST use live `CheckpointServer` (`CHECKPOINT_SERVER_URL`, `GAMECLUB_API_KEY`) and real `MainWindow` / `PanelWebView` / `CoreWebView2` (extend `ShellCiHttp` and/or add helpers under `tests/.../Shell/` + `Wpf/` only).
- **FR-011 (G3)**: MUST NOT use regex/file-text scanning of `app.js`/`index.html`/C# sources as behavioural proof.
- **FR-012 (G4)**: MUST NOT use `Skip =`, conditional early-return pass when WebView2/server missing, swallowed assertion/teardown exceptions, or empty `catch {}` hiding failures.
- **FR-013 (Fence)**: Implement diff MUST stay inside allow-list; MUST NOT edit `src/**`, migrations, `wwwroot/operator/**`, Billing, `ci-shell.ps1`, or `ci.yml` unless explicitly escalated.
- **FR-014 (Out of scope)**: MUST NOT add printing / print-preview / Ctrl+P report assertions.

### Key Entities

- **Shell WebView2 panel**: WPF `MainWindow.PanelWebView` hosting operator SPA.
- **Reports panel DOM**: `#reportsPanel` / `#reportsOut` income tables.
- **Shift close preview DOM**: `#closePreviewSummary` muted captions.
- **Income ground truth**: Daily + monthly-days JSON from CheckpointServer.
- **CI users**: `manager` (Manager) / `operator` (Operator).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Exact HEAD SHA shows **5/5** CI jobs green (`ubuntu net10`, `windows net48 and net10`, `windows-2022 kiosk integration`, `windows-2022 installer`, `windows-2022 shell`), with shell phase inventory `Executed == Discovered`, `Failed == 0`, `Skipped == 0`.
- **SC-002**: AC-1..AC-6 each have at least one failing-capable behavioural assertion against live DOM/API (proven by G2 RED demo once).
- **SC-003**: Zero `Skip=` attributes and zero soft-pass paths for missing WebView2/server in new tests.
- **SC-004**: Zero regex/source-text behavioural proofs in new tests.
- **SC-005**: Diff fence = only `tests/GameClub.Shell.Windows.IntegrationTests/**` + `specs/023-webview2-reports-test/**` (0 PR #113 path overlap).
- **SC-006**: After the suite, subsequent WindowsShell tests still run on the shared STA fixture (no Shutdown/ExitShell).

## Assumptions

- CheckpointServer in `ci-shell.ps1` already seeds CI users `manager`/`1234` and `operator`/`1111` and serves operator static files from the built server on `http://127.0.0.1:5000`.
- Existing operator SPA on base already implements the named selectors and Persian copy; this lane does not change them.
- Daily income API query params are Gregorian (UI converts via `jalaliToGregorian`); monthly-days uses Jalali year/month — tests must match those contracts when calling APIs for ground truth.
- Extending `ShellCiHttp` (or adding sibling helpers under `Shell/`) for Manager cookie + seed HTTP is preferred over inventing a second HTTP stack.
- Local private helpers such as `WaitForPanelWebViewAsync` / `UnquoteWebViewScriptString` in `ShellPanelNavigationFailureTests` may be duplicated or factored into a shared test helper **inside the same test project** (still under allow-list).
- Printing remains out of scope even though `ShellWebViewChromeTests.shell_ctrl_p_does_not_open_print_dialog` exists for chrome policy.

## Out of Scope

- Any `src/**` product fix (escalate if a real WebView2/JS defect is found).
- EF migrations; Billing; wwwroot edits; CI script/workflow edits.
- App-code mutant matrices / 20× soak loops.
- Print / print-preview / Ctrl+P report flows.
- Opening a PR in Stage 1 (push branch only).
