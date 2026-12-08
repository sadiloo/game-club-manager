# RED / GREEN log — 006 harness PowerShell stderr

**Rule**: Record **only** results from Windows CI artifacts on `cursor/diag-harness-ps-stderr` after coordinator **GO push &lt;sha&gt;**.

| Commit SHA | Branch | Phase | Test FQN | Expected | Actual (TRX excerpt) | GitHub run id |
|------------|--------|-------|----------|----------|-------------------|---------------|
| `a2b314a` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_non_zero_exit_includes_stdout_stderr_markers_and_exit_1` | Assert: stdout marker in message | **pending CI** | — |
| `a2b314a` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_non_zero_exit_includes_final_stderr_marker_after_many_lines` | Assert: stdout + FIRST + FINAL stderr markers | **pending CI** | — |
| `a2b314a` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_timeout_kills_process_tree_and_both_pids_exit` | Assert: PIDs gone; or `timed out` message | **pending CI** — child PID still running on harness at RED tip | — |
| `3adfbe7` | `cursor/diag-harness-ps-stderr` | GREEN | T010–T012 | Pass | **pending CI** | — |
| `b94a89d` | `cursor/diag-harness-ps-stderr` | MUT M1 | T010/T011 | Fail (stderr marker) | **pending CI** — note: M1 commit drops stderr only on **timeout** message; exit-path message still includes stderr unless amended on diag | — |
| `da6c5ac` | `cursor/diag-harness-ps-stderr` | MUT M2 | T011 especially | Fail or flaky | **pending CI** | — |
| `87b4944` | `cursor/diag-harness-ps-stderr` | MUT M3 | T012 | Fail — PIDs alive | **pending CI** | — |
| `9596a93` | `cursor/diag-harness-ps-stderr` | MUT M4 | T012 | Fail — wrong exception or PIDs | **pending CI** | — |

**Predicted RED (`a2b314a`, not run locally)**:

- **T010**: `Assert.Contains(stdoutMarker, ex.Message)` fails; message like `PowerShell exit 1. stderr: {…}. script: {…}` (no `stdout:`).
- **T011**: same class + missing FIRST/FINAL stderr markers if async race truncates.
- **T012**: `Assert.Contains("timed out", …)` fails **or** `Assert.False(IsProcessRunning(childPid))` fails with child still running.

**PR / merge target harness tree**: commit `3adfbe7` (GREEN), not mutant tips.