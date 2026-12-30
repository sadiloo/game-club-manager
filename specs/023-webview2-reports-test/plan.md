# Implementation Plan: WebView2 Reports Verification Tests (MVP Step 3)

**Branch**: `cursor/webview2-reports-test` | **Date**: 2026-12-20 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/023-webview2-reports-test/spec.md` (G1–G4, AC-1..AC-6; **0 open ambiguities**).

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/023-webview2-reports-test`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `e3cd3ffc30c1567ebc7c1eb26def7420e8990304`.

**Clarify**: **0 open ambiguities** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

Add **test-only** Windows Shell WebView2 integration coverage under `tests/GameClub.Shell.Windows.IntegrationTests/**` that drives the real `MainWindow` / `PanelWebView` / `CoreWebView2` against live `CheckpointServer` (CI users `manager`/`1234`, `operator`/`1111`) and proves AC-1..AC-6 with DOM + HTTP ground-truth assertions. Reuse existing STA collection, `WindowsShell` trait, `ShellCiHttp`, and WebView2 execute-script patterns. Auto-discover via existing `ci-shell.ps1` filter — **do not** edit CI scripts. Prove G2 with **one** verified RED demo (`t1566`). **Zero** `src/**`, migrations, wwwroot, Billing, or PR #113 overlap. Printing out of scope.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — `GameClub.Shell.Windows.IntegrationTests` **net48** (WPF + WebView2) |
| Primary types | NEW report verification test class(es) + HTTP seed/helpers under `tests/.../Wpf/` and `tests/.../Shell/`; reuse `WpfStaApplicationFixture`, `ShellCiHttp`, `MainWindow` test seams |
| Storage | Live CheckpointServer DB in CI (no migrations; isolate via unique station IDs / working dates) |
| Testing | xUnit 2.9.2 + Microsoft.NET.Test.Sdk; `[Collection("windows-shell-sta")]`; `[Trait("Category", "WindowsShell")]`; filter `Category=WindowsShell&Category!=ShellBlankRaceCiProof` |
| Target | Windows CI job `windows-shell` / display name `windows-2022 shell` (`scripts/windows/ci-shell.ps1`) |
| Constraints | Test-only fence; behavioural DOM/API only; no Skip/fake-green; no regex proofs; no print coverage; no CI file edits |
| Scale | Manager/Operator login + daily + monthly filter switch + close-preview + JS probe across one shared STA Application |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / UI / copy | **0 open** (criteria locked) | Use verbatim Persian labels + selectors from criteria / `index.html` / `app.js` |
| Printing | Out of scope | No Ctrl+P / print-preview tasks |
| CI discovery | Existing WindowsShell filter | New tests Trait only; never edit `ci-shell.ps1` / `ci.yml` |
| RED proof | `t1566` one verified RED demo | Ephemeral assert perturbation / injected console error / role-gate break — not app-code mutant matrix |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no product implement) | PASS |
| File fence tests + specs only (0 PR #113 overlap) | PASS |
| TDD / fail-capable asserts; G2 RED demo planned | PASS |
| Behavioural proof (live server + real WebView2) | PASS |
| No Skip / no fake-green | PASS |
| Auto CI discovery without workflow edits | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/023-webview2-reports-test/
├── spec.md       # Feature spec + clarify (0 ambiguities)
├── plan.md       # This file
├── tasks.md      # Ordered implement tasks
└── analyze.md    # Coverage / consistency verdict
```

### Tests (Stage 3 allow-list ONLY)

```text
tests/GameClub.Shell.Windows.IntegrationTests/
├── GameClub.Shell.Windows.IntegrationTests.csproj   # KEEP (edit only if new files need no extra refs)
├── Wpf/
│   ├── WpfStaApplicationCollection.cs               # KEEP — [CollectionDefinition("windows-shell-sta")]
│   ├── WpfStaApplicationFixture.cs                  # KEEP — RunAsync / CloseAllWindows / Shutdown guard
│   ├── ShellWebView2ReportsVerificationTests.cs     # NEW — AC-1..AC-6 facts (name may split suites)
│   ├── ShellWebView2ReportsDomHelper.cs             # NEW optional — ExecuteScript wait/login/DOM parse helpers
│   ├── ShellPanelNavigationFailureTests.cs          # READ-ONLY pattern source (WaitForPanelWebViewAsync / UnquoteWebViewScriptString)
│   ├── ShellPlanAIntegrationTests.cs                # READ-ONLY live CheckpointServer patterns
│   └── ShellWebViewChromeTests.cs                   # READ-ONLY WebView2RuntimePresent hard-fail pattern
├── Shell/
│   ├── ShellCiHttp.cs                               # EXTEND — Manager login cookie + report/seed HTTP helpers (or sibling)
│   └── ShellReportsSeedHttp.cs                      # NEW optional — deterministic income/shift seed via operator HTTP APIs
└── Seams/
    └── FakeShellSeams.cs                            # KEEP — ResetHarnessStatics via fixture
```

**Forbidden (explicit)**:
- `src/**` (Shell, Server, Billing, Kiosk, Guard, wwwroot)
- `src/GameClub.Server/Data/Migrations/**`
- `scripts/windows/ci-shell.ps1`, `scripts/windows/ci-shell-integration-filter.ps1`, `.github/workflows/ci.yml`
- Any PR #113 paths (`PaymentRounding`, `Accounts`, `MemberBillComposer`, `PcOvershootWriteOffCap` migration, wwwroot edits, etc.)

**Structure decision**: One primary xUnit class under `Wpf/` plus thin HTTP seed helpers under `Shell/`. Prefer extending `ShellCiHttp` over a second HTTP client stack. Factor shared DOM wait/login helpers into a small internal helper type if duplication with `ShellPanelNavigationFailureTests` would otherwise grow.

---

## Detailed design

### 1. Discovery & CI gate (no script edits)

- Annotate every new test class:
  - `[Collection("windows-shell-sta")]` (definition in `WpfStaApplicationCollection`)
  - `[Trait("Category", "WindowsShell")]`
- **Do not** add `ShellBlankRaceCiProof` trait.
- `scripts/windows/ci-shell-integration-filter.ps1` → `Get-CiShellIntegrationTestFilter` / `Get-CiShellIntegrationTestFilterForExecution` already returns `Category=WindowsShell&Category!=ShellBlankRaceCiProof`.
- `ci-shell.ps1` builds the integration project, inventories via `shell-windowshell-inventory.ps1 -Role Shell -Filter $shellFilter`, runs `dotnet test … --filter $shellFilter`, then `Invoke-CiPhaseInventoryGate -Name "dotnet-test-windows-shell" -Discovered $shellDiscovered -Executed … -Failed … -Skipped …`.
- G1 success: exact HEAD SHA **5/5** jobs green, including shell gate with `Executed == Discovered`, `Failed == 0`, `Skipped == 0`.

### 2. Fixture & WebView2 access

- Inject `WpfStaApplicationFixture`; body via `_fixture.RunAsync(async () => { … }, timeout)`.
- Create `new MainWindow(); window.Show();` then wait until `FindName("PanelWebView")` has non-null `CoreWebView2` and operator document ready (mirror `WaitForPanelWebViewAsync` / `ExecuteScriptAsync("location.pathname + '|' + document.readyState")` from `ShellPanelNavigationFailureTests`).
- Use `window.PanelCoreWebView2ForTests` and/or `AfterWirePanelWebViewForTests` for script injection.
- WebView2 missing → `throw new InvalidOperationException(...)` (same spirit as `ShellWebViewChromeTests`) — **never** `Skip`.
- Server missing / `ShellCiHttp.TryGetStationsOk() == false` → hard fail, not soft pass.

### 3. Document-created JS probe (AC-5) — before navigation/login

Register via `CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync` as early as possible after core exists (prefer `AfterWirePanelWebViewForTests` before first Navigate completes, or re-navigate after registration if required so counters cover login→reports→preview):

```javascript
window.__gcmWv2Probe = { onerror:0, rejection:0, consoleError:0, dialog:0 };
window.addEventListener('error', () => { window.__gcmWv2Probe.onerror++; });
window.addEventListener('unhandledrejection', () => { window.__gcmWv2Probe.rejection++; });
const ce = console.error.bind(console);
console.error = (...a) => { window.__gcmWv2Probe.consoleError++; return ce(...a); };
['alert','prompt','confirm'].forEach((k) => {
  const orig = window[k].bind(window);
  window[k] = (...a) => { window.__gcmWv2Probe.dialog++; return k === 'confirm' ? true : null; };
});
```

Assert all four counters `=== 0` at end of Manager happy path; also `document.documentElement.lang/dir` and report table `dir="rtl"` + Persian headers without `�`.

### 4. Login & role boundary (AC-1)

Drive DOM (not only HTTP):

```javascript
document.getElementById('username').value = '...';
document.getElementById('pin').value = '...';
document.getElementById('loginBtn').click();
```

Wait until `#app` visible / `#login` hidden. Manager: `#reportsPanel` without `.hidden`; controls present. Operator: `#reportsPanel` has `.hidden` (or computed display none). From Operator page context, `fetch` daily + monthly-days and assert `response.status === 403`.

### 5. Seeding & API ground truth (AC-2..AC-4)

- Extend `ShellCiHttp` (or `ShellReportsSeedHttp`) using `CHECKPOINT_SERVER_URL` + `GAMECLUB_API_KEY` and operator cookie login (existing `LoginOperatorAsync` uses `operator`/`1111`; add Manager login for report GETs).
- Seed deterministic station/session/settlement amounts for a chosen Jalali working day: play/buffet/services/rounding/surcharge/gift/wallet/cash/card-reader/card-to-card as required so **at least some columns are non-zero** and untouched columns stay 0.
- For close-preview: ensure active shift/period with cash + card-reader received, **non-zero pending** card-to-card, and **giftIssuedToman** distinct from cash/card received.
- Ground truth:
  - Daily: `GET /api/operator/reports/income/daily?year={gY}&month={gM}&day={gD}` (Gregorian — matches `app.js` `jalaliToGregorian` before fetch).
  - Monthly: `GET /api/operator/reports/income/monthly-days?year={jy}&month={jm}` (Jalali) — compare `monthlyIncome`, seeded day row, `total` / `جمع`, `pendingCardToCardToman`.
  - Preview: `GET /api/operator/shift/close/preview`.
- Prefer unique station IDs (e.g. `wv2-rep-{runId}-{n}`) to avoid collisions with other WindowsShell tests.

### 6. DOM numeric parity (AC-2 / AC-3)

- Set `#repJy`/`#repJm`/`#repJd` via script; click `#dailyIncomeBtn` / `#monthlyIncomeBtn`.
- Parse `#reportsOut` tables with `ExecuteScriptAsync` returning JSON (headers + cell text). Normalize Latin digit grouping (`toLocaleString("en-US")`) to `long` before compare — **exact integer parity**.
- Daily: table titled `ستون‌های درآمد` with the 11 headers from criteria; breakdown titles `بر اساس ایستگاه`, `بر اساس اپراتور`, `کارت مقصد`.
- Monthly: summary parity + `.im11a-income-month-wrap` / `درآمد روزبه‌روز ماه` / 13 headers including `کارت‌به‌کارت در انتظار`; day cell `jy/jm/jd`; final `جمع` row.
- Filter switch: change `#repJy`/`#repJm` to an empty month → click monthly → assert zero totals and absence of prior seeded day row → switch back → seeded row + totals reappear.

### 7. Close preview (AC-4)

- After Manager (or appropriate role that can open shift panel) has an active seeded shift, click `#closePreviewBtn`.
- Assert `#closePreviewSummary` contains three `<p class="muted">` nodes with ids/text per criteria matching preview JSON:
  1. `#closePreviewPreviewLine` — `مورد انتظار: نقد … | کارت‌خوان … | کارت‌به‌کارت تأییدشده … | مقصد: …`
  2. `#closePreviewPendingCaption` — `در انتظار تأیید: {pending}` (non-zero; pending **excluded** from confirmed)
  3. `#closePreviewReceivedCaption` — includes `هدیه داده‌شده {gift}` separated from cash/card-reader received

### 8. Teardown (AC-6)

- Always `try/finally` inside `RunAsync` body: `window?.Close()`.
- Never call `Application.Shutdown` or `MainWindow.ExitShell` (fixture already documents Shutdown poison).
- Settle/isolate seeded sessions/bills when feasible; unique IDs otherwise.
- Empty `catch {}` that swallows assertion/teardown failures is forbidden (fixture’s `CloseAllWindows` catch is pre-existing and out of edit scope unless required — new code must not copy that anti-pattern for asserts).

### 9. G2 one verified RED demo (`t1566`)

Before final clean GREEN commit (or on ephemeral `agent/scratch/*` / local mutation of the **test assertion** / temporary DOM expectation):

- Example RED shapes (pick one, record evidence):
  - Assert wrong expected Toman for a seeded column → test fails.
  - Force `console.error` during flow → AC-5 counter assert fails.
  - Expect Operator `#reportsPanel` visible → fails.
- **Not required**: app-code mutants, 20× loops, matrix.
- Revert RED perturbation; leave GREEN tests on the implement branch.

### 10. Out of scope / non-goals

- Printing / Ctrl+P (even though `ShellWebViewChromeTests` has chrome print-key coverage).
- Editing production SPA/server to “make tests green”.
- Changing inventory filter or inventing a new Trait category.

---

## Complexity tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| Live WebView2 + CheckpointServer (not jsdom) | Criteria G3 / AC-* require real Shell DOM | jsdom/Playwright-only cannot prove WPF `PanelWebView` wiring |
| HTTP seed helpers in test project | Need deterministic non-zero columns + pending/gift | Relying on ambient CI DB state is flaky and non-isolated |

---

## Implementation phases (see tasks.md)

1. **Helpers** — Manager HTTP + DOM wait/login/probe utilities under allow-list.
2. **RED facts** — Write AC-1..AC-6 tests expected to fail until seeds/DOM waits are complete; keep fail-capable.
3. **GREEN seeds + asserts** — Deterministic seed; parity; filter switch; preview; probe; teardown.
4. **G2 RED demo** — One verified failure evidence, then restore GREEN.
5. **G1 CI** — Exact-SHA 5/5 including `windows-2022 shell` inventory gate.

## Stop line

Stage 1 ends at `analyze.md` **PASS**. No test/product code in this commit beyond the four spec files. Implement waits for explicit approval.
