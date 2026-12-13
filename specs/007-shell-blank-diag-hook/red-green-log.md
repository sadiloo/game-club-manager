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

---

## stage3-r2 note: 6e65601 T007 needle without self-match (T030 record-only)

**Commit:** `6e65601a7491b607762e07852f633a8ebf6585ce` (no RED of its own).

**Why:** After GREEN `d8f47b2`, full contract failed (`19-green-d8f47b2-contract.log`, `contract_rc=1`) because `-match 'exec /usr/bin/python3'` self-matched the check source. `6e65601` split the needle so the contiguous forbidden text was not in the check lines. Record only; history not rewritten. Superseded structurally by stage3-r3 S-B2 AST check.

---

## stage3-r3 S-B1a RED-proof (T028 / B1 R-A2)

**RED:** `5fe25ed73a28f08c8a300f9828c380ae83ae8591` TREE `690469c26719e6d4ede215b4d32cd5185b560ef2`  
Reverted only `CreateDefault` sink `ShellFileLog.Write` → `_ => { }` (tests unchanged).  
**Failure:** `shell_blank_race_diagnostics_create_default_writes_through_shell_file_log` — `Assert.True() Failure` Expected: True Actual: False. Failed: 1, Passed: 0, Total: 1.

**Restore:** `23e51e733c10fd19852c59af0190a804ac5c16ee` TREE `497ab5ccc4b174a350026d9900ada1bc0d75488d`  
`git diff 6e65601a -- src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs` empty; test Passed: 1.

---

## stage3-r3 S-B1b RED-proof (T029 / B1 R-A6)

**RED:** `3a94807fd3cbe7862018ec59d555d2eb90ba440c` TREE `2ef25b121c3943ac91d3ed2a374aa775299e820b`  
Reverted only CreateDefault env reader to `_ => "1"` (tests unchanged); ran under `GCM_SHELL_BLANK_RACE=1`.  
**Failure:** `shell_blank_race_diagnostics_default_is_off_when_env_unset` — `Assert.False() Failure` Expected: False Actual: True. Failed: 1, Passed: 0, Total: 1.

**Restore:** `41a8f3e5789c46d5e6e977b78946abb22c1477c7` TREE `497ab5ccc4b174a350026d9900ada1bc0d75488d`  
`git diff 6e65601a HEAD -- src/` empty after this restore.

---

## stage3-r3 S-B2 A7 AST check (T030 / B2)

**GREEN fix:** `6e51283d2a9cf6c4fd8f788f5fb512e8c56a0366` — PowerShell AST of `Set-Content -Path $pyShim` array; require nested `$realPython3`; never scan check text.

**RED-proof:** `b4b67243300cc26274483cafe4824409c31fdd3f` TREE `c6d57862e0786fe943e9224c8fc437a7b362c616`  
Only shim line → `exec /usr/bin/python3 -I -S`; full contract: mutant suite PASS then throw `T007 shim must not hard-code /usr/bin/python3; resolve via PATH before shim dir is prepended` (`contract_rc=1`).

**Restore:** `e01eb6d14b317c94c866856459ddd9181b33fc8c` — file matches `6e51283` AST GREEN bytes.

---

## stage3-r3 S-A1 pyyaml-install-guard (T031 / A-1)

**RED:** `4dbca1a58ad8927c9b24e8211e5e5eca74bf8d7f` TREE `a5c7baf44481271c3aea49ebedc3981b39badf96`  
Added mutants B1-G1/G2/G3/G5. Suite: `mutant contract failed: z_pyyaml_b1_g1_venv_comment_pip3_break (RED)`.

**GREEN:** `152b534640932337aed998f1ec070056c80aa0d3` TREE `1413b9ebc456233d38d9a2a55b24e96deeee391a`  
Hardened guard (non-comment lines; ban pip3/sudo/break-system-packages; require GITHUB_PATH). All four killed with guard `::error::`; existing pyyaml mutants stay killed.

---

## stage3-r3 S-A2 Default via CreateDefault (T032 / A-2)

**RED:** `bfce8644002ea09dc7d208307b3b0b3b3cd8c306` TREE `25bac0b8c664ae9f841e1b83728c3449c5e1edcd`  
Mutant `z_diag_default_bypasses_create_default` (G-M6b). `mutant contract failed: z_diag_default_bypasses_create_default (RED)` (survived 14/14-style).

**GREEN:** `80e3c8c2ac71b5ce15829779072ab50ca2bd390b` TREE `55ceccaa957785aee1109a142800f55f81901f11`  
Test `shell_blank_race_diagnostics_default_is_built_through_create_default` kills mutant: `Assert.Contains() Failure: Sub-string not found` (green_sha `070C69AC…` mut_sha `ED9B6FCA…`). Diagnostics 15/15.

---

## stage3-r4 S-R4-A1 structural Default (T035 / A-1)

