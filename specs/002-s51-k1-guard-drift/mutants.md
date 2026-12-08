# S51-K1 box gate mutants

Runner filter: `Category!=MutantRed` on `tests/GameClub.Kiosk.Core.Tests` (359 tests at r12; command: `scripts/agent/test.sh ... -c Release --filter "Category!=MutantRed"` → Passed: 359).

## Equivalent (not killed — intentional product behavior)

| Mutant | Reason |
|--------|--------|
| F10_capture_group_dropped | Mutant sets `Group` to the real group name `Checkpoint Internet Off`; empty capture group is drift, but replacing with the correct group is a no-op for compare. |
| K11_setsmatch_allows_duplicate_display | Duplicate display-name rules are already rejected by product `SetsMatch` cardinality; relaxing duplicate handling does not change pass/fail on realistic captures. |

## Killed mutants (product-output tests)

| Mutant | Killing test(s) |
|--------|-----------------|
| F1_capture_drops_remoteaddress | `drift_capture_script_round_trip_asserts_emitted_rule_fields_F1_F13` |
| F2_capture_drops_protocol | `drift_capture_script_round_trip_asserts_emitted_rule_fields_F1_F13` |
| F3_capture_drops_program | `drift_capture_emits_program_any_for_programless_rules`, `drift_capture_script_round_trip_asserts_emitted_rule_fields_F1_F13` |
| F4_capture_remoteport_from_local | `drift_capture_script_round_trip_asserts_emitted_rule_fields_F1_F13` |
| F5_capture_localport_dropped | `drift_capture_script_round_trip_asserts_emitted_rule_fields_F1_F13` |
| F6_capture_enabled_always_true | `box_F6_capture_enabled_always_true_kill` |
| F7_capture_profile_always_any | `box_F7_capture_profile_not_any_kill` |
| F8_capture_action_allow | `box_F8_capture_action_allow_kill` |
| F9_capture_direction_outbound | `box_F9_capture_direction_outbound_kill` |
| F11_capture_profile_enabled_true | `box_F11_capture_profile_enabled_true_kill` |
| F12_capture_profile_outbound_block | `box_F12_capture_profile_outbound_block_kill` |
| F13_capture_profile_allowlocal_false | `box_F13_capture_profile_allowlocal_false_kill` |
| K4_compare_ignores_program | `drift_in_place_server_repair_script_clears_stray_program`, `drift_simulator_single_field_converges_on_first_pass` (F06 Program) |
| K5_compare_ignores_protocol | `drift_simulator_single_field_converges_on_first_pass` (F21), `mutant_compare_field_mismatch_detected` (Protocol) |
| K6_compare_ignores_ports | `drift_simulator_single_field_converges_on_first_pass` (F07/F17), `mutant_compare_field_mismatch_detected` (RemotePort) |
| K7_compare_ignores_action | `box_F8_capture_action_allow_kill`, `box_K7_compare_ignores_action_kill` |
| K8_compare_ignores_direction | `box_F9_capture_direction_outbound_kill`, `box_K8_compare_ignores_direction_kill` |
| K9_compare_ignores_group_field | `box_K9_compare_ignores_group_kill` |
| K12_profiles_ignore_allowlocal | `box_F13_capture_profile_allowlocal_false_kill`, `box_K12_profiles_ignore_allowlocal_kill` |
| K15_profiles_missing_profile_ok | `box_K15_profiles_missing_profile_ok_kill` |
| R6_steps_legacy_remove_before_new | `drift_repair_upgrades_legacy_guid_named_rule_to_stable_name_in_one_script`, `drift_repair_new_failure_leaves_legacy_rule_unremoved` |
| R7_steps_remove_silently_continue | `box_R7_steps_remove_silently_continue_kill` |
| R9_steps_eap_not_stop | `drift_generated_fragments_set_error_action_stop` |

## r10 gate survivors killed (parent `37e63d2`)

