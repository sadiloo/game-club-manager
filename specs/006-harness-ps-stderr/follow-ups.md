# Follow-ups — 006 harness PowerShell stderr

## Mutant results (r5, Windows CI)

| Mutant | Commit | Branch | CI run | Result |
|--------|--------|--------|--------|--------|
| M1-full — drop stderr from exit/timeout messages | `24f17e90ccab70d82a382df16f7e960753078e46` | `diag-006-m1` | 48070270494 | **KILLED** |
| M2 — omit parameterless `WaitForExit()` after timed wait | `099ee75fcb3fece0b0f2fd8ba33d272fa9590a6c` | `diag-006-m2` | 48070280008 | **SURVIVED** (1/1) |
| M3 — skip taskkill on timeout | `1857cf91ba34745dadb040c31947818e0a2d6949` | `diag-006-m3` | 48070279014 | **KILLED** |
| M4 — discard read of `ExitCode` on timeout | `5096bcef914a91231b64d28c3e385fa6b01e19e0` | `diag-006-m4` | 48070281400 | **KILLED** |

## FU-1 — M2 survived (test-strength gap, not a code defect)

M2 survived 1/1 in CI run 48070280008 (diag-006-m2 @ 099ee75f). Reason: the drain race can't be forced deterministically without a production delay seam. Proposed follow-up: a seam-based deterministic drain test.

## FU-2 — Shell flake (unrelated to 006)

ShellPanelNavigationFailureTests.shell_stopped_in_flight_operator_nav_shows_offline_data_not_about_blank failed once (Assert.NotEqual about:blank, :290) in CI run 48070280008; unrelated to 006 (M2 touches only the Kiosk harness; the same job passed in GREEN, M1, M3 and M4).
