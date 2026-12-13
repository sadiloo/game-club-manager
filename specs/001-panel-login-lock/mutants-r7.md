# Panel login lock — Mutant Kill Report (r7)

Runner: `python3 specs/001-panel-login-lock/run_mutants_r7.py --log-dir /tmp/panellock-r7-mutants-full`  
Re-runs: E3 after reservation killer → `/tmp/panellock-r7-mutants-e3`

Baseline GREEN topic: `Passed! … Total: 167` (after Clar2/E3 tests)

## Results (all KILLED)

| ID | Mutation | Verdict | Killing shipped test(s) |
|----|----------|---------|-------------------------|
| RF3 | per-IP decision gate removed | KILLED | `parallel_distinct_usernames_one_ip_allows_at_most_ip_wrong_limit_hash_verifies` |
| M28b | IP eviction ordinal tie-break reversed | KILLED | `client_ip_eviction_equal_last_failure_evicts_ordinal_smallest_unlocked_key` |
| W1–W4 | sliding-window mutants | KILLED | R7N7 suite |
| N1 | capacity-full blocks correct PIN | KILLED | good_pin_returns_200 + Clar2 F1 session/untracked |
| N1b | wrong PIN at capacity skips IP count | KILLED | wrong_pin_returns_401_and_counts_ip |
| O3 | IPv4-mapped normalisation removed | KILLED | R7O3 quartet |
| ICC | isCurrentClient always false | KILLED | `list_locked_client_ips_marks_is_current_client_for_caller_ip_only` |
| R7/R8 | dead members re-added | KILLED | tracker_has_no_public… |
| K2, E2, E5, D4, B2r, O5a, O5b, T2, M11a | r6b carry-over | KILLED | (same as r6b) |
| E3 | capacity full → MayVerify | KILLED | `reserve_pin_verify_slot_at_username_capacity_returns_not_trackable_capacity_full` |

Note: The first full run left E3 SURVIVED (HTTP path observationally equivalent under F1). Re-run after `reserve_pin_verify_slot_at_username_capacity_returns_not_trackable_capacity_full` → **E3 KILLED** (`/tmp/panellock-r7-mutants-e3`).
