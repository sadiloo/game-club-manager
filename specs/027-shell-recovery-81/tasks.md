# Tasks: Issue #81 — PlanA offline-waiter empty/non-JSON guard

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/shell-recovery-81`  
**Status**: Stage 3 **implement** in progress / complete under ADJ-1..ADJ-3 (Stage 2 PLAN GO).  
**Rule**: Test-only TDD — ForceEmpty **RED** first (`t1566`), then GREEN guard + AC-3 dual evidence. Fence: `tests/GameClub.Shell.Windows.IntegrationTests/**` + `specs/027-shell-recovery-81/**` only. **0 `src/**`**, **0** Server/migrations/`.github/**`, **0** PR #117 overlap. **0** sleeps / timeout increases / `Skip` / log-only recovery. Cover **AC-1..AC-7** and **M-01..M-05**.

**ADJ (Stage 2 — mandatory)**:
- **ADJ-1**: `ForceEmptyResults(8)` remains armed in the **committed** test5 offline wait (reset in `finally`) — not a temporary RED harness.
- **ADJ-2**: `TryParseOfflineSample` extraction + mandatory WindowsShell unit tests (incl. M-02).
- **ADJ-3**: RED→GREEN evidence in `/cursor/stores/bot/shell-recovery-81/stage3-red-demo.md` (no mutant/scratch left in tree).

---

## Phase 0 — Gate (before any test edit)

- [x] T000 Confirm explicit `APPROVED: implement specs/027-shell-recovery-81` (or parent GO) before writing tests
- [x] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `src/**` edits from Stage 1
- [x] T002 [P] Confirm **0 open business questions** still holds; criteria sha256 `8092e4a4e4dde179ed1ca52ef9f20225c80e4e2ff794cf0c7c6c5da741937618` unchanged
- [x] T003 [P] Confirm base SHA `edc6ee2aa8d3c09b070c354d4539f8dbb46451c1` ancestry; confirm **0** planned overlap with PR #117 paths

---

## Phase 1 — RED (`t1566` ForceEmpty vs unguarded waiter)

**Purpose**: Prove AC-2 / M-01 — unmodified `WaitForPanelUnavailableOfflineAsync` throws `JsonReaderException` under empty samples.

- [x] T1.1 [P] Add `Wpf/PanelWebViewScriptSample.cs` with `ForceEmptyResults(int n)` (N≥8) + `Reset` / `TryConsumeForcedEmpty`
- [x] T1.2 **ADJ-1**: Wire ForceEmpty into the **committed** test5 offline wait (not temporary); reset in `finally`
- [x] T1.3 **ADJ-3**: Capture `JsonReaderException` ("does not contain any JSON tokens") on unguarded empty parse (`t1566`)
- [x] T1.4 [P] Record RED evidence at `/cursor/stores/bot/shell-recovery-81/stage3-red-demo.md`

**Checkpoint**: RED demonstrated on unguarded helper. No Skip. No timeout increase. No `src/**`.

---

## Phase 2 — GREEN helper (AC-1) + mandatory pure parse coverage (**ADJ-2**)

- [x] T2.1 Implement empty / whitespace / `"null"` / non-`{` / non-object / `JsonException` → continue poll via `TryParseOfflineSample`; success only on `data:` + offline `1` + title contains `پنل در دسترس نیست` (**AC-1**)
- [x] T2.2 [P] Keep poll `Task.Delay(300)` and existing caller timeouts; deadline still throws `InvalidOperationException("panel-unavailable offline page did not appear")` (**AC-7**)
- [x] T2.3 [P] **ADJ-2 mandatory**: `PanelOfflineSampleParse.TryParseOfflineSample` + `PanelOfflineSampleParseTests` (`[Trait("Category","WindowsShell")]`) covering not-ready cases, ready case, and **M-02**
- [x] T2.4 ForceEmpty(8) + guarded waiter path in test5; clear ForceEmpty in `finally` (**AC-2** / **ADJ-1**)

**Checkpoint**: AC-1/AC-2 green under ForceEmpty. M-01 kill path retained via unit + ForceEmpty in CI.

---

## Phase 3 — test5 recovery dual evidence (AC-3) + flap unchanged (AC-5)

**Target**: `shell_running_panel_transient_probe_ok_then_fail_avoids_offline_flash_loop`.

- [x] T3.1 Before `OperatorPageOk = true`, write recovery log baseline
- [x] T3.2 Inside existing 60 s recovery loop, set recovered only when **both** (a) log delta contains `nav-completed-panel-ok` **and** (b) pathname starts with `/operator/` and ends with `|complete` (**AC-3**). **Forbidden**: log-alone `recovered = true` (**M-03**)
- [x] T3.3 [P] Keep `Assert.True(recovered, "Expected one panel recovery before re-failing probe")` message; do not lengthen `recoverDeadline`
- [x] T3.4 [P] Leave flap phase and flash asserts / PresentOffline `[0,1]` / `PollerVisualStateForTests == Running` unchanged (**AC-5**)

**Checkpoint**: test5 requires dual recovery evidence; flap behaviour identical to base.

---

## Phase 4 — Product / harness verifies (AC-4, AC-6, M-04, M-05) — 0 src edits

- [x] T4.1 [P] Confirm `scripts/windows/ci-shell.ps1:110-160` still publishes + starts CheckpointServer — **no file edit** (**AC-4**)
- [x] T4.2 [P] Confirm FakeHttp `OperatorPageOk` remains probe-only (**AC-4**, **AC-6**)
- [x] T4.3 Run `PanelNavigationHttpOutcomeTests` → green (**M-04**, **AC-6**)
- [ ] T4.4 [P] Sibling `shell_running_panel_recovers_exactly_once_when_probe_turns_healthy` / nav-failure suite on real Windows CI (**M-05**) — deferred to Windows CI after push

**Checkpoint**: M-04 green on Linux; AC-4/AC-6 documented; M-05 left to Windows CI.

---

## Phase 5 — Mutants + fence + exact-SHA CI (`t1566` close)

- [x] V1 M-01 RED shape recorded (unguarded Parse empty → `JsonReaderException`); ForceEmpty retained in committed test5
- [x] V2 M-02 behavioural unit coverage (empty ⇒ false)
- [x] V3 Review-check M-03 (log-only recovery) — implement requires path+log; no log-alone path
- [x] V4 M-04 killed by existing tests (T4.3); M-05 on Windows CI
- [x] C1 Diff fence: only `tests/GameClub.Shell.Windows.IntegrationTests/**` + `specs/027-shell-recovery-81/**`
- [x] C2 Grep touched tests: no new sleeps, no timeout increases, no `Skip=`
- [ ] C3 Exact-SHA CI green under **t1566** — after push (develop opens PR)
- [x] C4 [P] Trailing LF / `CRLF=0` on touched files

**Checkpoint**: Gate closed locally — RED demo + GREEN + fence; CI after push.

---

## Phase 6 — Polish

- [x] T5.1 [P] Reconfirm Issue #81 classification remains TEST SEAM (0 product defect) — no `src` fixes
- [x] T5.2 [P] SC evidence attached in `stage3-red-demo.md`
- [x] T5.3 No implement PR from coding agent (`develop` opens PR after verifying push)

---

## Dependencies & execution order

- Phase 0 blocks all test work.
- Phase 1 RED before Phase 2 GREEN helper.
- Phase 3 AC-3 with Phase 2 (same file).
- Phase 4 verifies independent once M-04 filter runnable on Linux.
- Phase 5 after GREEN; C3 needs Windows CI.
- **ADJ-2** T2.3 is mandatory (not optional).

## Implementation strategy

1. Gate → ForceEmpty RED on unguarded empty parse (`t1566` evidence file).
2. Guard waiter via `TryParseOfflineSample` + permanent ForceEmpty(8) in test5 (**ADJ-1**).
3. Mandatory parse unit tests (**ADJ-2**).
4. Strengthen test5 recovery to log **and** pathname inside 60 s; leave flap alone.
5. Verify M-04 on Linux; rely on CI for WindowsShell + M-05.
6. Never edit `src/**`, Server, migrations, `.github/**`, or PR #117 files. No PR from this agent.
