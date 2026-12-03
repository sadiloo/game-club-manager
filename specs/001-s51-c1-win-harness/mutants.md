# C1 win harness — mutant families (R5)

Handoff RED/GREEN logs: `/cursor/stores/self/handoff/c1-r5/mutants/` (also copied into agent store handoff bundle).

| ID | Target | Gate (behavioural) | RED log | GREEN-after-revert |
| --- | --- | --- | --- | --- |
| **F1** | Phase inventory gate / core FW discovery | `WinHarnessPhaseInventoryGate.Tests.ps1`, `WinHarnessCoreFirewallDiscovery.Tests.ps1` | (r4) | (r4) |
| **F2** | Shell deadman + inventory wiring | `WinHarnessShellIntegration.Tests.ps1`, `WinHarnessDeadman.Tests.ps1` | `S2-RED.log`* | `S2-GREEN.log`* |
| **F3** | Trx executed excludes Skipped/NotExecuted | `WinHarnessInventorySkipped.Tests.ps1` | (r3) | (r3) |
| **M3** | `Assert-PhaseInventory` executed=0 | `WinHarnessCiSurvivors.Tests.ps1`, `WinHarnessSurvivorsBehavioral.Tests.ps1` | — | — |
| **M4** | Policy rejects `gameclub_test_ci` on 5432 | `Test-CiGameClubTestDatabasePolicy` | — | — |
| **M5** | Policy requires Port=55432 | `WinHarnessPostgresPortBehavioral.Tests.ps1` | `S5-RED.log`* | `S5-GREEN.log`* |
| **M7** | Firewall CI step strict YAML | `WinHarnessCiSurvivors` / `WinHarnessSurvivorsBehavioral` S6 | `S6-RED.log`* | `S6-GREEN.log`* |
| **M8** | `ci-integration` exits `$script:FinalExitCode` | `WinHarnessPhaseInventoryWiring.Tests.ps1` | (r2) | (r2) |
| **H-6** | PG data not under `ProgramData\Checkpoint` | `WinHarnessPostgresDataDir.Tests.ps1`, S8 behavioural | `S8-RED.log`* | `S8-GREEN.log`* |
| **Pester step** | Linux `Assert-WinHarnessPesterSuite` strict | `WinHarnessCiPesterStep.Tests.ps1` S7 | `S7-RED.log`* | `S7-GREEN.log`* |
| **Firewall step** | Kiosk job firewall step strict | S6 in `WinHarnessSurvivorsBehavioral.Tests.ps1` | `S6-RED.log`* | `S6-GREEN.log`* |
| **S1** | `Test-CiShouldRunPhaseInventoryGate` condition | `WinHarnessPhaseInventoryGate.Tests.ps1` | `S1-RED.log` | `S1-GREEN.log` |
| **S2** | Deadman `Start-Process` vs armed log | `WinHarnessDeadman.Tests.ps1` | `S2-RED.log`* | `S2-GREEN.log`* |
| **S3** | `$script:FinalExitCode` from test exit | `WinHarnessShellExit.Tests.ps1` | `S3-RED.log` | `S3-GREEN.log` |
| **S4** | `Get-CiHarnessPostgresTestPort` / ensure **55432** | `WinHarnessSurvivorsBehavioral` S4 | `S4-RED.log` | `S4-GREEN.log` |
| **S5** | Policy accepts 5432 | `WinHarnessPostgresPortBehavioral` | `S5-RED.log`* | `S5-GREEN.log`* |
| **S6** | Firewall YAML neutering | PyYAML `Test-CiWorkflowStepRunsStrict` | `S6-RED.log`* | `S6-GREEN.log`* |
| **S7** | Harness Pester YAML neutering | `WinHarnessCiPesterStep.Tests.ps1` | `S7-RED.log`* | `S7-GREEN.log`* |
| **S8** | `RUNNER_TEMP` ignored for PG data root | `WinHarnessPostgresPortBehavioral` | `S8-RED.log`* | `S8-GREEN.log`* |

\*Additional RED/GREEN captures use the same `run-mutant-logs.sh` pattern (edit target, run filtered Pester, revert). S1/S3/S4 scripts are in handoff; extend script for S2/S5–S8/YAML steps as needed.