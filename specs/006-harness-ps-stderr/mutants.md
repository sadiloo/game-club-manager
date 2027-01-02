# Mutants r7 — diag-006-r7-* (base GREEN `f94daafe8618954e01544fb7a97beab2b745e0dd`)

GREEN harness blob `a20a250e6c02455ed0abba7c5fecc047700760d8` · identity `569ced5fc0d7e80e7d5adcdcf415302883253bcb` · tests `ce7d46e92553caf66309aaf0702147b8be6ac155` (RED_TIP `2878c5c244da4d799fc6d5f7be9f5650c556aa8e`).

| ID | Branch | Base | Mutant commit | Mutant blob (changed) | Expected RED test | Exact expected failure message |
|----|--------|------|---------------|----------------------|-------------------|-------------------------------|
| m1-full | `diag-006-r7-m1-full` | `f94daaf` | `3908d03147ac74c9f5f3428ef09e3ce065d0ea12` | harness `3419881f5ea4533e10a1a64c2c88961c4a4a5042` | T010/T011 stderr + T012 stderr | Not found: "GCM006_STDERR_…" / "GCM006_TO_STDERR_…" / FIRST/FINAL |
| m2 | `diag-006-r7-m2` | `f94daaf` | `630feb00890aa01e196cf095f59b3b58e8ac763b` | harness `3beee820712e6566a5ba8eac12c3b4e490852fc3` | T013 | Not found: "GCM006_LATE_<guid>" |
| m2b | `diag-006-r7-m2b` | `f94daaf` | `094e048c2ae59d850ed2e9867d449cbb5dc18212` | harness `87d5d1aaaf6aeafa80bdec9e3f4ad9ce92618fa7` | T013 | Not found: "GCM006_LATE_<guid>" |
| m3 | `diag-006-r7-m3` | `f94daaf` | `59efd473d253504cdd4412c71b5ef923d532e02c` | harness `2b6d3dbd739267d497eb3cc12eb9999004853018` | T012 | Not found: "taskkill exit 0" |
| m4 | `diag-006-r7-m4` | `f94daaf` | `b382864e7b147f181389eb954c28981fef5ffaa4` | harness `f45b5255c60848b15f847c4bc2d3b01d5d91d4f7` | T012 | Not found: "timed out" |
| m5 | `diag-006-r7-m5` | `f94daaf` | `b98fd0fef8b8c2acadd71ed163c24398f3ea5bdd` | harness `c436887234a6b7673d45a3133b64676c27864d8c` | T012 | Not found: "GCM006_TO_STDOUT_<guid>" |
| m6 | `diag-006-r7-m6` | `f94daaf` | `f6123a03f3ad48cb59df4155c42f6f14b4e0a85c` | harness `b1e02489811e56ba7e9b328d1dcdefa829aff36f` | T012 | Not found: "taskkill exit 0" |
| m7 | `diag-006-r7-m7` | `f94daaf` | `490ef270be77f5ff55fd9bfafaeebd7ee9251261` | harness `d51d30733f68d25fc8d5183197996971e0688f56` | T014 | GCM006_N1_DRAIN_UNBOUNDED: Run elapsed … |
| m8 | `diag-006-r7-m8` | `f94daaf` | `63efa17094115ee48727199abef96faf1605ffad` | harness `c6297b6efd63591c2da9c67403a3b834b84110cf` | T018 | GCM006_F5_CAP: … and/or Not found: "chars truncated" |
| m9 | `diag-006-r7-m9` | `f94daaf` | `502785a53614eaeac328377367b296694edc3550` | harness `20bb772cc7db71c44f7b3d0fcc9adf5a1f960d24` | T016 | GCM006_N2_TASKKILL_START: TryTaskKillTree must not throw… |
| m3p | `diag-006-r7-m3p` | `f94daaf` | `383befb988d4758dc45aec54a1848a7cd31e2413` | harness `54194f59f7599fde37dc62c276281ee24b888260` | T012 | Process <pid> still running after 5 s poll. |
| m11 | `diag-006-r7-m11` | `f94daaf` | `a730a2a8560f67a402ec8b6eddd758fe2f1f3aa3` | harness `3228de6f6308322c973384c1c2836c0e1de9f422` | T014 | Not found: "timed out" (EOF path; first WaitForExit path untouched) |
| m12 | `diag-006-r7-m12` | `f94daaf` | `b9f08654a243abfedb924829272a81861ace18e3` | harness `0994feb53f0c2b0380d8d1625b6248d0ae2c8e8a` | T018 | Not found: "GCM006_CAP_HEAD_<guid>" |
| m13 | `diag-006-r7-m13` | `f94daaf` | `18972c88fa1780ec5cbf77fdf6da65e2fcf2d0b9` | harness `38d0cfeb40d880ce8400fc61a2a5ece4ff577ce8` | T018 | Not found: "GCM006_CAP_TAIL_<guid>" |
| m14 | `diag-006-r7-m14` | `f94daaf` | `8baa1b15b8a3c2ca374304abee766403afccf469` | harness `7a1500e64ec38c17fb9a873c8f1477effd88e4fc` | T016 | Not found: "taskkill" |
| m15 | `diag-006-r7-m15` | `f94daaf` | `0c9d8c70dfd8613a66d5b396efef9f6fbab28e2f` | harness `6ef9a134a359affafaf247ce85baf4e6586e476b` | T010/T011 | Not found: "GCM006_STDOUT_…" / "GCM006_STDOUT_MANY_…" |
| m16 | `diag-006-r7-m16` | `f94daaf` | `f4dac38479b96c7526adab593f2d06f327528aa7` | harness `144d2c3dd405a09d3e7727c0e37865aed9015a1f` | T010 | Not found: "PowerShell exit 1" |
| m10 | `diag-006-r7-m10` | `f94daaf` | `71022a4731df1503933850623088ddc09f7524eb` | identity `7bd6ca52162717ca6f17f2d1504f2d336029ea9e` | T019/T020/T017 | GCM006_N6_TOLERANCE:… / GCM006_N6_UNKNOWN:… / GCM006_N6_IDENTITY:… |
| m10b | `diag-006-r7-m10b` | `f94daaf` | `f7e62174ec99c5a385fb2cdc8a07b12fe22218ef` | identity `c1838ad3cc1e8842629ba0fc1f720b2813306553` | T019 | GCM006_N6_TOLERANCE: IsSameProcess must be false when recorded start is real OS start + 1 s. |
| m10c | `diag-006-r7-m10c` | `f94daaf` | `e9aa944a19bd99aff3a82321b02ad88b2c79ba82` | identity `330d1d8064c8cc989b4ef3820db93575783475d1` | T020 | GCM006_N6_UNKNOWN: IsSameProcess must be false for {missing|empty|garbage} start record. |
| m10d | `diag-006-r7-m10d` | `f94daaf` | `9550500e1caea8d23763fd8283a0385e080bb77f` | tests `b16a1f2638e9726a72a53396131dc4550ccfe6a4` | T012/T013/T014 SOURCE | GCM006_N6_SOURCE: … recorded start … must equal OS start … |

