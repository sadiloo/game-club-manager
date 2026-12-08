# red-green-log — k-race-monotonic-offer r3

Base TREE `36276c272c2251a3350a16be29fbf1a641be7aec` @ `9145178`.

| Task | Test(s) | RED (before fix) | GREEN (after) |
|------|---------|------------------|---------------|
| T-r3-1 | `PcInternet_monotonic_probe_p9_*`, `probe_p6_*`, gate B3 | P9/P6 pins fail on r2 gate republish-all-finals (manual revert B3) | `scripts/agent/test.sh … --filter FullyQualifiedName~probe_p` → 2/2 pass |
| T-r3-2 | v1→v2→v1 restored (`stale_v1_after_v2_*`, `dequeue_skips_stale`) | r2: guardCalls=1; restored tests fail before B3 | monotonic filter 24/24 pass |
| T-r3-3 | `synchronously_at_offer`, `rg TestBypass` | X7 on bypass (r2) | bypass removed; X7 on gate (`mutant-logs/X7-red.log`) |
| T-r3-4 | `KraceFrameworkRulesTests`, race test probe line | (new) | net48 build OK; `KRACE_TEST_FRAMEWORK` in cell dry-run |
| T-r3-5 | actionlint | workflow expr error | `/tmp/actionlint` → exit 0 |
| T-r3-6 | `run-cell.sh` dry 2× | (harness r2) | validated=2 fail=0; workflow 4×50 + aggregate |
| T-r3-7 | M1-noprev, N1, N2, X6 + `run-mutants.sh` | survivors on r2 tree | `run-mutants.sh` all RED then GREEN (`mutant-logs/`) |
| T-r3-8 | newline script | stripped-file fail | all `git diff --name-only 0af6267...HEAD` end with `\n` |
| T-r3-9 | this file + handoff | — | complete |

Full suite: `GameClub.Kiosk.Core.Tests` net10.0 Debug/Release **257/257**; monotonic filter **20/20** repeat.
