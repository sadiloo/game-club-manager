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

## Item 1 GREEN (T003–T006) — pending

---

## Item 2 RED (T007–T009) — pending

---

## Item 2 GREEN (T010–T013) — pending

---

## Phase 4 / T019 fail-closed on GREEN — pending
