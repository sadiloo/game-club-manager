# S51-C1 follow-ups (non-blocking)

Logged after r10 handoff. None of these block the lean Z1/Z4/Z6 Assert fix.

## r10 hygiene / evidence polish

| Item | Root cause | Notes |
| --- | --- | --- |
| `mutants.md` Expected column detail | Docs-only commit recorded Expected lines from mixed ALL/port logs; some older rows still cite pin 172 or abbreviated `at` paths. | Authoritative outcomes remain handoff `mutants/results.tsv` + `*-RED.log`. Refresh on next docs pass if desired. |
| `rev.txt` `MERGE_TREE` | Handoff `rev.txt` listed HEAD/TREE/T0/T/BASE/N/BRANCH but not an explicit `MERGE_TREE=` line; merge-tree output lived only in `merge-tree.txt`. | Non-blocking evidence shape; add the line next handoff if the gate asks. |
| `WinHarnessFinalNewline.Tests.ps1` bash git shim | Temp-repo tests that break `git diff` rely on a PATH shim; brittle if the harness gains a non-bash runner. | Works on Linux CI; keep unless a pure-pwsh fake is required. |
| `WinHarnessFinalNewline.ps1` re-indent | The `git diff` / empty-list / foreach block uses an extra indent level from an earlier edit; behaviour unchanged. | Cosmetic only; avoid drive-by reformat unless touching that file for a real change. |
| Two `182` literals in `RunnerSafety.Tests.ps1` | GM11/GM12 Assert child launches previously hardcoded `-ExpectedTotal 182` (with empty Pester search). | Lean fix switches those launches to `99999` + real Pester search path so Invoke actually runs; leftover pin literals elsewhere still go through the eight pin sites / pin guard. |
| Z3 / Z10 / Z11 timeout-path tests | No dedicated Pester coverage yet for Assert `CI_ASSERT_INVOKE_TIMEOUT`, missing-result, or bad-result map paths beyond the happy / failed-suite cases. | Non-blocking; add when hardening timeout / artifact error branches. |

## Closed in this lean fix

- **Z6:** Assert exits non-zero when the Invoke child `ExitCode -ne 0` even if the artifact reports `failed=0`.
- **Z1/Z4 survivors via GM11/GM12 tests:** empty `-PesterModuleSearchPath` short-circuited Assert before Invoke; tests now pass a real Pester module search root and a failing `-ExpectedTotal` so artifact / exit checks run.
