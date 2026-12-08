# Tasks: Harness PowerShell stderr/stdout capture (006)

**Input**: [spec.md](./spec.md), [plan.md](./plan.md)  
**Branch**: `cursor/harness-ps-stderr` · **Diagnostics**: `cursor/diag-harness-ps-stderr` · **Base**: `0af6267abfe993dccb9369e08ddf2e0fd16df162`

**TDD log**: [red-green-log.md](./red-green-log.md) — **only** CI artifact rows after GO push per SHA.

**Legend**: **RED** = harness defect (PRODUCT per Rule 1). **GREEN** = harness implementation. **MUT** = throwaway commit on diag branch. **pending CI** = not run on Linux agent.

**Stage 2 scope**: This file defines work; **no product code** until `APPROVED: implement specs/006-harness-ps-stderr`.

---

## Phase 0: Setup (Stage 3 prep)

- [ ] **T001** Ensure `red-green-log.md` exists with columns: commit SHA, branch, test FQN, phase (RED|GREEN|MUT), expected substring, actual TRX message, GitHub run id.
- [ ] **T002** **[pending CI]** Build `GameClub.Kiosk.Windows.IntegrationTests` net48 + net10.0 `-warnaserror` on Windows or env with SDK; log result in handoff (Linux VM: report UNAVAILABLE if no SDK).

---

## Phase 1: RED commits (tests only — three commits)

> File: `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/WindowsIntegrationRunPowerShellTests.cs`  
> Each commit pushed to `cursor/diag-harness-ps-stderr` only after **GO push &lt;sha&gt;**; TRX fills `red-green-log.md`.

- [ ] **T010** **[RED commit 1]** Add `run_non_zero_exit_includes_stdout_stderr_markers_and_exit_1` — markers via `Write-Output` and `[Console]::Error.WriteLine`, `exit 1`. Assert `Message` contains stdout marker, stderr marker, `exit 1` / `PowerShell exit 1`.  
  **pending CI** expected: assert fails — no `stdout:` section on base (`0af6267`).

- [ ] **T011** **[RED commit 2]** Add `run_non_zero_exit_includes_final_stderr_marker_after_many_lines` — N lines (plan: 500) + unique final stderr line; assert contains final marker and expected line count (or contains count substring).  
  **pending CI** expected: assert fails on base (partial capture / no stdout).

- [ ] **T012** **[RED commit 3]** Add `run_timeout_kills_process_tree_and_both_pids_exit` — parent script spawns sleeping child; call `Run` with short internal `timeoutMs`; assert timeout exception; assert both PIDs gone (per Q1-A).  
  **pending CI** expected: assert fails on base (no tree kill; hung child remains).

---

## Phase 2: GREEN (harness — one commit)

- [ ] **T020** **[GREEN]** Edit `WindowsIntegrationRunPowerShell.cs` only:
  - After `WaitForExit(timeoutMs) == true`: call parameterless `WaitForExit()` (Q2-A).
  - Build throw message order: exit, stdout, stderr, script (Q4-A); raw stderr (Q3-A).
  - On timeout: `taskkill /T /F /PID`, never read `ExitCode`; partial streams + taskkill failure in message (Q1-A).
  - Add `int timeoutMs = 60_000` parameter with default (Q1-A); callers unchanged.
  **pending CI** expected: T010–T012 pass; FW phase discovers +3 tests (`FW_PHASE_DISCOVERED`).

- [ ] **T021** **[GREEN]** Re-run full `Category=PcInternetFirewall` on Windows CI — regression guard (no caller changes). **pending CI**.

---

## Phase 3: Mutants (diag branch — one commit each)

- [ ] **T030** **[MUT M1]** Drop stderr from exception message → **pending CI** must **RED** T010 or T011.
- [ ] **T031** **[MUT M2]** Remove parameterless `WaitForExit()` after timed wait → run T010–T012; **pending CI** report honest outcome (T2 may be nondeterministic).
- [ ] **T032** **[MUT M3]** Skip tree kill on timeout → **pending CI** must **RED** T012.

---

## Phase 4: Handoff / gates (Stage 3 end)

- [ ] **T040** Record `git log --oneline 0af6267..HEAD` showing RED commits before GREEN.
- [ ] **T041** **[AC-4]** `git diff --stat 0af6267..HEAD` — only `WindowsIntegrationRunPowerShell.cs`, `WindowsIntegrationRunPowerShellTests.cs`, `specs/006-harness-ps-stderr/**`.
- [ ] **T042** Copy final `red-green-log.md` with all CI run ids from diag branch pushes.
- [ ] **T043** Stage 3 handoff bundle `stage3-impl` per KERNEL-SK.

---

## Task ↔ requirement map

| FR / AC | Tasks |
|---------|--------|
| FR-R1, FR-D1, Q2-A | T020 |
| FR-R2, Q4-A | T010, T020 |
| FR-R3, Q1-A | T012, T020, T032 |
| FR-R4 | T021 |
| FR-R5, Q5-A | T020 (no sleep sync in harness) |
| FR-R6 | T010–T012 |
| AC-1 | T010–T012, T040 |
| AC-2 | T021 |
| AC-3 | T010 |
| AC-M | T030–T032 |

---

## Dependencies

```text
T001 → T010 → (GO push) → T011 → (GO push) → T012 → (GO push) → T020 → (GO push) → T021
→ T030 → T031 → T032 → T040–T043
```

---

## Test count delta

| Suite | Base | After feature |
|-------|------|----------------|
| `WindowsIntegrationRunPowerShellTests` | 0 (file absent) | **3** methods |
| FW `Category=PcInternetFirewall` discovered | ≥ 40 | ≥ 43 |

All Windows test execution: **pending CI** until GO push to `cursor/diag-harness-ps-stderr`.