**Docs:** `2b570e0c240afc59ec2496315eed0df806a56821` — tasks T035–T039 + r3-gate follow-ups.

**RED:** `72f0b77f1a722a4f8d137a606f9a58e88ffd4029` TREE `baf62139ffe41c0969b2e2f85278aaa338daf702`  
Added seven suite mutants (kill needle `shell_blank_race_diagnostics_default_structure_`). Per-mutant driver: each `mutant contract failed: <name> (RED)` (log `logs/s-r4-a1-red-each.log`).

**GREEN:** `625e2da52e8ea0edec16d987350bf1cd989c9be8` TREE `464dc937fd58a750dd22bc45369772fb01ebd5a6`  
New IL/Reflection test `shell_blank_race_diagnostics_default_structure_only_through_create_default`. All seven killed by unique assert messages; tests frozen from this commit (`git diff 625e2da HEAD -- tests/` empty).

**RED-proof:** `f0fa7fc31d3cc138ba7c187abfb181416fa73bda` TREE `34003996a57eba4e4424667bb349ba726f4297ee`  
Only `ShellBlankRaceDiagnostics.cs` → D2 static-ctor reassign. Structure test FAIL: `Default must have exactly one initializing store in the type initializer` (Release + Debug).

**Restore:** `ef44ac8c7c5d1935ef7f3c611de10267fa86263d` TREE `464dc937fd58a750dd22bc45369772fb01ebd5a6`  
Blob matches 356d68ea (`git diff 356d68ea HEAD -- src/` empty). Structure test PASS.

---

## stage3-r4 S-R4-A2 pyyaml-install-guard (T036 / A-2)

**RED:** `7f1b5da79b40eb2980a2873b4351c29c1de0e0e1` TREE `ed6d07f384c16740096f66e14cd741c073ceb09a`  
Ten mutants (C7–C11 × checks/validate) + vacuity `z_diag_default_create_default_no_newobj`. Per-mutant: each `mutant contract failed: z_pyyaml_*_<job> (RED)` with PyYAML present (log `logs/s-r4-a2-red-each.log`).

**GREEN:** `b7b232ac14e9e607d6a40413d81b6b2900088340` TREE `bb990233c1a7a0013778f60fc3817b5c60263e6a`  
Quote-aware `#` (single+double) + ban any system pip install except venv upgrade/pin lines. Each of 10 killed with guard `::error::` rc=2; baseline PASS.

---

## stage3-r5 B-1 exact IL sequence (T040 / B-1)

**Docs:** `52d4f01a6334c2bc32bcf5998ff837aa78576352` — tasks T040–T044 Phase 8.

**RED:** `6f6cf035c877417fd7f1318dbbac5d2c0a1696aa` TREE `227d9482ef54bdbfbb47c1713721cde36f9a0bb6`  
Added GX-A2/B2/C2 + B-1c suite mutants (kill needle `shell_blank_race_diagnostics_default_structure_`). Per-mutant: each `mutant contract failed: <name> (RED)` (log `logs/b1-red-each.log`). Mut sha match: GX-A2 `739fa851…`, GX-B2 `96a54621…`, GX-C2 `475f207c…`.

**F-1:** `bdfac2d3ef0c451f34cf3468af95a77ee8079d20` TREE `3bf155efb5100345c404d44c4d05df73a75282d2`  
KEEP + document CS0708/CS0102 on the two unprovable asserts (assert count 14→14; only comment hunks).

**GREEN:** `80b88608ba694c0741d3992928bcc5d8a2b3d904` TREE `731b5adea4ec9956f9e429cb7d20a93b626bbab3`  
New test `shell_blank_race_diagnostics_default_structure_exact_il_sequence` with BODY markers. GX-A2/C2 killed by new test alone (unique messages); tests frozen from this commit (`git diff 80b88608 HEAD -- tests/` empty).

**RED-proof:** `dfbaf594fcd176346233f5bb41276dec0b2ffc1e` TREE `bcedff20da1d71081f6d11709fbd2ea54c6c0b49`  
Only `ShellBlankRaceDiagnostics.cs` → GX-A2 form. Exact-IL FAIL: `Default store must be immediately preceded by call CreateDefault` (Release + Debug; markers present).

**Restore:** `fbf9e0160e75682bf743936fb859c439973acaa4` TREE `731b5adea4ec9956f9e429cb7d20a93b626bbab3`  
Blob matches d4fbe202 (`git diff d4fbe202 HEAD -- src/` empty). Exact-IL PASS.

---

## stage3-r5 B-2 pyyaml-install-guard (T041 / B-2)

**RED:** `06b8ed877c03e3d90102e836eedeb42b8b3d7a79` TREE `c7cbdff9a5d317b9cd16708c550d36b6d4063569`  
Sixteen mutants (8 bases × checks/validate). Per-mutant: each surviving mutant `mutant contract failed: z_pyyaml_*_<job> (RED)` (log `logs/b2-red-each.log`). GX1–GX5 mut_sha match gate.

