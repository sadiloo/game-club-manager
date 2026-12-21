# Feature Specification: Kiosk heartbeat continues during slow internet apply — residual proof gap (Issue #79)

**Feature Branch**: `cursor/kiosk-heartbeat-slow-apply-flake` (git); SpecKit dir `specs/034-kiosk-heartbeat-slow-apply-flake`

**Created**: 2026-12-21

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Single push of specs only; **no PR**.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/kiosk-heartbeat-slow-apply-flake/criteria.md`, sha256 `774862ce333b92aea7bf705dea5050094ae07209a06a4c0451d0395fbec4e730`) — root-cause proof, residual defects **R-1** / **R-2** / **R-3**, file fence, **AC-1..AC-7**, **M-01..M-06**, **TEST-ONLY (`t1566` fast gate, `0 src/**`)**. Issue **#79**. Target fact: `PcInternet_heartbeat_continues_during_slow_internet_apply_and_reports_result_on_later_beat`.

**Base commit (Stage 1 branch root)**: `e59d6734fbfb3c26169c5737c9b01a190e46a756` (`main`, Merge PR #123).

**Classification (Stage 3)**: **TEST-ONLY (`t1566` fast gate, `0 src/**`)**. Product audit (criteria §3): heartbeats continue during slow apply and piggyback `InternetApplied` on a later beat **by design** in `KioskRuntime`. **No `src/**` change is justified.** If Stage 3 finds otherwise → **STOP** and escalate to بن for a full product gate (reclass). Classification finalizes only after exact-SHA **5/5** CI green + target test **≥50×** on Windows net10.0 with **0** failures (**AC-7**) + scratch RED→GREEN + mutants **M-01..M-06** killed.

**Scope fence (Stage 3 — planned)**:
- **Allow**:
  - `tests/GameClub.Kiosk.Core.Tests/KioskRuntimeInternetApplyTests.cs` (primary — target fact only among the 9)
  - `tests/GameClub.Kiosk.Core.Tests/Fakes/FakeKioskHubTransport.cs` — **additive only** (e.g. handler-completed count and/or request log); **zero** behaviour change for existing callers
  - `specs/034-kiosk-heartbeat-slow-apply-flake/**`
- **Forbidden**:
  - **`0 src/**`**, **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`**
  - **`0 tests/GameClub.Server.Tests/**`**, **`0 specs/033-*/**`** (Lane 2 / PR #124 overlap = **0 files**)
  - **`0` other** `tests/GameClub.Kiosk.Core.Tests/**` files (out-of-fence WaitUntilAsync siblings are follow-up only)
  - No `Thread.Sleep` / `Task.Delay` polling as the wait mechanism; no timeout/CTS bumps as the fix; no `[Fact(Skip=…)]`; no retries; no `[Trait]` quarantine / `Category=MutantRed`; no weakened/removed asserts; no lowering the ≥3 beat requirement; no wall-clock cadence (`TestHeartbeatInterval` stays **60 s** with `ControlledDelayGate`)

**Product / UX**: No operator-facing, API, or Persian UI change. Heartbeat / internet-apply product behaviour stays as verified on base.

**Stage 3 Gate Profile (`t1566`)**:
- Exact-SHA **5/5 `pull_request` CI green** (**AC-7**)
- Target test included in a **≥50×** repeat on Windows **net10.0** (scratch CI allowed before GO) with **0** failures (**AC-7**)
- Scratch-only RED→GREEN demos (**RED-A** historical wall-clock; **RED-B** R-1 proof gap via **M-02**) — not committed
- Mutants **M-01..M-06** killed on scratch product tree; restore → **`0 src/**`** committed
- Sibling **8** facts in the same file unchanged and green (**AC-6**)

---

## Goal

Close residual proof gaps **R-1** and **R-2** in `PcInternet_heartbeat_continues_during_slow_internet_apply_and_reports_result_on_later_beat` on already event-driven main (PR #120 / `d9467322` removed the original Issue #79 wall-clock race). Keep heartbeats-during-slow-apply (≥3 event-driven beats while apply blocked) and exact report fields; **assert** that in-flight heartbeats carry `InternetApplied == null` and that a **later** heartbeat after apply finishes carries `InternetApplied` with exact `Epoch`, `Version=1`, `On=false`, `Error=null`; count those ≥3 beats from **one** consistent source (not `HeartbeatCallCount` mixed with a handler-local counter). Keep `reportReady` / queue-drained hook (**R-3**) but do not treat it as the only reporting proof. **0 `src/**`.**

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `e59d6734fbfb3c26169c5737c9b01a190e46a756` |
| Criteria hash | **PASS** — sha256 `774862ce333b92aea7bf705dea5050094ae07209a06a4c0451d0395fbec4e730` |
| Feature dir | **PASS** — `specs/034-kiosk-heartbeat-slow-apply-flake` |
| Git branch | **PASS** — `cursor/kiosk-heartbeat-slow-apply-flake` |
| Goal already met on base? | **NO** — target fact asserts `LastInternetReportForTests` after drain but **never** inspects `KioskHeartbeatRequest.InternetApplied` on later beats (**R-1**); beatTarget / ≥3 proof mixes `transport.HeartbeatCallCount` with handler-local `beat` (**R-2**) |
| Lane 2 / PR #124 overlap | **PASS** — Stage 3 allow-list has **0** `tests/GameClub.Server.Tests/**`, **0** `specs/033-*/**` |
| Business clarify | **PASS** — **0** open (criteria: **PO decision: none needed**) |

### Observed `main` (`e59d6734`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Classification | **TEST-ONLY (`t1566`)** — product design already correct; residual gaps are **test proof** only |
| Target fact | `KioskRuntimeInternetApplyTests.cs:262` — `PcInternet_heartbeat_continues_during_slow_internet_apply_and_reports_result_on_later_beat` |
| Event-driven waits (PR #120) | `ControlledDelayGate` (`:33+`); `enoughBeats` TCS (`:274`); `reportReady` via `TestInternetApplyWorkerOnQueueDrainedAsync` (`:301-305`); **0** `WaitUntilAsync` in this file |
| R-2 skew | `HeartbeatCallCount` read `:315` / `:325-328`; handler-local `beat` `:273` / `:278`; `beatTarget = hbBeforeRelease + 3` `:316` compared inside handler — same skew class as PR #122 / `032` |
| R-1 gap | After `applyBlock` release + `reportReady` (`:332-338`): asserts `LastInternetReportForTests` Epoch/1/false/null only — **no** capture of heartbeat **request** `InternetApplied` |
| Fake increment-before-handler | `FakeKioskHubTransport.cs:64-75` — `Interlocked.Increment` of `_heartbeatCallCount` **before** `HeartbeatRequestHandler` / `HeartbeatHandler` await |
| Fake already has request-aware handler | `HeartbeatRequestHandler` (`:27-28`, `:67-70`) — used elsewhere (e.g. `KioskRuntimeInternetVerdictTests`) to observe `request.InternetApplied`; target fact still uses `HeartbeatHandler` only |
| Product piggyback (read-only) | `KioskRuntime.RunHeartbeatAsync` `:465-527` — request builds `InternetApplied = Volatile.Read(ref _lastInternetReport)` (`:482`); then `OfferInternetCommand` (`:485`) — **does not await apply** |
| Offer / worker | `OfferInternetCommand` `:590-632` enqueues + ensures worker; `RunInternetApplyWorkerAsync` `:681+`; `ApplyInternetCommandAsync` `:781-829`; `PublishInternetReport` `:838-869` writes `_lastInternetReport` under `_internetApplyGate` |
| Queue-drained hook | After drain under lock, worker awaits `TestInternetApplyWorkerOnQueueDrainedAsync` (`:721-724`) — fires **after** `PublishInternetReport` for the successful apply (single worker, sequential) → **R-3** safe as a publish signal, not as sole “later beat” proof |
| Sibling facts in file | **9** `[Fact]`s total; other **8** already ControlledDelayGate / TCS / `TestHeartbeatInterval = 60 s`; **0** wall-clock cadence |
| TFMs | Tests `net10.0;net48`; Linux runs net10.0; Windows CI runs both |
| Issue #79 CI evidence | scratch-ci run `49591846801` / job `152711103627` — wall-clock `WaitUntilAsync` deadline (pre-`d9467322`); residual R-1/R-2 remain on current main |

Existing `KioskRuntimeInternetApplyTests` facts (all **MUST** stay green; only the target fact gains R-1/R-2 assertions):

1. `PcInternet_heartbeat_continues_during_slow_internet_apply_and_reports_result_on_later_beat` (**this lane**)
2. `PcInternet_internet_apply_fifo_without_reordering_or_duplicate_enqueue`
3. `PcInternet_runtime_stop_during_internet_apply_publishes_report_and_skips_duplicate_on_restart`
4. `PcInternet_offer_while_apply_in_flight_queued_v2_v3_applies_exactly_once_fifo_under_controlled_delay_gate`
5. `PcInternet_queue_dedup_keeps_single_v2_when_first_apply_is_non_guard_decided`
6. `PcInternet_inflight_key_dedup_ignores_duplicate_v1_offers_when_apply_non_guard_decided`
7. `PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap`
8. `PcInternet_heartbeat_restart_during_apply_preserves_single_flight_and_newer_report`
9. `PcInternet_restart_defers_v2_guard_apply_until_orphaned_v1_finishes`

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open clarify questions.**

Rationale (locked criteria: **PO decision: none needed**):

- Classification (**TEST-ONLY / `t1566` / `0 src/**`), file fence, **AC-1..AC-7**, **M-01..M-06**, non-weakening rules, and forbidden fixes are fully locked.
- No product, UX, Persian UI copy, API, pricing, or policy decision is introduced.
- Residual work is test-observation only: capture `InternetApplied` on heartbeat requests (**R-1**) and unify the beat counter source (**R-2**).
- No `[NEEDS CLARIFICATION]` markers remain.
- No `clarify-questions.md` produced.

Proceed through `plan` → `tasks` → `analyze`. **STOP before implement.**

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **R-1** | Name says “reports result on later beat”; body only asserts `LastInternetReportForTests` after queue drain — product regression that stops piggybacking (or reports while apply blocked) is not caught | **AC-2** + **AC-3** — capture heartbeat requests; assert `InternetApplied == null` while blocked; assert later beat carries exact E/1/false/null |
| **R-2** | `HeartbeatCallCount` (pre-handler) mixed with handler-local `beat` for ≥3 proof | **AC-5** — single consistent source (handler-completed **or** request-captured count) |
| **R-3** | `reportReady` on queue drain is after publish (safe) but must not be sole reporting proof | Keep drain hook + **AC-4** internal field asserts; **AC-3** supplies the later-beat proof |
| **Historical #79** | Wall-clock `WaitUntilAsync` race (already fixed on main by PR #120) | Preserve event-driven gate/TCS; **RED-A** scratch demo only; do not reintroduce wall-clock waits (**AC-1**, forbidden fixes) |
| **Mutant power** | Today’s test survives **M-02** (always-null piggyback) | Fixed test must kill **M-01..M-06** |
| **Weakening** | Temptation to lower ≥3, Skip, or timeout-bump | **AC-1..AC-7** + non-weakening + forbidden fixes |
| **Lane 2** | Overlap with panel-login lock e2e | Fence excludes Server tests + `033-*` |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Later-beat `InternetApplied` proof closes R-1 (Priority: P1)

As a maintainer, the target fact MUST observe actual `KioskHeartbeatRequest` payloads (via `HeartbeatRequestHandler` and/or an additive request log) so that:

1. While apply is blocked, every captured heartbeat request has `InternetApplied == null`, and `LastInternetReportForTests` stays null (**AC-2**).
2. After apply completes and the report is published, at least one subsequent gate-released heartbeat request carries `InternetApplied` with `Epoch == E`, `Version == 1`, `On == false`, `Error == null` (**AC-3**).
3. Existing internal `LastInternetReportForTests` asserts for E/1/false/null remain (**AC-4**).

**Why this priority**: Closes the name-vs-body proof gap; kills **M-02** / **M-03** / **M-04** / **M-05**.

**Independent test**: Target fact alone; event-driven `ControlledDelayGate`; no wall clock.

### User Story 2 — Single beat-count source closes R-2 (Priority: P1)

As a maintainer, the “≥3 further heartbeats while apply blocked” proof MUST use **one** consistent counter source (handler-completed beats or request-captured beats), not `HeartbeatCallCount` mixed with a separate handler-local counter (**AC-5**).

**Why this priority**: Same skew class as PR #122 / `032`; conservative today but unstable as a proof.

**Independent test**: Same target fact; count source audited in review.

### User Story 3 — Event-driven heartbeats-during-apply preserved (Priority: P1)

As a maintainer, beat 1 still delivers command (epoch E, v1); apply enters and stays blocked; while blocked, ≥3 further heartbeats complete through the handler, released one-at-a-time by `ControlledDelayGate` (**AC-1**). `LastSuccessfulHeartbeatAckUtc` remains non-null. No wall-clock cadence; `TestHeartbeatInterval` stays 60 s.

**Why this priority**: Non-weakening of the product behaviour already proved after PR #120.

### User Story 4 — Sibling safety + CI stability (Priority: P2)

The other **8** facts in `KioskRuntimeInternetApplyTests` stay unchanged and green; any `FakeKioskHubTransport` change is additive (**AC-6**). Exact-SHA CI **5/5** green; target test ≥50× Windows net10.0 with 0 failures (**AC-7**).

---

## Requirements *(mandatory)*

### Functional requirements

- **FR-001**: Target fact MUST capture heartbeat **request** `InternetApplied` values for beats during blocked apply and after apply completes (closes **R-1** / **AC-2** / **AC-3**).
- **FR-002**: While apply is blocked: every captured request has `InternetApplied == null`; `LastInternetReportForTests` is null; `LastSuccessfulHeartbeatAckUtc` is not null (**AC-2**).
- **FR-003**: After apply release + publish: ≥1 subsequent gate-released heartbeat request carries `InternetApplied` with exact Epoch E, Version 1, On false, Error null (**AC-3**).
- **FR-004**: Keep internal `LastInternetReportForTests` asserts (E/1/false/null) (**AC-4**).
- **FR-005**: ≥3 during-apply beat count MUST come from a single consistent source — not `HeartbeatCallCount` mixed with a handler counter (**AC-5** / **R-2**).
- **FR-006**: Beat 1 delivers command; apply stays blocked during the ≥3 further beats; event-driven gate only (**AC-1**).
- **FR-007**: Other 8 sibling facts unchanged and green; Fake additions additive only (**AC-6**).
- **FR-008**: Exact-SHA 5/5 CI + ≥50× Windows net10.0 target test, 0 failures (**AC-7**).
- **FR-009**: Scratch RED→GREEN: **RED-A** (historical wall-clock under stall) + **RED-B** (**M-02** survives today’s test, killed by fixed test); injection never committed.
- **FR-010**: Mutants **M-01..M-06** each turn the fixed target test RED on a scratch tree; restore → `0 src/**`.
- **FR-011**: Fence: only allow-listed test/fake + this specs dir; **0** `src/**` / `installer/**` / `scripts/**` / `.github/**` / Server tests / `033-*` / other Kiosk.Core test files.

### Non-weakening / forbidden

- Do not lower ≥3; do not remove product asserts; do not replace product observation with source/regex checks.
- Reuse `ControlledDelayGate` / TCS signals; keep `reportReady` drain hook (not sole proof).
- Forbidden: sleeps / `Task.Delay` polling; timeout/CTS bumps as fix; Skip; retries; Trait quarantine; wall-clock cadence; `src/**` edits under TEST-ONLY.

### Locked product mutants (scratch; concrete needles in plan)

| ID | Intent | Must kill |
| --- | --- | --- |
| **M-01** | Heartbeat loop awaits the apply (await worker/apply inside `OfferInternetCommand`) → heartbeats block on slow apply | AC-1 (≥3 during blocked apply fails) |
| **M-02** | `InternetApplied` in heartbeat request always null (report never piggybacked) | AC-3 (later-beat payload) — **today’s test survives this** |
| **M-03** | Premature/placeholder `InternetApplied` while apply still in flight | AC-2 (null while blocked) |
| **M-04** | `PublishInternetReport` drops the report (early return) | AC-3 + AC-4 |
| **M-05** | Wrong Epoch / Version / On, or non-null Error on success path | AC-3 + AC-4 field equality |
| **M-06** | `OfferInternetCommand` skipped for beat 1’s `ack.Internet` → apply never entered | apply-entered / AC-1 |

Zero survivors required (`t1566`: mutants are scratch proof of test power, not committed app changes).

---

## Success criteria *(mandatory)*

- **SC-001**: Fixed target fact asserts in-flight `InternetApplied == null` and later-beat exact report payload (**R-1** closed).
- **SC-002**: ≥3 during-apply count uses one consistent source (**R-2** closed).
- **SC-003**: All 9 facts green; Fake additive-only; fence clean.
- **SC-004**: Scratch RED-A / RED-B + M-01..M-06 kills documented; `0 src/**` after restore.
- **SC-005**: Exact-SHA CI 5/5; ≥50× Windows net10.0 target test, 0 failures.
- **SC-006**: Issue #79 comment by develop/بن (not reviewer) linking root cause (wall-clock fixed in PR #120; residual proof gap fixed here) — Stage 3 / human, not this Stage 1 push.

---

## Out of scope (this lane)

- Re-fixing wall-clock waits in other Kiosk.Core test files (criteria §4 out-of-fence list).
- Any `src/**` product change (unless Stage 3 escalates).
- Lane 2 panel-login lock e2e (`033-*` / Server tests / PR #124).
- Opening a PR in Stage 1.