## Non-vacuity table (every Contains-style assert → killer)

| Test | Assert needle (runtime-built unless noted) | Killer mutant | Proof needle not in script text |
|------|--------------------------------------------|---------------|----------------------------------|
| T010 | "PowerShell exit 1" | m16 | Literal in assert; mutant changes exit message prefix |
| T010 | stdoutMarker = GCM006_STDOUT_+guid | m15 | Script has ('GCM006_STDOUT_'+'{guid}') fragments only |
| T010 | stderrMarker = GCM006_STDERR_+guid | m1-full | Same runtime concat pattern |
| T011 | stdoutMarker = GCM006_STDOUT_MANY_+guid | m15 | Runtime concat |
| T011 | firstStderrMarker | m1-full | Runtime concat |
| T011 | finalStderrMarker | m1-full | Runtime concat |
| T012 | "timed out" | m4 | Not a substring of the sleep script |
| T012 | stdoutMarker GCM006_TO_STDOUT_+guid | m5 | Runtime concat |
| T012 | stderrMarker GCM006_TO_STDERR_+guid | m1-full | Runtime concat |
| T012 | "taskkill exit 0" | m3 (Contains) / m3p (poll after Contains passes) / m6 | Harness kill detail, not in script |
| T013 | lateMarker GCM006_LATE_+guid | m2 / m2b | Runtime concat in grandchild |
| T014 | "timed out" | m11 | EOF-path wording only; first path still has timed out (static) |
| T016 | "taskkill" in detail | m14 | Detail string from TryTaskKillTree, not script |
| T018 | headMarker GCM006_CAP_HEAD_+guid | m12 | Runtime concat |
| T018 | tailMarker GCM006_CAP_TAIL_+guid | m13 | Runtime concat |
| T018 | "chars truncated" | m8 | Inserted by CapCapturedStream |
| T012/T013/T014 | GCM006_N6_SOURCE equality | m10d | Compares recorded FILETIME to OS; m10d writes 0 |

## M3 vs M3' note

- **M3** (`taskkill skipped`): T012 fails at `Assert.Contains("taskkill exit 0", …)` → `Not found: "taskkill exit 0"`.
- **M3\'** (detail literal `taskkill exit 0`, taskkill never started): T012 passes that Contains, then fails at `AssertEventuallyNotRunning` → `Process <pid> still running after 5 s poll.`

## M11 static proof

On `diag-006-r7-m11`, first timeout throw (WaitForExit false) still contains `PowerShell timed out after`; second (EOF WaitAll false) uses `PowerShell deadline exceeded after` only.

## r2 harness mutants (scratch)

| ID | Mutation | Expected RED test | Exact expected failure |
|----|----------|-------------------|------------------------|
| H1 | Skip EOF `WaitAll` (return on process exit) | T013 | Not found: `GCM006_LATE_<guid>` |
| H2 | Unbounded `WaitAll(..., -1)` | T014 | `GCM006_N1_DRAIN_UNBOUNDED: Run elapsed …` |
| H3 | Drop `stderr:` from non-zero exit message | T010 | Not found: `GCM006_STDERR_<guid>` |
| H4 | Cleanup reverted to pid-file-only (no job terminate / no `KillProcessTreeFromRoot`; bare taskkill on listed pid) | T014 | `Sleeper process <pid> still running after finally cleanup` |
