# RED / GREEN log — 006 harness PowerShell stderr (r5 + r6)

**Rule**: Record **only** results from Windows CI artifacts after coordinator **GO push &lt;sha&gt;**. Any row without a run id stays **pending CI**.

**r4 void for T010/T011 (gate NO-GO #4)**: tip `78669372` markers were inlined in the script text; `Assert.Contains(marker, ex.Message)` always passed via `script: {script}` even with empty streams (10-vacuity-emulation). r5 rebuilds markers at PowerShell runtime so the contiguous full marker never appears in the script.

| Commit SHA | Branch | Phase | Test FQN | Expected | Actual (TRX excerpt) | GitHub run id |
|------------|--------|-------|----------|----------|-------------------|---------------|
| `e1ef170b` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_non_zero_exit_includes_stdout_stderr_markers_and_exit_1` | Assert fail: **stdout marker** missing (not via script:) | Failed 0.179 s — `Not found: "GCM006_STDOUT_a50b6b39…"` (test's own `Assert.Contains(stdoutMarker, …)` :39; body ran) | 48052610503 (RED REPORT `/workspace/ci-006-red-r5/REPORT.md` sha256 956e551a) |
| `e1ef170b` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_non_zero_exit_includes_final_stderr_marker_after_many_lines` | Assert fail: **stdout marker** missing (FIRST/FINAL may appear in stderr:) | Failed 0.192 s — `Not found: "GCM006_STDOUT_MANY_9c9bd42b…"` (own assert :67; body ran) | 48052610503 (RED REPORT `/workspace/ci-006-red-r5/REPORT.md` sha256 956e551a) |
| `e1ef170b` | `cursor/diag-harness-ps-stderr` | RED (tip) | `…run_timeout_kills_process_tree_and_both_pids_exit` | Assert fail: `timed out` and/or PID poll | Failed 10.124 s (≥ 10 s harness window) — `Not found: "timed out"` (own assert :103) | 48052610503 (RED REPORT `/workspace/ci-006-red-r5/REPORT.md` sha256 956e551a) |
| `dbe524e7` | `cursor/diag-harness-ps-stderr` | GREEN | T010–T012 | Pass | Passed (T012 10.110 s, T010 0.231 s, T011 0.245 s); firewall 49/49 | 48061224872 (GREEN REPORT `/workspace/ci-006-green-r5/REPORT.md` sha256 099ad237) |
| `24f17e90` | `cursor/diag-harness-ps-stderr` | MUT M1-full | T010/T011 | Fail **stderr** / FIRST/FINAL markers | **KILLED** — T010 `Not found: GCM006_STDERR_…` (:40), T011 `Not found: GCM006_STDERR_FIRST_…` (:68); T012 passed | 48070270494 (`diag-006-m1`; mutants REPORT `/workspace/ci-006-mutants-r5/REPORT.md` sha256 4460ae62) |
| `099ee75f` | `cursor/diag-harness-ps-stderr` | MUT M2 | T011 especially | Fail or flaky (honest) | **SURVIVED** 1/1 — T010/T011/T012 passed, firewall 49/49 (see `follow-ups.md`); **r6 T013 must kill** | 48070280008 (`diag-006-m2`; mutants REPORT `/workspace/ci-006-mutants-r5/REPORT.md` sha256 4460ae62) |
| `1857cf91` | `cursor/diag-harness-ps-stderr` | MUT M3 | T012 | Fail — PIDs alive | **KILLED** — T012 `AssertEventuallyNotRunning` (`Process … still running after 5 s poll.`), 15.1 s | 48070279014 (`diag-006-m3`; mutants REPORT `/workspace/ci-006-mutants-r5/REPORT.md` sha256 4460ae62) |
| `5096bcef` | `cursor/diag-harness-ps-stderr` | MUT M4 | T012 | Fail — missing `timed out` | **KILLED** — T012 `Not found: "timed out"` (:103), 10.2 s | 48070281400 (`diag-006-m4`; mutants REPORT `/workspace/ci-006-mutants-r5/REPORT.md` sha256 4460ae62) |
| `d7731afb` | `cursor/diag-harness-ps-stderr` | restore GREEN | T010–T012 | Pass | Pass on PR head evidence | 48083851810 (PR #67 head `5c4dc8c3`; kiosk FW 49/49) |
| `5756754` | `cursor/harness-ps-stderr` | RED (r6 tests) | T014 N1 drain / T015 taskkill / T016 N2 / T017 N6 / T018 F5 | Fail by own unique asserts on base harness | **pending CI** | — |
| `5756754` | `cursor/harness-ps-stderr` | RED (r6 B1/B2 via mutants) | T013 on M2; T012 new asserts on M1-full/M5/M6 | Fail Contains lateMarker / stdout|stderr|taskkill | **pending CI** | — |
| `924cc22` | `cursor/harness-ps-stderr` | GREEN (r6) | T010–T018 | Pass | **pending CI** | — |

## Expected TRX assertion text on RED (`e1ef170b`, pre-GREEN harness `aa909d6`)

- **T010**: `Assert.Contains` failure — expected substring **stdout GUID marker** (`GCM006_STDOUT_` + guid) **not** found in `InvalidOperationException.Message`. Message shape: `PowerShell exit 1. stderr: … script: …` with **no** `stdout:` section; script text contains only `('GCM006_STDOUT_' + '<guid>')` fragments so the contiguous marker cannot vacuous-match. (`PowerShell exit 1` may still match; stderr marker may match if stderr was captured.)
- **T011**: `Assert.Contains` failure — expected **stdout marker** (`GCM006_STDOUT_MANY_` + guid) missing from exit message (FIRST/FINAL may be present in `stderr:` if captured). Same non-vacuous script construction.
- **T012**: `Assert.Contains("timed out", …)` failure **or** `AssertEventuallyNotRunning` / `Assert.False(IsProcessRunning(…))` failure — RED tip does not emit timeout wording and does not kill tree; `"timed out"` is not a substring of the script.

## Expected r6 RED messages (static / local reasoning; pending CI)

| Test | Own assertion message / needle | When |
|------|-------------------------------|------|
| T013 | `Not found: "GCM006_LATE_<guid>"` | M2 / M2b (no EOF drain) |
| T012 (+B2) | `Not found` stdout/stderr timeout markers or `taskkill exit 0` | M1-full / M5 / M6 |
| T014 | `GCM006_N1_DRAIN_UNBOUNDED: Run elapsed …` | base unbounded `WaitForExit()` |
| T015 | `GCM006_N1_TASKKILL_UNBOUNDED: …` | base unbounded taskkill wait |
| T016 | `GCM006_N2_TASKKILL_START: …` | base throws on missing taskkill |
| T017 | `GCM006_N6_IDENTITY: helper with mismatched start time must still be alive…` | pre-identity helpers |
| T018 | `GCM006_F5_CAP: exception message length …` or missing `chars truncated` | uncapped messages (M8) |
| T014 | same as N1 drain | M7 unbounded EOF wait |

## Expected GREEN / mutant behaviour (static + vacuity emulation, pending CI)

| Tip | T010 | T011 | T012 | T013 | T014–T018 |
|-----|------|------|------|------|-----------|
| `924cc22` GREEN r6 | Pass | Pass | Pass | Pass | Pass |
| M1-full | Fail stderr | Fail FIRST | Fail new stream asserts | Pass | — |
| M2 / M2b | Pass? | Pass? | Pass | **Fail lateMarker** | — |
| M3 | Pass | Pass | Fail PID poll | Pass | — |
| M4 | Pass | Pass | Fail `timed out` | Pass | — |
| M5 | Pass | Pass | Fail stdout partial | Pass | — |
| M6 | Pass | Pass | Fail killDetail | Pass | — |
| M7 | Pass | Pass | Pass | Pass? | T014 Fail |
| M8 | Pass | Pass | Pass | Pass | T018 Fail |
| M9 | — | — | — | — | T016 Fail |
| M10 | — | — | — | — | T017 Fail |

**Harness blobs (r5)**:

| Label | Commit | Harness blob |
|-------|--------|--------------|
| RED tip | `e1ef170b` | `aa909d6894bf11fb4113284188bb434dda6d41dc` |
| GREEN | `dbe524e7` | `089fb82d02b19876189ddbf176502289e50ae328` |
| M1-full | `24f17e90` | `6a1a5d577e45f952221b0c65e9bcdfdef9c57772` |
| M2 | `099ee75f` | `d69bdce076a332fa5646205872cbdca9795cecca` |
| M3 | `1857cf91` | `751e35716312509e5103125246f8bdc548ec5207` |
| M4 | `5096bcef` | `61fddaa8d7eafea46fe123c76bb0dbecdab3e18c` |
| restore | `d7731afb` | `089fb82d02b19876189ddbf176502289e50ae328` |
| r6 GREEN | `924cc22` | *(see rev.txt)* |

**Test file blob (r5 non-vacuous markers, RED through restore)**: `bfaf34cd1436ffd00eb3dead31b9655f4ec064c1`

## RED evidence criterion and stack-line offsets (r5 CI)

- **Criterion**: a RED proves itself by showing the test **body ran** (console markers: `RunPowerShell stderr exit=1: GCM006_STDERR_…`, `GCM006_STDERR_FIRST_…`, `line_0..line_499`, `GCM006_STDERR_FINAL_…`; r6: `GCM006_T013_BODY`, `GCM006_T014_N1_BODY`, …) and failed on its **own uniquely identifiable assertion message** — not by a minimum duration. A timeout test must still run at least its own timeout window: T012 uses `harnessTimeoutMs = 10_000`. All r5 REDs are the test's own `Assert.Contains` failures (no framework error; TRX error/timeout/aborted = 0).
- **Stack-trace line numbers are offset**: the PDB line in the TRX stack is not a reliable pointer to the assert. Each failure is identified by its **unique message** (the `Not found:` needle or `GCM006_*` assert text).

## r7 (fix round — box-gate B1/B2/B3)

**RED_TIP**: `2878c5c244da4d799fc6d5f7be9f5650c556aa8e` (tests blob `ce7d46e92553caf66309aaf0702147b8be6ac155`)
**GREEN**: `f94daafe8618954e01544fb7a97beab2b745e0dd` (identity blob `569ced5fc0d7e80e7d5adcdcf415302883253bcb`)
Windows results: **pending CI** (no GO push yet).

| Commit SHA | Branch | Phase / class | Task | Test FQN / focus | Expected | Actual | GitHub run id |
|------------|--------|---------------|------|------------------|----------|--------|---------------|
| `82df0e6` | `cursor/harness-ps-stderr` | DOCS (tasks) | T-r7-* | tasks.md Phase 6 ADDITIONS | n/a | n/a | — |
| `e910dad` | `cursor/harness-ps-stderr` | REPAIR+RED | T-r7-B1/B2/B3 | T016 async; stub identity; T019–T021; SOURCE | T019/T020 RED by own msgs on stub; T016 body runs | **pending CI** | — |
| `2878c5c` | `cursor/harness-ps-stderr` | RED tip (REPAIR touch) | T-r7-B2 | selfgate B2 line rename | selfgate PASS | local selfgate PASS | — |
| `f94daaf` | `cursor/harness-ps-stderr` | GREEN | T-r7-B3 | WindowsProcessIdentity exact equality | T019–T021 pass; all prior pass | **pending CI** | — |

### Expected RED messages on stub (pre-GREEN identity) — static

| Test | Own assertion message | Body marker |
|------|----------------------|-------------|
| T019 | `GCM006_N6_TOLERANCE: IsSameProcess must be false when recorded start is real OS start + 1 s.` | `GCM006_T019_BODY` |
| T020 | `GCM006_N6_UNKNOWN: IsSameProcess must be false for {missing\|empty\|garbage} start record.` | `GCM006_T020_BODY` |

### Expected GREEN behaviour (static; pending CI)

T010–T021 pass on GREEN identity. Mutants per `mutants.md`.

## r1 (2026-12-15) — T013/T014 `-File` path quoting

| Commit SHA | Branch | Phase | Test | Expected | Actual | GitHub run id |
|------------|--------|-------|------|----------|--------|---------------|
| `07a7618` | `cursor/harness-ps-stderr` | RED (CI) | T013 | Contains lateMarker | Failed 0.386 s — `Not found: "GCM006_LATE_…"`; body `GCM006_T013_BODY`; stderr: `-File ''…''` path format not supported | 49102071267 (artifact 16673370248) |
| `07a7618` | `cursor/harness-ps-stderr` | RED (CI) | T014 | timedOutEx not null | Failed 0.579 s — `Assert.NotNull() Failure`; body `GCM006_T014_N1_BODY`; same `-File` path error | 49102071267 / 49102066947 |
| *(this tip)* | `cursor/harness-ps-stderr` | GREEN (TEST fix) | T013/T014 | Pass after Windows `-File "path"` quoting | **pending scratch/CI** | — |

**R1 label**: TEST defect — expected grandchild runs `.ps1` and holds/writes stderr; actual PowerShell never started the script (`path's format is not supported`); harness correctly drained EOF and reported real exit; wrong lines were T013/T014 `$psi.Arguments = ... -File ''{gcPath}''`.

## r2 (2026-12-15) — T014 whole-tree cleanup (FU-5)

| Commit SHA | Branch | Phase | Test | Expected | Actual | GitHub run id |
|------------|--------|-------|------|----------|--------|---------------|
| `7c21925` | `cursor/harness-ps-stderr` | RED (CI) | T014 | finally cleanup clears grandchild | Failed ~8 s — `Sleeper process <pid> still running after finally cleanup (file …gcm006-n1-child-…)`; T013 Passed; FW 63/64 | 49541528285 / 49541549850 |
| *(this tip)* | `cursor/harness-ps-stderr` | GREEN (TEST+harness) | T014 | Pass after kill-on-close job + `KillProcessTreeFromRoot` | **pending scratch/CI** | — |

**R2 label**: Harness defect — EOF timeout path parent already exited; root `taskkill /T` cannot reach orphan grandchild; pid-file cleanup used a bare `taskkill` without stream redirect / descendant walk / `Process.Kill` fallback. Fix: job containment + whole-tree killer shared by harness timeout and test finally.
