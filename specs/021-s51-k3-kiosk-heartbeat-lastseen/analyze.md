# /speckit.analyze — S51-K3 (`specs/021-s51-k3-kiosk-heartbeat-lastseen`)

**Date:** 2026-12-20  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `4dbb3cff8ff68542f357bfc00616c72291a80f119b8b39e7545582fcab8dde4c`, Stage 1 brief sha256 `b77fca62d8a1d6fbcac969ba21698608e0c855d6d1296824d98c8e4fb54784a6`  
**Clarify lock:** **0 open business questions** (spec § Clarifications)  
**Base:** `d1c1c720824fc336a2ee2a95cf6867bd10f483f1`  
**Verdict:** **PASS** — ready for review mutant-lock + implement gate only (no product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **G1..G4**, **AC-1..AC-9**, and **MI-1..MI-10** are fully mapped to FRs, design sections, and RED/GREEN tasks. Option A zero-overlap fence with PR #110 is explicit (especially `OperatorBillService.cs`). Architecture places connectivity in a shared pure rule + once-per-process start clock, Connected kick without a second loop, and monotonic NoResponse — matching criteria §4 proof requirements including Windows real-restart. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, business ambiguity left open, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Free-use presence uses 180 s NoContact, not 15 s “connected” | **Accepted** — plan fences pre-start LastSeen as not live contact while keeping 180 s threshold for post-start contacts; matches criteria “only if derives live contact” |
| A2 | LOW | Exact kick primitive (delay CTS vs flag) not mandated | **Accepted** — plan requires prompt Invoke, no second loop, stop-linked CTS; Stage 3 picks minimal seam |
| A3 | LOW | Mutant candidates not yet review-locked | **Expected** — Stage 3 waits for review + implement approval |
| A4 | LOW | Grid AC-1 incomplete until post-#110 `:1442` follow-up | **Accepted** — Option A / criteria §6; explicitly out of scope; T3.2 tracks |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| G1 stale LastSeen after restart | Gap + US1 + FR-001..003 | §1–§5 | T1.1–T1.7, P2.1–P2.6 |
| G2 no heartbeat kick on Connected | Gap + US2 + FR-004..005 | §6 | T1.8–T1.10, T1.17, P2.7 |
| G3 wall-clock ack age | Gap + US4 + FR-008 | §7 | T1.13, P2.8 |
| G4 down-state pacing | Gap + US4 + FR-007 | §8 | T1.14, P2.9 |
| AC-1 Restart-fenced connectivity | FR-001 / FR-002 | §2–§4 | T1.1–T1.5, P2.1–P2.5 |
| AC-2 Recovery on first contact | FR-003 | §5 | T1.6–T1.7, P2.6 |
| AC-3 Heartbeat kick on Connected | FR-004 | §6 | T1.8–T1.9, P2.7 |
| AC-4 Bounded recovery (Windows) | FR-005 | §10 | T1.17 |
| AC-5 Session continuity | FR-006 | §9 | T1.11–T1.12, P2.10 |
| AC-6 No flood while down | FR-007 | §8 | T1.14, P2.9 |
| AC-7 Monotonic ack age | FR-008 | §7 | T1.13, P2.8 |
| AC-8 Shutdown safety | FR-009 | §6 stop | T1.10, P2.7 |
| AC-9 No regression | FR-010 | §11 regression rows | T1.15–T1.16, P2.13–P2.14 |
| MI-1 | FR-013 | §12 table | T1.1, V1 |
| MI-2 | FR-013 | §12 | T1.1, P2.1, V1 |
| MI-3 | FR-013 | §12 | T1.4–T1.5, P2.4–P2.5, V1 |
| MI-4 | FR-013 | §12 | T1.6, P2.6, V1 |
| MI-5 | FR-013 | §12 | T1.8, V1 |
| MI-6 | FR-013 | §12 | T1.9, V1 |
| MI-7 | FR-013 | §12 | T1.10, V1 |
| MI-8 | FR-013 | §12 | T1.13, V1 |
| MI-9 | FR-013 | §12 | T1.14, V1 |
| MI-10 | FR-013 | §12 | T1.11–T1.12, V1 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open business questions | Clarifications | Clarifications applied | T002 |
| Q8 / B12 / D3 technical restart window | Goal + Assumptions | Summary | (implicit — no UX retune tasks) |
| No new operator/kiosk copy | Product / UX | Summary | N/A |
| No clarify-questions.md | Explicit | Explicit | N/A |

## Scope creep / Option A fence check

| Risk | Status |
|------|--------|
| `OperatorBillService.cs` (incl. `:1442`) | **Forbidden** — follow-up after #110 |
| Billing `Accounts.cs` / `Payments.cs` / `PaymentSplitter.cs` | **Forbidden** |
| `MemberBillComposer.cs` / `S51_12_*` / `S51_15_*` / other PR #110 paths | **Forbidden** |
| Changing 15 s / 5 s / 12 s / 180 s thresholds or status copy | Out of scope |
| DEV-28 Guard flake “fix” | Out of scope — name if seen |
| EF migration | None planned |
| Implementing product code in Stage 1 | **None** — specs only |
| Push / PR this stage | **Forbidden** (user Stage 1 stop) |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Shared `KioskLastSeenConnectivity` + once-per-process start clock | Yes |
| In-lane sites: SessionInternetSupport + free-use live contact | Yes |
| Middleware throttle bypass when LastSeen &lt; process start | Yes |
| `OperatorBillService.cs` untouched (Option A) | Yes |
| Connected kick without second concurrent loop | Yes |
| Monotonic NoResponse; UTC OK for display/logs | Yes |
| Down-state pacing + 30 s transport-fail debounce | Yes |
| SessionId + adopt→Playing unchanged | Yes |
| Windows real server-restart proof (4 evidence points) | Yes |
| Zero sleeps / zero regex proofs in unit correctness | Yes |
| Existing suites asserts add-only | Yes |
| MI-1..MI-10 → review-locked then V1 | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **40** (T000–T003, T1.1–T1.17, P2.1–P2.15, V1–V3, T3.1–T3.4) |

## Required proof checklist (criteria §4)

| Proof | Planned? |
|-------|----------|
| Restart fence (before start → not connected; ≥ start + within 15 s → connected) | Yes — T1.1–T1.2 |
| First HTTP contact after restart writes despite 30 s throttle | Yes — T1.6 |
| Hub heartbeat after restart flips connected | Yes — T1.7 |
| SessionInternetSupport uses shared rule | Yes — T1.4 |
| Connected → one immediate Invoke | Yes — T1.8 |
| Reconnect N times → ≤N kicks, one loop | Yes — T1.9 |
| Server-down pacing over fake-time window | Yes — T1.14 |
| Stop → no more Invokes | Yes — T1.10 |
| ±1 h wall jump does not change NoResponse | Yes — T1.13 |
| Windows: not connected → connected within bound → ≥1 ack → no re-pair | Yes — T1.17 |
| Every MI-x concrete locked mutant RED→GREEN | Yes — §12 + V1 (post-review) |
| CI on PR head (ubuntu net10, windows net48/net10, windows-2022 kiosk integration) | Yes — SC-007 / T3.4 |
| DEV-28 named if seen | Yes — FR-014 / T1.17 / T3.4 |

## Spec Kit stage gate

| Step | Status |
|------|--------|
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open business questions**; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |
| `/speckit.implement` | **STOPPED** — not started |

## Final verdict

**PASS.** Stage 1 artifacts are complete and internally consistent. Next human/review step: lock concrete MI-1..MI-10 mutants, then approve implement. No product `src/**` or `tests/**` edits in this commit. Planned Stage 3 fence confirms **zero overlap** with PR #110 (`OperatorBillService.cs` / billing).
