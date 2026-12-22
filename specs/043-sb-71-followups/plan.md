# Implementation Plan: SB #71 follow-ups (Issue #85)

**Branch**: `cursor/sb-71-followups` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/043-sb-71-followups/spec.md` (**AC-1..AC-14**; RED **R-1..R-7**; **0 open clarify questions**; locked **OC-1..OC-10**). Locked criteria sha256 `67445724a4b094f6f84a11756a9aa8a87736fe29fcd9604463a9887536480c70`.

**Stage 2 status**: `plan` + `tasks` + `analyze` only. **STOP before `implement`.** **NO PR.** Stage 2 tree edits **only** `specs/043-sb-71-followups/**`.

**Base**: `main` `3c52436136203f9127cdee5d2ecbdd189579d2e8`.

**Clarify**: **0 open clarify questions**. `OC-1..OC-10` binding (see `spec.md`).

## Summary

**FULL gate** follow-ups for Issue #85 after SB #71. On base `3c524361`:

1. **F14/DEV-29 (app):** `RecreatePanelWebViewAsync` (**1560–1638**) checks `_closed` only at entry; after `CreateAsync` (**1610**) it re-subscribes `BrowserProcessExited` (**1611**) and after `EnsureCoreWebView2Async` (**1612**) it Wires / sets ready / may navigate — with no mid-await abort and no recreate seam (**OC-1**, **OC-2**(a), **OC-10**).
2. **F16:** `shell-blank-race-checks.yml` `pull_request.paths` (**3–24**) omit Shell seams and related tests; guard (**18–27**) does not require widened globs; **no** push-to-main (**OC-4**).
3. **N2 / F-r25-2 / F-r25-5:** r25 test lacks load-failing precondition; holding seam counts only operator probes; `MarkClosed()` at **1687** is after Close preconditions.
4. **N4 / N5:** three readers vacuous on missing fields; `ConfigureAwait(false)` at five await-helper sites.
5. **F-r25-3 / PreflightOnly:** end-of-table decision (**803–861**) has no ubuntu self-test; `-PreflightOnly` returns without `exit 0` (**504–507**).
6. **Paperwork:** N1 moved NAV_ASYNC_ENTER; N3/r21 allowed-equivalent kept; F-a/F-b dropped; #84/#82 separate.

Stage 3 implements inside the allow-list with mandatory TDD (RED test first), DDD/clean seams (test-only observables + `ShellSeams` gates; product code stays free of test reads), F14 product mutants, and FULL Windows CI proof.

## Technical context

| Item | Value |
| --- | --- |
| Language / TFM | C#; Shell net48 WPF + WebView2 on Windows CI; net10 unit where applicable |
| App | `src/GameClub.Shell/MainWindow.xaml.cs`, `src/GameClub.Shell/Shell/ShellSeams.cs` |
| Tests | `tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPollerCloseRaceTests.cs` (+ optional new recreate test file / PlanA edits); `Seams/FakeShellSeams.cs` |
| Scripts / CI | `shell-close-abort-mutant-suite.ps1`, optional `shell-close-abort-stability-loop.ps1`, `shell-blank-race-checks.yml`, `shell-blank-race-pr-paths-guard.ps1` |
| Gate profile | **FULL** — Windows Shell behaviour + mutants + 20×; ubuntu static for path guard + F-r25-3 decision self-test + PreflightOnly |
| Constraints | Zero UI copy; zero Lane 1; no `scratch-ci.yml` / `ci.yml`; no Skip/retry/sleep/weaken; deterministic seams only for F14 |
| Scale | Focused edits in Shell recreate path + close-abort tests/scripts/workflow |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **OC-1** | Keep F14 inside #85, FULL gate | App + mutant + 20× in same Stage 3 PR topic |
| **OC-2** | F14 option **(a)** close-checks only | Add two `_closed` returns only; **no** placeholder / Visibility / copy change |
| **OC-3** | F-a / F-b dropped | Record in follow-ups; no AC/tasks/code |
| **OC-4** | Widen `pull_request` paths only | Add globs; **no** `on.push` / `main` |
| **OC-5** | Fix all three readers | Named precondition throws in all three |
| **OC-6** | Keep r21 allowed-equivalent | Record; F-r25-3 third case must exit 0 |
| **OC-7** | Remove ConfigureAwait(false) | Edit five sites in helper |
| **OC-8** | Script `exit 0` only | Change PreflightOnly path; do not touch scratch-ci.yml |
| **OC-9** | Ubuntu static self-test on real decision | Extract function; three cases in static job |
| **OC-10** | Deterministic recreate seams | New `ShellSeams` Func&lt;Task&gt;? gates after recreate awaits |
| Clarify count | **0 open** | Implement AC text as locked |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 2 only (no implement) | PASS |
| File fence = allow-list; zero Lane 1 | PASS |
| TDD / fail-capable; RED R-1..R-7 planned | PASS |
| FULL gate → Shell src + Windows mutants/20× | PASS (justified by F14) |
| Zero UI copy / OC-2 (a) | PASS |
| No fake-green / no Skip / no weaken | PASS |
| Stage 2 push OK / **NO PR** | PASS |

## Complexity tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| FULL gate (touches `src/GameClub.Shell`) | **OC-1** keeps F14 in #85; recreate close-checks are product behaviour | Splitting F14 out would be lean-gate but contradicts locked OC-1 |
| New ShellSeams recreate gates | **OC-10** requires deterministic STA-holdable seams | Browser-process kill harness is timing-dependent (rejected by OC-10) |

---

## Project structure

### Documentation (this feature)

```text
specs/043-sb-71-followups/
├── spec.md          # Feature spec + clarify (0 open Qs) + OC-1..OC-10
├── plan.md          # This file
├── tasks.md         # Ordered TDD / gate tasks
├── analyze.md       # Coverage / consistency verdict
├── follow-ups.md    # N1 / N3 / F-a/F-b / #84 / #82 disposition
└── mutants.md       # Proposed F14 product mutants (review lock before Stage 3)
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Shell/
├── MainWindow.xaml.cs                 # EDIT — F14 close re-checks; read-only load-failing observable
└── Shell/ShellSeams.cs                # EDIT — AfterRecreateCreateEnvironmentAsync + AfterRecreateEnsureCoreWebView2Async

tests/GameClub.Shell.Windows.IntegrationTests/
├── Wpf/ShellPollerCloseRaceTests.cs   # EDIT — N2, N4, N5, F-r25-2; optional F14 test host
├── Wpf/ShellPlanAIntegrationTests.cs  # EDIT and/or NEW Wpf/*Recreate*Close*Tests.cs — F14 behavioural + AC-9
└── Seams/FakeShellSeams.cs            # EDIT — null new recreate seams on Install/Restore/Reset

scripts/windows/
├── shell-close-abort-mutant-suite.ps1           # EDIT — exit 0; extract decision; SelfTest cases; F14 mutant rows
├── shell-close-abort-stability-loop.ps1         # EDIT only if F14 test joins 20× filters
└── shell-blank-race-pr-paths-guard.ps1          # EDIT — require widened globs

.github/workflows/shell-blank-race-checks.yml    # EDIT — widen pull_request paths; ubuntu F-r25-3 step
```

**Forbidden**: PR #132 files, `installer/**`, Kiosk, `.github/workflows/ci.yml`, `.github/workflows/scratch-ci.yml`, any path outside the allow-list.

**Structure decision**: Prefer a dedicated F14 recreate-close test (new file or PlanA neighbour) that owns the recreate seams, plus F14 mutant rows in the suite. Keep r25 test changes in `ShellPollerCloseRaceTests.cs`. Extract end-of-table decision into a PowerShell function in the same suite script (real code path, not a copy) so ubuntu can invoke `-SelfTest EndOfTable*` without WebView2.

---

## Detailed design

### 1. F14 recreate close-checks + deterministic seams (OC-1, OC-2(a), OC-10, AC-8, AC-9)

**Today**: After **1610** CreateAsync the method always hits **1611** re-subscribe; after **1612** Ensure it always Wires (**1619**) and may navigate (**1632**). Initial path already aborts via seams + `_closed` (**247–255**, **277–280**).

**Implement (locked)**:
1. Add `ShellSeams.AfterRecreateCreateEnvironmentAsync` (`Func<Task>?`) awaited immediately after CreateAsync returns, **before** the new `_closed` check / before **1611** re-subscribe.
2. Add `ShellSeams.AfterRecreateEnsureCoreWebView2Async` (`Func<Task>?`) awaited immediately after EnsureCoreWebView2Async returns, **before** the new `_closed` check / before Wire.
3. Insert `if (_closed) return;` at both points (option **(a)** — no placeholder).
4. `FakeShellSeams` Install / RestoreProduction / ResetHarnessStatics null both new seams.
5. Behavioural test: arm seam → start recreate path (or recovery that calls it) → Close on STA while gate held → release → assert `PanelWebViewWireCountForTests` unchanged vs post-unwire baseline, `WebViewReadyForTests == false`, zero post-close HttpProbe (operator+panel), no `navigate-panel-async-enter` in log delta. Bounded waits only.
6. Keep `shell_browser_process_exit_recreates_operator_panel` green (**AC-9**).
7. Join the F14 test filter into `shell-close-abort-stability-loop.ps1` if it is a close-abort integration Fact (recommended for FULL gate).

**Proposed product mutants** (see [mutants.md](./mutants.md); review locks before Stage 3):

| ID | Exact edit intent | Killed by |
| --- | --- | --- |
| **F14-M1** | Delete post-CreateAsync `_closed` return | Close during CreateAsync seam → observes BrowserProcessExited re-subscribe and/or proceeds into Ensure side effects |
| **F14-M2** | Delete post-Ensure `_closed` return | Close during Ensure seam → Wire count increases / ready true / possible navigate enter |
| **F14-M3** | Delete **both** returns | Same observables as M1+M2; required if M1/M2 mask each other |
| **F14-M5** | Invert one check to `if (!_closed) return;` | Open-window recreate regression (`shell_browser_process_exit_recreates_operator_panel` fails) |

(MI-4 placeholder mutant **out of scope** — OC-2(a). MI-6 is test/observable, not product.)

### 2. N2 load-failing precondition (AC-1)

**Today**: Setter `SetRunningPanelLoadFailingForTests` (**361**); r25 test never reads `_runningPanelLoadFailing` before **1689**.

**Implement**: Add `internal bool RunningPanelLoadFailingForTests => _runningPanelLoadFailing;` (read-only; unused by product). In r25 test, immediately before `await window.NavigatePanelAsync()` (**1689**), assert false with message id `CLOSE_ABORT_PRECONDITION_NAV_ASYNC_NOT_LOAD_FAILING`. Clean + `NavigatePanelAsync-_closed` must still KILL on `NAV_ASYNC_ENTER` (no PRECONDITION/UNMATCHED/ABORTED).

### 3. F-r25-2 holding seam (AC-3, AC-4, AC-5)

**Today**: `TryGetPanelOk` pass-through (**2009–2010**); `MarkClosed()` at **1687** after Close preconditions.

**Implement**:
1. Count panel entries the same way as operator (increment total + post-close when `_closedMarked`).
2. Call `MarkClosed()` immediately after `window.Close()` / ForceExit restore (**1670–1671**), **before** post-close preconditions that currently sit between Close and **1687**.
3. OBS assert (**1699–1702**) requires **both** post-close operator and panel counters == 0; keep as non-needle OBS after NAV_ASYNC_ENTER.
4. Prove no false red on clean + 20× (**AC-5**).

### 4. N4 three readers (OC-5, AC-2)

**Today**: `field is not null && (bool)…` vacuity at **1812–1834**.

**Implement**: If `GetField` returns null, throw `XunitException` with named ids, e.g.:
- `CLOSE_ABORT_PRECONDITION_REFLECT_PANEL_NAVIGATED`
- `CLOSE_ABORT_PRECONDITION_REFLECT_MAIN_CLOSED`
- `CLOSE_ABORT_PRECONDITION_REFLECT_POLLER_DISPOSED`

Add a small demonstration (same assembly) that forces a missing-field path and observes the named failure. Present-field behaviour unchanged.

### 5. N5 ConfigureAwait removal (OC-7, AC-11)

Remove `.ConfigureAwait(false)` at **1400**, **1406**, **1411**, **1417**, **1423** only. No other await helper redesign.

### 6. F-r25-3 extracted decision + ubuntu self-test (OC-9, OC-6, AC-6)

**Today**: Decision inline **803–861**; SelfTest only MissingNeedle/BrokenBuild.

**Implement**:
1. Extract the real end-of-table logic into a function, e.g. `Invoke-CloseAbortEndOfTableDecision` (parameters: kill-table rows, requiredKilled list, allowedEquivalent map) that performs the same checks and returns/exits with the same messages (`check=required-killed`, `check=unexpected-survived`, PASS/FAIL). The suite’s live path **must call this function** (not a duplicate).
2. Extend `-SelfTest` ValidateSet with cases such as `EndOfTableSurvivor`, `EndOfTableAllKilled`, `EndOfTableAllowedEquivalent` (names exact in tasks).
3. Case matrix:
   - **Survivor**: required id (e.g. `NavigatePanelAsync-_closed`) `SURVIVED` → process exit **1**
   - **All required KILLED** (allowed-equivalent may be absent or KILLED) → exit **0**
   - **Allowed-equivalent only**: `NavigatePanelFromProbe-_closed` `SURVIVED`, all required `KILLED` → exit **0**
4. Add ubuntu `shell_blank_race_static_checks` step invoking the three cases via `pwsh -File … -SelfTest …` (no WebView2).
5. Optional negative: emptied `requiredKilled` must make survivor case go red if decision is broken (**R-4**).

### 7. `-PreflightOnly` exit 0 (OC-8, AC-7)

Replace bare `return` after `PREFLIGHT_ONLY exit (skipping mutant execution)` (**504–507**) with `exit 0`. Do **not** edit `scratch-ci.yml`. Failure path already `exit 1`.

### 8. F16 path widen (OC-4, AC-10)

**Exact PR path additions** (replace narrow Shell entries with globs; keep existing script/workflow/fixture entries that remain useful):

In `.github/workflows/shell-blank-race-checks.yml` `on.pull_request.paths`, ensure at least:
- `src/GameClub.Shell/**`
- `tests/GameClub.Shell.Tests/**`
- `tests/GameClub.Shell.Windows.IntegrationTests/**`

(These cover the omitted files: `ShellSeams.cs`, `ShellPanelLoadingHtml.cs`, `FakeShellSeams.cs`, `WpfStaApplicationFixture.cs`, `ShellPanelHttpSplitStub.cs`, `ShellEnsureWebViewClosedAbortTests.cs`, `ShellInitialPlaceholderReadyOrderTests.cs`, plus existing MainWindow / PollerCloseRace paths.)

**Do not** add:

```yaml
on:
  push:
    branches: [main]
```

Update `shell-blank-race-pr-paths-guard.ps1` `$required` to include the two (or three) widened globs so removing them fails the guard.

### 9. Paperwork (AC-12, OC-3, OC-6)

[follow-ups.md](./follow-ups.md) records N1/F-r25-1, N3/r21, F-a/F-b dropped, #84 closed, #82 separate.

### 10. TDD / DDD seam rules (mandatory)

- **RED first**: For every behaviour change, write/adjust the failing test (or RED demo) before product/script GREEN.
- **Seams**: Test-owned `ShellSeams` gates and internal read-only observables only; product never reads test observables; no timing kills for F14.
- **Proof**: Runtime asserts / exit codes / CI logs — never source-text regex as the sole kill proof for product mutants.
- **Non-weakening**: No Skip, retry, raised bound, exit-code rewrite, or deleted asserts.

### Scratch-workflow discipline (Stage 3, if scratch CI used)

- Keep demo/probe logic in separate `.ps1` / `.py` files; **never** embed non-trivial code in workflow `run: |` blocks.
- Before push, paste local `python -c 'import yaml; yaml.safe_load(open("…"))'` (or equivalent) output proving the scratch workflow YAML parses.
- Push only to `agent/scratch/<name>`; after verification delete the branch; paste `SCRATCH_BRANCH_DELETED` + `git ls-remote --heads origin 'agent/scratch/*'` empty evidence before any GO request.
- Do **not** open PRs from scratch branches; do **not** merge scratch.

---

## RED demos (Stage 3 evidence)

| ID | Base RED | Head GREEN |
| --- | --- | --- |
| **R-1** | No load-failing precondition / no read-only observable | Precondition present; race row KILLED |
| **R-2** | Missing-field reader returns false | Named precondition throw |
| **R-3** | Panel probe after Close / probe between Close and old MarkClosed uncounted | Counted; OBS covers both |
| **R-4** | No EndOfTable self-test | Survivor→1, all-killed→0, allowed-eq→0 on real decision |
| **R-5** | PreflightOnly `$LASTEXITCODE` null | `0`; bad needle `1` |
| **R-6** | Close during recreate awaits leaves ready/wire changed | Head stops (**AC-8**) |
| **R-7** | PR touching only ShellSeams does not match paths; guard OK without widen | Paths+guard require widen |

---

## Implementation phases (see tasks.md)

1. Setup / fence confirm (no code)
2. RED-first demos (scratch optional)
3. Test-only hardening (N4, N5, F-r25-2, N2 test assert) → then observable
4. F14 seams + close-checks + behavioural test + mutants (TDD)
5. Script/CI: PreflightOnly, F-r25-3 extract+self-test, F16 paths+guard, stability filter
6. Paperwork + full Windows verification
7. Fence diff audit

**STOP**: This Stage 2 plan does not implement any of the above.
