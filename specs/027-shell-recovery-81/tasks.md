# Tasks: Issue #81 — PlanA offline-waiter empty/non-JSON guard

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/shell-recovery-81`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: Test-only TDD — ForceEmpty **RED** first (`t1566`), then GREEN guard + AC-3 dual evidence. Fence: `tests/GameClub.Shell.Windows.IntegrationTests/**` + `specs/027-shell-recovery-81/**` only. **0 `src/**`**, **0** Server/migrations/`.github/**`, **0** PR #117 overlap. **0** sleeps / timeout increases / `Skip` / log-only recovery. Cover **AC-1..AC-7** and **M-01..M-05**.

---

## Phase 0 — Gate (before any test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/027-shell-recovery-81` (or parent GO) before writing tests
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `src/**` edits from Stage 1
- [ ] T002 [P] Confirm **0 open business questions** still holds; criteria sha256 `8092e4a4e4dde179ed1ca52ef9f20225c80e4e2ff794cf0c7c6c5da741937618` unchanged
- [ ] T003 [P] Confirm base SHA `edc6ee2aa8d3c09b070c354d4539f8dbb46451c1` ancestry; confirm **0** planned overlap with PR #117 paths

---

## Phase 1 — RED (`t1566` ForceEmpty vs unguarded waiter)

**Purpose**: Prove AC-2 / M-01 — unmodified `WaitForPanelUnavailableOfflineAsync` (`ShellPlanAIntegrationTests.cs:1801-1823`, parse at `:1812`) throws `JsonReaderException` under empty samples.

- [ ] T1.1 [P] Add optional `tests/GameClub.Shell.Windows.IntegrationTests/Wpf/PanelWebViewScriptSample.cs` with `ForceEmptyResults(int n)` (N≥8) that forces empty script samples for the next N reads; ensure reset API for `finally`
- [ ] T1.2 Wire ForceEmpty into a **temporary** RED harness around PlanA offline wait (test5 offline wait at `:1341` or a focused fact) **without** the AC-1 guard yet
- [ ] T1.3 Run under WindowsShell / scratch-equivalent with **real** `:5000` (same as `ci-shell.ps1:110-160`) → capture `JsonReaderException` ("input does not contain any JSON tokens") evidence for `t1566`
- [ ] T1.4 [P] Record RED evidence path (specs dir or `/cursor/stores/bot/shell-recovery-81/` per parent)

**Checkpoint**: RED demonstrated on unguarded helper. No Skip. No timeout increase. No `src/**`.

---

## Phase 2 — GREEN helper (AC-1) + optional pure parse coverage

- [ ] T2.1 Implement empty / whitespace / `"null"` / non-`{` / non-object / `JsonException` → continue poll in `WaitForPanelUnavailableOfflineAsync`; success only on `data:` + offline `1` + title contains `پنل در دسترس نیست` (**AC-1**, **FR-001**, **FR-014** — mirror FailureTests `TryReadOfflineSampleObjectAsync` `:1377-1410`)
- [ ] T2.2 [P] Keep poll `Task.Delay(300)` and existing caller timeouts; deadline still throws `InvalidOperationException("panel-unavailable offline page did not appear")` (**AC-7**)
- [ ] T2.3 [P] Optional: pure helper unit coverage **inside** `tests/GameClub.Shell.Windows.IntegrationTests/**` only (no `GameClub.Shell.Tests` edits) if extracted parse is pure
- [ ] T2.4 Re-run ForceEmpty(8) + guarded waiter → offline page observed; clear ForceEmpty in `finally` (**AC-2**)

**Checkpoint**: AC-1/AC-2 green under ForceEmpty. M-01 kill path retained for revert demo.

---

## Phase 3 — test5 recovery dual evidence (AC-3) + flap unchanged (AC-5)

**Target**: `shell_running_panel_transient_probe_ok_then_fail_avoids_offline_flash_loop` (`:1321-1452`).

- [ ] T3.1 Before `OperatorPageOk = true` (`:1343`), write recovery log baseline (same pattern as sibling `:1122-1125`)
- [ ] T3.2 Inside existing 60 s recovery loop (`:1344-1364`), set recovered only when **both** (a) log delta contains `nav-completed-panel-ok` **and** (b) pathname starts with `/operator/` and ends with `|complete` (**AC-3**). **Forbidden**: log-alone `recovered = true` (**M-03**)
- [ ] T3.3 [P] Keep `Assert.True(recovered, "Expected one panel recovery before re-failing probe")` message; do not lengthen `recoverDeadline`
- [ ] T3.4 [P] Leave flap phase (`:1375-1415`) and flash asserts (`:1435-1439`) / PresentOffline `[0,1]` / `PollerVisualStateForTests == Running` unchanged (**AC-5**)

**Checkpoint**: test5 requires dual recovery evidence; flap behaviour identical to base.

---

## Phase 4 — Product / harness verifies (AC-4, AC-6, M-04, M-05) — 0 src edits

- [ ] T4.1 [P] Confirm `scripts/windows/ci-shell.ps1:110-160` still publishes + starts CheckpointServer and waits for `/api/local/server-status` — **no file edit** (**AC-4**)
- [ ] T4.2 [P] Confirm FakeHttp `OperatorPageOk` (`FakeShellSeams.cs:54-72`) remains probe-only; recovery never asserted from FakeHttp alone (**AC-4**, **AC-6**)
- [ ] T4.3 Run `scripts/agent/test.sh tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj --filter "FullyQualifiedName~PanelNavigationHttpOutcomeTests"` → green (**M-04**, **AC-6**)
- [ ] T4.4 [P] Confirm sibling `shell_running_panel_recovers_exactly_once_when_probe_turns_healthy` (`:1100-1175`) and nav-failure suite remain in WindowsShell discovery for M-05 on real CI (0 edits unless a compile break from shared helper — then fix inside fence only)

**Checkpoint**: M-04 green on Linux; AC-4/AC-6 documented; M-05 left to Windows CI.

---

## Phase 5 — Mutants + fence + exact-SHA CI (`t1566` close)

- [ ] V1 Apply M-01 (unguarded parse) → ForceEmpty RED → revert → GREEN; keep evidence
- [ ] V2 [P] Reason M-02 (empty ⇒ offline observed) would fail offline-not-observed / flap; do not leave mutant in tree
- [ ] V3 [P] Review-check M-03 (log-only recovery) against AC-3 text; reject if present
- [ ] V4 [P] M-04 already killed by existing tests (T4.3); M-05 confirmed on Windows CI sibling/nav-failure
- [ ] C1 Diff fence: `git diff --stat` vs base shows **only** `tests/GameClub.Shell.Windows.IntegrationTests/**` (+ this specs dir if updated). **0 `src/**`**, **0** PR #117 paths (**FR-013**, **AC-7**)
- [ ] C2 Grep touched tests: no new sleeps, no timeout increases, no `Skip=` (**AC-7**)
- [ ] C3 Exact-SHA CI green under **t1566** test-only fast gate (0 `src/**`); WindowsShell runs test5 with real `:5000`
- [ ] C4 [P] Trailing LF / `CRLF=0` on touched files

**Checkpoint**: Gate closed — RED demo + GREEN + fence + CI.

---

## Phase 6 — Polish

- [ ] T5.1 [P] Reconfirm Issue #81 classification remains TEST SEAM (0 product defect) — no late `src` "fixes"
- [ ] T5.2 [P] Stop before claiming done until SC-001..SC-005 evidence attached per parent
- [ ] T5.3 No Stage 1 PR was opened; implement PR only after parent GO (outside this Stage 1 stop)

---

## Dependencies & execution order

- Phase 0 blocks all test work.
- Phase 1 RED before Phase 2 GREEN helper.
- Phase 3 AC-3 can proceed after or with Phase 2 (same file; avoid conflicting edits).
- Phase 4 verifies are independent of ForceEmpty once M-04 filter is runnable on Linux.
- Phase 5 after GREEN; C3 needs Windows CI.
- Optional T2.3 pure parse tests only after helper extraction shape is known.

## Implementation strategy

1. Gate → ForceEmpty RED on unguarded PlanA waiter (`t1566`).
2. Guard waiter (FailureTests pattern) → ForceEmpty GREEN.
3. Strengthen test5 recovery to log **and** pathname inside 60 s; leave flap alone.
4. Verify M-04 on Linux; rely on CI for WindowsShell + M-05.
5. Mutant evidence + fence + exact-SHA CI.
6. Never edit `src/**`, Server, migrations, `.github/**`, or PR #117 files.
