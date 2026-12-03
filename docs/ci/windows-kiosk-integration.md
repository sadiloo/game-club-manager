# Windows kiosk integration CI harness

S51-C1 additive harness markers and policies for `windows-2022` jobs.

## Postgres

- **5432**: Chocolatey service install and health-check only.
- **55432**: all integration test traffic (`GAMECLUB_TEST_DATABASE`); unique `gameclub_test_<id>` per run.
- Fail loud: `CI_POSTGRES_PORT` when 55432 is not listening (no fallback to 5432).

## Timeout strings (distinct)

| Label | Meaning |
| --- | --- |
| `CI_WALL_DEADMAN` | Wall-clock supervisor deadline exceeded |
| `CI_WATCHDOG_TIMEOUT` | Per-phase dotnet watchdog cap |
| `CI_GLOBAL_DEADLINE` | Step global deadline exhausted |
| `CI_DEADMAN_SCHEDULE_INVALID` | Harness start schedule assertion failed |

## Schedule (per plan @ b348e23)

| Step | sum (s) | deadman | global | step (s) | step (min) | job (min) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Main integration | 4935 | 5160 | 5220 | 5280 | 88 | — |
| Firewall integration | 2726 | 2940 | 3000 | 3060 | 51 | 161 total job |
| Shell integration | 4384 | 4620 | 4680 | 4740 | 79 | 91 |

## Inventory

Each test phase emits:

`PHASE_INVENTORY name=… discovered=… executed=… passed=… failed=… skipped=…`

Build phases log inventory only. Job fails when `executed=0` or `executed < discovered`.

## pwsh

`CI_PWSH_RESOLVED` logged once. Resolution uses `;` PATH on Windows or `CI_PWSH_PATH`.

## Module entry

Harness helpers live under `scripts/ci/WinHarness*.ps1`. Run unit tests:

`pwsh scripts/ci/Invoke-WinHarnessPester.ps1`
