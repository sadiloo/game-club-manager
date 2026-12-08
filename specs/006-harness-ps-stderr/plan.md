# Implementation Plan: Harness PowerShell stderr/stdout capture (006)

**Branch**: `cursor/harness-ps-stderr` (PR) · **Diagnostics**: `cursor/diag-harness-ps-stderr` (RED/GREEN/mutants only)  
**Date**: 2026-12-08 · **Spec**: [spec.md](./spec.md)

**Base commit**: `0af6267abfe993dccb9369e08ddf2e0fd16df162` (`main`)

## Summary

Fix `WindowsIntegrationRunPowerShell.Run` so async stdout/stderr readers drain to EOF before return/throw, include labelled stdout and stderr on non-zero exit, and handle deadline expiry by killing the process tree with `taskkill /T /F /PID` without reading `ExitCode`. Add `WindowsIntegrationRunPowerShellTests` with three behavioural cases plus mutant coverage. No caller or Guard edits.

## Technical Context

| Item | Value |
|------|--------|
| **Language** | C# / `net48` (harness + tests); `net10.0` compiles test project without running Windows tests |
| **Test framework** | xUnit 2.9.3, `[Trait("Category","PcInternetFirewall")]`, `[Collection(PcInternetFirewallWindowsIntegrationCollection.Name)]` |
| **Target file** | `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/WindowsIntegrationRunPowerShell.cs` |
| **New tests** | `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/WindowsIntegrationRunPowerShellTests.cs` |
| **CI discovery** | `scripts/windows/ci-integration.ps1` FW filter `Category=PcInternetFirewall`; count must stay ≥ 40 |
| **Local agent** | Linux: compile net48 only; **do not run** net48 tests; all Windows runs **pending CI** on diag branch |
| **TDD log** | `specs/006-harness-ps-stderr/red-green-log.md` — CI TRX + run id only after GO push |

## Microsoft Learn evidence (cite in implementation commit message / code review)

