# RED / GREEN log — 006 harness PowerShell stderr

**Rule**: Record **only** results from Windows CI artifacts (`kiosk-windows-pc-internet-firewall.trx` or filtered harness run) on branch `cursor/diag-harness-ps-stderr` after coordinator **GO push &lt;sha&gt;**.

| Commit SHA | Branch | Phase | Test FQN | Expected | Actual (TRX excerpt) | GitHub run id |
|------------|--------|-------|----------|----------|-------------------|---------------|
| *(pending)* | `cursor/diag-harness-ps-stderr` | RED | `…run_non_zero_exit_includes_stdout_stderr_markers_and_exit_1` | Message lacks stdout marker | — | — |
| *(pending)* | `cursor/diag-harness-ps-stderr` | RED | `…run_non_zero_exit_includes_final_stderr_marker_after_many_lines` | Final marker / count fail | — | — |
| *(pending)* | `cursor/diag-harness-ps-stderr` | RED | `…run_timeout_kills_process_tree_and_both_pids_exit` | PIDs still alive or no timeout | — | — |
| *(pending)* | `cursor/diag-harness-ps-stderr` | GREEN | T010–T012 | Pass | — | — |
| *(pending)* | `cursor/diag-harness-ps-stderr` | MUT M1 | T010/T011 | Fail | — | — |
| *(pending)* | `cursor/diag-harness-ps-stderr` | MUT M2 | T010–T012 | Honest report | — | — |
| *(pending)* | `cursor/diag-harness-ps-stderr` | MUT M3 | T012 | Fail | — | — |

**Predicted RED (base `0af6267`, not executed locally)**: T1 assert `Contains(stdoutMarker)` fails with message shaped like `PowerShell exit 1. stderr: {…}. script: {…}` (no `stdout:` label).