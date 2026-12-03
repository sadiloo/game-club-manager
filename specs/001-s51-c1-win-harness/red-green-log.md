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

## AC revert hooks (Pester)

| AC | Revert fails when |
| --- | --- |
| AC-1 | `WinHarnessPwsh.Tests.ps1` (missing `Get-CiWindowsPwshExe`) |
| AC-2 | `WinHarnessSchedule.Tests.ps1` + `WinHarnessTimeoutLabels.Tests.ps1` |
| AC-3 | `WinHarnessFirewallConsole.Tests.ps1` |
| AC-4 | `WinHarnessPostgresPort.Tests.ps1` |
| AC-5 | `WinHarnessOopDb.Tests.ps1` |
| AC-6 | `WinHarnessInventory.Tests.ps1` |
