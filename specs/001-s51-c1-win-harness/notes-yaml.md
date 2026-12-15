# CI workflow YAML parse (R5)

**Choice:** keep **python3 + PyYAML** (`WinHarnessCiYaml.ps1`) instead of a PowerShell YAML module.

**Why:** Ubuntu linux CI already runs Python for kiosk mutation scripts; `python3-yaml` is a one-line apt pin with deterministic system packages. A PowerShell module would add another install path and version drift on `ubuntu-24.04`.

**Contract:**

- `Assert-CiHarnessWorkflowYamlPrereq` throws if `python3` or `import yaml` fails — **no Pester skip**.
- Linux job step `pin python3 PyYAML for harness workflow parse` installs `python3-yaml` when the import probe fails, then re-probes.
