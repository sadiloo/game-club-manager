# Red-Green Log: 007-shell-blank-diag-hook

## Amendment 2 / T017 — Base accepted-values quote (82cc31e)

Recorded **before** `shell_blank_race_diagnostics_rejects_non_one_env_values` is added.

```text
command: git show 82cc31eb94bfb77bfa68c445770b54199baa505d:src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs | nl -ba | sed -n '11,16p;62,66p'
    11	    private static readonly bool EnabledCached = IsEnabledCore();
    12	
    13	    internal static bool Enabled => EnabledCached;
    14	
    15	    /// <summary>Reads env each call — unit tests only.</summary>
    16	    internal static bool IsEnabledForTests => IsEnabledCore();
    62	    private static bool IsEnabledCore()
    63	    {
    64	        var raw = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE");
    65	        return string.Equals(raw, "1", StringComparison.Ordinal);
    66	    }
```

Accepted set at base: exact ordinal `"1"` only. Rows `"1 "` and `"true"` follow base → `Enabled == false`.

TREE of quote capture (amendments commit): `647fd8cc85fc2e32d707be7c3986873c03e7850c`

---

## Item 1 RED (T001–T002)

**Classification**: PRODUCT defects — production still exposes `IsEnabledForTests` and lacks `ShellBlankRaceTrace`.

**Command**:
`scripts/agent/test.sh tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj --filter "FullyQualifiedName~ShellBlankRaceDiagnosticsTests"`

**Result** (pre-RED-commit tree `647fd8cc…`, after test file change):
- Failed: 2, Passed: 1, Total: 3
- `shell_blank_race_diagnostics_exposes_no_test_only_hook`: `Assert.Null() Failure: Value is not null` / Actual: `Boolean IsEnabledForTests` (tests/.../ShellBlankRaceDiagnosticsTests.cs:18)
- `shell_blank_race_diagnostics_provides_single_path_trace_type`: `Assert.NotNull() Failure: Value is null` (tests/.../ShellBlankRaceDiagnosticsTests.cs:26)

---

## Item 1 GREEN (T003–T006 + T016)

**Command**: `scripts/agent/test.sh tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj --filter "FullyQualifiedName~ShellBlankRaceDiagnosticsTests"`

**Result**: Passed: 12, Failed: 0 (TREE recorded at commit time).

**Mutants** (applied blob + RED by assertion, then GREEN after revert):
- `z_diag_enabled_by_default` → kills `shell_blank_race_diagnostics_default_is_off_when_env_unset`
- `z_diag_log_guard_removed` → kills `shell_blank_race_diagnostics_log_methods_are_noop_when_disabled`
- `z_diag_env_reread_no_cache` → kills `shell_blank_race_diagnostics_caches_enabled_state_at_construction`
- `z_diag_uri_sanitize_broken` → kills `shell_blank_race_diagnostics_logs_trace_when_env_is_one`

`git diff 82cc31eb94bf..HEAD -- src/GameClub.Shell/MainWindow.xaml.cs` empty.

---

## Item 2 RED (T007–T009 + T018)

**Classification**: PRODUCT — flat-regex `shell-blank-race-ci-probe-policy-guard.ps1` does not require PyYAML and does not structurally bind job/step/condition.

**Evidence command**: `pwsh -NoProfile -File /tmp/item2-red-evidence.ps1` on TREE before RED commit (`df2c5935…` / HEAD `0a9a517…`).

| Check | Result on flat guard |
|-------|----------------------|
| T007 missing-PyYAML shim | rc=0 PASS (no PyYAML message) → contract assertion RED |
| `z_probe_filter_moved_to_other_job` | rc=0 SURVIVED → mutant RED phase fails |
| `z_probe_step_wrong_condition` | rc=0 SURVIVED → mutant RED phase fails |
| `z_probe_step_continue_on_error` | rc=0 SURVIVED → mutant RED phase fails |
| `z_checks_probe_moved_to_other_job` | rc=0 SURVIVED → mutant RED phase fails |
| `z_probe_filter_removed` | rc=1 `::error::ci.yml linux dotnet test filter must exclude...` (already killed by flat string check) |

---

## Item 2 GREEN (T010–T013 + T018 + T019)

**Positive guard**: `pwsh ... shell-blank-race-ci-probe-policy-guard.ps1` → rc=0 `SHELL-BLANK-RACE-CI-PROBE-POLICY-GUARD PASS`

