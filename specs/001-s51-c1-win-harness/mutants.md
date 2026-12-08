# C1 win harness — mutant families (R5b, full N4)

Logs directory: `handoff/c1-r5b/mutants/` (agent store).

| Label | Mutant | Gate (behavioural) | RED log | GREEN log |
| --- | --- | --- | --- | --- |
| **F1-callsite** | `ci-integration` uses `discovered -gt 0` only | `WinHarnessPhaseInventoryWiring.Tests.ps1` | `F1-callsite-RED.log` | `F1-callsite-GREEN.log` |
| **F1-gate-function** | No throw on `discovered=0` (+ decoy Assert mute) | `WinHarnessPhaseInventoryGate.Tests.ps1` | `F1-gate-function-RED.log` | `F1-gate-function-GREEN.log` |
| **F1-core-firewall** | Core list uses wrong test project | `WinHarnessCoreFirewallDiscovery.Tests.ps1` | `F1-core-firewall-RED.log` | `F1-core-firewall-GREEN.log` |
| **F2-deadman-deleted** | `Start-CiHarnessDeadmanSupervisor` renamed away | `WinHarnessShellIntegration.Tests.ps1` | `F2-deadman-deleted-RED.log` | `F2-deadman-deleted-GREEN.log` |
| **F2-exit-forced-0** | `Update-CiHarnessFinalExitCodeFromTest` removed | `WinHarnessShellIntegration.Tests.ps1` | `F2-exit-forced-0-RED.log` | `F2-exit-forced-0-GREEN.log` |
| **F2-inventory-deleted** | `Write-CiShellInventoryDiscoveryLogs` removed | `WinHarnessShellIntegration.Tests.ps1` | `F2-inventory-deleted-RED.log` | `F2-inventory-deleted-GREEN.log` |
| **F3-Skipped-counted** | Skipped increments `executed` | `WinHarnessInventorySkipped.Tests.ps1` | `F3-Skipped-counted-RED.log` | `F3-Skipped-counted-GREEN.log` |
| **F3-NotExecuted-counted** | NotExecuted increments `executed` | `WinHarnessInventorySkipped.Tests.ps1` | `F3-NotExecuted-counted-RED.log` | `F3-NotExecuted-counted-GREEN.log` |
| **M3** | `Assert-PhaseInventory` executed=0 disabled | `WinHarnessCiSurvivors.Tests.ps1` | `M3-RED.log` | `M3-GREEN.log` |
| **M4** | Policy accepts `gameclub_test_ci` on 5432 | `WinHarnessCiSurvivors.Tests.ps1` | `M4-RED.log` | `M4-GREEN.log` |
| **M5** | Port=55432 requirement removed | `WinHarnessCiSurvivors.Tests.ps1` | `M5-RED.log` | `M5-GREEN.log` |
| **M7-firewall-coe-after-name** | `continue-on-error` under step name | PyYAML / `WinHarnessCiSurvivors` S6 | `M7-firewall-coe-after-name-RED.log` | `M7-firewall-coe-after-name-GREEN.log` |
| **M7-firewall-coe-after-if** | `continue-on-error` after `if:` | same | `M7-firewall-coe-after-if-RED.log` | `M7-firewall-coe-after-if-GREEN.log` |
| **M7-firewall-after-if-false** | `if: false` on firewall step | same | `M7-firewall-after-if-false-RED.log` | `M7-firewall-after-if-false-GREEN.log` |
| **M7-firewall-semicolon-exit0** | `; exit 0` on firewall `run` | same | `M7-firewall-semicolon-exit0-RED.log` | `M7-firewall-semicolon-exit0-GREEN.log` |
| **S6** | (alias) firewall step neutered | same as M7-firewall-coe-after-name | `S6-RED.log` | `S6-GREEN.log` |
| **M8-exit0** | trailing `exit 0` in integration | `WinHarnessCiSurvivors.Tests.ps1` M8 | `M8-exit0-RED.log` | `M8-exit0-GREEN.log` |
| **M8-if-true-exit0** | `if ($true) { exit 0 }` | same | `M8-if-true-exit0-RED.log` | `M8-if-true-exit0-GREEN.log` |
| **M8-FinalExitCode-forced-zero** | `FinalExitCode = 0` before exit | same | `M8-FinalExitCode-forced-zero-RED.log` | `M8-FinalExitCode-forced-zero-GREEN.log` |
| **H6-ProgramData-path** | data root under `ProgramData\Checkpoint` | `WinHarnessPostgresDataDir.Tests.ps1` | `H6-ProgramData-path-RED.log` | `H6-ProgramData-path-GREEN.log` |
| **S1** | gate condition `discovered -gt 0` only | `WinHarnessPhaseInventoryGate.Tests.ps1` | `S1-RED.log` | `S1-GREEN.log` |
| **S2** | deadman start does not throw on bad pid | `WinHarnessDeadman.Tests.ps1` | `S2-RED.log` | `S2-GREEN.log` |
| **S3** | final exit forced 0 | `WinHarnessShellExit.Tests.ps1` | `S3-RED.log` | `S3-GREEN.log` |
| **S4** | port 5432 | `WinHarnessCiSurvivors.Tests.ps1` | `S4-RED.log` | `S4-GREEN.log` |
| **S5** | policy accepts harness on 5432 | `WinHarnessPostgresDataDir.Tests.ps1` | `S5-RED.log` | `S5-GREEN.log` |
| **S7** | harness Pester step `continue-on-error` | `WinHarnessCiPesterStep.Tests.ps1` | `S7-RED.log` | `S7-GREEN.log` |
| **S8-RUNNER_TEMP-ignored** | ignore `RUNNER_TEMP` | `WinHarnessPostgresDataDir.Tests.ps1` | `S8-RUNNER_TEMP-ignored-RED.log` | `S8-RUNNER_TEMP-ignored-GREEN.log` |
| **Pester-step-semicolon-exit0** | `; exit 0` on harness step | `WinHarnessCiPesterStep.Tests.ps1` | `Pester-step-semicolon-exit0-RED.log` | `Pester-step-semicolon-exit0-GREEN.log` |
| **Pester-step-if-false** | `if: false` on harness step | same | `Pester-step-if-false-RED.log` | `Pester-step-if-false-GREEN.log` |
| **Pester-step-removed** | suite replaced with `echo` | same | `Pester-step-removed-RED.log` | `Pester-step-removed-GREEN.log` |
| **Pester-count-changed** | wrong `ExpectedTotal` | full `Invoke-WinHarnessPester.ps1` | `Pester-count-changed-RED.log` | `Pester-count-changed-GREEN.log` |
| **H-6** | alias ProgramData | same as H6-ProgramData-path | `H6-ProgramData-path-RED.log` | `H6-ProgramData-path-GREEN.log` |
| **Firewall step** | alias S6/M7 firewall variants | `WinHarnessCiSurvivors` / `WinHarnessCiYaml.Tests.ps1` | see S6 / M7-* |
| **Pester step** | alias S7 + neuter variants | `WinHarnessCiPesterStep.Tests.ps1` | see S7 / Pester-step-* |
