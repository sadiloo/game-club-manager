# Tasks: Harness PowerShell stderr/stdout capture (006)

**Input**: [spec.md](./spec.md), [plan.md](./plan.md)  
**Branch**: `cursor/harness-ps-stderr` · **Diagnostics**: `cursor/diag-harness-ps-stderr` · **Base**: `0af6267abfe993dccb9369e08ddf2e0fd16df162`

**TDD log**: [red-green-log.md](./red-green-log.md) — **only** CI artifact rows after GO push per SHA.

**Legend**: **RED** = harness defect (PRODUCT per Rule 1). **GREEN** = harness implementation. **MUT** = throwaway commit on diag branch. **pending CI** = not run on Linux agent.

**Binding amendments (coordinator stage-2 review, 2026-12-08; r3/r4/r5 fix 2026-12-08)** — see Phase 0.5 / Phase 1 / Phase 1b / Phase 1c / Phase 3 / diagnostics push rules.

---

## Phase 0: Setup (Stage 3 prep)

- [x] **T001** Ensure `red-green-log.md` exists with columns: commit SHA, branch, test FQN, phase (RED|GREEN|MUT), expected substring, actual TRX message, GitHub run id.
- [ ] **T002** **[pending CI]** Build `GameClub.Kiosk.Windows.IntegrationTests` net48 + net10.0 `-warnaserror` on Windows or env with SDK; log result in handoff (Linux VM: report UNAVAILABLE if no SDK).

---

## Phase 0.5: Refactor (before RED tests — must compile T012)

- [ ] **T009** **[refactor commit]** In `WindowsIntegrationRunPowerShell.cs` only: add internal `int timeoutMs = 60_000` parameter to `Run`; pass `timeoutMs` into existing `WaitForExit(...)` instead of literal `60_000`. **No other behaviour change**; **no caller changes**. Enables T012 to call `Run(..., timeoutMs: …)` on base harness without build errors.
- [ ] **T009b** **[r2 pure-refactor]** Same file: ensure the pre-GREEN harness uses `WaitForExit(timeoutMs)` (not literal `60_000`) so T012 RED fails by **assertion** within xUnit timeout, not by `[Fact(Timeout=…)]` racing `timeoutMs`.

---

## Phase 1: RED commits (tests only — three commits, one diag push)

> File: `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/WindowsIntegrationRunPowerShellTests.cs`  
> **Diagnostics push (speed)**: commits **T010 + T011 + T012** land as three local commits; **one** `GO push <RED-tip-sha>` to `cursor/diag-harness-ps-stderr`. **One CI run** must show **all three** failing by **assertion** (not compile). Single **GO push** after GREEN tip; **one push per mutant** after each mutant commit.

- [ ] **T010** **[RED commit 1]** Add `run_non_zero_exit_includes_stdout_stderr_markers_and_exit_1` — markers via `Write-Output` and `[Console]::Error.WriteLine`, `exit 1`. Assert `Message` contains stdout marker, stderr marker, `PowerShell exit 1`.  
  **pending CI** expected: assert fails — no `stdout:` section on harness at RED tip (post-T009, pre-T020).

- [ ] **T011** **[RED commit 2]** Add `run_non_zero_exit_includes_final_stderr_marker_after_many_lines` — N lines (plan: 500) with a **FIRST** stderr marker before the loop and a **FINAL** stderr marker after; distinct stdout marker. Assert **deterministically**: message contains the stdout marker (stdout section), the **FIRST** stderr marker, and the **FINAL** stderr marker. **No** line-count substring and **no** “or” alternatives.  
  **pending CI** expected: assert fails on RED tip (missing stdout / incomplete stderr capture).

- [ ] **T012** **[RED commit 3]** Add `run_timeout_kills_process_tree_and_both_pids_exit` — parent script writes parent/child PIDs and a **READY** marker file, spawns sleeping child; call `Run(..., timeoutMs: …)` **without** waiting for READY before `Run` (script runs only inside `Run`); on timeout path assert `timed out` in message; bounded poll (≤5 s) for both PIDs gone when assertions in `try` run; **`finally`** reads PID files and kills surviving trees and **asserts** no sleeper remains (including when an assert inside `catch` fails on RED / M4).  
  **pending CI** expected: assert fails — child (and/or parent) still alive after harness return; no tree kill before T020.

### Phase 1b: r4 (xUnit `[Fact(Timeout)]` — binding)

- [ ] **T-r4a** T010, T011, T012: `public async Task` with **unchanged** `[Fact(Timeout = 60_000|60_000|120_000)]`; await sync `Run` via `Task.Run` / `Assert.ThrowsAsync`; **no** assert or timeout-value changes.
- [ ] **T-r4b** After GO push RED tip, CI evidence must show each test **body ran** (console markers, e.g. `RunPowerShell stderr exit=1: GCM006_STDERR_…`) and failed on its **own uniquely identifiable assertion message** (not xUnit “only supported for async tests” or any framework error); no minimum duration applies, but a timeout test (T012) must still run at least its own timeout window (`harnessTimeoutMs = 10_000`). PDB stack line offsets do not matter when each message identifies its assert. See `timeout-sync-audit.md`.

