# Feature Specification: GuardWatchdogLog concurrent write loss (`PIPE_TIMELINE` seq gaps)

**Feature Branch**: `cursor/guard-watchdog-log-concurrency` (git); SpecKit dir `specs/030-firewall-fifo-reassert-flake`

**Created**: 2026-12-21

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Specs committed + pushed; **NO PR**.

**Input**: Locked Criteria (`/cursor/stores/bot/firewall-fifo-reassert-flake/criteria.md`, sha256 `5aea6dccde21f7e6e7d63c9f71815ad6f407379818bb4319d6c343917431397b`) — classification, root-cause proof, file fence, **AC-1..AC-6**, **M-01..M-05** verbatim. Lane 1 Stage 1 Spec Kit ONLY. Target failure: `internet_pipe_mutating_apply_fifo_during_early_reassert_hold`.

**Base commit (Stage 1 branch root)**: `06d4b1e1a632e369043df749d89cf8f600bf0dc8` (`main`, merge of PR #119). Criteria diagnosis SHAs (`d9467322…` on PR #120) cite the same `GuardWatchdogLog.Append` body verified byte-identical at this base.

**Scope fence (Stage 3 — REAL PRODUCT DEFECT)**:
- **Allow**:
  - Product code (**ONLY**): `src/GameClub.Kiosk.Guard/GuardWatchdogLog.cs`
  - Tests: `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/GuardWatchdogLogTests.cs` (new `#if NET48` file with `[Trait("Category", "PcInternetFirewall")]`); optional `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/GuardWatchdogTimelineReader.cs` (`| FileShare.Delete` parity on `ReadLinesSince`)
  - Specs: `specs/030-firewall-fifo-reassert-flake/**`
- **Forbidden**:
  - **0** edits to `tests/GameClub.Kiosk.Core.Tests/KioskRuntimeInternetApplyTests.cs` or `specs/029-kiosk-internet-apply-flake/**` (PR #120 / Lane 2)
  - **0** edits to `src/GameClub.Kiosk.Guard/Internet/InternetPipeServer.cs` or `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/WindowsPcInternetGuardPersistenceIntegrationTests.cs`
  - **0** edits to `installer/**`, `src/GameClub.Server/**`, `src/GameClub.Kiosk.Core/**`
  - No `Thread.Sleep` / `Task.Delay` workarounds in tests or server to "space out" log writes
  - No weakened asserts; no `[Fact(Skip = ...)]`; no regex/source-text proof of concurrency/share behaviour
  - No unbounded retry loops inside `GuardWatchdogLog.Append` / `AppendToPath`

**Product / UX**: No operator-facing UI change. Fix is Guard watchdog log durability under concurrent writers so timeline markers (`PIPE_TIMELINE` / `GUARD_TIMELINE`) are not silently dropped. Classification = **REAL PRODUCT DEFECT** in `GuardWatchdogLog.cs` (**NOT** test-only / NOT `t1566` fast gate / NOT an `InternetPipeServer` FIFO defect).

**Stage 3 Gate Profile**:
- **Full Product Mutant Gate**: 0 surviving mutants `M-01..M-05` on `src/GameClub.Kiosk.Guard/GuardWatchdogLog.cs`, verified behaviourally on **real Windows `net48`**
- New `GuardWatchdogLogTests` green under `[Trait("Category", "PcInternetFirewall")]` on Windows `net48`
- Existing `internet_pipe_mutating_apply_fifo_during_early_reassert_hold` green with both hold-release tickets present; **0** `PIPE_TIMELINE seq=` gaps across the firewall integration phase
- **5/5 green `pull_request` CI** on the exact Stage 3 HEAD SHA

---

## Goal

Make `GuardWatchdogLog` persist every append under in-process multi-threaded and transient cross-handle contention on Windows `net48`, without hanging Guard threads on a permanently locked or unwritable path, while preserving the exact UTC ISO-8601 line format and non-fatal failure semantics — so CI timeline assertions (`Assert.Equal(2, holdReleases.Count)` for `pipe_request_hold_release ticket=0` and `ticket=1`) see durable log lines instead of silent drops from unsynchronized `File.AppendAllText` + swallowed `IOException`.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `06d4b1e1a632e369043df749d89cf8f600bf0dc8` |
| Criteria hash | **PASS** — sha256 `5aea6dccde21f7e6e7d63c9f71815ad6f407379818bb4319d6c343917431397b` |
| Feature dir | **PASS** — `specs/030-firewall-fifo-reassert-flake` |
| Git branch | **PASS** — `cursor/guard-watchdog-log-concurrency` |
| Goal already met on base? | **NO** — `GuardWatchdogLog.Append` still uses unsynchronized `File.AppendAllText` with empty `catch`; CI drops `PIPE_TIMELINE seq=13` (`pipe_request_hold_release ticket=0`) |
| Lane 2 overlap | **PASS** — Stage 3 allow-list has **0** `specs/029-*/**`, **0** `KioskRuntimeInternetApplyTests.cs`, **0** `InternetPipeServer.cs`, **0** persistence-test edits |
| `InternalsVisibleTo` | **PASS** — already exposes Guard internals to `GameClub.Kiosk.Windows.IntegrationTests` (csproj `:4` + `:30-33`); no csproj edit required for Stage 3 tests to call `internal` `Append` / planned `AppendToPath` |

### Observed `main` (`06d4b1e1`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Classification | **REAL PRODUCT DEFECT** — concurrent `GuardWatchdogLog.Append` drops lines; FIFO in `InternetPipeServer` is sound (criteria §1.2 audit) |
| Defect body | `GuardWatchdogLog.cs:14-30` — `Append` → `Directory.CreateDirectory` then `File.AppendAllText` (`:24`) inside `catch { /* non-fatal */ }` (`:26-29`) |
| `AppendToPath` | **Absent** on base — Stage 3 introduces internal core used by `Append` and by tests |
| TFM (product) | `GameClub.Kiosk.Guard.csproj:9` — `net48` |
| TFM (tests) | `GameClub.Kiosk.Windows.IntegrationTests.csproj:4` — `net48;net10.0`; Guard project reference under `net48` only (`:35`) |
| InternalsVisibleTo | `GameClub.Kiosk.Guard.csproj:3-5` (`InternalsVisibleTo Include=…`) and `:30-33` (`AssemblyAttribute` duplicate) → `GameClub.Kiosk.Windows.IntegrationTests` |
| Only append site | `GuardWatchdogLog.cs:24` is the **only** `File.AppendAllText` under `src/GameClub.Kiosk.Guard/**` |
| Call volume | **76** `GuardWatchdogLog.Append(` call sites across **12** Guard `.cs` files (criteria “78+/13” ≈ same class) |
| Failing test | `WindowsPcInternetGuardPersistenceIntegrationTests.cs:519` — `internet_pipe_mutating_apply_fifo_during_early_reassert_hold`; class trait `:29` `[Trait("Category", "PcInternetFirewall")]`; collection `:28` |
| Assert that goes red | `:609-613` — `holdReleases` from `pipe_request_hold_release ticket=`; `Assert.Equal(2, holdReleases.Count)` when `seq=13` dropped |
| Reader share (full) | `GuardWatchdogTimelineReader.cs:64-68` — `FileShare.ReadWrite \| FileShare.Delete` in `ReadAllTextWithShare` |
| Reader share (`ReadLinesSince`) | `:96` — `FileShare.ReadWrite` **without** `Delete` (optional Stage 3 parity) |
| CI surface | `.github/workflows/ci.yml` job `windows-2022 kiosk integration` (`:192`); step `pc internet firewall integration` (`:238-242`) runs `ci-integration.ps1 -PcInternetFirewallOnly` (criteria alias `dotnet-test-pc-internet-firewall`) |
| CI evidence | PR #120 runs `50741534903` / `50713653258` — identical `seq=12→14` gap dropping `pipe_request_hold_release ticket=0`; applies themselves still FIFO |

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open business / product / UI questions.**

Rationale: Locked `criteria.md` states **PO / Business Decisions Needed: None**. AC-1..AC-6 and M-01..M-05 fully specify durability, retry bounds, share mode, non-fatal boundary, line format, Windows CI proof, and forbidden tactics. No operator-facing copy, UX, pricing, or policy choice is introduced.

No `clarify-questions.md` produced. No `[NEEDS CLARIFICATION]` markers remain. Proceed to `/speckit.plan`.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-LOCK** | No in-process synchronization; concurrent `File.AppendAllText` → sharing violation | **AC-1** / **M-01** — serialize writers; multi-thread stress must keep all N lines |
| **G-RETRY** | First `IOException` swallowed; no bounded retry for transient exclusive locks | **AC-2** / **M-02** — bounded retry + short backoff; persist through ~80–150 ms exclusive hold |
| **G-SHARE** | `File.AppendAllText` opens with `FileShare.Read` (blocks concurrent writers/readers that need Write share) | **AC-3** / **M-03** — `FileStream` Append + `FileShare.ReadWrite \| FileShare.Delete` |
| **G-NF** | Must remain non-fatal and must not leak lock / hang forever | **AC-4** / **M-05** — outer catch after exhausted retries; lock released; subsequent valid appends succeed |
| **G-FMT** | Directory create + exact UTC ISO-8601 line format must stay | **AC-5** / **M-04** / **M-05** — create parent dir; UTF-8 no BOM; `"{DateTime.UtcNow:O} {message}{Environment.NewLine}"` |
| **G-CI** | Flaky/false-red FIFO test from dropped timeline lines | **AC-6** — hold releases both present; 0 seq gaps; GuardWatchdogLogTests green; 5/5 PR CI |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Concurrent in-process appends lose zero lines (Priority: P1)

As Guard (and as CI reading `watchdog.log`), when many threads append in the same millisecond, every line MUST land intact — no silent drops, no interleaved/corrupted lines.

**Why this priority**: Direct product fix for the CI `seq=13` drop when early-reassert release and pipe-client hold-release race (`AC-1`, `M-01`).

**Independent Test**: New `GuardWatchdogLogTests` on Windows `net48`: ≥16 barrier-synchronized threads × ≥100 appends each (≥1600 lines) via `AppendToPath` → assert line count and intactness (**AC-1**).

**Acceptance Scenarios**:

1. **Given** ≥16 threads barrier-synced onto the same path, **When** each performs ≥100 `AppendToPath` calls (≥1600 total), **Then** all N lines are present with 0 lost and 0 corrupted/interleaved lines (**AC-1**).
2. **Given** a mutant that removes the in-process lock / reverts to unsynchronized `File.AppendAllText`, **When** AC-1 runs, **Then** the test fails (**M-01**).

---

### User Story 2 — Transient sharing violations retry; permanent failure stays non-fatal (Priority: P1)

As Guard, when another handle briefly holds an exclusive lock (~80–150 ms) on the log file, append MUST retry within a bounded budget and persist the line. If the file stays locked past the budget or the path is permanently unwritable, append MUST return without throwing and MUST release its internal lock so later valid appends succeed. Retries MUST be strictly bounded (no hang).

**Why this priority**: Cross-process / exclusive-lock class of the same silent-drop defect (`AC-2`, `AC-4`, `M-02`, `M-05`).

**Independent Test**: AC-2 — background exclusive `FileShare.None` hold for ~80–150 ms while `AppendToPath` runs → line persists. AC-4 — permanent lock / invalid path → no unhandled throw; subsequent valid path append succeeds (**M-05**).

**Acceptance Scenarios**:

1. **Given** an exclusive lock released inside the retry window, **When** `AppendToPath` runs, **Then** the line is persisted (not dropped on first `IOException`) (**AC-2**).
2. **Given** `maxAttempts = 1` / retry removed (**M-02**), **When** AC-2 runs, **Then** the test fails.
3. **Given** permanent exclusive lock or invalid path past budget, **When** `AppendToPath` returns, **Then** no unhandled exception escapes and a later append to a valid path succeeds (**AC-4**, **M-05**).

---

### User Story 3 — Share mode + line format + directory create (Priority: P1)

As a concurrent reader (integration harness) and as operators inspecting `watchdog.log`, appends MUST open with `FileShare.ReadWrite | FileShare.Delete`, create the parent directory if missing, and write UTF-8 (no BOM) lines exactly as `"{DateTime.UtcNow:O} {message}{Environment.NewLine}"`.

**Why this priority**: Matches existing reader share (`ReadAllTextWithShare`) and preserves log contract (`AC-3`, `AC-5`, `M-03`, `M-04`, `M-05`).

**Independent Test**: AC-3 concurrent open-reader while appending; AC-5 nested missing subdirectory + format/encoding asserts.

**Acceptance Scenarios**:

1. **Given** a reader holding `FileShare.ReadWrite | FileShare.Delete` (or `ReadWrite`), **When** `AppendToPath` appends, **Then** no sharing violation and the line is readable (**AC-3**).
2. **Given** `FileShare` tightened to `None` or `Read` (**M-03**), **When** AC-3 runs, **Then** the test fails.
3. **Given** a non-existent nested parent directory, **When** `AppendToPath` runs, **Then** the directory is created and the formatted line is written (**AC-5**, **M-04**).
4. **Given** a mutant that drops the UTC `O` prefix or newline / rethrows after exhausted retries, **When** AC-4/AC-5 run, **Then** they fail (**M-05**).

---

### User Story 4 — Windows CI end-to-end: 0 `PIPE_TIMELINE` gaps (Priority: P1)

As CI on `windows-2022 kiosk integration` / `pc internet firewall integration` (`-PcInternetFirewallOnly`), the existing FIFO hold test and new GuardWatchdogLogTests MUST pass on real Windows `net48`, with zero `PIPE_TIMELINE seq=` gaps across the firewall phase, and 5/5 `pull_request` jobs green on the exact HEAD SHA.

**Why this priority**: Closes the observed flake/false-red on `internet_pipe_mutating_apply_fifo_during_early_reassert_hold` without touching that test (**AC-6**).

**Independent Test**: Windows CI firewall phase; optional scratch Windows run for RED→GREEN; mutant kills on real `net48`.

**Acceptance Scenarios**:

1. **Given** Stage 3 HEAD, **When** `internet_pipe_mutating_apply_fifo_during_early_reassert_hold` runs, **Then** both `pipe_request_hold_release ticket=0` and `ticket=1` appear in `watchdog.log` (**AC-6.1**).
2. **Given** Stage 3 HEAD, **When** `GuardWatchdogLogTests` run on Windows `net48`, **Then** all pass (**AC-6.2**).
3. **Given** the full firewall integration phase log, **When** `PIPE_TIMELINE seq=` values are inspected, **Then** there are **0** sequence gaps (**AC-6.3**).
4. **Given** the exact Stage 3 SHA, **When** `pull_request` CI runs, **Then** 5/5 jobs are green (**AC-6.4**).

---

### Edge Cases

- Concurrent appenders within the same process (early-reassert off + reconcile + pipe client) — primary production race.
- Transient exclusive lock from another process / handle released inside retry budget — must succeed.
- Permanent lock / invalid path — must not throw; must not hold the sync lock after return.
- Missing nested log directory — create then append (**AC-5**).
- Optional reader parity: `ReadLinesSince` today omits `FileShare.Delete` (`:96`) while `ReadAllTextWithShare` includes it — Stage 3 may align if needed for AC-3 harness stability; not a product-code requirement.
- Existing FIFO asserts in `WindowsPcInternetGuardPersistenceIntegrationTests` stay untouched and strong.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: `GuardWatchdogLog.AppendToPath` (internal core invoked by `Append`) MUST persist all lines under ≥16 barrier-synced threads × ≥100 appends (≥1600) on Windows `net48` with 0 lost and 0 corrupted/interleaved lines.
- **FR-002 (AC-2)**: On transient `IOException` (sharing violation) while another handle holds exclusive lock briefly (~80–150 ms), `AppendToPath` MUST retry with bounded attempts and short backoff and persist the line.
- **FR-003 (AC-3)**: Writes MUST use `FileStream` with `FileMode.Append`, `FileAccess.Write`, and `FileShare.ReadWrite | FileShare.Delete` (not `File.AppendAllText`'s `FileShare.Read`).
- **FR-004 (AC-4)**: After exhausted retries or permanently unwritable/invalid path, `AppendToPath` MUST return without unhandled exception and MUST release its internal lock so subsequent valid appends succeed.
- **FR-005 (AC-5)**: MUST create parent directory if missing; MUST write UTF-8 (no BOM) with exact format `"{DateTime.UtcNow:O} {message}{Environment.NewLine}"`.
- **FR-006 (AC-6)**: Windows firewall integration MUST show both hold-release tickets, 0 `PIPE_TIMELINE seq=` gaps, green `GuardWatchdogLogTests`, and 5/5 PR CI on exact SHA.
- **FR-007 (M-01..M-05)**: Stage 3 MUST kill all five locked product mutants behaviourally on real Windows `net48` (regex/source-text does NOT count).
- **FR-008 (Fence)**: Stage 3 edits stay inside the allow-list; forbidden files and tactics from criteria §2 / §6 apply.
- **FR-009 (Bounds)**: Retry loops MUST be strictly bounded — Guard threads MUST NOT hang if `watchdog.log` is permanently locked.
- **FR-010 (Visibility)**: Tests MAY call `internal` APIs via existing `InternalsVisibleTo` to `GameClub.Kiosk.Windows.IntegrationTests`; **0** csproj InternalsVisibleTo edits required unless Stage 3 discovers a build gap (not expected).

### Key Entities

- **`GuardWatchdogLog`**: Internal static logger; production entry `Append(string)`; Stage 3 core `AppendToPath(path, message)`.
- **`watchdog.log`**: `%ProgramData%\Checkpoint\guard\watchdog.log` (CommonApplicationData).
- **`PIPE_TIMELINE` / `GUARD_TIMELINE`**: Marker lines used by Windows integration tests.
- **`GuardWatchdogLogTests`**: New `#if NET48` xunit class tagged `PcInternetFirewall`.
- **Product mutants M-01..M-05**: Locked behavioural kill intents on `GuardWatchdogLog.cs` only.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: AC-1 stress on Windows `net48` retains 100% of ≥1600 lines with 0 corruption (**AC-1**).
- **SC-002**: AC-2 persists through transient exclusive lock; M-02 (`maxAttempts = 1`) fails AC-2 (**AC-2**).
- **SC-003**: AC-3 concurrent reader + Append share mode passes; M-03 tightened share fails (**AC-3**).
- **SC-004**: AC-4 permanent failure non-fatal + lock release; AC-5 dir+format; M-04/M-05 killed (**AC-4**, **AC-5**).
- **SC-005**: FIFO hold test sees tickets `[0,1]` (or ordered pair with Count==2); 0 seq gaps; GuardWatchdogLogTests green; 5/5 CI (**AC-6**).
- **SC-006**: Diff fence = allow-list only; Lane 2 / PipeServer / persistence test / installer / Server / Core untouched (**FR-008**).
- **SC-007**: 0 surviving mutants M-01..M-05 on real Windows `net48` (Full Product Mutant Gate).

## Assumptions

- `AppendToPath` is the testable internal core; `Append` routes to the default `LogPath` via `AppendToPath`.
- Bounded retry defaults (attempt count / backoff) are Stage 3 engineering choices provided they meet AC-2 (~80–150 ms exclusive hold) and FR-009 (strictly bounded).
- UTF-8 no BOM is implemented via `new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)` (or equivalent), not via `File.AppendAllText` defaults.
- Existing `InternalsVisibleTo` is sufficient; Stage 3 does not need a second friend assembly.
- Linux `dotnet build` of net48 is compile-only sanity; RED→GREEN and mutants require real Windows.
- Optional `ReadLinesSince` `| FileShare.Delete` is harness hygiene only if AC-3/CI readers need it — not a substitute for the product fix.

## Out of Scope

- Any change to `InternetPipeServer.cs` FIFO / hold-ticket logic.
- Any change to `WindowsPcInternetGuardPersistenceIntegrationTests.cs` (including sleeps, Skip, assert weakening).
- Any Lane 2 / `specs/029-*/**` / `KioskRuntimeInternetApplyTests.cs` work.
- Installer, Server, Kiosk.Core product changes.
- Unbounded wait/retry; regex-as-proof; fake-green CI wrappers.
- Opening a PR in Stage 1.

## Locked acceptance criteria (verbatim mapping)

| ID | Locked criterion (criteria.md §3) |
| --- | --- |
| AC-1 | ≥16 barrier threads × ≥100 appends (≥1600) → all N lines intact; 0 lost; 0 interleaved/corrupted |
| AC-2 | Transient exclusive lock (~80–150 ms) → bounded IOException retry + short backoff → line persists |
| AC-3 | `FileStream` Append/Write with `FileShare.ReadWrite \| FileShare.Delete`; concurrent readers OK |
| AC-4 | Exhausted retries / unwritable path → no unhandled throw; internal lock released; later valid appends OK |
| AC-5 | Create parent dir; UTF-8 no BOM; exact `"{DateTime.UtcNow:O} {message}{Environment.NewLine}"` |
| AC-6 | Windows firewall CI: both hold releases present; GuardWatchdogLogTests green; 0 `PIPE_TIMELINE seq=` gaps; 5/5 PR CI |

## Locked mutants (verbatim mapping)

| ID | Mutant | Must fail |
| --- | --- | --- |
| M-01 | Remove in-process `lock` / revert to unsynchronized `File.AppendAllText` | AC-1 |
| M-02 | Disable `IOException` retry / `maxAttempts = 1` | AC-2 |
| M-03 | Restrict `FileShare` to `None` or `Read` | AC-3 |
| M-04 | Remove `Directory.CreateDirectory` | AC-5 |
| M-05 | Rethrow on permanent write failure OR drop UTC ISO-8601 timestamp / newline | AC-4 / AC-5 |

## RED → GREEN proof plan (Stage 3, real Windows `net48`)

1. **RED**: Add `GuardWatchdogLogTests` (AC-1 / AC-2 / AC-3 at minimum) against unmodified `GuardWatchdogLog` (or thin `AppendToPath` wrapping original `File.AppendAllText` without lock/retry) on Windows `net48` — observe deterministic failures (dropped lines; no retry).
2. **GREEN**: Implement durable `AppendToPath` in `GuardWatchdogLog.cs`; re-run `GuardWatchdogLogTests` + firewall integration on Windows `net48` — 100% pass and 0 `PIPE_TIMELINE seq=` gaps.
3. **Mutants**: Empirically apply M-01..M-05 on Windows `net48`; each must fail the mapped AC test; revert → green.
4. **CI**: 5/5 `pull_request` green on exact HEAD SHA.
