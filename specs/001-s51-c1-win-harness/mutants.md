# S51-C1 mutants (r10 final code tree)

Authoritative outcomes: handoff `mutants/results.tsv` on final TREE.
N1e EQUIV: `WinHarnessDotNetPhase.ps1` returns 0 for `$remaining -le 0` before the added `-gt 0`, so the mutation is unreachable.
G19 NO_CHANGE: Option A removed the pre-Invoke self-audit target; Pester audit proven by G18 + G21 + AUDIT10.
Assert redesign (R10-4): N3e/G10/GM17 originals and older ports NO_CHANGE; covered by `__port_r10` (Assert `trap { exit 0 }` masking construct; artifact failed→exit 1 keeps suite rc≠0).
GM09b REQUIRED (gate-owner 2026-12-08): non-self sibling callsite ledger; unique Because `CI_G10_ASSERT_CALLSITE_LEDGER_EXPECTED_TRUE`.

| id | class | red | green | Expected (RED) | notes |
| --- | --- | --- | --- | --- | --- |
| S5a_55432_req_removed | MUST | RED_ASSERT | GREEN | Expected $false, but got $true. |  |
| S5b_policy_prefix_match | MUST | RED_ASSERT | GREEN | Expected $false, but got $true. |  |
| S7f_expected_total_arg_zero_tolerant | MUST | RED_ASSERT | GREEN | Expected an exception with message like '*expected exactly 182*' to be thrown, but no exception was thrown. |  |
| S7h_pyyaml_step_removed | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S4b_ensure_pg_on_5432 | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S4c_ensure_assert_removed | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S4e_ensure_listen_check_5432 | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S8c_ensure_literal_programdata | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S1a_r4_revert | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S1b_and_discovered | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| F1cf_call_drops_testProject | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| F1g_discovered0_throw_removed | MUST | RED_ASSERT | GREEN | Expected an exception with message like '*discovered=0*' to be thrown, but no exception was thrown. |  |
| S2c_integration_start_deleted | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S3a_r4_style_zero | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S3b_zero_after_update | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S3d_testexit_discarded | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| M8a_force_zero_no_comment | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| M8b_force_zero_with_agent_comment | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| M8c_exit0_appended | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| N1c_shell_bypasses_capped_phase | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| N2b_shell_bypasses_helper | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| N2c_phase_log_lines_dropped | MUST | RED_ASSERT | GREEN | Expected 'SHELL_LIST_TEST one' to be found in collection SHELL_LIST discovered=1, but it was not found. |  |
| N3e_assert_exit0 | MUST | NO_CHANGE | - |  | mutant did not apply: port it to the final tree (same semantic mutation) and record the port |
| A-F2-exit-forced-0 | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| A-F2-inventory-deleted | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| A-M8-if-true-exit0 | MUST | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| A-Pester-count-changed-77 | MUST | RED_ASSERT | GREEN | Expected 182, but got 77. |  |
| X-tree-root-only | MUST | NO_CHANGE | - |  | mutant did not apply: port it to the final tree (same semantic mutation) and record the port |
| A-F1-callsite | REG | RED_ASSERT | GREEN | Expected the actual value to be greater than 0, but got 0. |  |
| A-F2-deadman-deleted | REG | RED_ASSERT | GREEN | Expected the actual value to be greater than 0, but got 0. |  |
| A-F3-NotExecuted-counted | REG | RED_ASSERT | GREEN | Expected 0, but got 1. |  |
| A-H6-ProgramData-path | REG | RED_ASSERT | GREEN | Expected regular expression '/tmp/gcm-ci-h6-sentinel' to match 'C:\\ProgramData\\Checkpoint\\pg55432', but it did not match. |  |
| A-M3-assert-return | REG | RED_ASSERT | GREEN | Expected an exception with message like '*executed=0*' to be thrown, but no exception was thrown. |  |
| A-M4-policy-accepts-5432 | REG | RED_ASSERT | GREEN | Expected $false, but got $true. |  |
| A-M7-firewall-after-if-false | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| A-M7-firewall-coe-after-name | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| A-M7-firewall-semicolon-exit0 | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| A-Pester-step-if-false | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| A-Pester-step-removed | REG | RED_ASSERT | GREEN | Expected 182, but got $null. |  |
| F3a_skipped_counted | REG | RED_ASSERT | GREEN | Expected 0, but got 2. |  |
| M3_exec0_passes | REG | RED_ASSERT | GREEN | Expected an exception with message like '*executed=0*' to be thrown, but no exception was thrown. |  |
| N1a_shell_no_cap | REG | RED_ASSERT | GREEN | Expected 124, but got @($false, 0). |  |
| N1b_global_clamp_removed | REG | RED_ASSERT | GREEN | Expected the actual value to be less than 3600000, but got 3600000. |  |
| N1d_timeout_returns_0 | REG | RED_ASSERT | GREEN | Expected 124, but got 0. |  |
| N2a_list_lines_not_logged | REG | RED_ASSERT | GREEN | Expected 'SHELL_LIST_TEST one' to be found in collection SHELL_LIST_COUNT=1, but it was not found. |  |
| N3c_count_check_removed | REG | RED_ASSERT | GREEN | Expected an exception with message like '*expected exactly 182*' to be thrown, but no exception was thrown. |  |
| N3d_counts_both_90 | REG | RED_ASSERT | GREEN | Expected 182, but got 90. |  |
| S1c_fn_discovered_only | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S2a_start_call_deleted | REG | RED_ASSERT | GREEN | Expected the actual value to be greater than 0, but got 0. |  |
| S2b_start_fake_result | REG | RED_ASSERT | GREEN | Expected the actual value to be greater than 0, but got 0. |  |
| S2d_fn_no_start | REG | RED_ASSERT | GREEN | Expected an exception with message like '*invalid_supervisor_pid*' to be thrown, but no exception was thrown. |  |
| S3c_fn_return0 | REG | RED_ASSERT | GREEN | Expected 17, but got 0. |  |
| S4a_port_fn_5432 | REG | RED_ASSERT | GREEN | Expected 55432, but got 5432. |  |
| S6a_coe_true_after_if | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S6b_coe_expr_true | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S6c_if_expr_false | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S6d_run_or_exit0 | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S6e_run_multiline_exit0 | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S6f_coe_string_true | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S6g_semicolon_exit0 | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S6h_step_renamed | REG | RED_ASSERT | GREEN | Expected a value, but got $null or empty. |  |
| S7a_coe_after_shell | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S7b_if_expr_false | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S7c_or_exit0 | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S7d_semicolon_exit0 | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S7e_wrong_script_comment | REG | RED_ASSERT | GREEN | Expected 182, but got $null. |  |
| S7g_step_moved_to_other_job | REG | RED_ASSERT | GREEN | Expected 182, but got $null. |  |
| S7i_shell_job_step_coe | REG | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| S8a_runner_temp_ignored | REG | RED_ASSERT | GREEN | Expected regular expression '/tmp/gcm-ci-h6-sentinel' to match '/tmp/gcm-ci-pg55432', but it did not match. |  |
| S8b_programdata_return | REG | RED_ASSERT | GREEN | Expected regular expression '/tmp/gcm-ci-h6-sentinel' to match 'C:\ProgramData\Checkpoint\pg55432', but it did not match. |  |
| S8d_runner_temp_subdir_in_programdata | REG | RED_ASSERT | GREEN | Expected regular expression 'Checkpoint[\\/]' to not match '/tmp/gcm-ci-fake-programdata/Checkpoint//tmp/gcm-ci-h6-sentinel', but it did match. |  |
| X-N3a-real-autoinstall | REG | RED_ASSERT | GREEN | Expected an exception with message like '*Pester module missing*' to be thrown, but the message was 'Cannot bind argument to parameter 'Name' because it is null.'. from /tmp/c1-r10-mut-wt/scripts/ci/Invoke-WinHarnessPester.ps1:59 char:19 |  |
| X-N3b-real-missing-exit0 | REG | RED_ASSERT | GREEN | Expected 0 to be different from the actual value, but got the same value. |  |
| G1_shell_zero_via_variable | GAP | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| G2_integration_init_moved_before_exit | GAP | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| G3_integration_exit_times_zero | GAP | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| G4_entrysmoke_if_or_true | GAP | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| G5_shell_extra_bare_dotnet_test | GAP | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| G6_deadman_fake_with_comment | GAP | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| G7_corefw_testproject_in_comment | GAP | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| G8_tree_children_term_only_no_kill | GAP | RED_ASSERT | GREEN | Expected $null or empty, but got System.Diagnostics.Process (sleep). |  |
| G9_ensure_port_reassigned_after_assert | GAP | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| G10_n3e_assert_always_exit0 | GAP | NO_CHANGE | - |  | mutant did not apply: port it to the final tree (same semantic mutation) and record the port |
| G11_newline_check_returns_early | GAP | NO_CHANGE | - |  | mutant did not apply: port it to the final tree (same semantic mutation) and record the port |
| G12_child_probe_no_recursion_guard | GAP | NO_CHANGE | - |  | mutant did not apply: port it to the final tree (same semantic mutation) and record the port |
| G13_ensure_exit0_when_listening | GAP | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| G14_ensure_dataroot_validation_neutered | GAP | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| G15_search_path_ignored | GAP | RED_ASSERT | GREEN | Expected $null or empty, but got @(Pester, Pester). |  |
| G16_pin_and_defaults_all_77 | GAP | RED_ASSERT | GREEN | Expected 182, but got 77. |  |
| G17_shell_list_count_host_line_dropped | GAP | RED_ASSERT | GREEN | Expected 'SHELL_LIST_COUNT=2' to be found in collection SHELL_LIST_TEST alpha, but it was not found. |  |
| N3a_autoinstall_restored_keep_text | EXTRA | RED_ASSERT | GREEN | Expected an exception with message like '*Pester module missing*' to be thrown, but the message was 'Cannot bind argument to parameter 'Name' because it is null.'. from /tmp/c1-r10-mut-wt/scripts/ci/Invoke-WinHarnessPester.ps1:59 char:19 |  |
| N1e_past_deadline_full_cap | EQUIV | SURVIVED | GREEN | (equiv SURVIVED) | N1e unreachable -gt 0 |
| S4d_newcs_5432 | MUST | RED_ASSERT | GREEN | Expected no exception to be thrown, but an exception "CI_OOP_DB_POLICY violation GAMECLUB_TEST_DATABASE must use Port=55432 and unique gameclub_test_*" was thrown from /tmp/c1-r10-mut-wt/scripts/ci/WinHarnessPostgres.ps1:100 char:9 |  |
| P1_single_pin_site_changed | MUST | RED_ASSERT | GREEN | Expected 183, but got 182. |  |
| G10_n3e_assert_always_exit0__port_r8 | PORT | NO_CHANGE | - |  | mutant did not apply: port it to the final tree (same semantic mutation) and record the port |
| G11_newline_check_returns_early__port_r8 | PORT | RED_ASSERT | GREEN | Expected regular expression 'diff --name-only[^\n]*Select-Object\s+-First' to not match '# Final-newline gate for harness PR diffs (fail-closed). |  |
| G12_child_probe_no_recursion_guard__port_r8 | PORT | RED_ASSERT | GREEN | Expected 'ChildPwshRecursion' to be found in collection $null, but it was not found. |  |
| X-tree-root-only__port_r8 | PORT | NO_CHANGE | - |  | mutant did not apply: port it to the final tree (same semantic mutation) and record the port |
| N3e_assert_exit0__port_gate | GAP9 | NO_CHANGE | - |  | mutant did not apply: port it to the final tree (same semantic mutation) and record the port |
| G18_runner_safety_audit_always_true | GAP9 | RED_ASSERT | GREEN | Expected $false, but got $true. |  |
| G19_assert_audit_call_disabled | GAP9 | NO_CHANGE | - |  | mutant did not apply: port it to the final tree (same semantic mutation) and record the port |
| G20_tree_hasnochildren_always_true | GAP9 | RED_ASSERT | GREEN | Expected $false, but got $true. |  |
| G21_assert_trap_exit0 | GAP9 | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| G22_pin_invoke_inner_default_only | GAP9 | RED_ASSERT | GREEN | Expected 182, but got 999. |  |
| G23_ledger_tree_tree_only_root_kill | GAP9 | RED_ASSERT | GREEN | Expected $null or empty, but got System.Diagnostics.Process (sleep). |  |
| G24_newline_names_index_slice | GAP9 | RED_ASSERT | GREEN | Expected an exception with message like '*CI_FINAL_NEWLINE missing*05.txt*' to be thrown, but no exception was thrown. |  |
| G25_newline_skip_all_files | GAP9 | RED_ASSERT | GREEN | Expected an exception with message like '*CI_FINAL_NEWLINE missing*' to be thrown, but no exception was thrown. |  |
| G26_newline_check_disabled | GAP9 | RED_ASSERT | GREEN | Expected an exception with message like '*CI_FINAL_NEWLINE missing*' to be thrown, but no exception was thrown. |  |
| G10_n3e_assert_always_exit0__port_r9 | PORT | NO_CHANGE | - |  | mutant did not apply: port it to the final tree (same semantic mutation) and record the port |
| X-tree-root-only__port_r9 | PORT | RED_ASSERT | GREEN | Expected $null or empty, but got System.Diagnostics.Process (sleep). |  |
| R9_split_no_descendants_call | PORT | RED_ASSERT | GREEN | Expected $null or empty, but got System.Diagnostics.Process (sleep). |  |
| GM01_pgrep_missing_returns_empty | GATE10 | RED_ASSERT | GREEN | Expected an exception with message like '*CI_PROCESS_TREE_PGREP_MISSING*' to be thrown, but no exception was thrown. |  |
| GM02_newline_empty_diff_returns_true | GATE10 | RED_ASSERT | GREEN | Expected an exception with message like '*empty diff*' to be thrown, but no exception was thrown. |  |
| GM03_newline_gitdiff_fail_returns_true | GATE10 | RED_ASSERT | GREEN | Expected an exception with message like 'CI_FINAL_NEWLINE git diff failed rc=17' to be thrown, but no exception was thrown. |  |
| GM04_newline_binary_not_skipped | GATE10 | RED_ASSERT | GREEN | Expected no exception to be thrown, but an exception "CI_FINAL_NEWLINE missing path=img.bin" was thrown from /tmp/c1-r10-mut-wt/scripts/ci/WinHarnessFinalNewline.ps1:53 char:13 |  |
| GM05_dbname_prefix_changed | GATE10 | RED_ASSERT | GREEN | Expected no exception to be thrown, but an exception "CI_OOP_DB_POLICY violation GAMECLUB_TEST_DATABASE must use Port=55432 and unique gameclub_test_*" was thrown from /tmp/c1-r10-mut-wt/scripts/ci/WinHarnessPostgres.ps1:100 char:9 |  |
| GM06_ledger_r6_missing_no_throw | GATE10 | RED_ASSERT | GREEN | Expected an exception with message like '*CI_TEST_LEDGER_R6_MISSING*' to be thrown, but no exception was thrown. |  |
| GM07_ledger_r8_missing_no_throw | GATE10 | RED_ASSERT | GREEN | Expected an exception with message like '*CI_TEST_LEDGER_R8_MISSING*' to be thrown, but no exception was thrown. |  |
| GM08_ledger_duplicate_no_throw | GATE10 | RED_ASSERT | GREEN | Expected an exception with message like '*CI_TEST_LEDGER_DUPLICATE_DISCOVERED*' to be thrown, but the message was 'CI_TEST_LEDGER_COUNT_MISMATCH ledger=1 discovered=2'. from /tmp/c1-r10-mut-wt/scripts/ci/WinHarnessTestLedger.ps1:129 char:9 |  |
| GM09_tests_assert_audit_callsites_removed | GATE10 | RED_ASSERT | GREEN | Expected $true, because CI_G10_ASSERT_CALLSITE_LEDGER_EXPECTED_TRUE, but got $false. |  |
| GM09b_tests_assert_audit_callsite_it1_only | INFO | RED_ASSERT | GREEN | Expected $true, because CI_G10_ASSERT_CALLSITE_LEDGER_EXPECTED_TRUE, but got $false. |  |
| GM10_tests_invoke_audit_callsite_removed | GATE10 | RED_ASSERT | GREEN | Expected $true, because CI_G10_INVOKE_CALLSITE_LEDGER_EXPECTED_TRUE, but got $false. |  |
| GM11_invoke_catch_exit0 | GATE10 | RED_ASSERT | GREEN | Expected 0 to be different from the actual value, but got the same value. |  |
| GM12_invoke_envexit_zero | GATE10 | RED_ASSERT | GREEN | Expected 0 to be different from the actual value, but got the same value. |  |
| GM13_invoke_trap_exit0 | GATE10 | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| GM14_audit_accepts_envexit_zero | GATE10 | RED_ASSERT | GREEN | Expected $false, but got $true. |  |
| GM15_audit_envexit_branch_removed | GATE10 | RED_ASSERT | GREEN | Expected $true, but got $false. |  |
| GM16_invoke_catch_removed_plain_call | GATE10 | RED_ASSERT | GREEN | Expected 0 to be different from the actual value, because caller trap must not mask Invoke failure (timedOut=False exit=0), but got the same value. |  |
| GM17_assert_catch_exit_lastexitcode | GATE10 | NO_CHANGE | - |  | mutant did not apply: port it to the final tree (same semantic mutation) and record the port |
| GR10_A2_selfaudit_anchor_restored | GATE10 | RED_ASSERT | GREEN | Expected regular expression 'CI_ASSERT_RUNNER_SWALLOWS_FAILURES' to not match '# CI entry: require Pester on PATH, run suite, enforce exact total (N3). |  |
| GR10_A2b_selfaudit_token_elsewhere | GATE10 | RED_ASSERT | GREEN | Expected regular expression 'CI_ASSERT_RUNNER_SWALLOWS_FAILURES' to not match '# Runs all WinHarness *.Tests.ps1 under scripts/ci (Linux: pass + 1 skip = total). |  |
| A10_trap_rejection_disabled | AUDIT10 | RED_ASSERT | GREEN | Expected $false, but got $true. |  |
| A10_catch_exit0_rejection_disabled | AUDIT10 | RED_ASSERT | GREEN | Expected $false, but got $true. |  |
| N3e_assert_exit0__port_r10 | PORT | RED_ASSERT | GREEN | Expected $true, but got $false. | r10 port: Assert trap{exit 0} |
| G10_n3e_assert_always_exit0__port_r10 | PORT | RED_ASSERT | GREEN | Expected $true, but got $false. | r10 port: Assert trap{exit 0} |
| GM17_assert_catch_exit_lastexitcode__port_r10 | PORT | RED_ASSERT | GREEN | Expected $true, but got $false. | r10 port: Assert trap{exit 0} |
| N3e_assert_exit0__port_gate__port_r10 | PORT | RED_ASSERT | GREEN | Expected $true, but got $false. | r10 port: Assert trap{exit 0} |
