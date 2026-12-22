# Tasks: SB #71 follow-ups (Issue #85)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) + [mutants.md](./mutants.md)  
**Branch**: `cursor/sb-71-followups`  
**Status**: Stage 2 — tasks authored. **STOP before `implement`.** **NO PR.**  
**Rule**: FULL-gate TDD under allow-list **only**. Stage 2 tree may contain **only** `specs/043-sb-71-followups/**`.  
Cover **AC-1..AC-14**, **OC-1..OC-10**, RED **R-1..R-7**, F14 mutants **F14-M1/M2/M3/M5**.  
Gate: exact-SHA Windows `shell-blank-race-checks` + `windows-2022 shell` green; required mutants KILLED; 27 needles; 20× 20/20.

### Implementation file fence (verbatim — Stage 3)

**Allowed**:
- `src/GameClub.Shell/MainWindow.xaml.cs`
- `src/GameClub.Shell/Shell/ShellSeams.cs`
- `tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPollerCloseRaceTests.cs`
- `tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPlanAIntegrationTests.cs` (or new `tests/GameClub.Shell.Windows.IntegrationTests/Wpf/*Recreate*Tests.cs`)
- `tests/GameClub.Shell.Windows.IntegrationTests/Seams/FakeShellSeams.cs`
- `scripts/windows/shell-close-abort-mutant-suite.ps1`
- `scripts/windows/shell-close-abort-stability-loop.ps1` (only if needed)
- `.github/workflows/shell-blank-race-checks.yml`
- `scripts/windows/shell-blank-race-pr-paths-guard.ps1`
- `specs/043-sb-71-followups/**`

**Forbidden**: any PR #132 files (`src/GameClub.Server/**`, `tests/GameClub.Server.Tests/**`, `specs/009-*`, `specs/041-*`), `installer/**`, Kiosk files, `.github/workflows/ci.yml`, `.github/workflows/scratch-ci.yml`.

No Skip; no retry; no `|| true`; no `continue-on-error`; no sleep-as-settle; no weakened/deleted asserts; no UI copy/layout; no push-to-main trigger.

---

## Phase 0 — Gate (before any src/test/script edit)