**T007 on GREEN**: python3 `-I -S` shim → rc=11 and `::error::PyYAML is required...`

**Mutants killed (applied blob + ::error::)**:
- `z_probe_filter_moved_to_other_job` rc=1 exclude missing on linux test net10
- `z_probe_step_wrong_condition` rc=2 must not set if:
- `z_probe_filter_removed` rc=1 exclude missing
- `z_probe_step_continue_on_error` rc=3 must not set continue-on-error
- `z_checks_probe_moved_to_other_job` rc=6 archive-proof must run probe

Pinned install step added in `shell_blank_race_static_checks` before contract tests (`--require-hashes`).

---

## Phase 4 / T019 fail-closed on GREEN

Re-run of T007 on GREEN tree recorded above (rc=11, clear PyYAML message). Positive path rc=0.

---

## stage3-r2 R-A2/A4 RED (T022/T024)

**TREE (docs parent):** `fd75d543c4c1f65737af272e3ce339c31b575155` (07e79de)

**Classification:** PRODUCT — `CreateDefault` missing; allow-list requires it.

**Command:** `scripts/agent/test.sh tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj --filter FullyQualifiedName~ShellBlankRaceDiagnosticsTests`

**Failing assertions:**
- `shell_blank_race_diagnostics_exposes_create_default_factory`: `Assert.NotNull() Failure: Value is null`
- `shell_blank_race_diagnostics_static_members_match_allow_list`: `Assert.Contains() Failure` Not found: `"CreateDefault"`

Failed: 2, Passed: 11, Total: 13

---

## stage3-r2 R-A2/A4/A6 GREEN (T022/T024/T025)

**CreateDefault** production seam; `Default = CreateDefault()`; allow-list includes CreateDefault; env collection for default-off + ShellFileLog write-through.

**Tests:** Passed 14/14. Host-independent default-off: PASS under `GCM_SHELL_BLANK_RACE=1` and unset.

**Mutant** `z_diag_default_sink_dropped`: applied blob differs; kills `create_default_writes_through_shell_file_log` (`Assert.True()` on log file existence).

---

## stage3-r2 R-A3 RED (T023)

**TREE:** `e0d4b1bcf7da526fabe8a3b307c12b7a3e2221b0` (a13ad1c)

**Classification:** PRODUCT — guard substring-matches `run` text, so filter-only-in-`#` comment survives.

**Evidence:** applied True; guard rc=0 `SHELL-BLANK-RACE-CI-PROBE-POLICY-GUARD PASS` under `z_probe_filter_in_comment_only` mutation (green_sha≠mut_sha). Mutant suite RED phase expects kill → fails.

---

## stage3-r2 R-A3 GREEN (T023)

Parse `dotnet test --filter` from non-comment run lines. Comment-only mutant: applied True; rc=1 `::error::ci.yml linux 'test net10' filter must exclude Category=ShellBlankRaceCiMetadataProbe`. Clean guard rc=0.

---

## stage3-r2 R-B1 + R-A7 RED (T021/T026)

**TREE:** `cb6df6243508301958a2cb6b636ca5f095cbab45` (4a1ac50)

**Classification:** PRODUCT
- Install guard: `::error::shell-blank-race-checks.yml job 'shell_blank_race_static_checks' must not use system python3 -m pip install for pinned PyYAML (use a venv)` rc=2
- R-A7: contract assertion `T007 shim must not hard-code /usr/bin/python3...`

---

## stage3-r2 R-B1 + R-A7 GREEN (T021/T026)

Isolated venv install (`python3 -m venv` + `pip --require-hashes`) in both `shell_blank_race_static_checks` and `validate`; `$GITHUB_PATH` venv bin; T007 resolves real `python3` via PATH before shim prepend.

**R-B1 (a):** system `python3 -m pip install --require-hashes` → `error: externally-managed-environment` (PEP 668; `/usr/lib/python3.12/EXTERNALLY-MANAGED` present) rc=1.

**R-B1 (b)/(c):** verbatim venv install → PyYAML 6.0.2; install-guard PASS; probe-policy PASS with venv `python3` first on PATH.

**Mutants:** `z_pyyaml_system_pip_reintroduced` RED rc=2 system-pip `::error::`; `z_pyyaml_validate_install_removed` RED rc=3 missing-venv `::error::`; GREEN after restore.
