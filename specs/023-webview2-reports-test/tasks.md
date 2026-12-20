# Tasks: WebView2 Reports Verification Tests (MVP Step 3)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/webview2-reports-test`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: Behavioural WebView2 tests first; fail-capable asserts; **one** G2 RED demo (`t1566`); then GREEN. Fence: `tests/GameClub.Shell.Windows.IntegrationTests/**` + `specs/023-webview2-reports-test/**` only. **0 `src/**`**, **0 migrations**, **0** `ci-shell.ps1` / `ci.yml`, **0** PR #113 overlap. Printing out of scope. No Skip / no regex proofs / no fake-green.

---

## Phase 0 — Gate (before any test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/023-webview2-reports-test` (or parent GO) before writing tests
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `src/**` edits from Stage 1
- [ ] T002 [P] Confirm **0 open ambiguities** still holds; criteria sha256 `844b951a596108698139c2efe092b2676161807293a3761c1b90357f821d010e` unchanged
- [ ] T003 [P] Confirm base SHA `e3cd3ffc30c1567ebc7c1eb26def7420e8990304` ancestry / no unintended merge of PR #113 paths into the implement diff

---

## Phase 1 — Shared helpers (allow-list only)

**Purpose**: HTTP seed + WebView2 DOM utilities reused by AC tests.

- [ ] T1.1 [P] Extend `tests/GameClub.Shell.Windows.IntegrationTests/Shell/ShellCiHttp.cs` **or** add `Shell/ShellReportsSeedHttp.cs` with Manager login cookie (`manager`/`1234`), Operator cookie reuse, and JSON GET helpers for `/api/operator/reports/income/daily`, `/api/operator/reports/income/monthly-days`, `/api/operator/shift/close/preview` using `CHECKPOINT_SERVER_URL` + `GAMECLUB_API_KEY`
- [ ] T1.2 [P] Add seed helpers that create unique station IDs and deterministic settled income (play/buffet/cash/card-reader/card-to-card/gift as needed) on a known Jalali working day, plus pending card-to-card + gift for close-preview (**AC-2..AC-4**)
- [ ] T1.3 [P] Add DOM helper (new `Wpf/ShellWebView2ReportsDomHelper.cs` or private methods) mirroring real patterns from `ShellPanelNavigationFailureTests` (`WaitForPanelWebViewAsync`, `UnquoteWebViewScriptString`, `ExecuteScriptAsync`) and hard-fail WebView2/server absence like `ShellWebViewChromeTests` (throw, never Skip)
- [ ] T1.4 [P] Add document-created probe installer using `CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync` via `MainWindow.AfterWirePanelWebViewForTests` / `PanelCoreWebView2ForTests` **before** login navigation coverage (**AC-5**)

**Checkpoint**: Helpers compile under net48 project; no product `src/**` changes.

---

## Phase 2 — RED / fail-capable tests (AC mapping)

**Harness**: `[Collection("windows-shell-sta")]` + `[Trait("Category", "WindowsShell")]` on `Wpf/ShellWebView2ReportsVerificationTests.cs` (split files allowed if clearer). Use `WpfStaApplicationFixture.RunAsync`. Expect failures until seeds/DOM waits land; never Skip.

### US1 — Role boundary — AC-1

- [ ] T2.1 [P] [US1] Manager login via `#username`/`#pin`/`#loginBtn` → `#app` visible; `#reportsPanel` without `.hidden`; `#dailyIncomeBtn`, `#monthlyIncomeBtn`, `#repJy`, `#repJm`, `#repJd`, `#reportsOut` interactive (heading `گزارش‌های مدیریتی`)
- [ ] T2.2 [P] [US1] Operator login → `#reportsPanel` remains `.hidden` / non-visible
- [ ] T2.3 [P] [US1] From Operator WebView2 session, `fetch` daily + monthly-days → HTTP 403

### US2 — Daily parity — AC-2

- [ ] T2.4 [US2] Seed day + Manager API ground truth; set Jalali inputs; click `#dailyIncomeBtn` (`درآمد روزانه`); assert `#reportsOut` RTL `ستون‌های درآمد` 11 headers/cells exact integer parity (incl. zeros)
- [ ] T2.5 [P] [US2] Assert breakdown tables `بر اساس ایستگاه`, `بر اساس اپراتور`, `کارت مقصد` match seeded/API totals

### US3 — Monthly + filter — AC-3

- [ ] T2.6 [US3] Click `#monthlyIncomeBtn` (`درآمد ماهانه (شمسی)`); assert summary vs `monthlyIncome`; `.im11a-income-month-wrap` / `درآمد روزبه‌روز ماه` / 13 columns; seeded `jy/jm/jd` row + `جمع` match API incl. `pendingCardToCardToman` when seeded
- [ ] T2.7 [US3] Switch `#repJy`/`#repJm` to empty month → monthly reload → zero totals, no stale seeded day row; switch back → seeded row + `جمع` restored