1. **[Process.WaitForExit(Int32)](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.waitforexit#system-diagnostics-process-waitforexit(system-int32))** — returns when the associated process terminates or the timeout elapses; does not guarantee async event handlers have finished reading redirected streams.
2. **[Process.WaitForExit()](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.waitforexit#system-diagnostics-process-waitforexit)** — waits indefinitely for the process to exit; used **after** the timed wait returns `true` so `OutputDataReceived` / `ErrorDataReceived` can process remaining buffer data until EOF (coordinator Q2-A).
3. **Redirected streams** — [Process.BeginOutputReadLine](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.beginoutputreadline) requires not reading synchronously while async read is active; plan keeps async path and adds post-exit drain only.

## Architecture / behaviour

### Happy path (process exits within deadline)

```text
Start powershell.exe (encoded command)
BeginOutputReadLine + BeginErrorReadLine
if WaitForExit(timeoutMs) == true:
    WaitForExit()              // parameterless — drain handlers
    read StringBuilders → outText, errText
    if ExitCode != 0 && !tolerateNonZeroExit:
        throw InvalidOperationException with ordered fields (Q4-A)
    return outText
else:
    → timeout path (below)
```

### Non-zero exit message shape (Q4-A)

Single string; tests use **contains** (not full equality):

```text
PowerShell exit {exitCode}. stdout: {outText}. stderr: {errText}. script: {script}
```

Preserve `PowerShell exit` prefix for log grep compatibility. Stderr raw (Q3-A); no CLIXML decode.

### Timeout path (Q1-A)

When `WaitForExit(timeoutMs)` returns `false`:

1. Capture `proc.Id`; run `taskkill /T /F /PID {id}` via separate `Process` (NET48 — no `Process.Kill(true)`).
2. Record `taskkill` exit code in thrown message if non-zero.
3. **Do not read** `proc.ExitCode`.
4. Include partial stdout/stderr captured so far (same labels as failure message where applicable).
5. Throw `InvalidOperationException` with explicit timeout wording (exact phrase chosen in implementation; must mention timeout and include partial streams).

### API surface

- Public to call sites: `Run(string script, bool tolerateNonZeroExit = false)` — **unchanged call sites** (optional third parameter only if added with default `60_000` on an **internal** overload OR same method with `int timeoutMs = 60_000` as third parameter — all 30 call sites compile without edits).
- Tests use shorter `timeoutMs` only from `WindowsIntegrationRunPowerShellTests` (same assembly, internal access).

**Recommendation**: `internal static string Run(string script, bool tolerateNonZeroExit = false, int timeoutMs = 60_000)` — third parameter defaults preserve callers.

## Test design (`WindowsIntegrationRunPowerShellTests.cs`)

All methods: `#if NET48`, Windows platform guard (`RuntimeInformation.IsOSPlatform(Windows)` or existing collection pattern), snake_case names.

**r5 (non-vacuous markers)**: T1/T2 scripts must build each marker at PowerShell runtime (`'PREFIX_' + '<guid>'`) so the contiguous full marker never appears in the script text. Exception messages always end with `script: {script}` (FR-D2); inlining the marker made `Assert.Contains` vacuous. Keep asserting on the full marker string; Timeout values unchanged.

| ID | Method (proposed) | Purpose | RED on base? |
|----|-------------------|---------|--------------|
| **T1** | `run_non_zero_exit_includes_stdout_stderr_markers_and_exit_1` | GUID stdout + stderr markers via `[Console]::Error.WriteLine`; `exit 1` | **Yes** — stdout absent in message |
| **T2** | `run_non_zero_exit_includes_final_stderr_marker_after_many_lines` | e.g. 500 lines + unique final line; assert contains final marker + line count in message or stderr section | **Yes** — incomplete stderr / missing stdout possible on base |
| **T3** | `run_timeout_kills_process_tree_and_both_pids_exit` | Parent starts `Start-Process powershell -ArgumentList '-NoProfile','-Command','Start-Sleep 600'` (or inline job); pass short `timeoutMs` (e.g. 2_000); expect timeout throw; poll until parent and child PIDs not running | **Yes** — base ignores timeout bool, no kill |

**PID assertions (T3)**: Script records parent `$PID` and child PID to distinct markers in stdout (or temp files); test parses throw message / output and uses `Process.GetProcessById` expect throw or `tasklist` helper until both absent (no `Thread.Sleep` as sync — use poll with deadline per FR-R5; e.g. loop with 100 ms wait capped at 10 s total is **not** allowed if interpreted as sleep sync — use `Wait` on process handle or repeated `GetProcessById` with tight spin bounded by xUnit timeout). *Plan note*: prefer checking `Get-Process -Id` from a follow-up **short** `Run` probe script invoked after timeout, not `Thread.Sleep` in test CLR code.

### Expected RED messages (pending CI — diagnostic branch)

Recorded before GREEN; actual text from TRX after first RED push:

| Test | Expected failure class | Expected message substring (predicted on base `0af6267`) |
|------|------------------------|----------------------------------------------------------|
| T1 | PRODUCT (harness) | Assert fails: stdout marker **not** in `InvalidOperationException.Message` (message like `PowerShell exit 1. stderr: …` without `stdout:` section) |
| T2 | PRODUCT | Assert fails: final marker missing or line count assert fails |
| T3 | PRODUCT | Assert fails: processes still alive, or no timeout exception, or `WaitForExit` returns while hung |

Full TRX quotes → `red-green-log.md` after CI only.

## Mutants (diag branch — throwaway commits after GREEN)

| ID | Change | Expected |
|----|--------|----------|
| **M1** | Remove stderr from exception message | T1 or T2 **RED** |
| **M2** | Omit parameterless `WaitForExit()` after timed exit | T2 may flake **RED**; report honestly if GREEN on CI |
| **M3** | Skip `taskkill` on timeout | T3 **RED** (child still running) |

## Commit strategy (Stage 3)

| Order | Commit | Contents |
|-------|--------|----------|
| 1 | RED-1 | T1 test only |
| 2 | RED-2 | T2 test |
| 3 | RED-3 | T3 test |
| 4 | GREEN | Harness fix + all tests pass |
| 5+ | M1, M2, M3 | Separate mutant commits on `cursor/diag-harness-ps-stderr` |

PR branch `cursor/harness-ps-stderr` does **not** fast-forward diag commits. Equivalence is by harness/test **blobs** (e.g. RED `e1ef170b` ↔ `aa909d68`+`bfaf34cd`; GREEN `dbe524e7` ↔ `089fb82d`+`bfaf34cd`). Coordinator gates by tree SHA; diag mutant branches are throwaway.

### C-B1 (r6 T013) — race-free M2 kill

Grandchild inherits stderr (`UseShellExecute=false`, no redirect), waits on a **handshake file** (not a fixed sleep). The test starts `Run` async, waits until the parent has exited (PID file + process gone), then writes the handshake so the grandchild emits `GCM006_LATE_<guid>` while GREEN’s EOF drain is still open. On M2/M2b (no EOF wait) `Run` returns before the handshake → `Assert.Contains(lateMarker, …)` fails by its own assertion. No timing race on the failure path.

### C-IDENT + harness freeze (r7)

- **Harness freeze**: `WindowsIntegrationRunPowerShell.cs` blob `a20a250e6c02455ed0abba7c5fecc047700760d8` is immutable in r7 (Run body, TryTaskKillTree, CapCapturedStream). Fixes are test-side only.
- **C-IDENT**: `WindowsProcessIdentity` (`ReadRecordedStart` / `TryGetOsStart` / `IsSameProcess`) compares PID + OS `StartTime.ToFileTimeUtc()` with **exact** equality. Missing/empty/unparseable record ⇒ unknown ⇒ not same. All kill/poll/cleanup paths (T012–T014, helpers) require start-record paths. Tests frozen after RED_TIP; GREEN touches only the identity file (+ specs).

## Build verification (Stage 3)

```text
dotnet build tests/GameClub.Kiosk.Windows.IntegrationTests/GameClub.Kiosk.Windows.IntegrationTests.csproj -c Release -f net48 -warnaserror
dotnet build tests/GameClub.Kiosk.Windows.IntegrationTests/GameClub.Kiosk.Windows.IntegrationTests.csproj -c Release -f net10.0 -warnaserror
```

On Linux agent: **pending** if `dotnet` unavailable (this VM); CI / environment snapshot required.

## NOTICED BUT NOT TOUCHING

- 30 `Run(...)` call sites across `FirewallStoreEcho.cs`, `WindowsPcInternetFirewallIntegrationTests.cs`, `WindowsPcInternetGuardPersistenceIntegrationTests.cs`, `WindowsPcInternetPipeReconcileIntegrationTests.cs`.
- `tolerateNonZeroExit: true` at `FirewallStoreEcho.cs:27,:36` and `WindowsPcInternetFirewallIntegrationTests.cs:141`.
- `src/GameClub.Kiosk.Guard/**`, `InternetPowerShellRunner`, topic 004 tamper fix.

## Docs

None (`docs/specs/` N/A — harness only).