| Mutant | Killing test(s) |
|--------|-----------------|
| GUARD1_ci_windows_filter_drops_mutantred | `ci_yml_filters_list_tests_exclude_mutant_red_logs` |
| GUARD2_ci_ubuntu_filter_drops_mutantred | `ci_yml_filters_list_tests_exclude_mutant_red_logs` |
| SPLIT1_flush_drops_triggering_line | `drift_repair_split_steps_second_chunk_runs_after_first_ok` |
| P2b_tcp_no_localport | `drift_in_place_server_tcp_pins_P2b_set_rule_and_tcp_filters` |
| P2f_new_tcp_no_localport | `drift_new_server_tcp_pins_P2f_localport_on_add` |
| PROBE1_waitforexit_unchecked | `drift_probe_product_fail_closed_contract`, `drift_probe_hung_executable_returns_false_without_orphan` (r11 behavioural; source grep removed) |
| PROBE2_no_kill_on_timeout | `drift_probe_product_fail_closed_contract`, `drift_probe_hung_executable_returns_false_without_orphan` (r11 child-PID scoped) |
| PROBE3_no_resolve_cache | `drift_probe_product_fail_closed_contract`, `drift_probe_resolve_caches_first_success_when_override_cleared` |

## r11 gate blockers closed (base `10f798bba6694cc7c8aaa4384bbb5f8a5e72806b`)

| Mutant | Killing test(s) |
|--------|-----------------|
| MARK1_chunk_no_ok_marker | `drift_repair_split_steps_second_chunk_runs_after_first_ok` (`Assert.Equal(steps.Count, markerCount);`) |
| PROBE1_waitforexit_unchecked | `drift_probe_product_fail_closed_contract`, `drift_probe_hung_executable_returns_false_without_orphan` |
| PROBE2_no_kill_on_timeout | `drift_probe_product_fail_closed_contract`, `drift_probe_hung_executable_returns_false_without_orphan` |
| PROBE3_no_resolve_cache | `drift_probe_product_fail_closed_contract`, `drift_probe_resolve_caches_first_success_when_override_cleared` |
| CIGUARD1_waitforexit_unchecked | `ci_yaml_guard_run_process_times_out_kills_tree_and_includes_timeout_command_stderr` |
| CIGUARD2_no_kill_on_timeout | `ci_yaml_guard_run_process_times_out_kills_tree_and_includes_timeout_command_stderr` |
| CIGUARD3_nonzero_exit_ignored | `ci_yaml_guard_run_process_non_zero_exit_throws_with_command_and_stderr` |

All r10 killed mutants (`F1-F9`, `F11-F13`, `K4-K9`, `K12`, `K15`, `R6`, `R7`, `R9`, `GUARD1/2/4/5`, `SPLIT1`, `P2b`, `P2f`, `PROBE3`, plus carried r9 `PP1/2/4/5/6/7`, `SIM1/2`, `P2a/c/d/e`) verified KILLED (RED -> GREEN) in r11.

r11-auto re-verified on tree `61a7d9a14528c7419be62c6bbbd77b9ca21412ca` (44/44 batch IDs in `summary-batch.txt` plus PROBE1/PROBE2/CIGUARD1–3). MARK1 anchor: `chunk.AppendLine("'drift_repair_ok'");` drop in `InternetFirewallMergedOffScriptBuilder.cs`.

Runner: `scripts/agent/k1-box-mutants/run-r10-mutant-kill.sh` (single-file `git checkout` restore) + gate `mut_r9.r10` for MARK1/GUARD4/GUARD5.

Regression: `scripts/agent/k1-box-mutants/mut.py` + `run-mut-r8.sh` (paths adapted under repo root for handoff logs).

## r12 (base `a8539735`, GREEN restore tree `24df563e442eec1a0cba5f5a88dd07d8d90e6299`, D1 tree `9ba8ba61aa617546082a3e3ef1cfcfdabfc1342b`)

