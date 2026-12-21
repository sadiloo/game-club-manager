# Implementation Plan: GuardWatchdogLog concurrent write loss (`PIPE_TIMELINE` seq gaps)

**Branch**: `cursor/guard-watchdog-log-concurrency` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/030-firewall-fifo-reassert-flake/spec.md` (AC-1..AC-6, M-01..M-05; **0 open business questions**). Locked criteria sha256 `5aea6dccde21f7e6e7d63c9f71815ad6f407379818bb4319d6c343917431397b`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/030-firewall-fifo-reassert-flake`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `06d4b1e1a632e369043df749d89cf8f600bf0dc8`.

**Clarify**: **0 open business questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

Fix the **REAL PRODUCT DEFECT** in `src/GameClub.Kiosk.Guard/GuardWatchdogLog.cs` where unsynchronized `File.AppendAllText` (`:24`) plus a silent empty `catch` (`:26-29`) drops concurrent `PIPE_TIMELINE` / `GUARD_TIMELINE` lines under Windows sharing violations. Observed CI (PR #120 runs `50741534903`, `50713653258`) loses `seq=13` (`pipe_request_hold_release ticket=0`) while FIFO apply order in `InternetPipeServer` remains correct — the persistence test then fails `Assert.Equal(2, holdReleases.Count)` (`WindowsPcInternetGuardPersistenceIntegrationTests.cs:613`). Stage 3 introduces an internal `AppendToPath` core with in-process lock, `FileStream` share `ReadWrite|Delete`, bounded `IOException` retry, non-fatal outer catch, directory create, and exact UTC line format; proves AC-1..AC-6 on real Windows `net48`; kills M-01..M-05 (Full Product Mutant Gate); leaves PipeServer / persistence test / Lane 2 / installer / Server / Core untouched.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / .NET Framework 4.8 (`LangVersion` latest, nullable enable on Guard) |
| Primary product file | `src/GameClub.Kiosk.Guard/GuardWatchdogLog.cs` (**ONLY** product edit) |
| Primary tests | New `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/GuardWatchdogLogTests.cs` (`#if NET48`, `[Trait("Category", "PcInternetFirewall")]`) |
| Optional harness | `GuardWatchdogTimelineReader.cs` — add `| FileShare.Delete` to `ReadLinesSince` (`:96`) for parity with `ReadAllTextWithShare` (`:64-68`) |
| Visibility | Existing `InternalsVisibleTo` → `GameClub.Kiosk.Windows.IntegrationTests` (`GameClub.Kiosk.Guard.csproj:4` and `:30-33`) — **no csproj change expected** |
| Storage | `%ProgramData%\Checkpoint\guard\watchdog.log` (CommonApplicationData) |
| Testing | xunit 2 on Windows `net48` via `Category=PcInternetFirewall`; Linux compile-only for Guard |
| Target | `windows-2022 kiosk integration` → step `pc internet firewall integration` (`ci-integration.ps1 -PcInternetFirewallOnly`) |
| Constraints | Bounded retry only; no Sleep/Delay workarounds in PipeServer/persistence test; no Skip; no regex-as-proof; fence strict |
| Gate profile | Full Product Mutant Gate (0 survivors M-01..M-05 on real Windows net48) + 5/5 PR CI |
| Scale | Single static class rewrite + one new test file (+ optional 1-line reader share) |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / PO | **0 open** | Implement AC text as locked; no product copy invention |
| Classification | REAL PRODUCT DEFECT in `GuardWatchdogLog.cs` | Stage 3 edits product Guard logger; not test-only; not PipeServer FIFO |
| Gate | Full Product Mutant Gate + 5/5 CI | Empirical M-01..M-05 on Windows net48; no source-text kills |
| Lane 2 | Overlap 0 | Never touch `specs/029-*`, `KioskRuntimeInternetApplyTests.cs` |
| Persistence test | Sound / forbidden | Do not weaken `Assert.Equal(2, holdReleases.Count)` or add sleeps |
| InternalsVisibleTo | Already present | Tests call `internal` `Append`/`AppendToPath` without csproj edits |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence GuardWatchdogLog + new tests (+ optional reader) + specs | PASS |
| TDD / fail-capable; RED→GREEN on real Windows planned | PASS |
| Product defect → product fix (not harness-only) | PASS |
| No fake-green / no Sleep workaround / no unbounded retry / no regex proof | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/030-firewall-fifo-reassert-flake/
├── spec.md       # Feature spec + clarify (0 business Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Kiosk.Guard/
└── GuardWatchdogLog.cs                 # EDIT ONLY product file — Append → AppendToPath core (AC-1..AC-5)

tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/
├── GuardWatchdogLogTests.cs            # NEW #if NET48 — AC-1..AC-5 behavioural tests; Trait PcInternetFirewall
└── GuardWatchdogTimelineReader.cs      # OPTIONAL EDIT — ReadLinesSince FileShare add | Delete (parity)

# READ-ONLY evidence / must NOT edit in Stage 3:
src/GameClub.Kiosk.Guard/GameClub.Kiosk.Guard.csproj          # InternalsVisibleTo already OK
src/GameClub.Kiosk.Guard/Internet/InternetPipeServer.cs       # FIFO sound; forbidden
tests/.../WindowsPcInternetGuardPersistenceIntegrationTests.cs # AC-6 consumer; forbidden
tests/GameClub.Kiosk.Core.Tests/KioskRuntimeInternetApplyTests.cs # Lane 2; forbidden
specs/029-kiosk-internet-apply-flake/**                        # Lane 2; forbidden
```

**Forbidden**: PipeServer, persistence integration test, Lane 2 Core tests/specs, installer, Server, Kiosk.Core, Sleep/Delay workarounds, Skip, weakened asserts, regex/source-text proof, unbounded retry inside Append.

**Structure decision**: Keep a single static `GuardWatchdogLog` class. Extract `internal static void AppendToPath(string path, string message)` as the synchronised, retrying writer; `Append(string)` continues to target the existing `LogPath`. Tests exercise `AppendToPath` with temp paths under `#if NET48` so Linux net10.0 TFM compile of the test project remains clean. Trait `PcInternetFirewall` places tests in the Windows firewall CI phase alongside the existing persistence suite.

---

## Detailed design

### 1. AC-1 / M-01 — In-process lock + multi-thread durability

**Today** (`GuardWatchdogLog.cs:14-30`):

```csharp
internal static void Append(string message)
{
    try
    {
        var dir = Path.GetDirectoryName(LogPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.AppendAllText(LogPath, $"{DateTime.UtcNow:O} {message}{Environment.NewLine}");
    }
    catch
    {
        /* non-fatal */
    }
}
```

**Target**:

1. Private static sync object (e.g. `readonly object Gate = new object();`).
2. `Append(message)` → `AppendToPath(LogPath, message)`.
3. `AppendToPath` takes the lock for the whole create-dir + write + retry sequence for a given call (lock released on all exit paths — **AC-4**).
4. **M-01**: Removing the lock / reverting to unsynchronized `File.AppendAllText` must fail AC-1 stress.

### 2. AC-2 / M-02 — Bounded `IOException` retry

1. Inside the lock, attempt write in a loop with **strict maxAttempts ≥ 2** (exact count Stage 3 chooses; must cover ~80–150 ms exclusive hold with short backoff).
2. Catch `IOException` only for retry; other failures fall to outer non-fatal catch.
3. Backoff: short sleep between attempts (e.g. tens of ms, possibly exponential) — **this sleep is inside the product retry budget**, not a test/server workaround. Forbidden Sleep/Delay rules apply to PipeServer / persistence tests / “space out writers”, not to bounded product retry backoff required by AC-2.
4. **M-02**: `maxAttempts = 1` or removing the retry loop must fail AC-2.

### 3. AC-3 / M-03 — `FileShare.ReadWrite | FileShare.Delete`

1. Replace `File.AppendAllText` with:

```csharp
using (var stream = new FileStream(
    path,
    FileMode.Append,
    FileAccess.Write,
    FileShare.ReadWrite | FileShare.Delete))
