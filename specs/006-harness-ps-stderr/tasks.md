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

## Phase 5: Fix round r6 (review r1 B1/B2/N1–N11 + QA F-2/F-4/F-5)

> **L6' SIGNATURE + CALLER FREEZE (بن amendment 1, 2026-12-08 19:22 Asia/Tehran; sha256 `50dd02ba8cde5811d06fea4315a2925a6a12a659990c7ae3babca26d152f0626`)**: `Run` **signature** (and the 4 caller file blobs / caller-file set) MUST stay byte-identical to `5c4dc8c3`. **Body** of `Run` MAY change TEST-FIRST only for R-N1 drain/EOF-event, R-N3 (only if deterministic RED exists), R-F5 stream cap; R-N4 may touch `:49`. Mutants M2b/M7/M8 restored. Prior L6 full-body freeze and section-5 `[L6 OVERRIDE]` notes are void.

- [ ] **T-r6-B1** **[pending CI]** Add T013 `[Fact(Timeout=60_000)] public async Task` proving EOF drain via handle-inheriting grandchild + runtime `GCM006_LATE_<guid>` marker in `ex.Message`; handshake release after parent exit (C-B1). Must RED on M2 / M2b harness; GREEN on head. Update FR-D5 / AC-M / FU-1 / plan.md C-B1 note.
- [ ] **T-r6-B2** **[pending CI]** T012: write runtime stdout+stderr markers before long wait; assert both in timeout `ex.Message`; assert contains `taskkill exit 0`; keep existing `"timed out"` and all other asserts. RED on M1-full / M5 / M6.
- [ ] **T-r6-N1/F-4** **[pending CI]** (1) Replace `:52` parameterless `WaitForExit()` with EOF-event wait bounded by remaining `timeoutMs`; on expiry tree-kill + labelled timeout with partial streams. (2) `TryTaskKillTree`: `WaitForExit(5_000)` + async/concurrent stream reads. RED first: grandchild holds stderr past deadline (handshake after Run returns) → base blocks past deadline, unique elapsed/`timed out` assert; hanging fake taskkill for helper. Spec clarifications: بن r6 supersedes Q2. M2b/M7 apply.
- [ ] **T-r6-N2** **[pending CI]** Taskkill start failure must not replace the timeout exception: catch in `TryTaskKillTree` (and/or timeout path) and put error text into kill detail. RED first via C-SEAM bad `taskKillExe` path. M9.
- [ ] **T-r6-N3** **[pending CI or follow-up]** StringBuilder lock in `Run` handlers — ONLY if a deterministic RED by assertion exists; otherwise `follow-ups.md` with reason (no code change).
- [ ] **T-r6-N4** Fix `{killDetail}.` double period (`TryTaskKillTree` and/or Run `:49`). R-B2 `taskkill exit 0` assert must hold.
- [ ] **T-r6-N5** Remove unused `readyFile` / `GCM006_READY` from T012 (`:83,:88,:93,:122`). Not an assert removal.
- [ ] **T-r6-N6/F-2** **[pending CI]** PID-reuse safety: every kill-by-PID / `AssertEventuallyNotRunning` / `AssertNoSleepersFromPidFiles` checks identity (start time). RED: live unrelated process + PID file with WRONG start time must not be killed and must not be reported still-running. M10. PID-file write window → `follow-ups.md` if no fix without widening timeouts.
- [ ] **T-r6-N7** spec.md:48 "full line count": **reword** to FIRST/FINAL markers (T011); do not edit T011 asserts.
- [ ] **T-r6-N8** plan.md:118 + spec.md:128: stop claiming PR FF of diag commits; state blob equivalence (`e1ef170b`/`dbe524e7`); note `b1ba760`/`8eb400e` titled RED but pass on GREEN harness (no amend).
- [ ] **T-r6-N9** FR-R4: allow optional `timeoutMs` (FR-R5/Q1). AC-1: RED was missing stdout only.
- [ ] **T-r6-N10** Tick tasks.md only with CI run id on the same line (T010–T012: 48061224872/48083851810). Every r6 task stays `[ ]` + pending CI until a run id exists.
- [ ] **T-r6-N11** Final newline on both touched `.cs` files.
- [ ] **T-r6-F5** **[pending CI]** Cap each captured stream in exception messages and `RunPowerShell stderr exit=` echo: head+tail with `[... <n> chars truncated ...]` (default cap 16_384 = 8_192+8_192). RED: script >100_000 chars/stream → bound, head, tail, truncation marker. T010/T011 unchanged. M8.
- [ ] **T-r6-handoff** Bundle `/cursor/stores/bot/handoff/harness-ps-stderr/r6/` (patches, bundle, rev.txt, mutants.md, run-freeze-proof.txt with L6' signature check, SHA256SUMS). No push.

---

## Task ↔ requirement map

| FR / AC | Tasks |
|---------|--------|
| FR-R1, FR-D1, Q2-A | T020, T-r6-B1 |
| FR-R2, Q4-A | T010, T020 |
| FR-R3, Q1-A | T009, T012, T020, T032, T033, T-r6-B2, T-r6-N1/F-4 |
| FR-R4 | T021, T-r6-N9 |
| FR-R5, Q5-A | T020 (no sleep sync in harness); T-r6-F5 follow-up (cap) |
| FR-R6 | T010–T012, T-r6-B1 |
| AC-1 | T009, T010–T012, T040, T-r6-N9 |
| AC-2 | T021 |
| AC-3 | T010 |
| AC-M | T030–T033, T-r6-B1 (M2 must RED) |
| Review B1/B2 | T-r6-B1, T-r6-B2 |
| Review N1–N11 / QA F-2/F-4/F-5 | T-r6-N1/F-4 … T-r6-F5 |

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
