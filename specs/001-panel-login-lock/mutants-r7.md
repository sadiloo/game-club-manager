# Panel login lock — Mutant Kill Report (r7)

Runner: `python3 specs/001-panel-login-lock/run_mutants_r7.py --log-dir /tmp/panellock-r7-mutants`

## Core r7 mutants (2026-12-08, `/tmp/panellock-r7-mutants/summary.txt`)

Baseline GREEN topic: `Passed! … Total: 164`

| ID | Mutation | Verdict | Killing shipped test(s) |
|----|----------|---------|-------------------------|
| RF3 | per-IP decision gate removed | KILLED | `parallel_distinct_usernames_one_ip_allows_at_most_ip_wrong_limit_hash_verifies` |
| M28b | IP eviction ordinal tie-break reversed | KILLED | `client_ip_eviction_equal_last_failure_evicts_ordinal_smallest_unlocked_key` |
| W1 | gap rule restored for IP | KILLED | sliding N7 suite (8 failed) |
| W2 | age exactly window still counts | KILLED | `…exactly_15m00…` HTTP+tracker |
| W3 | age window-1s not counted | KILLED | `…14m59s…` HTTP+tracker |
| W4 | never drop old IP failures | KILLED | spaced-10-minutes never locks |
| N1 | capacity-full blocks correct PIN | KILLED | `capacity_full_active_locks_real_operator_good_pin_returns_200` (+ Clar2 F1 session test in runner filter) |
| N1b | wrong PIN at capacity not counted vs IP | KILLED | `capacity_full_active_locks_real_operator_wrong_pin_returns_401_and_counts_ip` |
| O3 | IPv4-mapped normalisation removed | KILLED | R7O3 quartet |
| R7 | re-add MaxTrackableUsernameLength | KILLED | `tracker_has_no_public_max_trackable…` |
| R8 | re-add RegisterClientIpSuccess | KILLED | same |
| ICC | isCurrentClient always false | pending re-run after UI/G1 | `list_locked_client_ips_marks_is_current_client_for_caller_ip_only` |

Carry-over r6b killers still in `run_mutants_r7.py`: K2, E2, E3, M11a, E5, D4, B2r, O5a, O5b, T2 — re-run full batch after S1 load-B frees the tree.