B1'' non-zero-exit Contains non-vacuity (working-tree mutants on GREEN restore commit `62b16fa`; GREEN blob `82bfb4a765d8e935ac93ec5e372c2b5cea67208a` for `CiYamlMutantRedGuard.cs` unless noted).

| Mutant | Killing test | Assert id / text | GREEN blob | Mutant blob | RED rc |
|--------|--------------|------------------|------------|-------------|--------|
| CGMSG4_nonzero_msg_no_exitcode | `ci_yaml_guard_run_process_non_zero_exit_throws_with_command_and_stderr` | K1R12_NZ_EXITCODE | `82bfb4a765d8e935ac93ec5e372c2b5cea67208a` | `eaf0b7b55324645542151a47186fc064f0d4ab76` | Failed: 1 |
| CGMSG5_nonzero_msg_no_stderr | same | K1R12_NZ_STDERR | `82bfb4a765d8e935ac93ec5e372c2b5cea67208a` | `b1bbdd10f42cd2563fadfbbecf27c4e4dfe5e9fd` | Failed: 1 |
| CGMSG6_nonzero_msg_no_command | same | K1R12_NZ_COMMAND | `82bfb4a765d8e935ac93ec5e372c2b5cea67208a` | `9703a55557ef55ce117841885b8e79617f260807` | Failed: 1 |
| CGMSG7_nonzero_msg_only_command | same | K1R12_NZ_EXITCODE | `82bfb4a765d8e935ac93ec5e372c2b5cea67208a` | `703c66f7e600f2789d614f1b9051b10568d4758c` | Failed: 1 |
| CGMSG1_timeout_msg_no_ms | `ci_yaml_guard_run_process_times_out_kills_tree_and_includes_timeout_command_stderr` | Assert.Contains (ms) | `82bfb4a765d8e935ac93ec5e372c2b5cea67208a` | `0c2f10153553c0a9ca34ee8af7a9e80939ededa6` | Failed: 1 |
| CGMSG2_timeout_msg_no_command | same | Assert.Contains (command) | `82bfb4a765d8e935ac93ec5e372c2b5cea67208a` | `95b2d76ccc69984dba3d773328d8ce8b0c09b324` | Failed: 1 |
| CGMSG3_timeout_msg_no_stderr | same | Assert.Contains (stderr) | `82bfb4a765d8e935ac93ec5e372c2b5cea67208a` | `5bc9ce0b10b116bcc55a7da09947746f6d3e66e6` | Failed: 1 |
| CIGUARD1_waitforexit_unchecked | timeout test | Assert.Throws TimeoutException | `82bfb4a765d8e935ac93ec5e372c2b5cea67208a` | `3250c3917c1d3d20b5d0f6d98e6bd48493fba1f4` | Failed: 1 |
| CIGUARD2_no_kill_on_timeout | timeout test | Assert.Contains / PID exit | `82bfb4a765d8e935ac93ec5e372c2b5cea67208a` | `2e682e229dff2c554db0a79c88662f480fb33755` | Failed: 1 |
| CIGUARD3_nonzero_exit_ignored | non-zero test | Assert.Throws InvalidOperationException | `82bfb4a765d8e935ac93ec5e372c2b5cea67208a` | `dfb57c95b86fa38076ce18b56eebc088c9aae9ea` | Failed: 1 |
| TEST_MUTANT_contiguous_marker_in_script | non-zero test | K1R12_NZ_PRECOND_SCRIPT | tests blob `1052142db9ad410084d36ffd1be720b8bfaefad7` | (contiguous marker injected in script text) | Failed: 1 |

D1 (A1): **done** — removed duplicated hang block from `drift_probe_product_fail_closed_contract` (section 2 → comment renumber only). PROBE1/2/4 stay RED via `drift_probe_hung_executable_returns_false_without_orphan` alone (PID timeline assertion); PROBE3/5 stay RED via remaining contract sections.