**GREEN:** `baca209e3137159f257102dc4222df5bc7a0da15` TREE `994c8ec6a3bdd977cc75ddbdeea94d5b981955f6`  
Bash word-boundary `#` + every system-pip spelling. Each of 16 killed with guard `::error::` rc=2; GX13 PASS; GX8–GX12 killed; baseline PASS.

---

## stage3-r5 B-3 / F-1 evidence (T042 / T043)

**Evidence commit (this entry's tree):** mutants.md full Error Message rows (no truncation); follow-ups F-1 CLOSED; red-green-log additions. Truncation self-check PASS (`logs/truncation-check.log`).

---

## stage3-r6 B-2R pyyaml option tokens (T045 / B-2R)

**Docs:** Phase 9 tasks T045–T047 (first commit of this round).

**RED:** `8c0bc1ffefa18cb0730e8b7cd2dd0f25fc52ac25` TREE `b89fedf44938215403f72abc544e181794298154`
Added 28 mutants (14 bases × checks/validate). Per-mutant driver: each of the 28 survived the r5 guard (rc=0) and failed with verbatim `mutant contract failed: <name> (RED)` (log `logs/b2r-red-each.log`). Rows 1–7 mut_sha first-12 match gate (checks/validate).

**GREEN:** `a91361da8d281dc73a1d00c88449ab241e099ac1` TREE `10ef5290050cb0c2e5ed8a2ccaeb6ab4c3c74096`
Hardened `has_forbidden_system_install`: option tokens inside one simple command between pip / python -m pip invocation and whole-word `install`. Each of 28 killed with guard `::error::` rc=2 (log `logs/b2r-green-each.log`). Baseline PASS. Differential vs d4fbe202: REGRESSIONS 0, SURVIVE-BOTH 0, CONTROL-DEFECTS 0 (log `logs/b2r-differential.log`). Non-vacuity: removing pip branch lets pip-option rows survive; removing python branch lets `-mpip` option rows 9–10 survive; dropping option-token part lets all 14 option rows survive (log `logs/b2r-nonvacuity.log`).

## stage3-r6 advisory 1 vacuity-guard asserts (T046)

Docs only (follow-ups.md section below). Line numbers from `tests/GameClub.Shell.Tests/ShellBlankRaceDiagnosticsTests.cs` at GREEN HEAD `a91361da…` (unchanged through the evidence commit). Each assert KEPT as a mandated vacuity guard (brief r5 / advisory 1). The two shared-message asserts at lines 250–252 and 267–270 are told apart by `SB_R5_IL_FOUND_STORE` marker values (`prev=<opcode> operand=<method>`) printed before they run.

| line | assert | guards | why no compilable mutant reaches it | KEPT |
| --- | --- | --- | --- | --- |
| 242–244 | `storeIndex > 0` | preceding instruction exists before the single `stsfld Default` | A compilable type initializer that stores Default as the first IL instruction would still be preceded by compiler-emitted prolog or would fail earlier asserts (`cctorStores.Count == 1` / call CreateDefault); reachable only by deleting the scanned IL / store discovery code already covered by GX-A2/B2/C2 and branch-bypass mutants | yes |
| 253–255 | `prev.InlineToken is not null` | call operand token present | After `prev.Op == OpCodes.Call` (line 250–252), a Call without an inline method token is not emit-able by C# for a managed call target; reachable only by deleting token-read code | yes |
| 309–312 | `ReflectionTypeLoadException` branch | `Assembly.GetTypes()` loader failures | Requires a ReflectionTypeLoadException from `GetTypes()` on the already-loaded `GameClub.Shell` test assembly; not producible by a source mutant of `ShellBlankRaceDiagnostics.cs` alone | yes |
| 359–361 | `scannedMethods > 0` | assembly method scan non-empty | The loaded Shell assembly always has methods; zero would require deleting the scan loop already proven by foreign-store mutants (X4–X6 style) that depend on the same walk | yes |
| 362–364 | `types.Length > 0` | assembly type scan non-empty | Same assembly always reports types after a successful `GetTypes()`; empty array unreachable without breaking GetTypes (covered by the ReflectionTypeLoadException path above) | yes |
| 372–378 | final conjunction | non-vacuous summary of field/store/call/scan | Conjunction of facts already individually asserted; a compilable mutant that falsifies it already fails an earlier unique assert (exact-IL / CreateDefault / scan). KEPT as mandated vacuity guard | yes |

## stage3-r6 B-3 evidence (T045 harvest / T042 rule)

`mutants.md` re-harvested on GREEN tree: 79 rows (18 diag + 1 probe + 60 pyyaml). Truncation self-check: 0 defects (`logs/truncation-check.log`).
