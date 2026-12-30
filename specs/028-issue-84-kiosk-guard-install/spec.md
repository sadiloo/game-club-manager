# Feature Specification: Issue #84 — B-5 second kiosk install exit 150 (uninstall→reinstall SCM delete-pending race)

**Feature Branch**: `cursor/issue-84-kiosk-guard-install` (git); SpecKit dir `specs/028-issue-84-kiosk-guard-install`

**Created**: 2026-12-21

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Specs committed + pushed; **NO PR**.

**Input**: Locked Criteria (`/cursor/stores/bot/issue-84-kiosk-guard-install/criteria.md`, sha256 `db5dfae39efc6d8f6543fcc2d88e4ae265a3f0a27443a4c8dde6e6a30f5b401d`) — classification, root-cause proof, file fence, **AC-1..AC-8**, **M-01..M-08** verbatim. Lane 1 Stage 1 Spec Kit ONLY. GitHub Issue #84.

**Base commit (Stage 1 branch root)**: `29596bb1a82975a36eca3cbbe0dae7015ac4e0ee` (`main`, merge of PR #118). Criteria file header records diagnosis against `edc6ee2aa8d3c09b070c354d4539f8dbb46451c1`; installer/harness paths cited below are **byte-identical** between those two SHAs (`git diff --stat` empty on the allow-list).

**Scope fence (Stage 3 — PROVEN INSTALLER PRODUCT DEFECT)**:
- **Allow**: `installer/**` — specifically `installer/kiosk/CheckpointKiosk.iss`, `installer/kiosk/KioskWizard.inc.iss`, `installer/tools/kiosk-postinstall.ps1`, `installer/tools/CheckpointInstall.Common.psm1`, `installer/tools/acceptance/Invoke-B5-KioskInstall.ps1`, `installer/tools/acceptance/Invoke-AcceptanceCommon.ps1` (as needed for B-5 failure diagnostics), `installer/tests/**`, `installer/README.md`; `scripts/windows/Write-InstallerAcceptanceStepDiagnostics.ps1` (**diagnostics only**); optional `docs/install/**` wording; this `specs/028-issue-84-kiosk-guard-install/**`.
- **Forbidden**: **0** edits to `src/GameClub.Kiosk.Guard/**`; **0** edits to `src/GameClub.Kiosk.Core/**` or `tests/GameClub.Kiosk.Core.Tests/**` (Lane 2 — overlap **0**); no exit-code rewrites / fake-green in harness or wizard; no `Start-Sleep` / fixed sleeps or blind timeout bumps **as the fix** (polling with bounded deadline only); no regex/source-text tests as behavioural proof; UTF-8 with BOM on any new/changed `.ps1` that carries Persian text; every `Start-Process -ArgumentList` path with spaces quoted; no `pkill -f` / `-P`; no Postgres / `:55432`.

**Product / UX**: No new operator-facing wizard pages. Failure remains exit **150** with a clear `CHECKPOINT_KIOSK_POSTINSTALL_ABORT` line. Classification = **PROVEN INSTALLER PRODUCT DEFECT** (uninstall→reinstall SCM delete-pending race), not a harness gap, not a Guard `src` defect, not a slow-start timeout.

**Stage 3 Gate Profile**:
- Box-side Pester (injected status/clock) for new wait helper(s) covers AC-8 + kills M-02..M-05, M-07 at unit level.
- Windows CI installer acceptance: **B-5** (install → immediate uninstall → immediate reinstall) green on the exact SHA; **B-7** upgrade leg still green (**AC-7**).
- Empirical mutant kills **M-01..M-08** recorded in Stage 3 (app/installer code only; M-08 harness-check may be follow-up class if only that survives).

---

## Goal

Make kiosk uninstall fully remove `CheckpointGuard` (Stopped **and** deleted / OpenService → 1060) under a bounded poll, and make kiosk postinstall wait out (or safely reuse) a still-visible / delete-pending service before register/start — so a real operator (and B-5) uninstall→immediate reinstall never hits ERROR_SERVICE_MARKED_FOR_DELETE (1072) or a skipped-reconfigure reuse path that then fails `Start-Service`, both of which today map to Setup exit **150**. Keep the existing Running stability wait (`Wait-CheckpointGuardRunning -TimeoutSeconds 30 -StableSeconds 5`) unchanged. Keep failure red with `phase=guard-register` (new) vs `phase=guard-running` (existing). Improve B-5 / CI diagnostics so the second Inno log is printed on failure.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `29596bb1a82975a36eca3cbbe0dae7015ac4e0ee` |
| Criteria hash | **PASS** — sha256 `db5dfae39efc6d8f6543fcc2d88e4ae265a3f0a27443a4c8dde6e6a30f5b401d` |
| Feature dir | **PASS** — `specs/028-issue-84-kiosk-guard-install` |
| Git branch | **PASS** — `cursor/issue-84-kiosk-guard-install` |
| Goal already met on base? | **NO** — `[UninstallRun]` still fire-and-forget; postinstall still `if (-not $svc)` skip reconfigure; B-5 back-to-back with no wait; diagnostics omit `b5-kiosk-install-second.log` |
| Lane 2 overlap | **PASS** — Stage 3 allow-list has **0** `src/GameClub.Kiosk.Core/**` / `tests/GameClub.Kiosk.Core.Tests/**` / `src/GameClub.Kiosk.Guard/**` |

### Observed `main` (`29596bb1`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Classification | **PRODUCT DEFECT (installer uninstall→reinstall service lifecycle race)** — criteria §1; CI job 152798853896 proves install #2 never registered/started Guard |
| B-5 sequence | `Invoke-B5-KioskInstall.ps1:12-14` install #1 → `:41-45` uninstall → `:47-50` install #2 with **no** inter-wait |
| Uninstall fire-and-forget | `CheckpointKiosk.iss:59-61` — `sc.exe stop CheckpointGuard` then `sc.exe delete CheckpointGuard` (`Flags: runhidden`); no wait for Stopped or deletion |
| Guard stop budget | `src/GameClub.Kiosk.Guard/Program.cs:77-84` — `OnStop` `_thread?.Join(TimeSpan.FromSeconds(5))` (read-only evidence; **0** Stage 3 Guard edits) |
| PrepareToInstall empty | `CheckpointKiosk.iss:79-84` — `NeedsRestart := False`; no service wait |
| Postinstall register skip | `kiosk-postinstall.ps1:96-104` — `Get-Service CheckpointGuard`; if present, **skips** `New-Service` / `sc failure` / `sc sdset` |
| Start + stability | `kiosk-postinstall.ps1:109-126` — `Start-Service` then `Wait-CheckpointGuardRunning -TimeoutSeconds 30 -StableSeconds 5` (`CheckpointInstall.Common.psm1:313-350`) |
| Exit 150 map | `KioskWizard.inc.iss:2` constant 150; `:25-33` maps `Rc < 128` → 150; `installer/ci/checkpoint-setup-exit-codes.ps1:19` `$script:CheckpointSetupExitFailKioskPostinstall = 150` |
| CI proof shape | Install #1 stable at 18:41:56.240; SCM stopped 18:41:56.632; **no** second 7045 / running; install #2 failed by 18:41:57.914 (~1.3 s) — **not** the 30 s `phase=guard-running` branch; later `sc query` → 1060 |
| Observability gap | B-5 throws at `:50` without printing `b5-kiosk-install-second.log`; `Write-InstallerAcceptanceStepDiagnostics.ps1:32-42` and `Invoke-AcceptanceCommon.ps1:853-863` only tail first `b5-kiosk-install.log` |
| BOM / quoting | BOM present on `kiosk-postinstall.ps1`, `CheckpointInstall.Common.psm1`, `Invoke-B5-KioskInstall.ps1`, `Invoke-AcceptanceCommon.ps1`; `KioskWizard.inc.iss:16` quotes `-File` path |
| Existing injectable wait pattern | `Wait-CheckpointGuardRunning` already accepts `-GetStatus` / `-Sleep` (`:321-327`); exercised by `installer/tests/KioskInstallStatic.Tests.ps1:32-57` |
| Post-success B-5 sleep | `Invoke-B5-KioskInstall.ps1:56` existing `Start-Sleep -Seconds 5` **after** success asserts — not the defect; Stage 3 must **not** add sleeps as the uninstall/reinstall fix |

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open business / product / UI questions.**

Rationale: Locked `criteria.md` states **PO decisions: 0**. AC-1..AC-8 and M-01..M-08 fully specify uninstall wait bound (≤ 60 s), postinstall pending-delete / reuse behaviour, abort phase naming (`guard-register` vs keep `guard-running`), stability wait unchanged, B-5 log printing, CI B-5/B-7 expectations, box-side injected tests, and forbidden tactics. No operator-facing copy choice is introduced beyond optional docs/README wording that mirrors existing exit-150 language.

No `clarify-questions.md` produced. No `[NEEDS CLARIFICATION]` markers remain. Proceed to `/speckit.plan`.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-UNINS** | Uninstall `sc stop`/`sc delete` fire-and-forget; service can remain delete-pending | **AC-1** / **M-01** — bounded poll until Stopped + deleted (1060); deadline miss must not silently succeed |
| **G-REG** | Postinstall treats visible service as "already registered"; skips reconfigure; may `Start-Service` while marked-for-delete or race `New-Service` → 1072 | **AC-2** / **AC-3** / **M-02** / **M-03** / **M-05** — wait until gone or safely reusable; never start marked-for-delete; always reapply binary path / start type / failure actions / SDDL with **current** kiosk SID |
| **G-ABORT** | Failure may look like `phase=guard-running` in issue title though real fail is register/start race | **AC-4** / **M-04** / **M-07** — deadline miss → exit 150 + `CHECKPOINT_KIOSK_POSTINSTALL_ABORT` with `phase=guard-register` (or equivalent) + reason/state/elapsed_ms; keep `phase=guard-running` only for existing stability wait |
| **G-STABLE** | Risk of "fixing" by bumping stability timeout | **AC-5** / **M-06** — `Wait-CheckpointGuardRunning -TimeoutSeconds 30 -StableSeconds 5` stays as is |
| **G-OBS** | B-5 / CI diagnostics omit second Inno log | **AC-6** / **M-08** — print relevant Inno log (incl. second) before throw; still fail on exit ∉ {0,3010}; fingerprints must still differ |
| **G-CI** | B-5 red on Windows installer CI | **AC-7** — B-5 green + B-7 still green on exact SHA |
| **G-TEST** | Need behavioural (injected) proof for new waits | **AC-8** — box-side Pester with injected status/clock; no regex-as-behavioural-proof |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Uninstall completes Guard deletion (Priority: P1)

As an operator (or B-5), after the kiosk uninstaller exits 0, `CheckpointGuard` MUST be Stopped **and** fully deleted (OpenService / query → 1060). The uninstall path MUST poll service state with a bounded wait (≤ 60 s), not a fixed sleep. If the deadline passes, uninstall MUST log the state clearly and MUST NOT report silent success.

**Why this priority**: Root cause step 1 — delete-pending leftover from uninstall (**AC-1**, **M-01**).

**Independent Test**: Box/CI — after uninstall, `sc query CheckpointGuard` → 1060 within bound; injected helper tests: deleted → success; never-deleted → abort/fail with logged state (**AC-8** cases for uninstall helper).

**Acceptance Scenarios**:

1. **Given** CheckpointGuard was Running from install #1, **When** uninstall runs `sc stop` + `sc delete` and waits, **Then** before uninstaller success the service is gone (1060) within ≤ 60 s (**AC-1**).
2. **Given** deletion never completes before the deadline, **When** the wait ends, **Then** uninstall does not silently succeed; state is logged (**AC-1**, **M-04** analogue on uninstall path).
3. **Given** a mutant that restores fire-and-forget uninstall, **When** B-5 / AC-1 coverage runs, **Then** the test fails (**M-01**).

---

### User Story 2 — Postinstall waits out delete-pending / reuses safely (Priority: P1)

As an operator reinstalling immediately after uninstall (or upgrading in place), postinstall MUST NOT call `Start-Service` on a service marked for deletion, and MUST NOT treat a delete-pending visible service as a finished registration. Before registering, if CheckpointGuard exists and is pending deletion, or StopPending/Running from a previous install, postinstall waits (bounded, polling) until it is either gone (then `New-Service`) or stopped and reusable. On the reuse path, binary path, start type, failure actions, and SDDL (with the **current** kiosk SID) are reapplied every install.

**Why this priority**: Direct product fix for install #2 exit 150 (**AC-2**, **AC-3**).

**Independent Test**: Injected status/clock Pester — gone → register; pending-delete then gone → register; never gone → abort 150 with reason; marked-for-delete never started (**AC-8**). Reuse path must re-run `sc failure` / `sc sdset` (**AC-3**, **M-05**).

**Acceptance Scenarios**:

1. **Given** service is Missing / 1060, **When** postinstall registers, **Then** `New-Service` + failure actions + SDDL run, then start + existing stability wait (**AC-2**, **AC-5**).
2. **Given** service is delete-pending then becomes gone before deadline, **When** postinstall waits, **Then** it registers fresh (**AC-2**, **M-02**, **M-03**).
3. **Given** service remains reusable (Stopped, not marked for deletion), **When** postinstall runs, **Then** it reuses and reapplies path/start/failure/SDDL with current SID; never skips reconfigure (**AC-3**, **M-05**).
4. **Given** service is marked for deletion through the deadline, **When** wait ends, **Then** abort exit 150 with `phase=guard-register` and **no** `Start-Service` (**AC-2**, **AC-4**, **AC-8**).

---

### User Story 3 — Failure stays red; stability wait unchanged (Priority: P1)

As a maintainer, any AC-1/AC-2 deadline miss MUST exit **150** with a `CHECKPOINT_KIOSK_POSTINSTALL_ABORT` line carrying `phase=guard-register` (or equivalent) plus reason/state/elapsed_ms. The existing stability failure path keeps `phase=guard-running`. `Wait-CheckpointGuardRunning -TimeoutSeconds 30 -StableSeconds 5` MUST stay as is (no timeout bump, no StableSeconds 0).

**Why this priority**: Prevents fake-green and preserves R10j stability contract (**AC-4**, **AC-5**, **M-04**, **M-06**, **M-07**).

**Independent Test**: Injected deadline-miss → exit 150 + abort line fields; static/wiring check that wait call still uses 30/5; mutant raising timeout or zeroing StableSeconds fails (**M-06**).

**Acceptance Scenarios**:

1. **Given** register wait deadline miss, **When** postinstall aborts, **Then** exit 150 and abort line includes `phase=guard-register`, reason, state, elapsed_ms (**AC-4**, **M-07**).
2. **Given** stability wait fails after start, **When** aborting, **Then** line still uses `phase=guard-running` (**AC-4** keep).
3. **Given** a mutant that returns success on deadline miss, **When** tests run, **Then** they fail (**M-04**).
4. **Given** a mutant that changes StableSeconds/TimeoutSeconds of the stability wait, **When** AC-5 guard runs, **Then** it fails (**M-06**).

---

### User Story 4 — B-5 observability + Windows CI (Priority: P2)

As CI, on any B-5 install/uninstall failure the harness prints the relevant Inno log (**including the second install log**) before throwing; it still fails on any exit not in `{0, 3010}` and still asserts fingerprints differ. No added sleeps as the uninstall→reinstall fix. Windows CI B-5 is green on the exact SHA; B-7 upgrade leg remains green.

**Why this priority**: Closes the observability gap that hid 1072 vs Start-Service and proves the product fix under real SCM (**AC-6**, **AC-7**, **M-08**).

**Independent Test**: Harness test that second-install failure path prints `b5-kiosk-install-second.log` (**M-08**); full Windows installer acceptance B-5 + B-7.

**Acceptance Scenarios**:

1. **Given** second install exits ∉ {0,3010}, **When** B-5 throws, **Then** second log contents (or clear path + tail) were printed first (**AC-6**, **M-08**).
2. **Given** two successful installs, **When** fingerprints compared, **Then** they differ (**AC-6** keep).
3. **Given** Stage 3 head SHA, **When** Windows installer CI runs, **Then** B-5 and B-7 are green (**AC-7**).

---

### Edge Cases

- Service visible but marked for deletion during `New-Service` attempt → wait/abort path, never swallow 1072 as success.
- Uninstall deletes Guard dir (`[UninstallDelete]` `:64-66`) while process still exiting → wait is on SCM identity, not file presence alone.
- Upgrade-in-place (B-7) where service already exists and is Running/Stopped (not delete-pending) → reuse + reapply config; stability wait unchanged.
- Postinstall user SID changes between installs → SDDL must use the **current** translated SID (`kiosk-postinstall.ps1:77-95` pattern).
- Diagnostics script and acceptance common diagnostics should also surface the second B-5 log when present (diagnostics-only edits).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: After kiosk uninstall exits 0, CheckpointGuard MUST be Stopped and fully deleted (query/OpenService → 1060), using a bounded poll ≤ 60 s (no fixed sleep as the fix). Deadline miss MUST log state and MUST NOT silent-succeed.
- **FR-002 (AC-2)**: Before register/start, postinstall MUST wait (bounded poll) when CheckpointGuard is pending deletion or transitional (StopPending/Running from prior install) until gone (then `New-Service`) or safely stopped for reuse; MUST NEVER `Start-Service` a marked-for-delete service.
- **FR-003 (AC-3)**: On reuse (upgrade-in-place / still-registered), every install MUST reapply binary path, start type, failure actions, and SDDL with the **current** kiosk SID — not only on the `New-Service` branch.
- **FR-004 (AC-4)**: Deadline miss in FR-001/FR-002 paths that fail Setup MUST exit **150** with `CHECKPOINT_KIOSK_POSTINSTALL_ABORT` carrying `phase=guard-register` (or equivalent) + reason/state/elapsed_ms. Existing stability abort keeps `phase=guard-running`.
- **FR-005 (AC-5)**: `Wait-CheckpointGuardRunning -TimeoutSeconds 30 -StableSeconds 5` call site and semantics stay unchanged (no bump).
- **FR-006 (AC-6)**: B-5 on install/uninstall failure prints the relevant Inno log (second log included) before throw; still rejects exits outside `{0,3010}`; still asserts fingerprints differ; no added sleeps as the fix.
- **FR-007 (AC-7)**: Windows CI B-5 green on exact Stage 3 SHA; B-7 upgrade leg still green.
- **FR-008 (AC-8)**: Box-side Pester/static tests cover new wait helper(s) with injected status/clock: gone → register; pending-delete then gone → register; never gone → abort 150 with reason; marked-for-delete never started.
- **FR-009 (M-01..M-08)**: Stage 3 MUST kill all eight locked mutants (empirical and/or injected behavioural tests as specified in criteria §4).
- **FR-010 (Fence)**: Stage 3 edits stay inside the allow-list; **0** `src/GameClub.Kiosk.Guard/**`, **0** Lane 2 Core/tests; forbidden tactics from criteria §5 apply.
- **FR-011 (Encoding / process)**: New/changed `.ps1` with Persian text stay UTF-8 with BOM; `Start-Process -ArgumentList` paths with spaces stay quoted; no `pkill -f/-P`; no Postgres.
- **FR-012 (Exit codes)**: Keep `CHECKPOINT_EXIT_FAIL_KIOSK_POSTINSTALL = 150` / `$script:CheckpointSetupExitFailKioskPostinstall = 150`; no harness/wizard exit-code rewrite to fake green.

### Key Entities

- **CheckpointGuard (SCM service)**: Windows service registered by kiosk postinstall; states of interest: Running, StopPending, Stopped, Missing/1060, Marked for delete (1072 on create/start).
- **Kiosk Setup exit 150**: Inno/KioskWizard mapping for postinstall failure.
- **Abort line**: `CHECKPOINT_KIOSK_POSTINSTALL_ABORT phase=… reason=… status=… elapsed_ms=…`.
- **B-5 logs**: `b5-kiosk-install.log` (first) and `b5-kiosk-install-second.log` (second).
- **Wait helper(s)**: New Common.psm1 function(s) with injectable status/clock (mirror `Wait-CheckpointGuardRunning` seam style).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: B-5 install → immediate uninstall → immediate reinstall exits ∈ {0,3010} on Windows CI for the Stage 3 SHA (**AC-7**).
- **SC-002**: After successful uninstall, `sc query CheckpointGuard` returns 1060 without relying on a fixed sleep (**AC-1**).
- **SC-003**: Injected Pester cases for new helper(s) pass for the four AC-8 shapes; mutants M-02/M-03/M-04/M-05/M-07 demonstrably red when applied (**AC-8**, § Mutants).
- **SC-004**: Stability call remains exactly `-TimeoutSeconds 30 -StableSeconds 5`; M-06 red if changed (**AC-5**).
- **SC-005**: Second-install failure path prints `b5-kiosk-install-second.log` before throw (**AC-6**, **M-08**).
- **SC-006**: Diff fence contains only allow-listed paths; Guard/Core/Lane 2 untouched (**FR-010**).
- **SC-007**: No fake-green exit rewrite; deadline miss still 150 (**AC-4**, **M-04**).

## Assumptions

- SCM delete-pending behaviour (sc delete marks for deletion; actual removal after process exit + handle close) is the OS contract; we wait/poll rather than change Guard stop timing.
- ≤ 60 s uninstall wait bound from criteria is sufficient given Guard `OnStop` Join ≤ 5 s plus SCM teardown slack.
- "Equivalent" for `phase=guard-register` means the same token family already used (`phase=<name>`); Stage 3 should prefer the literal `guard-register` unless an existing shared constant already names it otherwise — criteria locks the name.
- Optional `docs/install/**` / `installer/README.md` updates only clarify that 150 can also mean `phase=guard-register`, without changing operator wizard UX.
- Lane 2 work is out of scope and must remain untouched.

## Out of Scope

- Any change to `src/GameClub.Kiosk.Guard/**` (including OnStop Join duration).
- Any change to `src/GameClub.Kiosk.Core/**` or `tests/GameClub.Kiosk.Core.Tests/**`.
- Raising `Wait-CheckpointGuardRunning` timeouts or StableSeconds.
- Rewriting B-5 to accept non-{0,3010} exits.
- Postgres, server installer, `pkill`, Linux process hacks.
- Opening a PR in Stage 1.

## Locked acceptance criteria (verbatim mapping)

| ID | Locked criterion (criteria.md §3) |
| --- | --- |
| AC-1 | Uninstall: after uninstaller exits 0, CheckpointGuard Stopped **and** fully deleted (1060), bounded wait ≤ 60 s polling; deadline logs state (no silent success) |
| AC-2 | Install/postinstall: wait pending deletion / transitional states; never Start-Service marked-for-delete; gone → New-Service or stop+reuse safely |
| AC-3 | Reused service: binary path, start type, failure actions, SDDL (current kiosk SID) reapplied every install |
| AC-4 | Deadline miss → exit 150 + ABORT line `phase=guard-register` (+ reason/state/elapsed_ms); `phase=guard-running` only for existing stability wait |
| AC-5 | `Wait-CheckpointGuardRunning -TimeoutSeconds 30 -StableSeconds 5` unchanged |
| AC-6 | B-5 prints relevant Inno log (second included) before throw; fail ∉ {0,3010}; fingerprints differ; no added sleeps as fix |
| AC-7 | Windows CI B-5 green on exact SHA; B-7 still green |
| AC-8 | Box-side Pester/static with injected status/clock for new wait helper(s) — four shapes listed in criteria |

## Locked mutants (verbatim mapping)

| ID | Mutant | Must fail |
| --- | --- | --- |
| M-01 | Remove uninstall stop/delete wait (fire-and-forget) | AC-1 / AC-7 |
| M-02 | Postinstall skips pending-deletion wait; registers/starts immediately | AC-2 / AC-8 |
| M-03 | Wait helper treats "Missing" as ready before deadline while service still exists (pending delete) | AC-2 / AC-8 |
| M-04 | Deadline miss returns success / exit 0 instead of 150 | AC-4 |
| M-05 | SDDL/failure actions only on fresh New-Service (reuse skipped) | AC-3 |
| M-06 | Stability wait changed (StableSeconds 0 or timeout raised) | AC-5 |
| M-07 | Abort line missing phase/reason | AC-4 |
| M-08 | B-5 second-install failure path without printing log2 | AC-6 (harness; follow-up class if only this survives) |
