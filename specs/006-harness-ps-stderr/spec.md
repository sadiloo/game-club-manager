# Feature Specification: Windows integration harness — complete PowerShell stderr/stdout capture

**Feature Branch (git)**: `cursor/harness-ps-stderr`

**Spec Kit directory**: `006-harness-ps-stderr`

**Created**: 2026-12-08

**Status**: Clarified (Stage 2 — plan/tasks/analyze; awaiting implement token)

**Input**: KERNEL-SK topic — CI run `47216622833` lost real PowerShell stderr because `WindowsIntegrationRunPowerShell.Run` can return before async stream readers finish; بن ruling 2026-12-08 (topic 005 item 2): separate small PR, Composer 2.5, no Guard code.

**Product rules source of truth**: None — **test harness only**; no `docs/specs/` section applies. Do not restate product firewall or billing rules here.

## Traceability

| Source | Role |
|--------|------|
| Base SHA `0af6267abfe993dccb9369e08ddf2e0fd16df162` | Harness and callers at implement time |
| `/cursor/stores/bot/handoff/tamper-exit1-rc/ROOT-CAUSE.md` §1 | PROVEN: throw at `WindowsIntegrationRunPowerShell.cs:50-54`; async capture race HYPOTHESIS |
| [Process.WaitForExit(Int32)](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.waitforexit#system-diagnostics-process-waitforexit(system-int32)) | Timeout overload returns when process exits; does not wait for `BeginOutputReadLine` / `BeginErrorReadLine` handlers to reach EOF (.NET Framework behavior — cite in plan) |
| `scripts/windows/ci-integration.ps1:874-884` | New tests must use `[Trait("Category","PcInternetFirewall")]` so FW phase discovers them (`FW_PHASE_DISCOVERED` count must stay ≥ 40) |

### Binding decisions (بن 2026-12-08 — record as FR-IDs)

These are fixed for this topic; only implementation mechanics left for plan after clarify answers:

1. **FR-D1**: Stderr (and stdout) MUST be captured fully before `Run` returns or throws — either wait until both async read loops see EOF, or read both streams synchronously without deadlock (e.g. one stream on a separate task). Plan picks one approach and cites Microsoft Learn for `WaitForExit` vs async redirect.
2. **FR-D2**: On non-zero exit with `tolerateNonZeroExit == false`, the thrown exception `Message` MUST include exit code, **complete stdout**, and **complete stderr**, each labelled, plus the script text (as today).
3. **FR-D3**: No retry, no new tolerance, no continue-on-error, no `Thread.Sleep` / `Task.Delay` used as synchronization. Exception: coordinator Q1 allows an **internal** optional timeout parameter (default `60_000`, no caller changes) for the tree-kill timeout test only — not a production or Guard switch.
4. **FR-D4 (TDD)**: RED first — commit failing test(s) before harness fix; failure because stdout/stderr missing from message (not build/setup). Record expected RED text; Windows CI only for actual runs (`cursor/diag-harness-ps-stderr` per coordinator addendum).
5. **FR-D5 (mutant)**: Mutant A — drop stderr from exception message → stderr test MUST go RED. Mutant B (M2/M2b) — omit EOF drain / skip EOF-event wait → T013 MUST go RED (deterministic; no “report honestly” allowance — بن 2026-12-08 r6).
6. **FR-D6**: One topic only — no `src/GameClub.Kiosk.Guard/**`, no InternetPipeServer, no money/billing/lease code, no caller edits.

## User Scenarios & Testing

### User Story 1 — CI failure shows real PowerShell output (Priority: P1)

When a firewall integration test runs a PowerShell script that fails, the harness exception message includes everything the script wrote to stdout and stderr so engineers do not see `stderr: .` with the real error hidden.

**Why this priority**: Direct fix for lost diagnostics in run `47216622833`.

**Independent Test**: `WindowsIntegrationRunPowerShellTests` on Windows CI only (`#if NET48`).

**Acceptance Scenarios**:

1. **Given** a script that writes a unique stdout marker, writes a unique stderr marker via `[Console]::Error.WriteLine` (plain text, not CLIXML), then `exit 1`, **When** `Run(script)` is called with default `tolerateNonZeroExit`, **Then** `InvalidOperationException.Message` **contains** the stderr marker, the stdout marker, and evidence of exit code 1; message field order: exit, stdout, stderr, script (Q4-A).
2. **Given** a script that writes many stderr lines with a unique FIRST marker before the loop and a unique FINAL marker after, then `exit 1`, **When** `Run(script)` is called, **Then** the message contains the FIRST and FINAL markers (T011; line-count substring not required — R-N7 reword). Large-stream messages are capped per R-F5 (Q5-A superseded for message size by r6).

---

### User Story 2 — Success and tolerant paths unchanged (Priority: P1)

Existing integration tests that rely on exit 0 or `tolerateNonZeroExit: true` keep the same return value (stdout text only) and behaviour.

**Independent Test**: No edits to callers; regression = full existing `Category=PcInternetFirewall` suite on Windows CI.

**Acceptance Scenarios**:

1. **Given** exit code 0, **When** `Run(script)` completes, **Then** return value is stdout text as on base (`WindowsIntegrationRunPowerShell.cs:56`).
2. **Given** non-zero exit and `tolerateNonZeroExit: true`, **When** `Run(script)` completes, **Then** no throw; return value is stdout text as on base.

---

### Edge Cases

- Process exceeds deadline without exiting — kill tree via `taskkill /T /F /PID` (NET48 has no `Process.Kill(true)`); throw timeout message with partial streams; **never read `ExitCode`**; failed `taskkill` noted in message (Q1-A). Harness test: parent PowerShell spawns sleeping child; short internal timeout; assert both PIDs gone.
- Very large stdout/stderr — no cap in exception message (Q5-A); large-payload test uses many lines with final marker.
- PowerShell CLIXML on stderr — keep raw capture in harness (Q3-A); new tests use `[Console]::Error.WriteLine` only.
- Hung child with open pipes — timeout test covers tree kill; Guard `InternetPowerShellRunner` hang tests remain separate.

## Requirements

### Functional Requirements

| ID | Requirement |
|----|-------------|
| **FR-R1** | `Run` MUST return or throw only after both stdout and stderr have been read to EOF; no captured line may be lost when the process exits. |
| **FR-R2** | When exit code ≠ 0 and `tolerateNonZeroExit` is false, `Run` MUST throw `InvalidOperationException` whose `Message` contains the exit code, complete labelled stdout, complete labelled stderr, and the script text. |
| **FR-R3** | The existing 60_000 ms deadline MUST NOT be widened. If the deadline passes before exit, behaviour follows coordinator answer Q1 (not agent-chosen). |
| **FR-R4** | Exit code 0 and `tolerateNonZeroExit: true` behaviour MUST match base: same return value (stdout string); **30 call sites** MUST NOT change. The `Run` signature may add optional `timeoutMs` (default `60_000`) per FR-R5/Q1; no new overload and no caller argument changes. |
| **FR-R5** | No retry, no new tolerance, no continue-on-error, no sleep/delay as sync. Internal optional `timeoutMs` (default `60_000`) allowed for harness tests only; **30 callers** unchanged (default argument). |
| **FR-R6** | New xUnit tests in `WindowsIntegrationRunPowerShellTests.cs`: `#if NET48`, `[Collection(PcInternetFirewallWindowsIntegrationCollection.Name)]`, `[Trait("Category","PcInternetFirewall")]`; scripts per User Story 1; committed RED before harness fix. |

### Non-Goals (out of scope)

- Any caller of `Run` (including `FirewallStoreEcho.cs`, `WindowsPcInternetFirewallIntegrationTests.cs`, persistence/pipe reconcile tests).
- Semantics of `tolerateNonZeroExit` beyond preserving base behaviour for its three `true` call sites.
- Topic 004 tamper script fix, Guard production runners, CLIXML decode parity with `InternetPowerShellCompletedOutcome`.
- `src/GameClub.Kiosk.Guard/**`, InternetPipeServer, billing/lease, server/kiosk/panel, CI scripts, workflows, all other test files.

### Implementation scope (Stage 3 — gated by `APPROVED: implement specs/006-harness-ps-stderr`)

| Path | Change |
|------|--------|
| `tests/.../Guard/WindowsIntegrationRunPowerShell.cs` | Capture/wait/throw only inside `Run` |
| `tests/.../Guard/WindowsIntegrationRunPowerShellTests.cs` | New file — harness tests only |
| `specs/006-harness-ps-stderr/**` | Spec Kit artifacts |

**Evidence at base** (`0af6267`):

```43:54:tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/WindowsIntegrationRunPowerShell.cs
        proc.WaitForExit(60_000);
        var errText = stderr.ToString();
        // ...
        throw new InvalidOperationException(
            $"PowerShell exit {proc.ExitCode}. stderr: {errText}. script: {script}");
```

Stderr-only in message; stdout omitted; `WaitForExit(60_000)` bool result ignored; no post-exit wait for async handlers.

## Success Criteria (acceptance criteria)

| ID | Criterion | Check method |
|----|-----------|--------------|
| **AC-1** | RED commit (tests only) precedes fix; historical RED = missing **stdout** in message (stderr may already appear) | `git log --oneline 0af6267..HEAD`; `red-green-log.md` with expected vs CI TRX |
| **AC-2** | After fix, new tests pass Windows CI; FW phase lists them | CI log `FW_PHASE_DISCOVERED` + TRX (PENDING until GO push) |
| **AC-3** | Exit 1 message contains exit code, stdout marker, stderr marker | Test asserts + throw site file:line |
| **AC-4** | No caller, Guard, InternetPipeServer, or money files changed | `git diff --stat 0af6267..HEAD` ⊆ allowed paths |
| **AC-5** | Test project builds net48 and net10.0 with `-warnaserror` → 0 errors, 0 warnings | Build logs (Linux net48 compile allowed; tests NOT RUN locally) |
| **AC-M** | Mutant A drops stderr → RED; Mutant B/M2b omit EOF drain → T013 RED; Mutant C skips tree kill → timeout PID test RED | Mutant table in `specs/006-harness-ps-stderr/` (Windows CI only after GO) |

## Assumptions (agent — not coordinator decisions)

1. `#if NET48` gates both harness and new tests; net10.0 build compiles an empty or excluded surface — same as existing Guard integration layout.
2. Unique test markers are GUID-prefixed strings to avoid collision with encoded command boilerplate.
3. First RED case fails on base deterministically because stdout is absent from the exception message (stderr may be present or empty depending on race).
4. Diagnostics branch evidence is by **blob equivalence** (e.g. `e1ef170b` harness `aa909d68` + tests `bfaf34cd`; `dbe524e7` = head blobs `089fb82d`/`bfaf34cd`), not by fast-forward of diag commits onto the PR branch (R-N8). PR commits `b1ba760` / `8eb400e` are titled RED but sit on the GREEN harness (pass; not renamed — no amend).
5. `xunit` 2.9.3 and project TFM versions remain as in `GameClub.Kiosk.Windows.IntegrationTests.csproj` at base.

## Clarifications

### coordinator ruling 2026-12-08

- Q1: A. Kill the tree, then throw a timeout message with the partial streams. ExitCode is never read. NET48 has no Process.Kill(true), so use `taskkill /T /F /PID` and check its exit code; a failed kill goes into the message. Test: a parent PowerShell that spawns a sleeping child. A test-only timeout parameter is allowed (internal, default 60_000, no caller changes). Assert that both PIDs are gone.
- Q2: A. Keep the async reads, and add a parameterless WaitForExit() after the timed WaitForExit returns true.
- Q3: A. Keep stderr raw.
- Q4: A. The order is exit, stdout, stderr, script, and tests use contains.
- Q5: A. No cap.
- **بن 2026-12-08 r6 (supersedes Q2 for drain mechanics)**: replace parameterless `WaitForExit()` with EOF-event waits bounded by the remaining `timeoutMs`; on expiry tree-kill and throw a labelled timeout with partial streams. Surviving M2 is not accepted; T013 must kill M2/M2b.
- **بن 2026-12-08 r6 L6'**: `Run` signature + callers frozen; body may change test-first for N1 drain, N3 (if deterministic RED), F5 cap. Message streams capped (R-F5; default 16_384).
- **بن 2026-12-08 r7 (box-gate fix round)**: (B1) every timed test is `public async Task` (no sync `void` + Timeout). (B2) tests frozen after RED_TIP; identity is real OS process start (`StartTime.ToFileTimeUtc()`), exact equality, no wall-clock/tolerance. (B3) start-time identity on every kill/poll/cleanup path via `WindowsProcessIdentity`; unknown record = not same. Whole harness file frozen at r6 GREEN blob.

## Docs not updated

No `docs/specs/` change — harness-only topic.