### US4 — Close preview — AC-4

- [ ] T2.8 [US4] Seed shift with cash/card-reader + pending C2C + gift; click `#closePreviewBtn` (`پیش‌نمایش بستن`); assert `#closePreviewPreviewLine`, `#closePreviewPendingCaption` (`در انتظار تأیید: …` non-zero, excluded from confirmed), `#closePreviewReceivedCaption` (`هدیه داده‌شده` separated) vs preview API

### US5 / US6 — Probe + teardown — AC-5 / AC-6

- [ ] T2.9 [P] [US5] Assert `lang==="fa"`, `dir==="rtl"`, report tables `dir="rtl"`, non-empty Persian headers without `�`; probe counters onerror/rejection/consoleError/dialog all 0 across full flow; `#error` empty on valid Manager path
- [ ] T2.10 [P] [US6] Every test `try/finally` closes `MainWindow` only; never `Application.Shutdown` / `ExitShell`; unique station/working-day isolation

**Checkpoint**: Tests exist, are discovered by `Category=WindowsShell`, and fail for the right reasons until GREEN seeds/waits complete. No `Skip=`.

---

## Phase 3 — GREEN stabilization

- [ ] T3.1 Complete seed HTTP so AC-2..AC-4 amounts are deterministic and non-flaky under `ci-shell.ps1` CheckpointServer
- [ ] T3.2 Stabilize WebView2 waits (panel ready, post-login, post-click render) without soft-pass timeouts that return green
- [ ] T3.3 Confirm numeric normalization handles `toLocaleString("en-US")` grouping while preserving exact integer equality
- [ ] T3.4 Diff fence check: only `tests/GameClub.Shell.Windows.IntegrationTests/**` + `specs/023-webview2-reports-test/**`

**Checkpoint**: Local/CI shell filter run can pass AC-1..AC-6 on a healthy agent.

---

## Phase 4 — G2 one verified RED demo (`t1566`)

- [ ] V1 Choose **one** RED shape (wrong expected Toman **or** injected `console.error` **or** broken Operator role expectation); run under WindowsShell filter; capture failing test name + log evidence under `specs/023-webview2-reports-test/` (or bot store path required by parent)
- [ ] V2 Revert RED perturbation; re-run → GREEN
- [ ] V3 Confirm **no** app-code mutant matrix and **no** 20× soak loops were used

---

## Phase 5 — G1 exact-SHA CI (5/5)

- [ ] C1 Push implement HEAD; confirm all five jobs green: `ubuntu net10`, `windows net48 and net10`, `windows-2022 kiosk integration`, `windows-2022 installer`, `windows-2022 shell`
- [ ] C2 On `windows-2022 shell`, confirm `Invoke-CiPhaseInventoryGate` phase `dotnet-test-windows-shell` logs `Executed == Discovered`, `Failed == 0`, `Skipped == 0`, and new report tests executed (not filtered out)
- [ ] C3 Confirm filter still sourced from `Get-CiShellIntegrationTestFilterForExecution` (`Category=WindowsShell&Category!=ShellBlankRaceCiProof`) with **no** edits to `ci-shell.ps1` / `ci.yml`

---

## Phase 6 — Polish

- [ ] T4.1 [P] Trailing LF / `CRLF=0` on touched files; clean `git status --porcelain` for intentional paths only
- [ ] T4.2 [P] Re-confirm printing / Ctrl+P **not** asserted; PR #113 paths untouched
- [ ] T4.3 Stop before claiming done until SC-001..SC-006 evidence is attached per parent process

---

## Dependencies & execution order

- Phase 0 blocks all test work.
- Phase 1 helpers before or with Phase 2 test authoring.
- Phase 2 AC tests before Phase 3 stabilization.
- Phase 4 RED demo after asserts exist; before final GREEN claim.
- Phase 5 CI proof after GREEN on HEAD.
- US1/US5/US6 helper+tests can proceed in parallel ([P]) once T1.3/T1.4 exist; US2/US3/US4 depend on seed helpers (T1.1/T1.2).

## Implementation strategy

1. Gate → helpers (`ShellCiHttp` / DOM / probe).
2. Author WindowsShell facts for AC-1..AC-6 (fail-capable).
3. Seed + stabilize → GREEN.
4. One G2 RED demo → revert → GREEN.
5. Exact-SHA 5/5 including shell inventory gate.
6. Never touch `src/**` or CI scripts unless escalated defect approval.
