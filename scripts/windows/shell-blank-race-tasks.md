# SHELL-BLANK race diagnostics — tasks

## Completed (2e–2i)

Outcome/aggregate/workflow guards, trx classification, newline fail-closed, CI proof isolation, behavioural filter guard (metadata probe + Windows list-tests), contract mutant suite, archive validate/guard.

## Step 2j (gate 2i NO-GO)

- T-2j-1: Category `ShellBlankRaceCiMetadataProbe` on metadata probe; exclude only in `.github/workflows/ci.yml` linux test filter; guard + mutant that Windows checks still run the probe.
- T-2j-2: `Invoke-CiShellIntegrationTestRun` propagates scalar exit code; contract + mutant `x_ci_shell_drop_exit_capture`.
- T-2j-3: Trait reader merges base-type chain + assembly-level traits; unit tests + base-class mutant kills guard.
- T-2j-4: Regenerate full 2e–2i mutant evidence on final tree (tree sha in header, RED line+rc, GREEN).
- T-2j-5: `GITHUB_ACTIONS=true` refuses `-RepoRootParam`/`-BaseRefParam` on newline check; refuse literal WindowsShell filter in `ci-shell.ps1`; contract tests each.
- T-2j-6: Kill survivors `y_proof_trx_note_off`, `z_listonly_validation_off`, `z_windows_listonly_step_removed`, `z_pr_paths_drop_ci_shell`.
- T-2j-7: Restore archive-proof FORCE/artifact-dir ordering guard + mutant `x_force_before_dir_check`.
