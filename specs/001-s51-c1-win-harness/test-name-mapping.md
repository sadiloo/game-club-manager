# S51-C1 Test Name Mapping (r6 + r8 aliases)

Exact 1:1 alias tables in `scripts/ci/WinHarnessTestLedger.ps1`:
- `Get-CiHarnessR6AliasMap` — 4 pairs (unchanged)
- `Get-CiHarnessR8AliasMap` — 1 pair (R10-5)

All other baseline names match by exact `(file, name)` string with zero prefix matching.
No test was deleted. The only r10 rename is the R10-5 G10 Option A rename below.

## r6 aliases (4)

| File | r6 Exact Name | Current Exact Name | Origin |
| --- | --- | --- | --- |
| `WinHarnessCiPesterStep.Tests.ps1` | `Assert suite child pwsh with empty PSModulePath exits non-zero` | `Assert suite child pwsh with empty module search exits non-zero` | r7 child-pwsh mechanism rewording (accepted) |
| `WinHarnessCiPesterStep.Tests.ps1` | `Invoke-WinHarnessPester fails on wrong test count` | `Invoke-WinHarnessPester fails on wrong test count (S7f)` | r7 tag suffix |
| `WinHarnessDriverBehavior.Tests.ps1` | `Invoke-WinHarnessPester child fails in pwsh with empty PSModulePath (no auto-install)` | `Invoke-WinHarnessPester child fails without Pester module search path` | r7 child-pwsh mechanism rewording (accepted) |
| `WinHarnessCiSurvivors.Tests.ps1` | `M5 policy requires Port=55432 for harness DB` | `M5 policy requires Port=55432 for harness DB (S5a/S5b)` | r7 tag suffix |

## r8 aliases (1)

| File | r8 Exact Name | Current Exact Name | Origin |
| --- | --- | --- | --- |
| `WinHarnessRunnerSafety.Tests.ps1` | `Assert-WinHarnessPesterSuite throws when swallowing-catch audit fails (G10)` | `Assert-WinHarnessPesterSuite has no trap or catch and passes the swallowing-catch audit (G10, Option A)` | R10-5 Option A rename (body no longer throws) |
