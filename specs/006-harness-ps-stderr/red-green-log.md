# RED / GREEN log — 006 harness PowerShell stderr (r2)

**Rule**: Record **only** results from Windows CI artifacts on `cursor/diag-harness-ps-stderr` after coordinator **GO push &lt;sha&gt;**. Any row without a run id stays **pending CI**.

| Commit SHA | Branch | Phase | Test FQN | Expected | Actual (TRX excerpt) | GitHub run id |
|------------|--------|-------|----------|----------|-------------------|---------------|
| `7c40a64` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_non_zero_exit_includes_stdout_stderr_markers_and_exit_1` | Assert: stdout marker in message | **pending CI** | — |
| `7c40a64` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_non_zero_exit_includes_final_stderr_marker_after_many_lines` | Assert: stdout + FIRST + FINAL stderr markers | **pending CI** | — |
| `7c40a64` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_timeout_kills_process_tree_and_both_pids_exit` | Assert: `timed out` and PIDs gone | **pending CI** | — |
| `f8ecc8b` | `cursor/diag-harness-ps-stderr` | GREEN | T010–T012 | Pass | **pending CI** | — |
| `fd45ca9` | `cursor/diag-harness-ps-stderr` | MUT M1-full | T010/T011 | Fail (stderr marker) | **pending CI** | — |
| `84fd469` | `cursor/diag-harness-ps-stderr` | MUT M2 | T011 especially | Fail or flaky | **pending CI** | — |
| `53644f7` | `cursor/diag-harness-ps-stderr` | MUT M3 | T012 | Fail — PIDs alive | **pending CI** | — |
| `1b25498` | `cursor/diag-harness-ps-stderr` | MUT M4 | T012 | Fail — wrong exception or PIDs | **pending CI** | — |
| `4a0c0c5` | `cursor/diag-harness-ps-stderr` | restore GREEN | T010–T012 | Pass | **pending CI** | — |

**Predicted RED (`7c40a64`, not run on this Linux agent)**:

- **T010**: `Assert.Contains(stdoutMarker, ex.Message)` fails; message like `PowerShell exit 1. stderr: {…}. script: {…}` (no `stdout:`).
- **T011**: assert fails — missing stdout and/or FIRST/FINAL stderr markers.
- **T012**: `Assert.Contains("timed out", …)` fails and/or bounded PID poll fails with processes still running.

**Harness blobs (r2)**:

| Label | SHA | Harness blob |
|-------|-----|--------------|
| RED tip (pre-GREEN + T009b) | `fbb369f` | `3daaef1…` (see rev.txt) |
| GREEN | `f8ecc8b` | `089fb82d02b19876189ddbf176502289e50ae328` |
| M1-full | `fd45ca9` | `6a1a5d577e45f952221b0c65e9bcdfdef9c57772` |
| M2 | `84fd469` | `d69bdce076a332fa5646205872cbdca9795cecca` |
| M3 | `53644f7` | `751e35716312509e5103125246f8bdc548ec5207` |
| M4 | `1b25498` | `61fddaa8d7eafea46fe123c76bb0dbecdab3e18c` |

**PR / merge target**: harness + tests tree at `f8ecc8b` (blob `089fb82`); branch tip `4a0c0c5` matches harness byte-for-byte with GREEN.