### Phase 1c: r5 (non-vacuous markers — binding)

- [ ] **T-r5a** T010/T011 scripts: build each marker at **PowerShell runtime** so the contiguous full marker string never appears in the script text (e.g. `Write-Output ('GCM006_STDOUT_' + '<guid>')`, `[Console]::Error.WriteLine('GCM006_STDERR_' + '<guid>')`; same for FIRST/FINAL). Keep asserting `Assert.Contains` on the **full** marker string. Same Timeout values; assertions unchanged; harness unchanged.
- [ ] **T-r5b** Non-vacuity proof: for every Contains-style assert in T010–T012, show it **FAILS** on a mutant/emulation where the asserted output is missing from the message; re-run gate emulation against RED / M1-full / M2 / GREEN; rewrite expected-RED rows in `red-green-log.md`.

---

## Phase 2: GREEN (harness — one commit)

- [ ] **T020** **[GREEN]** Edit `WindowsIntegrationRunPowerShell.cs` only:
  - After `WaitForExit(timeoutMs) == true`: call parameterless `WaitForExit()` (Q2-A).
  - Build throw message order: exit, stdout, stderr, script (Q4-A); raw stderr (Q3-A).
  - On timeout: `taskkill /T /F /PID`, never read `ExitCode`; partial streams + **report failed kill** in message (Q1-A).
  - `timeoutMs` already added in T009 (default `60_000`).
  **pending CI** expected: T010–T012 pass; FW phase discovers +3 tests (`FW_PHASE_DISCOVERED`).

- [ ] **T021** **[GREEN]** Re-run full `Category=PcInternetFirewall` on Windows CI — regression guard (no caller changes). **pending CI**.

---

## Phase 3: Mutants (diag branch — one commit each, one push each)

- [x] **T030** **[MUT M1-full]** commit `24f17e90ccab70d82a382df16f7e960753078e46` (`diag-006-m1`) → must **RED** T010 or T011 — **KILLED**, CI run 48070270494 (mutants REPORT `/workspace/ci-006-mutants-r5/REPORT.md` sha256 4460ae62).
- [x] **T031** **[MUT M2]** commit `099ee75fcb3fece0b0f2fd8ba33d272fa9590a6c` (`diag-006-m2`) → report honest outcome (T011 may be nondeterministic) — **SURVIVED** 1/1, CI run 48070280008 (mutants REPORT `/workspace/ci-006-mutants-r5/REPORT.md` sha256 4460ae62) (see `follow-ups.md`).
- [x] **T032** **[MUT M3]** commit `1857cf91ba34745dadb040c31947818e0a2d6949` (`diag-006-m3`) → must **RED** T012 — **KILLED**, CI run 48070279014 (mutants REPORT `/workspace/ci-006-mutants-r5/REPORT.md` sha256 4460ae62).
- [x] **T033** **[MUT M4]** commit `5096bcef914a91231b64d28c3e385fa6b01e19e0` (`diag-006-m4`) → must **RED** T012 — **KILLED**, CI run 48070281400 (mutants REPORT `/workspace/ci-006-mutants-r5/REPORT.md` sha256 4460ae62).

---

## Phase 4: Handoff / gates (Stage 3 end)

- [ ] **T040** Record `git log --oneline` r5 sequence in handoff `rev.txt`.
- [ ] **T041** **[AC-4]** PR-branch diff scope verified in handoff (allowed paths only).
- [ ] **T042** Copy final `red-green-log.md` with all CI run ids from diag branch pushes.
- [ ] **T043** Handoff bundle `r5-impl` per KERNEL-SK (`rev.txt`: HEAD, tree, RED-tip, GREEN, each mutant SHA).

---

## Task ↔ requirement map

| FR / AC | Tasks |
|---------|--------|
| FR-R1, FR-D1, Q2-A | T020 |
| FR-R2, Q4-A | T010, T020 |
| FR-R3, Q1-A | T009, T012, T020, T032, T033 |
| FR-R4 | T021 |
| FR-R5, Q5-A | T020 (no sleep sync in harness) |
| FR-R6 | T010–T012 |
| AC-1 | T009, T010–T012, T040 |
| AC-2 | T021 |
| AC-3 | T010 |
| AC-M | T030–T033 |

---

## Dependencies

```text
T001 → T009 → T009b → T010 → T011 → T012 → T-r4a → T-r5a → (one GO push RED tip) → T020 → (GO push GREEN) → T021
→ T030 → (GO push) → T031 → (GO push) → T032 → (GO push) → T033 → (GO push) → T-r5b → T040–T043
```

---

## Test count delta

| Suite | Base | After feature |
|-------|------|----------------|
| `WindowsIntegrationRunPowerShellTests` | 0 (file absent) | **3** methods |
| FW `Category=PcInternetFirewall` discovered | ≥ 40 | ≥ 43 |

All Windows test execution: **pending CI** until GO push to `cursor/diag-harness-ps-stderr` (r5 RED tip: one run for T010–T012; then GREEN; then per-mutant).
