# RED / GREEN log — 006 harness PowerShell stderr (r3)

**Rule**: Record **only** results from Windows CI artifacts on `cursor/diag-harness-ps-stderr` after coordinator **GO push &lt;sha&gt;**. Any row without a run id stays **pending CI**.

| Commit SHA | Branch | Phase | Test FQN | Expected | Actual (TRX excerpt) | GitHub run id |
|------------|--------|-------|----------|----------|-------------------|---------------|
| `dfdef203` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_non_zero_exit_includes_stdout_stderr_markers_and_exit_1` | Assert: stdout marker in message | **pending CI** | — |
| `dfdef203` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_non_zero_exit_includes_final_stderr_marker_after_many_lines` | Assert: stdout + FIRST + FINAL stderr markers | **pending CI** | — |
| `dfdef203` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_timeout_kills_process_tree_and_both_pids_exit` | Assert: `timed out` and bounded PID poll | **pending CI** | — |
| `53bfba54` | `cursor/diag-harness-ps-stderr` | GREEN | T010–T012 | Pass | **pending CI** | — |
| `869cd1cc` | `cursor/diag-harness-ps-stderr` | MUT M1-full | T010/T011 | Fail (stderr marker) | **pending CI** | — |
| `40650508` | `cursor/diag-harness-ps-stderr` | MUT M2 | T011 especially | Fail or flaky | **pending CI** | — |
| `68840736` | `cursor/diag-harness-ps-stderr` | MUT M3 | T012 | Fail — PIDs alive | **pending CI** | — |
| `f75f8219` | `cursor/diag-harness-ps-stderr` | MUT M4 | T012 | Fail — missing `timed out` in message | **pending CI** | — |
| `c79213fb` | `cursor/diag-harness-ps-stderr` | restore GREEN | T010–T012 | Pass | **pending CI** | — |

**Predicted RED (`dfdef203`, not run on this Linux agent)**:

- **T010**: `Assert.Contains(stdoutMarker, ex.Message)` fails; message like `PowerShell exit 1. stderr: {…}. script: {…}` (no `stdout:`).
- **T011**: assert fails — missing stdout and/or FIRST/FINAL stderr markers.
- **T012**: `Assert.Contains("timed out", …)` fails (harness waits full `timeoutMs` then reads `ExitCode` without tree kill or timeout message) **or** bounded PID poll fails with processes still running.

**Predicted GREEN (`53bfba54`)**: all three tests pass by assertion within Fact timeouts (T012 ~10 s harness timeout + ≤5 s PID polls).

**Harness blobs (r3)**:

| Label | Commit | Harness blob |
|-------|--------|--------------|
| RED tip (pre-GREEN harness + r3 tests) | `dfdef203` | `aa909d6894bf11fb4113284188bb434dda6d41dc` |
| pre-GREEN only | `76ff482c` | `aa909d6894bf11fb4113284188bb434dda6d41dc` |
| GREEN | `53bfba54` | `089fb82d02b19876189ddbf176502289e50ae328` |
| M1-full | `869cd1cc` | `6a1a5d577e45f952221b0c65e9bcdfdef9c57772` |
| M2 | `40650508` | `d69bdce076a332fa5646205872cbdca9795cecca` |
| M3 | `68840736` | `751e35716312509e5103125246f8bdc548ec5207` |
| M4 | `f75f8219` | `61fddaa8d7eafea46fe123c76bb0dbecdab3e18c` |
| restore | `c79213fb` | `089fb82d02b19876189ddbf176502289e50ae328` |

**Test file blob (r3 RED through restore)**: `64dc1dc8747ce2fd7ab2df0274f0a337b52267f4`

**PR / merge target**: harness + tests at `53bfba54` / restore tip `c79213fb` (harness `089fb82`, tests `64dc1dc`).

**T012 static walk-through (r3 test body)**:

- **RED tip (`dfdef203`)**: `Run` times out at 10 s without killing tree or throwing `timed out`; on RED harness may throw on `ExitCode` or return after wait — `Assert.Contains("timed out", …)` fails by **assertion** (not READY `TimeoutException`). `finally` still kills sleepers if `catch` assert fails.
- **GREEN (`53bfba54`)**: timeout path throws with `timed out`, taskkill runs; `try` PID polls pass; `finally` cleanup is a no-op on running PIDs.
- **M3 (`68840736`)**: timeout message present but no taskkill; PID poll in `try` fails by **assertion** within ≤5 s; `finally` kills survivors and asserts none remain.
- **M4 (`f75f8219`)**: `_ = proc.ExitCode` throws before timeout message; `Assert.Contains("timed out", …)` fails in `catch` by **assertion**; `finally` reads PID files, kills trees, asserts no sleeper (no 600 s orphan).

**FF GO push order (pending coordinator)**: `dfdef203` → `53bfba54` → `869cd1cc` → `40650508` → `68840736` → `f75f8219` → `c79213fb` (mutant tips only; restores are local merge targets).