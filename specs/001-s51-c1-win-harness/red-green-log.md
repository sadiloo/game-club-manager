# S51-C1 red-green log (Rule 2a)

## Harness Pester (28 tests, 1 Skip off Windows)

| Task | RED evidence | GREEN evidence |
| --- | --- | --- |
| T003–T005 schedule | Pre-impl: `WinHarnessSchedule.Tests.ps1` missing (not run) | `/cursor/stores/self/handoff/c1-impl/gate-harness-pester.log` |
| T006–T008 pwsh | Tests before `WinHarnessCommon.ps1` | gate log |
| T009–T011 labels | `WinHarnessTimeoutLabels.Tests.ps1` before driver strings | gate log; M-1 mutant |
| T012–T013 firewall console | Tests before `Assert-TestPhaseExitWithConsole` wire | gate log |
| T014–T015 inventory | Tests before `Write-PhaseInventory` in driver | gate log |
| T016–T019 55432 | Tests before `WinHarnessPostgres.ps1` wire | gate log |

## Mutants

| ID | Mutation | RED log | GREEN-after-revert |
| --- | --- | --- | --- |
| M-1 | Remove `CI_WALL_DEADMAN` in deadman supervisor | `handoff/c1-impl/mutant-M1-RED.log` | `mutant-M1-GREEN.log` |
| M-2 | `dotnet-build-1` cap 226 | `mutant-M2-RED.log` | `mutant-M2-GREEN.log` |

## R7 (T-r7-1..8, parent efc48ee)

| Task | RED | GREEN |
| --- | --- | --- |
| T-r7-1 child pwsh / pin 123 | `WinHarnessCiPesterStep.Tests.ps1` child hangs reverted to non-recursive probe + `ChildPwshRecursion` tag | `handoff/c1-r7/full-suite.log` total=123 |
| T-r7-2 driver wiring | Survivor mutants S1/M8/N1 (name-only) | `WinHarnessDriverWiring.Tests.ps1` + strict `Test-CiHarnessDriverScriptExitUsesFinalResolver` |
| T-r7-3 dead hook removed | N3e assert exit 0 | `Invoke-WinHarnessPester.ps1` uses `PesterModuleSearchPath` only |
| T-r7-4 ensure script | S4/S8 ensure survivors | `WinHarnessEnsure55432.Tests.ps1` AST + restored strings |
| T-r7-5 counts/ports/yaml | S5/S7/A-Pester survivors | `WinHarnessCiPesterStep` / `WinHarnessCiYaml` / M5 ports |
| T-r7-6 process tree | X-tree-root-only | `WinHarnessProcessTree.ps1` + real pwsh child probe |
| T-r7-7 mutants | S5/M5 ParseException logs (generator) | `scripts/ci/generate-all-mutant-logs.sh` + `mutants/RESULTS-r7.txt` |
| T-r7-8 newlines | strip newline | `WinHarnessFinalNewline.Tests.ps1` |

## AC revert hooks (Pester)

| AC | Revert fails when |
| --- | --- |
| AC-1 | `WinHarnessPwsh.Tests.ps1` (missing `Get-CiWindowsPwshExe`) |
| AC-2 | `WinHarnessSchedule.Tests.ps1` + `WinHarnessTimeoutLabels.Tests.ps1` |
| AC-3 | `WinHarnessFirewallConsole.Tests.ps1` |
| AC-4 | `WinHarnessPostgresPort.Tests.ps1` |
| AC-5 | `WinHarnessOopDb.Tests.ps1` |
| AC-6 | `WinHarnessInventory.Tests.ps1` |
