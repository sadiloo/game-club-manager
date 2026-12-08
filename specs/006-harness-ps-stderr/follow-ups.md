# Follow-ups — 006 harness PowerShell stderr

## Mutant results (r5, Windows CI)

| Mutant | Commit | Branch | CI run | Result |
|--------|--------|--------|--------|--------|
| M1-full — drop stderr from exit/timeout messages | `24f17e90ccab70d82a382df16f7e960753078e46` | `diag-006-m1` | 48070270494 | **KILLED** |
| M2 — omit parameterless `WaitForExit()` after timed wait | `099ee75fcb3fece0b0f2fd8ba33d272fa9590a6c` | `diag-006-m2` | 48070280008 | **SURVIVED** (1/1) — addressed in r6 by T013 (must RED on M2/M2b) |
| M3 — skip taskkill on timeout | `1857cf91ba34745dadb040c31947818e0a2d6949` | `diag-006-m3` | 48070279014 | **KILLED** |
| M4 — discard read of `ExitCode` on timeout | `5096bcef914a91231b64d28c3e385fa6b01e19e0` | `diag-006-m4` | 48070281400 | **KILLED** |

## FU-1 — M2 drain proof (rewritten r6)

**Superseded premise**: FU-1 previously said the drain race "can't be forced deterministically without a production delay seam". That premise is **wrong**. A grandchild that inherits the redirected stderr handle and writes only after a test-owned handshake (C-B1) separates process-exit from pipe-EOF without a production seam. r6 adds T013; M2/M2b MUST go RED. Pending CI on r6 tips.

## FU-2 — Shell flake (unrelated to 006)

ShellPanelNavigationFailureTests.shell_stopped_in_flight_operator_nav_shows_offline_data_not_about_blank failed once (Assert.NotEqual about:blank, :290) in CI run 48070280008; unrelated to 006 (M2 touches only the Kiosk harness; the same job passed in GREEN, M1, M3 and M4).

## FU-3 — R-N3 StringBuilder lock (r6)

No deterministic RED-by-assertion was found for concurrent `StringBuilder.AppendLine` vs `ToString` on the timeout path without a production seam or timing flake. Per brief: **no code change** this round. Optional follow-up: lock around Append/ToString if a deterministic RED appears.

## FU-4 — T012 PID-file write window (R-N6 note)

If a slow runner does not finish writing both PID files before the 10 s harness timeout returns, T012 fails loud with "PID marker files were not written". Fixing that without widening `timeoutMs` / Fact Timeout needs a READY handshake before the long sleep (removed as unused in N5) or a longer harness window. Left as follow-up; fails closed (no fake green).

## Amendment 1 record

L6' SIGNATURE + CALLER FREEZE (بن 2026-12-08 19:22 Asia/Tehran): sha256 `50dd02ba8cde5811d06fea4315a2925a6a12a659990c7ae3babca26d152f0626`.
