# Feature Specification: Issue #81 — ShellPlanA `WaitForPanelUnavailableOfflineAsync` empty/non-JSON sample guard

**Feature Branch**: `cursor/shell-recovery-81` (git); SpecKit dir `specs/027-shell-recovery-81`

**Created**: 2026-12-20

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Specs committed + pushed; **NO PR**.

**Input**: Locked Criteria (`/cursor/stores/bot/shell-recovery-81/criteria.md`, sha256 `8092e4a4e4dde179ed1ca52ef9f20225c80e4e2ff794cf0c7c6c5da741937618`) — classification, root-cause proof, file fence, **AC-1..AC-7**, **M-01..M-05** verbatim. Lane 2 Stage 1 Spec Kit ONLY. GitHub Issue #81.

**Base commit**: `edc6ee2aa8d3c09b070c354d4539f8dbb46451c1` (`main`, merge of PR #116)

**Scope fence (Stage 3 — test-only)**:
- **Allow**: `tests/GameClub.Shell.Windows.IntegrationTests/**` — specifically `Wpf/ShellPlanAIntegrationTests.cs` + optional new `Wpf/PanelWebViewScriptSample.cs`; pure helper parsing unit tests **only if** they stay inside this same project fence; this `specs/027-shell-recovery-81/**`.
- **Forbidden**: **0 `src/**`** (incl. `src/GameClub.Shell/**`), **0** `GameClub.Server/**`, **0** migrations, **0** `.github/**`, **0** overlap with PR #117 (`cursor/operator-users-require-manager` — Server OperatorUsers / Manager role), **0** sleeps added, **0** timeout increases, **0** `Skip`, **0** weakening of AC-3 recovery checks.
- **Note**: criteria correctly records that test5 does **not** live under `tests/GameClub.Shell.Tests/**`; it lives in `GameClub.Shell.Windows.IntegrationTests`. Existing product-guard suite `tests/GameClub.Shell.Tests/PanelNavigationHttpOutcomeTests.cs` is **verify-only** (0 edits).

**Product / UX**: No new operator-visible copy, screens, or behaviour. Classification = **TEST SEAM / HARNESS GAP — 0 product defect**. Offline Persian title `پنل در دسترس نیست` is already shipped and only asserted, not rewritten.

**Stage 3 Gate Profile (`t1566` — test-only fast gate)**:
- **0** `src/**` edits → exact-SHA CI green.
- **1** verified RED demo proving `PanelWebViewScriptSample.ForceEmptyResults(8)` (or equivalent) fails with `JsonReaderException` on **unmodified** `ShellPlanAIntegrationTests.WaitForPanelUnavailableOfflineAsync`, and passes with the AC-1 guard.
- Existing **M-04** product guard `PanelNavigationHttpOutcomeTests` stays green (0 `src` change).

---

## Goal

Make PlanA's private offline waiter (`WaitForPanelUnavailableOfflineAsync`) treat empty, whitespace, `"null"`, and non-JSON `ExecuteScript` samples as "not yet" (keep polling inside the existing timeout; never throw `JsonException` / `JsonReaderException`), so WindowsShell **test5** `shell_running_panel_transient_probe_ok_then_fail_avoids_offline_flash_loop` stays deterministic under transient empty samples — without raising timeouts, adding sleeps, Skip, or weakening recovery evidence (must still require **both** `nav-completed-panel-ok` **and** `/operator/` + `readyState === "complete"`).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `edc6ee2aa8d3c09b070c354d4539f8dbb46451c1` |
| Criteria hash | **PASS** — sha256 `8092e4a4e4dde179ed1ca52ef9f20225c80e4e2ff794cf0c7c6c5da741937618` |
| Feature dir | **PASS** — `specs/027-shell-recovery-81` |
| Git branch | **PASS** — `cursor/shell-recovery-81` |
| Goal already met on base? | **NO** — PlanA helper still unguarded `JsonDocument.Parse(sample)` at `:1812` |
| PR #117 overlap | **PASS** — allow-list is Windows IntegrationTests + this specs dir only (no Server OperatorUsers paths) |

### Observed `main` (`edc6ee2a`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Classification | Issue #81 title/body started as possible product defect; locked criteria proves **test seam / harness gap**, 0 product defect |
| Scratch mis-harness | `scripts/ci/scratch-flakes-75-76-loop-test5-shell.sh` (@`6f30d775`) ran only `dotnet test` filter; never published/started `GameClub.Server`. Real CI `scripts/windows/ci-shell.ps1:110-160` publishes server, installs `CheckpointServer` on `127.0.0.1:5000`, waits for `/api/local/server-status` |
| Panel origin | `src/GameClub.Shell/Shell/ShellPaths.cs:8-9` `PanelOrigin = http://127.0.0.1:5000`, `PanelUrl = …/operator/`; `ShellSeams.ResolvePanelUrl` at `ShellSeams.cs:314` |
| Fake HTTP seam | `FakeShellSeams.Http.OperatorPageOk` (`FakeShellSeams.cs:54-72`) flips probe only; does **not** serve real WebView2 navigation |
| Product path (unchanged) | Poller 5 s (`ServerStatePoller.cs:36`) → `MainWindow.xaml.cs:172-175` → `TryRunningPanelProbeWhenDue` (`:795-806`) → backoff 5/10/30/30 (`PanelNavigationRetryPolicy.cs` / `PanelNavigationRetryBackoff`) → `TryRunningPanelProbeCoreAsync` (`:985-1024`) → `NavigatePanelFromProbe` → `TryStartLoopbackPanelNavigation(ResolvePanelUrl())` (`:1131-1132`) |
| Recovery log gate | `OnNavCompleted` (`MainWindow.xaml.cs:703-733`) emits `nav-completed-panel-ok` only when `ShouldRecoverFromPanelNavigation` (`:705`, `:1640-1645`) — while failing requires confirmed 2xx (`PanelNavigationHttpOutcome.cs:23-46`) |
| Sibling green in real CI | `shell_running_panel_recovers_exactly_once_when_probe_turns_healthy` (`ShellPlanAIntegrationTests.cs:1100-1175`) asserts exactly 1 `nav-completed-panel-ok` |
| **Bug under fix** | `WaitForPanelUnavailableOfflineAsync` (`ShellPlanAIntegrationTests.cs:1801-1823`) — unguarded `JsonDocument.Parse(sample)` at `:1812`; empty/`null` after `UnquoteWebViewScriptString` (`:2141-2156` → `""`) throws `JsonReaderException` ("input does not contain any JSON tokens") |
| Flap phase already tolerant | test5 flap sampling (`:1375-1415`) already treats empty + `JsonException` as non-fatal sample (`NoWebView`); flash asserts (`:1435-1439`) must stay unchanged (**AC-5**) |
| Sibling helper already guarded | `ShellPanelNavigationFailureTests.WaitForPanelUnavailableOfflineAsync` (`:1351-1375`) + `TryReadOfflineSampleObjectAsync` (`:1377-1410`) already skip empty / non-`{` / non-object samples |
| `ForceEmptyResults` | **Absent on base** — optional Stage 3 add `Wpf/PanelWebViewScriptSample.cs` (test-only; FIX `d9f70cab` shape) |
| M-04 suite | `tests/GameClub.Shell.Tests/PanelNavigationHttpOutcomeTests.cs` — `confirmed_recovery_requires_2xx_not_http_zero`, `http_zero_navigation_never_counts_as_panel_recovery`, `after_http_zero_failure_confirmed_2xx_clears_failing_state` |
| Forbidden FIX weakening | FIX `d9f70cab` set `recovered = true` on log alone when pathname lagged — **MUST NOT** be carried (**AC-3** / **M-03**) |

---

## Clarifications

### `/speckit.clarify` — 2026-12-20

**0 open business / product / UI questions.**

Rationale: Locked `criteria.md` § "Business / UI copy ambiguities: 0" plus full AC/M matrix. This is a test-harness JSON-sample guard. Offline Persian copy, recovery semantics, timeouts, and product `OnNavCompleted` rules are already fixed and only asserted. No operator-facing choice is introduced.

No `clarify-questions.md` produced. No `[NEEDS CLARIFICATION]` markers remain. Proceed to `/speckit.plan`.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-JSON** | PlanA offline waiter throws on empty/non-JSON `ExecuteScript` samples | **AC-1** / **AC-2** — treat as "not yet"; ForceEmpty RED→GREEN |
| **G-HARNESS** | Server-less scratch falsely looked like missing recovery | **AC-4** — test5 only where real `:5000` answers 2xx (`ci-shell.ps1`); FakeHttp alone never "proves" recovery |
| **G-WEAK** | FIX `d9f70cab` recovered on log alone | **AC-3** / **M-03** — require log **and** pathname/`complete`; no log-only fallback |
| **G-SCOPE** | Risk of editing product Shell / Server / CI | Fence + **AC-7** — 0 `src/**`, 0 migrations, 0 `.github/**`, 0 PR #117 overlap |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Offline waiter survives empty/non-JSON samples (Priority: P1)

As a WindowsShell maintainer running PlanA tests, when `ExecuteScriptAsync` transiently returns empty, whitespace, `"null"`, or non-JSON during document swap / BrowserProcessExited, `WaitForPanelUnavailableOfflineAsync` MUST keep polling inside the caller-supplied timeout and MUST NOT throw `JsonException`/`JsonReaderException`. It MUST return only when a parsed sample shows `protocol == "data:"`, `offline == "1"`, and title containing `پنل در دسترس نیست`.

**Why this priority**: Direct fix for Issue #81 / #75 shell flake root cause (**AC-1**).

**Independent Test**: Arm `ForceEmptyResults(N≥8)` before the offline wait in test5 (or a focused helper RED demo); unmodified helper → `JsonReaderException`; guarded helper → offline observed without throw (**AC-2**, **M-01**).

**Acceptance Scenarios**:

1. **Given** `WaitForPanelUnavailableOfflineAsync` receives empty / whitespace / `"null"` / non-JSON samples, **When** polling continues, **Then** samples are treated as "not yet" and no `JsonException` escapes (**AC-1**).
2. **Given** a well-formed sample with `data:` + offline `1` + title containing `پنل در دسترس نیست`, **When** parsed, **Then** the helper returns successfully (**AC-1**).
3. **Given** `ForceEmptyResults(8)` armed before the offline wait on the **unmodified** helper, **When** the wait runs, **Then** it fails with `JsonReaderException` (RED gate); with the guard, the same arming still reaches the real offline page (**AC-2**, **M-01**).

---

### User Story 2 — test5 recovery evidence stays strict (Priority: P1)

As a maintainer, after offline is observed and `FakeShellSeams.Http.OperatorPageOk = true`, test5's recovery phase MUST stay within the existing **60 s** bound and MUST require **both**:
(a) `nav-completed-panel-ok` in the log delta after the recovery baseline, and
(b) `location.pathname` starting with `/operator/` and `readyState` `"complete"`.
Setting `recovered = true` on the log alone (FIX weakening) is forbidden.

**Why this priority**: Prevents masking a real recovery miss and preserves product evidence (**AC-3**, **M-03**).

**Independent Test**: Review + behavioural assert both conditions in `shell_running_panel_transient_probe_ok_then_fail_avoids_offline_flash_loop` recovery loop (`:1343-1366` today pathname-only — strengthen without timeout increase). Sibling `shell_running_panel_recovers_exactly_once_when_probe_turns_healthy` (`:1100-1175`) remains green on real CI (**M-05**).

**Acceptance Scenarios**:

1. **Given** recovery baseline written and probe flipped healthy, **When** recovery succeeds, **Then** both log `nav-completed-panel-ok` **and** `/operator/`+`complete` are observed within 60 s (**AC-3**).
2. **Given** a mutant that accepts recovery on the log alone, **When** reviewed against AC-3, **Then** it is rejected (**M-03**, review-only under lean bar).

---

### User Story 3 — Real panel origin required; flap + product guards unchanged (Priority: P1)

As CI, test5 MUST run only where a real panel origin answers 2xx on `127.0.0.1:5000` (as `ci-shell.ps1:110-160` provides). Recovery MUST never be "proven" by FakeHttp alone. The flap phase (`:1375-1415`) and flash assertions stay unchanged; poller stays `Running` with no offline flash loop (**AC-4**, **AC-5**). Product invariant: probe-ok + non-2xx/failed real navigation MUST NOT emit `nav-completed-panel-ok` (**AC-6**); existing `PanelNavigationHttpOutcomeTests` keep killing http-0 / `IsSuccess=false` recovery (**M-04**).

**Why this priority**: Separates harness lies from product truth; keeps anti-flash and HTTP recovery invariants.

**Independent Test**: No CI-script edits; verify `ci-shell.ps1` still starts CheckpointServer; flap asserts unchanged; run `PanelNavigationHttpOutcomeTests` green; sibling recovers_exactly_once / nav-failure suite kill M-05 on Windows CI.

**Acceptance Scenarios**:

1. **Given** FakeHttp `OperatorPageOk=true` but no listener on `:5000`, **When** real WebView2 navigates, **Then** absence of `nav-completed-panel-ok` is expected product behaviour — not a product defect to "fix" in `src/**` (**AC-4**, **AC-6**).
2. **Given** flap sampling after re-fail, **When** empty/JSON-tolerant samples run, **Then** flash measure still passes and PresentOffline count stays in `[0,1]` (**AC-5**).
3. **Given** `IsConfirmedPanelHttpRecovery(true, true, 0)` or `IsSuccess=false`, **When** `PanelNavigationHttpOutcomeTests` runs, **Then** recovery is false (**M-04**).

---

### User Story 4 — No flake-masking hygiene (Priority: P2)

No sleeps added, no timeout increases, no `Skip`, no whole-test retries, no catch-and-ignore beyond AC-1's sample parse, no weakened asserts. PlanA suites P1–P9, OnNavCompleted-_closed, L1–L5, N1–N6 and NavigatePanelAsync-_closed stay untouched; **0 `src` diff** means every existing product kill still holds (**AC-7**).

**Why this priority**: Safety rail against reintroducing FIX-loop masking.

**Independent Test**: Diff fence + grep for new `Thread.Sleep`/`Task.Delay` increases/`Skip=` in touched tests; full WindowsShell discovery green on exact SHA.

---

### Edge Cases

- `UnquoteWebViewScriptString` already maps empty/`null` → `""` (`:2141-2156`); guard must handle `""` before `JsonDocument.Parse`.
- Whitespace-only and non-object JSON (e.g. `[]`, `true`) are "not yet", not offline observed (**M-02**).
- Treating empty as offline-observed early-return must fail flap / offline-not-observed asserts (**M-02**).
- Document swap / BrowserProcessExited producing ~8 empty samples (~2.4 s at 300 ms poll) must be survived inside existing timeouts (60 s offline wait in test5).
- Optional `ForceEmptyResults` arming must be test-local and not leak into later facts (reset in `finally`).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: `ShellPlanAIntegrationTests.WaitForPanelUnavailableOfflineAsync` MUST treat empty, whitespace, `"null"`, and non-JSON / non-object samples as "not yet", keep polling until the existing timeout, never throw `JsonException`/`JsonReaderException`, and return only on `protocol=="data:"` && `offline=="1"` && title contains `پنل در دسترس نیست`.
- **FR-002 (AC-2)**: With `PanelWebViewScriptSample.ForceEmptyResults(N≥8)` (or equivalent test-only arm) before the offline wait, test5 MUST still observe the real offline page; RED gate MUST show unmodified helper throws `JsonReaderException`.
- **FR-003 (AC-3)**: test5 recovery phase MUST keep the existing 60 s bound and require **both** (a) `nav-completed-panel-ok` in log delta after recovery baseline and (b) pathname starting with `/operator/` and `readyState` `"complete"`. MUST NOT set `recovered=true` on the log alone.
- **FR-004 (AC-4)**: test5 MUST run only where real panel origin answers 2xx on `127.0.0.1:5000` (ci-shell.ps1). Any scratch/loop that runs test5 MUST start the server the same way. Recovery MUST never be proven by FakeHttp alone. Stage 3 does **not** edit `ci-shell.ps1` (already correct); scratch scripts, if re-run, stay on scratch branches only.
- **FR-005 (AC-5)**: Flap phase (`ShellPlanAIntegrationTests.cs:1375-1415`) and flash assertions MUST remain behaviourally unchanged; poller MUST stay `ShellServerVisualState.Running` with no offline flash loop.
- **FR-006 (AC-6)**: With probe ok but real navigation non-2xx/failed, Shell MUST NOT emit `nav-completed-panel-ok` and MUST stay failing (`PanelNavigationHttpOutcome` + `MainWindow.xaml.cs:705`). **0 product code change** — verify via existing tests / sibling suites.
- **FR-007 (AC-7)**: MUST NOT add sleeps, increase timeouts, add `Skip`, retry whole tests, or catch-and-ignore beyond AC-1 sample parse; MUST NOT weaken asserts; MUST NOT touch P1–P9 / OnNavCompleted-_closed / L1–L5 / N1–N6 / NavigatePanelAsync-_closed beyond what AC-1/AC-3 require for test5 + helper.
- **FR-008 (M-01)**: Restoring unguarded `JsonDocument.Parse` in the PlanA waiter MUST go red under ForceEmpty (**t1566** RED demo).
- **FR-009 (M-02)**: Treating empty sample as "offline observed" (early return) MUST fail (offline-not-observed or flap assertions).
- **FR-010 (M-03)**: Accepting recovery on the log alone (drop pathname check) is a review-only AC-3 check under the lean bar.
- **FR-011 (M-04)**: `PanelNavigationHttpOutcomeTests` MUST remain green proving `IsConfirmedPanelHttpRecovery` false for http 0 / non-2xx / unsuccessful navigation (0 `src` edit).
- **FR-012 (M-05)**: Sibling `shell_running_panel_recovers_exactly_once_when_probe_turns_healthy` (`panelOkCount==1`) / nav-failure suite MUST continue to kill OnNavCompleted panel-ok without `ShouldRecoverFromPanelNavigation` on real Windows CI (0 `src` edit).
- **FR-013 (Fence / t1566)**: Stage 3 diff MUST stay inside `tests/GameClub.Shell.Windows.IntegrationTests/**` + this specs dir; **0 `src/**`**, **0** Server/migrations/`.github/**`, **0** PR #117 overlap. Gate = test-only fast gate (`t1566`): exact-SHA CI green + one ForceEmpty RED demo + M-04 still green.
- **FR-014 (Pattern reuse)**: Prefer mirroring the already-correct `ShellPanelNavigationFailureTests.TryReadOfflineSampleObjectAsync` empty/`{`-prefix/object guard when adapting PlanA (duplicate or shared helper **inside** the Windows IntegrationTests project only).

### Key Entities

- **PlanA offline waiter**: `ShellPlanAIntegrationTests.WaitForPanelUnavailableOfflineAsync` (`:1801-1823`).
- **test5**: `shell_running_panel_transient_probe_ok_then_fail_avoids_offline_flash_loop` (`:1321-1452`).
- **ForceEmpty seam (optional new)**: `Wpf/PanelWebViewScriptSample.cs` — test-only empty `ExecuteScript` injector.
- **Fake HTTP seam**: `FakeShellSeams.Http.OperatorPageOk` — probe only.
- **Product recovery gate**: `PanelNavigationHttpOutcome` + `MainWindow` OnNavCompleted `nav-completed-panel-ok`.
- **CI panel origin**: `CheckpointServer` on `http://127.0.0.1:5000` via `ci-shell.ps1`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001 (`t1566`)**: Exact HEAD SHA CI green with **0** `src/**` edits; WindowsShell inventory continues to discover test5; M-04 `PanelNavigationHttpOutcomeTests` green.
- **SC-002**: One verified RED demo: ForceEmpty(8) + unmodified PlanA waiter → `JsonReaderException`; after guard → GREEN offline observed.
- **SC-003**: AC-1..AC-7 and M-01..M-05 all mapped and satisfied without timeout increases / Skip / log-only recovery.
- **SC-004**: Diff fence = only `tests/GameClub.Shell.Windows.IntegrationTests/**` + `specs/027-shell-recovery-81/**` (0 PR #117 path overlap).
- **SC-005**: Flap flash asserts and PresentOffline bound unchanged vs base behaviour.

## Assumptions

- Real Windows CI (`ci-shell.ps1`) already provides a healthy `:5000` panel origin; Stage 3 does not edit that script.
- `UnquoteWebViewScriptString` empty→`""` behaviour remains; the fix guards **after** unquote, before parse.
- Optional `PanelWebViewScriptSample` is preferred for ForceEmpty RED/GREEN; if inlined, it must still be test-only and resettable.
- Pure parsing unit tests are optional and only allowed inside `tests/GameClub.Shell.Windows.IntegrationTests/**` (not `GameClub.Shell.Tests`, to keep fence = 0 edits outside Windows IntegrationTests + specs).
- Scratch CI loops, if ever re-run, belong on `agent/scratch/*` only and must start CheckpointServer like `ci-shell.ps1` (**AC-4**); they are not part of the main PR fence.

## Out of Scope

- Any `src/**` product change (including `MainWindow`, `PanelNavigationHttpOutcome`, poller, retry policy).
- Server / Billing / Kiosk / Guard / migrations / `.github/**`.
- PR #117 OperatorUsers Manager-role work.
- Carrying FIX `d9f70cab` log-only recovery weakening.
- Raising the 60 s recovery bound or offline wait timeouts.
- Opening a PR in Stage 1 (push branch only).
- `/speckit.implement` (stopped).
