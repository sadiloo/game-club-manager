# SHELL-BLANK step 2h red/green log

## B1 CI archive proof (TDD)

- RED: `shell-blank-race-ci-archive-proof.ps1` without `GCM_SHELL_BLANK_RACE_ARTIFACT_DIR` and assert wrapped in `ThrowsAny` — classifier never reaches `TEST_FAIL` / `INFRA_FAIL` as required (gate 2f NO-GO B1).
- GREEN: proof sets per-run artifact dir; dedicated `shell_blank_race_ci_proof_primary_assert_with_archive_note` (`Category=ShellBlankRaceCiProof`) uses real `Assert.Fail`; archive-only expects Passed + INFRA marker + `INFRA_FAIL`.

## B3 shallow newline check

- RED: depth-1 clone + old check printed `PASS files=0` (gate reproduction).
- GREEN: `fetch-depth: 0` in workflows; script fails on unresolved base, git diff error, or empty file list.

## B4 mutation coverage

- RED: `n_newline_patterns` / strip-newline byte-only / `n_guard_range` survived gate 2f.
- GREEN: temp worktree strip + real `final-newline-check`; patterns mutant via basename-only glob; guard cases id 29, -1, duplicate id, range-check-off.

## Step 2h (R1–R5)

- RED (R1): proof test on `ShellPanelNavigationFailureTests` inherited `Category=WindowsShell`; main `ci-shell` filter selected it (gate 2g B1).
- GREEN (R1): `ShellBlankRaceCiProofTests` class with only `ShellBlankRaceCiProof`; `ci-shell.ps1` uses `Category!=ShellBlankRaceCiProof`; `shell-blank-race-ci-filter-guard.ps1` + mutants `x_ci_shell_drop_proof_exclusion`, `x_proof_drop_trait`.
- RED (R2): `ci-archive-proof.ps1` required PRIMARY before NOTE in console (vstest order probe: NOTE first).
- GREEN (R2): assert+archive validated via trx `Failed` + `ErrorInfo` contains PRIMARY; NOTE in trx/console blob; removed console order check.
- RED (R4/R5): empty-list and git-diff-error newline branches had no contract pins; CI env overrides could vacuous-pass.
- GREEN: `BASE_REF=HEAD` + no-merge-base fixtures; refuse overrides when `GITHUB_ACTIONS=true`; workflow scan for `GCM_SHELL_RACE_NEWLINE_*`.

## Step 2i (gate 2h NO-GO)

- B1 RED: text `shell-blank-race-ci-filter-guard.ps1` bypass via comment/single-quote filter, trait spacing/const, proof on WindowsShell class — GREEN: `ci-shell-integration-filter.ps1` + `Get-CiShellIntegrationTestFilterForExecution`; guard uses `Invoke-CiShellIntegrationTestRun -ListOnly` (Windows) or `ShellBlankRaceCiShellFilterProbeTests` metadata probe (Linux); dual-category synthetic assertion; mutants `x_filter_ps1_drop_exclusion`, `x_ci_shell_comment_single_quote_filter`, `x_proof_trait_*`.
- B2 RED: `GITHUB_ACTIONS=true` + `GCM_SHELL_RACE_NEWLINE_*` from `contract-lib.ps1` broke strip-newline GREEN — GREEN: child newline checks clear `GITHUB_ACTIONS`/overrides except dedicated refusal mutants; full contract log `logs/contract-github-actions.log`.
- B3 RED: dotnet mutants before `setup-dotnet`/`restore` — NETSDK1004 counted as RED — GREEN: checks workflow restores before contract-tests; `Invoke-ShellBlankRaceDotnetTestWithOutput` treats SDK errors as harness fail.
- B4: archive-proof guard validates Passed+PRIMARY trx and Failed-without-PRIMARY; evidence in `logs/mutant-evidence-2i.log`.

## Step 2j (gate 2i NO-GO)

- T-2j-1 GREEN: `ShellBlankRaceCiMetadataProbe` category + `ci.yml` exclusion; Windows checks run probe; `shell-blank-race-ci-probe-policy-guard.ps1`.
- T-2j-2 GREEN: `Invoke-CiShellIntegrationTestRun` pipes dotnet to `Out-Host`, returns `[int]`; `Invoke-ShellBlankRaceCiShellDotnetExitContract` + `x_ci_shell_drop_exit_capture`.
- T-2j-3 GREEN: trait reader walks base types + assembly traits; `z_proof_class_base_inherits`.
- T-2j-5/6/7: newline/ci-shell CI param refusal, survivor mutants, archive FORCE-before-dir guard.
