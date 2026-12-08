# S51-C1 red-green log (Rule 2a) — r9 / Option A

Base for this agent's NEW commits: `bf198ddd53dc107de55f2ef87aeb981e1b321f6a` (inherited r9 work above `e03ea5c` is unverified claim; killing evidence below is from this agent's runs).

## T-r9-1 evidence integrity
- Docs/handoff artifact task. Evidence: handoff `rev.txt`, `replay-check.txt`, `evidence-tree-check.txt`, `patches/`, bundle (commands pasted in handoff).

## T-r9-2 runner masking + Option A
### RED (pin 172) — EnvExit / Option A AST retarget
- Commit: `d0ef823d6cba248e4d2171a18fba5b0acebaaecb`
- Command: `pwsh -NoProfile -File scripts/ci/Assert-WinHarnessPesterSuite.ps1 -ExpectedTotal 172`
- Log: handoff will include copy of `/tmp/c1-r9-rg/T-r9-2-envexit-RED.log`
- Assertion lines:
  - `[-] ... audit returns true for catch with Environment::Exit(1) ... Expected $true, but got $false.`
  - `[-] ... Invoke-WinHarnessPester script entry uses Environment::Exit on failure ... Expected ... >= 1, but got 0.`
- Exit: non-zero (FAILED total=172 passed=169 failed=2 skipped=1)
- Classification: PRODUCT (audit rejected EnvExit; Invoke lacked EnvExit).

### GREEN — EnvExit + audit accept
- Commit: `d81c98352371cb42c0dcd9f8b8edbb55a6fabcac`
- Command: same Assert suite `-ExpectedTotal 172`
- Result: total=172 passed=171 failed=0 skipped=1 rc=0

### Option A removal-only
- Commit: `9dbbf02da3a590dcfcf3668e5dcfd134cb66fb40` (Assert self-audit lines only)
- Suite after removal: total=172 passed=171 failed=0 skipped=1 rc=0
- Mutant proofs (Pester audit kept): `G18_runner_safety_audit_always_true` RED_ASSERT+GREEN; `G21_assert_trap_exit0` RED_ASSERT+GREEN
- `N3e_assert_exit0__port_gate` RED_ASSERT+GREEN on post-Option-A tree

## T-r9-3 final-newline e2e
- Inherited on base; killing evidence on final tree: G24/G25/G26 RED_ASSERT+GREEN in `mutants/results.tsv` (Expected lines in those RED logs).

## T-r9-4 process-tree split / pgrep / Tests A+B
- Inherited on base; killing evidence: G8/G20/G23 + `R9_split_no_descendants_call` + `X-tree-root-only__port_r9` RED_ASSERT+GREEN.
- Hang mutants: none of the package ALL run hit HANG/TIMEOUT on this tree (see results.tsv).

## T-r9-5 child-pwsh scan / stale pins
- Inherited on base; killing evidence: G22 + pin guard / recursion tests green on suite; G12 ports RED_ASSERT.

## T-r9-6 test ledger exact match
- Inherited on base; suite `WinHarnessTestLedger.Tests.ps1` green; ledger regenerated in handoff on final TREE.

## T-r9-7 N3e port
- RED_ASSERT on final tree: `N3e_assert_exit0__port_gate` Expected `$true, but got $false` (audit) / catch-count asserts; GREEN after revert.

## T-r9-8 Initialize-CiHarnessTestDatabaseEnv
- Inherited; S4d_newcs_5432 RED_ASSERT+GREEN on final tree.

## T-r9-9 GAP9 pins
- G18–G26 (except G19 NO_CHANGE/Option A) + N3e port: RED_ASSERT+GREEN on final tree ALL run.
- G19: NO_CHANGE (target removed by Option A); audit proven by G18+G21.

## RULE 2b DDD
- n/a (no server/domain code in this round; harness scripts only).

---

# S51-C1 red-green log (Rule 2a) — r10

Base for r10 commits: `0e26148c63d0648692c67458f486f713f27302d5`. Pin N=182 on final code tree.

## T-r10-1 [B1] audit rejects Environment::Exit(0)
### RED
- Commit: `test(s51-c1): RED T-r10-1 audit rejects Environment::Exit(0)` (see `git log --grep=T-r10-1`)
- Assertion: `audit returns false for catch Environment::Exit(0)` / `System.Environment::Exit(0)` → Expected `$false, but got $true.`
- Classification: PRODUCT (audit accepted Exit(0)).
### GREEN
- Commit: `fix(s51-c1): GREEN T-r10-1 reject Environment::Exit(0) in audit`
- Kill: `GM14_audit_accepts_envexit_zero` RED_ASSERT + GREEN.

## T-r10-2 [B2] caller trap cannot mask Invoke
### RED
- Behavioural child-pwsh test expects non-zero under caller `trap { exit 0 }`.
- Classification: PRODUCT (throw before Environment::Exit left process maskable).
### GREEN
- Invoke catch uses `[Environment]::Exit(1)` (uncatchable by trap).
- Kill: `GM16_invoke_catch_removed_plain_call` RED_ASSERT + GREEN.

## T-r10-3 [B3] exact git-diff failure message
### RED / GREEN
- Exact `Should -Throw -ExpectedMessage 'CI_FINAL_NEWLINE git diff failed rc=<rc>'`.
- Kill: `GM03_newline_gitdiff_fail_returns_true` RED_ASSERT + GREEN.

## T-r10-4 [A1] Assert process exits non-zero
### RED
- Assert must not mask Invoke Exit(0); independent Pester result artifact.
- Classification: PRODUCT.
### GREEN
- Assert child-Invoke + artifact `failed`/`total` checks; empty-Pester short-circuit.
- Kill: `GM11_invoke_catch_exit0`, `GM12_invoke_envexit_zero` RED_ASSERT + GREEN.
- Ports for Assert redesign NO_CHANGE: `N3e_assert_exit0__port_r10`, `G10_n3e_assert_always_exit0__port_r10`, `GM17_assert_catch_exit_lastexitcode__port_r10`, `N3e_assert_exit0__port_gate__port_r10` (trap `{ exit 0 }` on Assert; artifact keeps rc≠0).

## T-r10-5 [A2] Option A anchors + r8 alias
### RED / GREEN
- Anchor-absent scan kills `GR10_A2_selfaudit_anchor_restored`, `GR10_A2b_selfaudit_token_elsewhere`.
- G10 rename + exactly one r8 alias; r6 table unchanged (4).
- GM09b REQUIRED: sibling dedicated-It callsite ledger (non-self); Because `CI_G10_ASSERT_CALLSITE_LEDGER_EXPECTED_TRUE`; console markers `CI_MARKER_G10_*`.
- Child-pwsh allowlist: `WinHarnessPesterCi.ps1::Start-CiHarnessAssertInvokeProcess`.

## T-r10-6 [A3] AUDIT10 mutants
- `A10_trap_rejection_disabled`, `A10_catch_exit0_rejection_disabled` RED_ASSERT + GREEN.

## T-r10-7 evidence
- Full package ALL + EQUIV on docs-only HEAD (T); results in handoff `mutants/`.
- Suite: total=182 passed=181 failed=0 skipped=1 rc=0.
- Ledger: r6 112 / r8 140 / deleted 0 / 1 r8 alias / N=182.

## RULE 2b DDD
- n/a (harness scripts / tests / docs only; no `src/**`).
