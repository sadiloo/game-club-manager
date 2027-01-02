# Follow-ups — 006 harness PowerShell stderr

## Mutant results (r5, Windows CI)

| Mutant | Commit | Branch | CI run | Result |
|--------|--------|--------|--------|--------|
| M1-full — drop stderr from exit/timeout messages | `24f17e90ccab70d82a382df16f7e960753078e46` | `diag-006-m1` | 48070270494 | **KILLED** |
| M2 — omit parameterless `WaitForExit()` after timed wait | `099ee75fcb3fece0b0f2fd8ba33d272fa9590a6c` | `diag-006-m2` | 48070280008 | **SURVIVED** (1/1) — addressed in r6 by T013 (must RED on M2/M2b) |
| M3 — skip taskkill on timeout | `1857cf91ba34745dadb040c31947818e0a2d6949` | `diag-006-m3` | 48070279014 | **KILLED** |
| M4 — discard read of `ExitCode` on timeout | `5096bcef914a91231b64d28c3e385fa6b01e19e0` | `diag-006-m4` | 48070281400 | **KILLED** |

## FU-1 — M2 drain proof (rewritten r6)

**Superseded premise**: FU-1 previously said the drain race "can't be forced deterministically without a production delay seam". That premise is **wrong**. A grandchild that inherits the redirected stderr handle and writes only after a test-owned handshake (C-B1) separates process-exit from pipe-EOF without a production seam. r6 adds T013; M2/M2b MUST go RED. Pending CI on r6/r7 tips.

## FU-2 — Shell flake (unrelated to 006)

ShellPanelNavigationFailureTests.shell_stopped_in_flight_operator_nav_shows_offline_data_not_about_blank failed once (Assert.NotEqual about:blank, :290) in CI run 48070280008; unrelated to 006 (M2 touches only the Kiosk harness; the same job passed in GREEN, M1, M3 and M4).

## FU-3 — R-N3 StringBuilder lock (r7 status: still open)

No deterministic RED-by-assertion was found for concurrent `StringBuilder.AppendLine` vs `ToString` on the timeout path without a production seam or timing flake. **r7: no code change** (harness frozen). Optional: lock around Append/ToString if a deterministic RED appears.

## FU-4 — T012 PID-file write window (r7 status: still open)

If a slow runner does not finish writing both PID/start files before the 10 s harness timeout returns, T012 fails loud with "PID marker files were not written". Fixing that without widening `timeoutMs` / Fact Timeout needs a READY handshake before the long sleep or a longer harness window. Left as follow-up; fails closed (no fake green). r7 adds start-record files; same race class applies.

## FU-5 — Grandchild orphans after EOF timeout (r7; fixed r2)

On the EOF-timeout path the parent has already exited, so `taskkill /T /F /PID <parent>` cannot reach an orphaned grandchild that still holds the redirected pipe. **r2 fix**: harness assigns the root to a kill-on-close job and on timeout calls `KillContainedTree` (TerminateJobObject + `KillProcessTreeFromRoot`); test finally uses the same tree killer (not bare pid-file taskkill). CI RED on `7c21925` T014 (`Sleeper process … still running after finally cleanup`) was the proof.

## FU-6 — ManualResetEventSlim disposed on throw (r7)

`using var` disposes `stdoutDone`/`stderrDone` on the throw path while reader callbacks may still call `Set` (net48). Likely benign; PENDING CI. Consider not disposing / guarding if a failure appears.

## FU-7 — WaitHandle.WaitAll on STA threads (r7)

`WaitHandle.WaitAll` throws `NotSupportedException` on STA threads. xUnit uses an MTA pool today — fine. If a future host forces STA, drain will break.

## FU-8 — `-File` ExecutionPolicy dependence (r7)

T013/T014 grandchild scripts use `powershell.exe -File`. CI default policy is OK; locked-down ExecutionPolicy environments may fail script launch. Not changed in r7.

## Amendment 1 record

L6' SIGNATURE + CALLER FREEZE (بن 2026-12-08 19:22 Asia/Tehran): sha256 `50dd02ba8cde5811d06fea4315a2925a6a12a659990c7ae3babca26d152f0626`.

## r7 harness freeze

Whole harness file blob `a20a250e6c02455ed0abba7c5fecc047700760d8` is frozen for r7; residual TOCTOU between identity check and `taskkill` is documented, not solved.

## N-1 — T016 fixture path can vacuous-match `"taskkill"` (logged)

T016 builds a missing exe path under temp whose filename contains the substring `taskkill` (`gcm006-missing-taskkill-… .exe`). On .NET Core, a start-failure detail that embeds the full path can satisfy `Assert.Contains("taskkill", detail)` via the path alone. net48 Windows CI is the verifying surface for the real `TryTaskKillTree` start-failure message; left as follow-up (no assert change in this lean fix).

## r1 (2026-12-15) — T013/T014 `-File` quoting (TEST defect, fixed)

Windows CI PR run 49102071267 / push 49102066947 on `07a7618`: T013/T014 RED. Console showed `Processing -File ''C:\Users\runneradmin\AppData\Local\Temp\gcm006-….ps1'' failed: The given path's format is not supported.` Root cause: T013/T014 set `ProcessStartInfo.Arguments` with PowerShell-style `''path''` single quotes; CreateProcess passes those quotes into the `-File` path → grandchild never runs → stderr EOF is immediate (T014 `timedOutEx` null; T013 missing `GCM006_LATE_*`). Fix: Windows double-quote `-File \"\"path\"\"` in both scripts. Harness drain unchanged (blob `a20a250e`).
