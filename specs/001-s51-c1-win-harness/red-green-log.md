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
