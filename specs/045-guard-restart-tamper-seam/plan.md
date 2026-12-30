# Implementation Plan: Guard restart tamper seam (Issue #80 / test4)

**Branch**: `cursor/guard-restart-tamper-seam` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/045-guard-restart-tamper-seam/spec.md` (**AC-1..AC-9**, **OC-1..OC-6**; **0 open clarify questions**). Locked criteria sha256 `67cb2220c11453d8629810b8b4ad4ac549e7731ab4ecbd8d95719a05c3f3b697`.

**Stage 3 IMPLEMENT** under review **ADJ-1..ADJ-5** (`APPROVED: implement 045-guard-restart-tamper-seam`). **NO PR** this turn.

**Base**: `main` `ce9e46f6f63f338188e2023117d8f8f323252737`.

**Clarify**: **0 open clarify questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

Close the DEV-28 flake of `internet_off_guard_process_restart_reasserts_before_pipe_ready` as a **TEST-ONLY (`t1566` lean)** harness race.

### ADJ-1 — real root cause (required)

Primary artifact + job `152420328741` watchdog + matching run `47216622833` (2026-12-03):

- Exact failure: `System.InvalidOperationException : PowerShell exit 1. stderr: . script: Set-NetFirewallProfile … NotConfigured; … Remove-NetFirewallRule …` from `WindowsIntegrationRunPowerShell.Run` at tamper `:192` (**OC-2 = A**).
- After `early_reassert_off_lock_exit` (`10:04:06.172Z`), guard1 `reconcile_work` starts `apply_merged begin on=False` (`10:04:06.297Z`) and **never logs an end** — killed mid-reconcile.
- Orphan cleanup cannot see `-EncodedCommand` Guard scripts (`CI_ORPHAN_INTERNET_PS killed=0`) → reconcile PowerShell races `:192`.

### ADJ-2..ADJ-5 — Stage 3 binding

| ADJ | Binding |
| --- | --- |
| **ADJ-2** | RED barrier = remove/re-add `Checkpoint Internet Off` + profiles **Block** (not NotConfigured); engaged marker only after verified; 3/3 `PowerShell exit N` at `:192` while engaged |
| **ADJ-3** | GREEN waits (event) on guard1 recorded child PowerShell exit before `:192`; no fake-green via barrier disable/keep/sleep/retry/`tolerateNonZeroExit`; `:192` single-shot; `:193` intact |
| **ADJ-4** | Barrier `try/finally`/`using`; stop tree by PID; distinct early-exit + hang-guard messages |
| **ADJ-5** | Log reconcile window + observed/waited child PS PIDs on RED and GREEN |

Helpers: `FirewallReconcileCompetingBarrier` + `GuardInternetPowerShellChildren` under Guard test folder. RED mode via `CHECKPOINT_TAMPER_SEAM_RED=1` (scratch only). Default path = GREEN. `0 src/**`. OC-4/OC-6 unchanged.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / xunit 2; TFM **net48** only for this fact (`#if NET48`) |
| Primary test | `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/WindowsPcInternetGuardPersistenceIntegrationTests.cs` — fact `:135+` |
| Tamper | `TamperOpenEgressScript` `:77-79`; call `:192`; sanity `:193` |
| Helper | `WindowsIntegrationRunPowerShell.Run` — throws `InvalidOperationException` on non-zero exit (`:76-80`) |
| New helpers | New file(s) under `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/` (handshake barrier + engaged marker) |
| Product (read-only) | `src/GameClub.Kiosk.Guard/**` — early OFF reassert / `pipe_listening` / `pipe_ready`; **must not change** under lean |
| Testing | Windows CI `pc internet firewall integration`; serial collection `pc-internet-firewall-windows` |
| Gate profile | **`t1566` lean** — `0 src/**` + 3× RED + exact-SHA Windows CI GREEN |
| Constraints | Handshake sync only; no r2 reuse; no tolerateNonZeroExit; no Skip/retry/weaken; Lane 1 overlap 0 |
| Scale | Small — one fact + new Guard test helper(s) |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **OC-1 = A** | Test-only seam | Stage 3 plans **`0 src/**`**; escalate if product defect found |
| **OC-2 = A** | `:192` tamper exit ≠ 0 | RED must force non-zero PowerShell exit on real tamper path; not Sanity assert alone |
| **OC-3 = A** | Handshake barrier + engaged marker | Competing firewall state that provably defeats tamper; wait on marker — no timed hold |
| **OC-4 = A** | Discard r2 gate + tolerateNonZeroExit FIX | New helper name/design; never call `Run(..., tolerateNonZeroExit: true)` for the tamper |
| **OC-5 = 3** | 3 consecutive RED | Scratch/CI RED loop shows 3/3 body-reached failures |
| **OC-6 = A** | Leave `:182` / `:250` | Document in [follow-ups.md](./follow-ups.md); do not replace in this PR |
| AC-1 | Artifact primary evidence | Verbatim text in spec + this plan; artifact stays in `/tmp` only |
| Business / PO | **0 open** | Implement AC text as locked |

## AC-1 primary evidence (locked into plan)

| Field | Value |
| --- | --- |
| Artifact | `kiosk-windows-integration` / id `16868140062` from run `49509528141` |
| Files | `kiosk-windows-pc-internet-firewall-console.log`, `.trx`, `watchdog.log` |
| Failing line (behaviour) | Tamper `Run` at source **`:192`** (PDB MoveNext attributed **line 193**; exception is PowerShell exit, not Sanity) |
| Exception | `System.InvalidOperationException : PowerShell exit 1. stderr: . script: Set-NetFirewallProfile …` |
| Exit / stderr | exit **1**; stderr **empty** |
| Watchdog window | `10:03:51.49Z` apply OFF → `10:04:01.58Z` guard1 `run_begin`/`pipe_listening` → `10:04:06.17Z` `early_reassert_off_lock_exit` → `10:04:11.79Z` `reset_script` (finally); no guard2 `run_begin` before fail |
| OC-2 | **A** |
| Product defect? | **No** — Guard not running in failing window |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 3 implement under ADJ-1..ADJ-5 | PASS |
| File fence: Guard Windows integration tests + helpers + specs; 0 src/workflows/scripts/044 | PASS |
| TDD / fail-capable; RED→GREEN planned | PASS |
| TEST-ONLY → test/helper fix (not product) | PASS |
| No fake-green / no sleep workaround / no Skip / no tolerateNonZeroExit | PASS |
| Stage 3 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/045-guard-restart-tamper-seam/
├── spec.md         # Feature spec + clarify (0 open Qs) + AC-1 verbatim
├── plan.md         # This file
├── tasks.md        # Ordered TDD / gate tasks
├── follow-ups.md   # OC-6 delays + out-of-scope
└── analyze.md      # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/
├── WindowsPcInternetGuardPersistenceIntegrationTests.cs   # EDIT — wire handshake barrier around :192 tamper; event-based GREEN sync
├── FirewallReconcileCompetingBarrier.cs                   # ADD — ADJ-2/4 Block+Off-group barrier (NOT FirewallTamperRaceGate)
└── GuardInternetPowerShellChildren.cs                     # ADD — ADJ-3/5 list+WaitForExit guard1 PS children

# READ-ONLY / must NOT edit under lean:
src/GameClub.Kiosk.Guard/**                                # product; scratch mutants only if reclass to FULL
.github/workflows/** / scripts/** / .cursor/rules/**       # forbidden
specs/044-scratch-ci-hardening/**                          # Lane 1 forbidden
tests/** (any other project)                               # forbidden
```

**Forbidden**: `src/**`; r2 `FirewallTamperRaceGate` / `tolerateNonZeroExit` retry; workflows; scripts; 044; other test projects; new sleeps as settle; Skip; weakened asserts; committed artifact zips/logs.

**Structure decision (ADJ-bound)**: Keep `TamperOpenEgressScript` and single-shot `Run`. **RED:** `FirewallReconcileCompetingBarrier` (Block + Off-group remove/re-add; engaged after verify) → `:192` fails. **GREEN:** record guard1 PowerShell children → stop guard1 → `WaitForExit` on those PIDs → `:192` succeeds → `:193`. Do not keep the RED barrier engaged on GREEN.

---

## Implementation approach (Stage 3 — in progress)

### Phase A — RED (scratch; `CHECKPOINT_TAMPER_SEAM_RED=1`)

1. `FirewallReconcileCompetingBarrier`: Block + Off-group remove/re-add; engaged after verify (**ADJ-2**).
2. Log reconcile window + child PS PIDs (**ADJ-5**); engage barrier → `:192` fails with `PowerShell exit N`.
3. Prove **3/3** consecutive RED on real Windows net48 (**OC-5**); body reached; SID set.

### Phase B — GREEN (default path)

1. Record guard1 PowerShell children → stop guard1 → `WaitForExit` on those PIDs before `:192` (**ADJ-3**).
2. Single-shot tamper; `:193` intact; no barrier kept engaged; no sleep/retry/`tolerateNonZeroExit`.
3. Barrier dispose by PID when used; hang-guard / early-exit messages (**ADJ-4**).
4. Keep asserts at least as strong; fixture cleanup as today (**AC-7**).

### Phase C — Proof

1. Exact-SHA `ci.yml` green including pc-internet firewall integration (**AC-8**).
2. Confirm `git diff ce9e46f6..HEAD -- src/` empty; path fence scan (**AC-6**, **AC-9**).
3. Sibling facts green including sibling tamper (**AC-7**).

---

## Complexity tracking

| Topic | Complexity | Notes |
| --- | --- | --- |
| Handshake vs timed hold | Necessary | Timed hold failed in r2; handshake is the locked mechanism |
| Competing firewall state | Necessary | Must defeat real tamper on real Windows; wrapper-only fake exits forbidden unless still running real script (**OC-3** prefers competing state) |
| Product seam | Rejected | No evidence Guard src defect; FULL + MI-1..MI-4 only if reclass |

## Risks

| Risk | Mitigation |
| --- | --- |
| Barrier does not actually force exit ≠ 0 | RED must fail 3/3 on real Windows before GREEN work |
| Barrier leaks firewall state | Dispose + existing reset_script / fixture cleanup; assert siblings green |
| Accidentally reuse r2 patterns | Explicit forbid in tasks; helper must not be named/copied from `FirewallTamperRaceGate` |
| Scope creep into `:182`/`:250` | OC-6 follow-ups only |
| Discover failure outside `:186-193` or Guard defect | STOP; escalate FULL |

## Verification (Stage 3)

- Targeted: filter `FullyQualifiedName~internet_off_guard_process_restart_reasserts_before_pipe_ready` on Windows net48.
- Full job: `pc internet firewall integration` (all 52-class suite siblings).
- Fence: `git diff --name-only ce9e46f6..HEAD` ⊆ allow-list; `git diff -- src/` empty.
- No artifact files committed from `/tmp/dev28-artifact`.
