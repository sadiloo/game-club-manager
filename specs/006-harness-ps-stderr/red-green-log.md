# RED / GREEN log — 006 harness PowerShell stderr (r4)

**Rule**: Record **only** results from Windows CI artifacts on `cursor/diag-harness-ps-stderr` after coordinator **GO push &lt;sha&gt;**. Any row without a run id stays **pending CI**.

**Prior void RED (invalid)**: push `dfdef203` → run `48036609016` — all three tests failed in **1 ms** with xUnit `Tests marked with Timeout are only supported for async tests` (not product RED).

| Commit SHA | Branch | Phase | Test FQN | Expected | Actual (TRX excerpt) | GitHub run id |
|------------|--------|-------|----------|----------|-------------------|---------------|
| `78669372` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_non_zero_exit_includes_stdout_stderr_markers_and_exit_1` | Assert fail: stdout marker missing in message | **pending CI** (duration &gt;1 s; not async Timeout error) | — |
| `78669372` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_non_zero_exit_includes_final_stderr_marker_after_many_lines` | Assert fail: stdout / FIRST / FINAL markers | **pending CI** | — |
| `78669372` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_timeout_kills_process_tree_and_both_pids_exit` | Assert fail: `timed out` and/or PID poll | **pending CI** | — |
| `f3b569b7` | `cursor/diag-harness-ps-stderr` | GREEN | T010–T012 | Pass | **pending CI** | — |
| `b4805ad4` | `cursor/diag-harness-ps-stderr` | MUT M1-full | T010/T011 | Fail (stderr marker) | **pending CI** | — |
| `43697773` | `cursor/diag-harness-ps-stderr` | MUT M2 | T011 especially | Fail or flaky | **pending CI** | — |
| `0c786d70` | `cursor/diag-harness-ps-stderr` | MUT M3 | T012 | Fail — PIDs alive | **pending CI** | — |
| `89b401e8` | `cursor/diag-harness-ps-stderr` | MUT M4 | T012 | Fail — missing `timed out` | **pending CI** | — |
| `960f39d5` | `cursor/diag-harness-ps-stderr` | restore GREEN | T010–T012 | Pass | **pending CI** | — |

## Expected TRX assertion text on RED (`78669372`, pre-GREEN harness `aa909d6`)

- **T010**: `Assert.Contains` failure — expected substring **stdout GUID marker** not found in `InvalidOperationException.Message` (message shape: `PowerShell exit 1. stderr: …` without `stdout:` section).
- **T011**: `Assert.Contains` failure — expected **stdout marker** and/or **FIRST** / **FINAL** stderr markers missing from exit message.
- **T012**: `Assert.Contains("timed out", …)` failure **or** `AssertEventuallyNotRunning` / `Assert.False(IsProcessRunning(…))` failure — harness on RED tip does not emit timeout wording and does not kill tree.

## Expected GREEN / mutant behaviour (static, pending CI)

| Tip | T010 | T011 | T012 |
|-----|------|------|------|
| `f3b569b7` GREEN | Pass | Pass | Pass (~10 s harness + polls) |
| `b4805ad4` M1 | Fail stderr marker | Fail stderr marker | Pass |
| `43697773` M2 | Pass | May flake | Pass |
| `0c786d70` M3 | Pass | Pass | Fail PID poll |
| `89b401e8` M4 | Pass | Pass | Fail `timed out` in catch; `finally` still cleans |

**Harness blobs (r4)**:

| Label | Commit | Harness blob |
|-------|--------|--------------|
| RED tip | `78669372` | `aa909d6894bf11fb4113284188bb434dda6d41dc` |
| GREEN | `f3b569b7` | `089fb82d02b19876189ddbf176502289e50ae328` |
| M1-full | `b4805ad4` | `6a1a5d577e45f952221b0c65e9bcdfdef9c57772` |
| M2 | `43697773` | `d69bdce076a332fa5646205872cbdca9795cecca` |
| M3 | `0c786d70` | `751e35716312509e5103125246f8bdc548ec5207` |
| M4 | `89b401e8` | `61fddaa8d7eafea46fe123c76bb0dbecdab3e18c` |
| restore | `960f39d5` | `089fb82d02b19876189ddbf176502289e50ae328` |

**Test file blob (r4 async, RED through restore)**: `48675e9d27e60fe01c7e6957744d26fbb34fe99d`

**FF GO push order (pending coordinator)**: `78669372` → `f3b569b7` → `b4805ad4` → `43697773` → `0c786d70` → `89b401e8` → `960f39d5`.
