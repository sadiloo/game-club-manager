# Feature Specification: Guard restart tamper seam (Issue #80 / test4)

**Feature Branch**: `cursor/guard-restart-tamper-seam` (git); SpecKit dir `specs/045-guard-restart-tamper-seam`

**Created**: 2026-12-22

**Status**: Stage 3 — **IMPLEMENT** under **ADJ-1..ADJ-5** (`APPROVED: implement 045-guard-restart-tamper-seam`, `ask-qy5za2`). **NO PR** this turn (`develop` opens PR).

**Input**: Locked Stage 1 Criteria (`/cursor/stores/bot/briefs/guard-restart-tamper-seam/criteria.md`, sha256 `67cb2220c11453d8629810b8b4ad4ac549e7731ab4ecbd8d95719a05c3f3b697`) — **AC-1..AC-9**, **OC-1..OC-6** (locked by بن `2026-12-22 10:29 Tehran`, `ask-f43ylx`), gate **`t1566` lean**, Issue **#80**. Target fact: `internet_off_guard_process_restart_reasserts_before_pipe_ready`.

**Base commit (Stage 2 branch root)**: `ce9e46f6f63f338188e2023117d8f8f323252737` (`main`, Merge PR #134).

**Classification (Stage 3)**: **TEST-ONLY (`t1566` lean gate, `0 src/**`)**. Primary artifact evidence (AC-1) shows the DEV-28 failure is the test-owned single-shot tamper PowerShell exiting non-zero before guard2 starts — **not** a `src/GameClub.Kiosk.Guard/**` product defect. If Stage 3 discovers otherwise → **STOP** and escalate to بن for FULL gate (`MI-1..MI-4`).

**Scope fence (Stage 3 — planned)**:
- **Allow**:
  - `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/WindowsPcInternetGuardPersistenceIntegrationTests.cs`
  - New helper file(s) under `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/`
  - `specs/045-guard-restart-tamper-seam/**`
- **Forbidden**:
  - **`0 src/**`** (under OC-1 = A)
  - **`0 .github/workflows/**`**, **`0 scripts/**`** (including `scripts/agent/**`), **`0 .cursor/rules/**`**
  - **`0 specs/044-scratch-ci-hardening/**`** and any other test project (zero overlap with Lane 1 PR #135)
  - No reuse of unmerged r2 `FirewallTamperRaceGate` (`d0b767de`) or `tolerateNonZeroExit: true` retry (`d9f70cab`) (**OC-4 = A**)
  - No new sleeps / `Task.Delay` / `Start-Sleep` settles, raised timeouts, retries that hide failures, catch-ignore, `[Flaky]`/Skip, or weakened/removed asserts (**AC-4**)

**Product / UX**: No operator-facing, API, or Persian UI change. Guard early-OFF reassert-before-`pipe_ready` intent is preserved (**AC-5**).

**Stage 3 Gate Profile (`t1566` lean)**:
- Exact-SHA `ci.yml` green on PR head, including `windows-2022 kiosk integration` → `pc internet firewall integration` (**AC-8**)
- Deterministic RED on real Windows net48: **3** consecutive failures reaching the test body and failing on its own assertion/exception (**OC-5 = 3**, **AC-2**, **AC-3**)
- GREEN on real Windows CI with the seam still engaged / proving the ordering it guards (**AC-4**, **AC-5**)
- Sibling facts in the same file stay green (**AC-7**); `git diff … -- src/` empty (**AC-6**)

---

## Goal

Make test4 (`internet_off_guard_process_restart_reasserts_before_pipe_ready`) deterministic against the observed DEV-28 flake: a single-shot test-owned firewall tamper at `:192` that sometimes exits non-zero (`PowerShell exit 1`) before guard2 starts.

### Real root cause (ADJ-1)

After `early_reassert_off_lock_exit`, guard1's `reconcile_work` starts `apply_merged_off` (watchdog `10:04:06.297Z` on DEV-28) and that `apply_merged` never logs an end — guard1 is killed mid-reconcile by `taskkill /T /F`. Guard launches firewall scripts as `-EncodedCommand` (`InternetPowerShellLaunch`), so `StopOrphanedInternetPowerShell` (literal `Checkpoint Internet Off` command-line match) reports `killed=0`. The leftover / contended reconcile PowerShell then races the tamper at `:192`, which exits 1. The same signature appears on run `47216622833` (2026-12-03). **No Guard `src/**` product defect** — the race is harness ordering vs orphan encoded PowerShell.

### Stage 3 fix shape (ADJ-2..ADJ-5)

- **RED (ADJ-2):** handshake competing barrier that remove/re-adds `Checkpoint Internet Off` rules and sets profiles to **Block** (never `NotConfigured` like r2); engaged marker only after verified state; 3/3 `PowerShell exit N` from `:192` while engaged.
- **GREEN (ADJ-3):** before `:192`, event-wait on guard1's recorded PowerShell child process handles/exit so unfinished reconcile PS can no longer race; single-shot tamper + `:193` intact; no disable-barrier fake-green, no sleep/retry/`tolerateNonZeroExit`.
- **Lifecycle (ADJ-4):** barrier `using`/`try/finally`, stop by recorded PID, distinct early-exit + hang-guard messages.
- **Logs (ADJ-5):** emit guard1 reconcile window + observed/waited child PowerShell PIDs on RED and GREEN.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `ce9e46f6f63f338188e2023117d8f8f323252737` |
| Criteria hash | **PASS** — sha256 `67cb2220c11453d8629810b8b4ad4ac549e7731ab4ecbd8d95719a05c3f3b697` |
| Feature dir | **PASS** — `specs/045-guard-restart-tamper-seam` |
| Git branch | **PASS** — `cursor/guard-restart-tamper-seam` |
| AC-1 primary artifact | **PASS** — run `49509528141` artifact `16868140062` (`kiosk-windows-integration`) downloaded to `/tmp/dev28-artifact` (not committed) |
| OC-2 lock from AC-1 | **PASS** — **A** (`:192` tamper exit ≠ 0); see § Clarifications |
| Goal already met on base? | **NO** — single-shot `Run(TamperOpenEgressScript)` at `:192` still races; no handshake barrier |
| Lane 1 / PR #135 overlap | **PASS** — Stage 3 allow-list has **0** overlap with PR #135's 10 files |
| Business clarify | **PASS** — **0** open after AC-1 + OC-1..OC-6 |

### Observed `main` (`ce9e46f6`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Classification | **TEST-ONLY (`t1566` lean)** — Guard not running during `:177-193`; failure is test-owned tamper |
| Target fact | `WindowsPcInternetGuardPersistenceIntegrationTests.cs:135` — `internet_off_guard_process_restart_reasserts_before_pipe_ready` (`Timeout = 120_000`) |
| Tamper script | `TamperOpenEgressScript` `:77-79` — `Set-NetFirewallProfile … NotConfigured` + remove first `Checkpoint Internet Off` rule |
| Tamper call | `:192` — `WindowsIntegrationRunPowerShell.Run(TamperOpenEgressScript)` (throws on any non-zero exit; helper `:76-80`) |
| Sanity assert | `:193` — `Assert.True(TryTcp("1.1.1.1", 443, 3_000), "Sanity: profile tamper must temporarily open egress.")` |
| Pre-existing delays (out of scope) | `:182` `Task.Delay(500)`; `:250` 500 ms poll (**OC-6 = A** → follow-ups.md) |
| Collection | serial `pc-internet-firewall-windows`; `#if NET48` |
| Sibling tamper | `:317-318` must stay green (**AC-7**) |

---

## Clarifications

### `/speckit.clarify` — 2026-12-22

**0 open clarify questions.**

Rationale: `OC-1..OC-6` are pre-locked by بن (`2026-12-22 10:29 Tehran`, `ask-f43ylx`) and recorded verbatim below. **AC-1** primary evidence from artifact `16868140062` locks **OC-2 = A**. Criteria **AC-1..AC-9**, file fence, lean gate, and zero UI copy are fully specified. No new business/product ambiguity surfaced during specify (no pricing, Persian UI, operator policy, or API contract choice). No `[NEEDS CLARIFICATION]` markers remain. No `clarify-questions.md` produced. Proceed to `/speckit.plan`.

### Locked Open Choices (`OC-1..OC-6`) — verbatim

| OC | Locked | Text |
| --- | --- | --- |
| **OC-1** | **A** | Test-only seam under `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/**` (`t1566` lean gate; `src/**` diff must stay empty). |
| **OC-2** | **A** (was C → confirmed) | Confirm the exact DEV-28 failing line first (`AC-1`) from run `49509528141` artifact `16868140062` (`kiosk-windows-integration`) and lock A (`:192` tamper exit ≠ 0) vs B (`:193` egress stays closed) from that exact primary evidence. **Locked A.** |
| **OC-3** | **A** | Handshake-confirmed competing firewall state / barrier with an engaged marker the test waits for (no sleeps/timed holds). |
| **OC-4** | **A** | Do NOT reuse unmerged `r2` `FirewallTamperRaceGate` (`d0b767de`) or `tolerateNonZeroExit: true` retry fix (`d9f70cab`). |
| **OC-5** | **3** | 3 consecutive deterministic RED failures on real Windows net48 (reaching the test body, failing on its own assertion/exception), then GREEN on real Windows CI. |
| **OC-6** | **A** | Leave pre-existing `Task.Delay(500)` (`:182`) and 500 ms poll (`:250`) out of scope as a follow-up (`follow-ups.md`). |

### AC-1 primary evidence (verbatim) — run `49509528141` / artifact `16868140062`

**Sources (temporary, never committed):**
- `/tmp/dev28-artifact/kiosk-windows-pc-internet-firewall-console.log`
- `/tmp/dev28-artifact/kiosk-windows-pc-internet-firewall.trx`
- `/tmp/dev28-artifact/watchdog.log`

**Failing test:** `GameClub.Kiosk.Windows.IntegrationTests.Guard.WindowsPcInternetGuardPersistenceIntegrationTests.internet_off_guard_process_restart_reasserts_before_pipe_ready`  
**Duration:** ~20 s (`startTime=2026-12-15T10:03:51.4462479+00:00`, `endTime=2026-12-15T10:04:11.8679522+00:00`)

**Exact exception / assertion text:**
```text
System.InvalidOperationException : PowerShell exit 1. stderr: . script: Set-NetFirewallProfile -Name Domain,Private,Public -DefaultOutboundAction NotConfigured; Get-NetFirewallRule -Group 'Checkpoint Internet Off' | Select-Object -First 1 | Remove-NetFirewallRule -ErrorAction SilentlyContinue
```

**Exact stack (console + TRX):**
```text
at GameClub.Kiosk.Windows.IntegrationTests.Guard.WindowsIntegrationRunPowerShell.Run(String script, Boolean tolerateNonZeroExit) in …\WindowsIntegrationRunPowerShell.cs:line 78
at GameClub.Kiosk.Windows.IntegrationTests.Guard.WindowsPcInternetGuardPersistenceIntegrationTests.<internet_off_guard_process_restart_reasserts_before_pipe_ready>d__6.MoveNext() in …\WindowsPcInternetGuardPersistenceIntegrationTests.cs:line 193
```

**Tamper PowerShell:** exit code **1**; stderr **empty** (message shows `stderr: .` then the script text).

**Line attribution (OC-2 = A):**
- Exception type/message is `InvalidOperationException` / `PowerShell exit 1` from `WindowsIntegrationRunPowerShell.Run` — the `:192` tamper invocation path.
- Source at `ce9e46f6`: `:192` = `Run(TamperOpenEgressScript)`; `:193` = `Assert.True(TryTcp…, "Sanity: profile tamper…")`.
- PDB maps the async `MoveNext` call site to **line 193**; the Sanity `Assert.True` was **not** reached (that would be `Xunit.Sdk.TrueException` with the Sanity message). **OC-2 locks A**, not B.
- Failure is inside the `:186-193` window (precondition + tamper + sanity). Guard1 stopped; **no** guard2 `run_begin` before failure → **not** outside `:186-193` → lean plan proceeds.

**Guard watchdog window (`watchdog.log`, UTC `10:03:51Z–10:04:12Z`) — verbatim key lines:**
```text
2026-12-15T10:03:51.4931222Z apply_merged begin on=False budget_ms=22000
2026-12-15T10:03:56.4843604Z apply_merged end on=False result=applied
2026-12-15T10:04:01.5843632Z PIPE_TIMELINE seq=1 ms=0 event=run_begin
2026-12-15T10:04:01.5999924Z GUARD_TIMELINE event=pipe_listening
2026-12-15T10:04:01.5999924Z PIPE_TIMELINE seq=6 ms=6 event=early_reassert_off_lock_enter
2026-12-15T10:04:06.1723441Z PIPE_TIMELINE seq=7 ms=4589 event=early_reassert_off_lock_exit elapsed_ms=4584
2026-12-15T10:04:06.1879785Z GUARD_TIMELINE event=pipe_ready thread=7
2026-12-15T10:04:11.7898220Z powershell_step step=reset_script outcome=ok elapsed_ms=2442 budget_ms=28000
```
No second Guard `run_begin` between `10:04:06Z` and the `[FAIL]` at `10:04:11Z`. Next `run_begin` is `10:04:19.3020586Z` (post-failure teardown / next test).

**Console timeline around failure:**
```text
GUARD_TIMELINE ms=14773 event=guard1_stop_begin
… process_tree_kill …
GUARD_TIMELINE ms=14922 event=guard1_stop_end
CI_ORPHAN_INTERNET_PS killed=0 pids=
[xUnit.net …] System.InvalidOperationException : PowerShell exit 1. stderr: . script: Set-NetFirewallProfile …
Failed …internet_off_guard_process_restart_reasserts_before_pipe_ready [20 s]
```

**Hard-stop checks:** failure **is** in `:186-193`; **no** evidence of a `src/GameClub.Kiosk.Guard/**` product defect during the failing window → continue lean gate.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **DEV-28 / AC-1** | Single-shot tamper at `:192` exits 1 on CI; exact message now known | **OC-2 = A**; RED forces this exit mode via handshake barrier (**OC-3 = A**) |
| **r2 hope race** | Timed competing `Set-NetFirewallProfile` hold did not force failure | **OC-4 = A** discard; new handshake-confirmed barrier (**OC-3**) |
| **r2 FIX** | `tolerateNonZeroExit` + retry hid failures | Forbidden (**OC-4**, **AC-4**) |
| **Intent** | Must still prove restart reasserts OFF before `pipe_ready` | **AC-5** — keep tamper must open egress, restart markers, early-reassert order |
| **Weakening** | Sleeps, Skip, retries, swallow exits | Forbidden list + **AC-4** |
| **Lane 1** | PR #135 overlap | Fence excludes workflows/scripts/044/** |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Deterministic RED for tamper exit-1 (Priority: P1)

As a CI owner, I need a RED that forces the real Windows tamper path to fail with non-zero PowerShell exit every time (handshake-confirmed barrier engaged), so the flake is reproducible without hope-based timing.

**Why this priority**: Without a deterministic RED, GREEN cannot prove the race is closed (**AC-2**, **AC-3**, **OC-5**).

**Independent Test**: Scratch / CI RED commit on Windows net48: test body reached; fails on own exception/assertion from the tamper path; **3/3** consecutive (**OC-5**).

**Acceptance Scenarios**:

1. **Given** the handshake barrier is engaged (marker observed), **When** the unfixed test4 runs the real `TamperOpenEgressScript` via `WindowsIntegrationRunPowerShell.Run`, **Then** it fails with a non-zero PowerShell exit (same class as DEV-28 `PowerShell exit 1`), not a missing-SID / setup error.
2. **Given** the barrier process, **When** the test waits for the engaged marker, **Then** it proceeds only after confirmation — no `Task.Delay` / timed hold as the sync mechanism (**OC-3**).

---

### User Story 2 — GREEN with event-based sync (Priority: P1)

As a CI owner, I need test4 to pass deterministically with the seam still proving the ordering it guards, using observed conditions (tamper exit/completion, egress, Guard timeline), while preserving restart-before-`pipe_ready` intent.

**Why this priority**: Closes Issue #80 / blocks full close of #75 guard path (**AC-4**, **AC-5**, **AC-8**).

**Independent Test**: Same Windows CI job green for the target fact + siblings; exact-SHA `ci.yml` green (**AC-7**, **AC-8**).

**Acceptance Scenarios**:

1. **Given** the seam engaged in RED ordering (or proving the guarded order), **When** the FIXED test4 runs, **Then** it passes without new sleeps, raised budgets, retries that hide failures, or `tolerateNonZeroExit: true` on the tamper.
2. **Given** a successful tamper that really opened egress (`:193` still required), **When** guard2 restarts, **Then** early OFF reassert still precedes `pipe_ready`, and `guard.restart launched_pid_` appears exactly once as today (**AC-5**).

---

### User Story 3 — Zero product / zero Lane-1 overlap (Priority: P2)

As a parallel-lane maintainer, I need Stage 3 to touch only the Guard Windows integration test allow-list so PR #135 and `src/**` stay untouched.

**Why this priority**: Overlap or `src/**` would force FULL reclass or merge conflict (**AC-6**, **AC-9**, **OC-1**).

**Independent Test**: `git diff ce9e46f6..HEAD -- src/` empty; diff paths ⊆ allow-list.

**Acceptance Scenarios**:

1. **Given** the Stage 3 PR head, **When** scoped against the fence, **Then** only allow-listed test/helper/specs paths change.

---

### Edge Cases

- Barrier must leave no background PowerShell or firewall state after fixture cleanup (**AC-7**).
- Sibling tamper at `:317-318` must remain green on the same job.
- If AC-1-class failure ever appears outside `:186-193` or Guard src is implicated → STOP / escalate (do not weaken lean plan silently).
- Pre-existing `:182` / `:250` delays stay (**OC-6**); not part of this seam.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Capture and record AC-1 primary evidence before RED (done in this Stage 2 spec).
- **FR-002**: RED adds a test-owned handshake-confirmed competing firewall barrier that defeats the tamper (forces non-zero exit at the real `:192` path) with an engaged marker (**OC-3 = A**, **OC-2 = A**).
- **FR-003**: RED failure must be the test's own assertion/exception after reaching the body; exercise real PowerShell + real Windows firewall (**AC-2**, **AC-3**).
- **FR-004**: GREEN synchronises on observed conditions only; forbidden workarounds listed in scope fence (**AC-4**).
- **FR-005**: Preserve test4 behavioural intent: real egress open after tamper, restart markers, early-reassert-before-`pipe_ready` (**AC-5**).
- **FR-006**: `0 src/**`; siblings green; cleanup leaves restored firewall / 0 leaked guard processes (**AC-6**, **AC-7**).
- **FR-007**: Exact-SHA Windows CI green for pc-internet firewall integration (**AC-8**).
- **FR-008**: Only allow-listed paths; zero PR #135 overlap (**AC-9**).

### Key Entities

- **TamperOpenEgressScript**: test-owned PowerShell that opens egress (profile NotConfigured + remove one OFF rule).
- **Handshake barrier / seam**: test-owned competing firewall state process with engaged marker (new helper under Guard test folder).
- **Guard timeline markers**: `pipe_listening`, `early_reassert_off_lock_*`, `pipe_ready`, `guard.restart launched_pid_`.

### Success Criteria

- **SC-001**: AC-1 evidence recorded; OC-2 = A.
- **SC-002**: 3/3 consecutive RED failures on real Windows net48 (**OC-5**).
- **SC-003**: GREEN on exact-SHA Windows CI; siblings green; `src/**` empty.
- **SC-004**: No forbidden sync/weakening patterns; OC-4 artifacts unused.

### Assumptions

- Windows net48 integration harness and `CHECKPOINT_KIOSK_SID` setup remain as on `ce9e46f6`.
- Artifact `16868140062` remains the AC-1 source of truth for DEV-28.
- Stage 3 does not open a PR until implement GO; Stage 2 pushes specs only.