- [ ] T000 Confirm explicit Stage 3 GO / `APPROVED: implement specs/043-sb-71-followups` before writing production/test/script/workflow code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md` / spec fence; working tree has no accidental out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions**; **OC-1..OC-10** unchanged; criteria sha256 `67445724a4b094f6f84a11756a9aa8a87736fe29fcd9604463a9887536480c70` unchanged
- [ ] T003 [P] Confirm base SHA `3c52436136203f9127cdee5d2ecbdd189579d2e8` ancestry; ground-truth pins still match (recreate **1560–1638**, readers **1812–1834**, PreflightOnly **504–507**, decision **803–861**, paths **3–24**)
- [ ] T004 [P] Confirm review has locked [mutants.md](./mutants.md) F14 table (or record ADJ if review adjusts ids)

**Checkpoint**: Implement unlocked; fence + OC locks confirmed. No code yet.

---

## Phase 1 — RED-first gap demos on base (scratch optional)

**Purpose**: On base `3c524361` (+ demo only), show gaps before GREEN. Scratch-only / not committed.

- [ ] T1.1 [P] Scratch **R-5**: `-PreflightOnly` success leaves `$LASTEXITCODE` null
- [ ] T1.2 [P] Scratch **R-2**: forced missing-field `ReadPanelNavigated` returns false
- [ ] T1.3 [P] Scratch **R-6**: close during recreate awaits changes ready/wire on base
- [ ] T1.4 [P] Scratch **R-7**: paths omit `ShellSeams.cs`; guard passes without widen globs
- [ ] T1.5 [P] Follow **scratch-workflow rule**: separate `.ps1`/`.py` (no code in `run: |`); local `yaml.safe_load` before push; delete `agent/scratch/*` after capture; paste deletion evidence

**Checkpoint**: Gap evidence recorded (or skipped if already in criteria). No GREEN yet.

---

## Phase 2 — Test/script hardening without F14 product change (TDD)

**Allow-list**: `ShellPollerCloseRaceTests.cs`, `shell-close-abort-mutant-suite.ps1` (PreflightOnly + decision extract/self-test may start here), later observables in MainWindow for N2.

### N5 (OC-7, AC-11)

- [ ] T2.1 [US6] RED/confirm then remove `ConfigureAwait(false)` at `AwaitCompletedOrTimeoutAsync` / `TryAwaitSignalAsync` sites **1400, 1406, 1411, 1417, 1423** in `ShellPollerCloseRaceTests.cs`

### N4 (OC-5, AC-2)

- [ ] T2.2 [US3] RED **R-2**: demonstration that missing `_panelNavigated` / `_closed` / `_disposed` must fail loud
- [ ] T2.3 [US3] Change `ReadPanelNavigated`, `ReadMainWindowClosed`, `ReadPollerDisposed` to throw named precondition ids when `GetField` is null; keep present-field behaviour

### F-r25-2 (AC-3, AC-4, AC-5)

- [ ] T2.4 [US2] RED **R-3**: show panel probe / between-Close-and-MarkClosed probe uncounted on base arrangement
- [ ] T2.5 [US2] Update `HoldingCountingHttpProbeSeam` to count `TryGetPanelOk` post-close; call `MarkClosed()` immediately after `window.Close()` in r25 test; widen OBS to operator **and** panel counters == 0
- [ ] T2.6 [P] [US2] Confirm clean r25 + existing suite still green (no false red) (**AC-5**)

### N2 (AC-1)

- [ ] T2.7 [US2] RED **R-1**: add precondition assert site expecting read-only observable (fails until T2.8)
- [ ] T2.8 [US2] Add `internal bool RunningPanelLoadFailingForTests => _runningPanelLoadFailing;` in `MainWindow.xaml.cs`; assert `CLOSE_ABORT_PRECONDITION_NAV_ASYNC_NOT_LOAD_FAILING` immediately before post-close `NavigatePanelAsync`; confirm `NavigatePanelAsync-_closed` still KILLED on NAV_ASYNC_ENTER

### PreflightOnly (OC-8, AC-7)

- [ ] T2.9 [US4] RED **R-5** then replace PreflightOnly bare `return` with `exit 0` at `shell-close-abort-mutant-suite.ps1` **504–507**; do **not** touch `scratch-ci.yml`; verify `$LASTEXITCODE` 0 / bad needle 1

### F-r25-3 extract + self-test (OC-9, AC-6)

- [ ] T2.10 [US4] Extract real end-of-table decision into `Invoke-CloseAbortEndOfTableDecision` (or equivalent name); live suite path **calls** it (no duplicated logic)
- [ ] T2.11 [US4] Add `-SelfTest` cases: `EndOfTableSurvivor` (exit 1), `EndOfTableAllKilled` (exit 0), `EndOfTableAllowedEquivalent` (exit 0 for `NavigatePanelFromProbe-_closed` SURVIVED alone)
- [ ] T2.12 [US4] Wire three cases into ubuntu job `shell_blank_race_static_checks` in `.github/workflows/shell-blank-race-checks.yml`
- [ ] T2.13 [P] [US4] Optional: emptied `requiredKilled` breaks survivor self-test (**R-4** negative)

**Checkpoint**: Test/CI hardening green on its own where runnable; F14 product still open.

---

## Phase 3 — F14 recreate close-checks (Priority P1 / US1) 🎯 MVP app

**Allow-list**: `MainWindow.xaml.cs`, `ShellSeams.cs`, `FakeShellSeams.cs`, F14 test file, mutant suite, optional stability loop.

### Tests first (mandatory TDD)

- [ ] T3.1 [US1] RED **R-6**: add behavioural test `shell_recreate_panel_webview_aborts_when_closed_during_awaits` (name may vary) using deterministic seams; assert wire/ready/probe/log observables per **AC-8**
- [ ] T3.2 [P] [US1] Confirm existing `shell_browser_process_exit_recreates_operator_panel` remains the **AC-9** open-window control (will kill **F14-M5**)

### Seams + product

- [ ] T3.3 [US1] Add `ShellSeams.AfterRecreateCreateEnvironmentAsync` and `ShellSeams.AfterRecreateEnsureCoreWebView2Async` (`Func<Task>?`) with docs matching `AfterEnsureCoreWebView2Async`
- [ ] T3.4 [US1] Null both new seams in `FakeShellSeams` Install / RestoreProduction / ResetHarnessStatics
- [ ] T3.5 [US1] In `RecreatePanelWebViewAsync`: after CreateAsync await → await create seam → `if (_closed) return;` **before** BrowserProcessExited re-subscribe; after EnsureCoreWebView2Async await → await ensure seam → `if (_closed) return;` **before** Wire/ready/visibility/navigate (**OC-2**(a) — no placeholder)
- [ ] T3.6 [US1] GREEN T3.1; keep T3.2 green

### Product mutants (review-locked table)

- [ ] T3.7 [US1] Add suite rows **F14-M1**, **F14-M2**, (**F14-M3** if needed), **F14-M5** per [mutants.md](./mutants.md); each killed by T3.1 / T3.2 observables — not source regex alone
- [ ] T3.8 [P] [US1] If F14 test is a close-abort integration Fact, add its filter to `shell-close-abort-stability-loop.ps1`; otherwise document why loop unchanged

**Checkpoint**: F14 AC-8/AC-9 green; F14 mutants KILLED; zero UI change.

---

## Phase 4 — F16 paths + guard (US5)

- [ ] T4.1 [US5] Widen `.github/workflows/shell-blank-race-checks.yml` `pull_request.paths` with `src/GameClub.Shell/**`, `tests/GameClub.Shell.Tests/**`, `tests/GameClub.Shell.Windows.IntegrationTests/**` (**OC-4** — no push/main)
- [ ] T4.2 [US5] Update `shell-blank-race-pr-paths-guard.ps1` `$required` to require those globs; removing them fails guard (**AC-10**, **R-7**)

**Checkpoint**: Guard PASS with widen; FAIL without.

---

## Phase 5 — Paperwork (US6)

- [ ] T5.1 [P] [US6] Ensure [follow-ups.md](./follow-ups.md) records N1/F-r25-1 moved NAV_ASYNC_ENTER, N3/r21 allowed-equivalent, F-a/F-b dropped, #84 closed, #82 separate (**AC-12**, **OC-3**, **OC-6**)
- [ ] T5.2 [P] [US6] Update red-green / mutant notes in this feature dir after Stage 3 kills (do not invent kills in Stage 2)

**Checkpoint**: Paperwork complete.

---

## Phase 6 — Full verification + fence

- [ ] T6.1 Run targeted Windows integration filters for r25 + F14 + related close-abort Facts
- [ ] T6.2 Run full `GameClub.Shell.Tests` + `GameClub.Shell.Windows.IntegrationTests` on Windows CI path
- [ ] T6.3 Confirm race-checks: 27 needles `matchCount=1`, required rows KILLED, F-r25-3 self-tests, PreflightOnly exit 0, 20× 20/20 net48+net10, `-warnaserror` clean (**AC-13**)
- [ ] T6.4 `git diff --name-only <base>..HEAD` ⊆ allow-list; zero Lane 1 / installer / Kiosk / `ci.yml` / `scratch-ci.yml` (**AC-14**)
- [ ] T6.5 Final-newline / no CRLF on touched files

**Checkpoint**: FULL gate evidence ready for review/QA. Still **NO** merge without human GO.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 0**: Blocks all implement work
- **Phase 1**: Optional evidence; does not block Phase 2
- **Phase 2**: Test/script hardening; N2 observable may land with F14 MainWindow edits but prefer before F14 close-checks
- **Phase 3**: Depends on seams design; may share MainWindow.cs with T2.8 — sequence T2.8 before T3.5 if same file conflict
- **Phase 4**: Independent of F14 after workflow allow-list confirmed
- **Phase 5–6**: After behaviour complete

### Parallel Opportunities

- T2.1 (N5), T2.2–T2.3 (N4), T2.9 (PreflightOnly), T4.* (F16) can proceed in parallel (different files)
- T3.1 test authoring before T3.5 product
- T5 paperwork parallel with verification prep

### Within F14 story

1. RED behavioural test  
2. Seams + FakeShellSeams reset  
3. Product `_closed` returns  
4. GREEN test  
5. Mutant rows  
6. Stability filter if needed  

---

## Implementation Strategy

### MVP First (User Story 1 / F14)

1. Phase 0 GO  
2. Phase 3 TDD F14 only → validates FULL-gate core  
3. Then Phase 2 remainders + Phase 4–6  

### Incremental Delivery

1. Script/CI-only items (PreflightOnly, F-r25-3, F16) can land before or after F14 but **same PR** per **OC-1**  
2. Never split F14 to a second PR unless OC-1 is re-opened by بن  

### Scratch-workflow (when used)

- Separate script files; `yaml.safe_load`; delete scratch branches; no PR from scratch  

---

## Notes

- Stage 2 authored these tasks only — **no** `[x]` completion of implement tasks in this round  
- `[P]` = different files / no ordering dependency  
- `[USn]` maps to spec user stories  
- Exact F14 mutant source edits are in [mutants.md](./mutants.md) for review lock before Stage 3  
