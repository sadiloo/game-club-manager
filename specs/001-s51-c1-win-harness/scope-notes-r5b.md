# R5b scope / file growth (answers “61 files, +2855 lines”)

The **61 / +2855** figure is **cumulative** from the full C1 harness lane (r2→r4→r5), not a single r5b commit.

**This round (on top of `1e12bb9`):**

| Area | Files touched |
| --- | --- |
| `scripts/ci/` | helpers + consolidated `WinHarness*.Tests.ps1` (removed 5 duplicate test files; added `WinHarnessCiYaml.Tests.ps1`) |
| `scripts/windows/` | no new files (existing `ci-integration.ps1`, `ci-shell.ps1`, `ensure-ci-postgres-55432.ps1` wiring only) |
| `.github/workflows/ci.yml` | linux PyYAML pin step |
| `specs/001-s51-c1-win-harness/` | `mutants.md`, `notes-yaml.md`, `scope-notes-r5b.md`, `tasks.md` Phase R5 |

**Nothing under `src/`, billing, or lease code.**

**Consolidation:** merged overlapping behaviour tests (survivors, shell caps, PG S5/S8, N3 Pester suite) to cut redundant `WinHarness*.Tests.ps1` shards without dropping coverage.