using (var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
{
    writer.Write($"{DateTime.UtcNow:O} {message}{Environment.NewLine}");
    // flush as needed
}
```

2. Optional harness: `ReadLinesSince` (`GuardWatchdogTimelineReader.cs:96`) currently opens with `FileShare.ReadWrite` only — may add `| FileShare.Delete` to match `ReadAllTextWithShare` (`:64-68`) if concurrent Delete-share matters for tests; product AC-3 is on the writer.
3. **M-03**: Tightening share to `None`/`Read` must fail AC-3.

### 4. AC-4 / AC-5 / M-04 / M-05 — Non-fatal + format + directory

1. Keep outer `try/catch` non-fatal after retries exhausted / invalid path.
2. Ensure lock is not held after return (use `lock` statement or `try/finally`).
3. Preserve `Directory.CreateDirectory` before write (**M-04**).
4. Exact format string and `Environment.NewLine`; UTF-8 no BOM (**M-05** format half).
5. **M-05** rethrow half: removing outer catch / rethrowing after permanent failure must fail AC-4.

### 5. AC-6 — Windows CI end-to-end

1. Do **not** edit `internet_pipe_mutating_apply_fifo_during_early_reassert_hold` — it already asserts Count==2 on hold releases (`:609-613`).
2. New tests must carry `[Trait("Category", "PcInternetFirewall")]` (class or methods) so `ci-integration.ps1 -PcInternetFirewallOnly` executes them.
3. After GREEN: verify both tickets present; scan firewall-phase `watchdog.log` for 0 `PIPE_TIMELINE seq=` gaps; 5/5 PR CI on exact SHA.

### 6. RED → GREEN (real Windows `net48`)

| Step | Action | Expect |
| --- | --- | --- |
| RED | Ship `GuardWatchdogLogTests` against base/unsync AppendToPath shim | AC-1/AC-2/AC-3 fail deterministically |
| GREEN | Durable AppendToPath in `GuardWatchdogLog.cs` | All new tests + firewall FIFO hold pass; 0 seq gaps |
| Mutants | Apply M-01..M-05 one at a time on Windows | Each mapped AC red → revert → green |
| CI | `pull_request` on exact SHA | 5/5 green |

Linux: `scripts/agent/build.sh` on Guard is compile sanity only — **not** mutant proof.

### 7. Mutants (Stage 3 empirical, behavioural only)

| Mutant | How to kill |
| --- | --- |
| M-01 | Remove lock / unsync AppendAllText → AC-1 red |
| M-02 | `maxAttempts = 1` / no retry → AC-2 red |
| M-03 | Share `None` or `Read` → AC-3 red |
| M-04 | Skip `Directory.CreateDirectory` → AC-5 nested-dir red |
| M-05 | Rethrow after permanent fail **or** drop `O` timestamp / newline → AC-4 / AC-5 red |

Regex/source-text assertions **do not** count as kills.

---

## Line-number anchors (base `06d4b1e1`)

| Symbol / region | Path:lines |
| --- | --- |
| `LogPath` | `GuardWatchdogLog.cs:8-12` |
| `Append` + empty catch | `:14-30` |
| `File.AppendAllText` (sole Guard site) | `:24` |
| Guard TFM `net48` | `GameClub.Kiosk.Guard.csproj:9` |
| `InternalsVisibleTo` Include | `:4` |
| `InternalsVisibleTo` AssemblyAttribute | `:30-33` |
| Test TFMs | `GameClub.Kiosk.Windows.IntegrationTests.csproj:4` |
| Guard ProjectReference (net48) | `:35` |
| Persistence class Trait | `WindowsPcInternetGuardPersistenceIntegrationTests.cs:29` |
| FIFO hold test | `:519-614` |
| `holdReleases` assert Count==2 | `:609-613` |
| `ReadAllTextWithShare` share | `GuardWatchdogTimelineReader.cs:64-68` |
| `ReadLinesSince` share (no Delete) | `:96` |
| CI job | `.github/workflows/ci.yml:192` `windows-2022 kiosk integration` |
| Firewall step | `:238-242` `-PcInternetFirewallOnly` |

---

## Risks / non-goals

| Risk | Mitigation |
| --- | --- |
| “Fix” by sleeping in persistence test / PipeServer | **Forbidden** — product logger fix only |
| Unbounded retry hangs Guard | FR-009 / AC-4 — strict maxAttempts |
| Regex tests claimed as mutant kills | Criteria §5 — behavioural only on Windows |
| Touching Lane 2 / 029 specs | Fence + analyze scope check |
| Editing csproj for InternalsVisibleTo | Already present — avoid drive-by |
| Weakening `Assert.Equal(2, holdReleases.Count)` | **Forbidden** |
| Claiming Linux RED/GREEN as proof | Standing ruling — real Windows net48 required |
| Scope creep into InternetPipeServer FIFO | Audited sound; out of scope |

## Implementation order (Stage 3 preview)

1. RED: `GuardWatchdogLogTests` (AC-1, AC-2, AC-3, plus AC-4/AC-5 cases) on Windows net48 against unsync behaviour.
2. GREEN: `AppendToPath` + lock + share + bounded retry + format/dir in `GuardWatchdogLog.cs`.
3. Optional: `ReadLinesSince` `| FileShare.Delete`.
4. Mutant kills M-01..M-05 on Windows; firewall phase 0 seq gaps; 5/5 CI.
5. Diff fence audit.

**STOP** — no product/test code in Stage 1.
