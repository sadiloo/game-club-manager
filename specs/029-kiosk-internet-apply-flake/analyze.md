# /speckit.analyze — KioskRuntimeInternetApplyTests Flake (`specs/029-kiosk-internet-apply-flake`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `4c495a30fd6ece92b30ad6fc7b12fd2bb1b6cedee9b3748cb238288825a76134`  
**Clarify lock:** **0 open business questions** (spec § Clarifications)  
**Base:** `29596bb1a82975a36eca3cbbe0dae7015ac4e0ee`  
**Verdict:** **PASS** — ready for implement gate only (no `src/**` or `tests/**` code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-6** and locked mutants **M-01..M-07** are fully mapped to FRs, design sections, and Stage 3 tasks. Classification is **CONDITIONAL TEST-ONLY (`t1566`)** with an explicit AC-4 Windows re-class trigger. Stage 3 fence is `tests/GameClub.Kiosk.Core.Tests/**` only (`0 src/**` unless re-classified), with optional latch-hook hygiene under the same test project. Line numbers, helper signatures, and fact names were verified on base `29596bb1`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Criteria cites gate watermark `:103-118`; verified same-epoch watermark block is `:108-123` (epoch-seq stale starts `:103`) | **Accepted** — plan/tasks use verified `:108-123` and note criteria cite; M-07 intent unchanged |
| A2 | LOW | AC-4 fact name is a suggestion (`PcInternet_offer_while_…`) | **Accepted** — Stage 3 may shorten; behaviour pins are normative |
| A3 | LOW | Whether sibling waits keep a tiny non-Yield helper vs pure TCS-only is left to implement | **Accepted** — FR-001 forbids Yield-spin-until-deadline as primary wait; event signals required for flake lines |
| A4 | LOW | Optional latch-hook conversion (T2.6) is conditional on Windows evidence | **Accepted** — matches criteria AC-5; still inside Core.Tests fence |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| CONDITIONAL TEST-ONLY / t1566 | Classification + FR-007 | Summary + Clarifications | T001, T3.2, T2.3 |
| AC-1 Event-driven waits | FR-001 / US1.1 | §1 | T1.1, T1.2, T1.5, T1.9 |
| AC-2 FIFO + thread-safe order | FR-002 / US1.2 | §2 | T1.3, T1.4, T1.5 |
| AC-3 Stop/restart unweakened | FR-003 / US1.3 | §3 | T1.6, T1.7 |
| AC-4 Product proof (cadence gate) | FR-004 / US2.1 | §4 | T2.1, T2.2, T2.3 |
| AC-5 Pool hygiene | FR-005 / US3.1 | §5 | T2.4, T2.6 |
| AC-6 No Skip/timeout↑; CI green | FR-006 / US3.2 | §6 | T2.5, T2.7, T3.3 |
| File fence `0 src/**` | Scope + FR-007 | Project structure | T001, V8, T3.1 |
| M-01 | FR-008 | §7 | V1 / T1.7 |
| M-02 | FR-008 | §7 | V2 / T1.7, T2.2 |
| M-03 | FR-008 | §7 | V3 / T1.4, T2.2 |
| M-04 | FR-008 | §7 | V4 / T2.2 |
| M-05 | FR-008 | §7 | V5 / T1.4 |
| M-06 | FR-008 | §7 | V6 / T1.6 |
| M-07 | FR-008 | §7 | V7 / T1.7 |
| Existing 6 facts | FR-009 | Summary | T1.8 |
| Forbidden tactics | Scope fence | §6 | T2.5 |

## Symbol / TFM / seam verification (base `29596bb1`)

| Item | Verified |
|------|----------|
| `WaitUntilAsync` `:43-52` (Assert `:51`) | Yes |
| FIFO fact `:118-168`; wait `:158` | Yes |
| Stop/restart fact `:171-253`; wait `:241` | Yes |
| Sibling WaitUntilAsync sites (2 s / 5 s) | Yes |
| `List<long> order` `:133` | Yes |
| No `[Collection]` on internet-apply class | Yes |
| Latch `ManualResetEventSlim.Wait` `:771`/`:857`/`:875` | Yes |
| `OfferInternetCommand` `:590-632` | Yes |
| In-flight `:601-604`; queue dedup `:606-612` | Yes |
| `EnsureInternetApplyWorkerLocked` `:634-649` | Yes |
| Worker `:681-779`; apply `:781-828` | Yes |
| Publish locks `:844` / `:879` | Yes |
| Heartbeat loop `:465+`; delay seam `:548-549` | Yes |
| `TestGuardInternetApplyAsync` `:137`; drain seam `:144`; offer-for-tests `:152` | Yes |
| `TryOffer` `:83-146`; IssuedAt `:235-244`; watermark `:108-123` | Yes |
| `pipe_error` via `GuardInternetClientErrorCodes.PipeError` | Yes |
| Core TFMs `netstandard2.0;net10.0`; Tests `net10.0;net48` | Yes |
| Six existing fact names | Yes |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open business questions | Clarifications | Clarifications applied | T002 |
| No clarify-questions.md | Explicit | Explicit | N/A |
| No product/UX decisions | Product / UX | Summary | N/A |
| Classification conditional on AC-4 Windows | Classification + FR-004 | Summary | T2.3, T3.3 |

## Scope creep / fence check

| Risk | Status |
|------|--------|
| Edits under `src/**` in Stage 3 commit | **Forbidden** (unless re-classified) |
| Guard / installer / Server / migrations / `.github` | **Forbidden** |
| Timeout increases / Skip / retries / catch-ignore | **Forbidden** |
| `.Wait` / `.GetResult()` in new/changed code | **Forbidden** |
| Weakened FIFO / dedup / stop-restart asserts | **Forbidden** |
| Mutants left in committed tree | **Forbidden** — scratch + restore |
| Implementing code in Stage 1 | **None** — specs only |
| Opening a PR this stage | **Forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| CONDITIONAL TEST-ONLY + AC-4 re-class trigger | Yes |
| Event-driven waits ≤ 2 s / 5 s | Yes |
| FIFO thread-safe order + pre-release v2 assert | Yes |
| Stop/restart pipe_error + ≥3 dup beats + v2 | Yes |
| AC-4 controlled `TestHeartbeatIntervalDelayAsync` | Yes |
| Optional latch hooks only for AC-5 | Yes |
| M-01..M-07 → named AC kills + restore | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **34** (T000–T003, T1.1–T1.9, T2.1–T2.7, V1–V10, T3.1–T3.4) |

## Required proof checklist (criteria)

| Proof | Planned? |
|-------|----------|
| AC-1 event-driven waits (no Yield-spin primary) | Yes — T1.1 / T1.2 / T1.9 |
| AC-2 FIFO order / count / pre-release / thread-safe | Yes — T1.3–T1.5 |
| AC-3 pipe_error / once / ≥3 beats / v2 | Yes — T1.6–T1.7 |
| AC-4 cadence-controlled exactly-once FIFO | Yes — T2.1–T2.3 |
| AC-5 no pool-blocking in new/changed code | Yes — T2.4 / T2.6 |
| AC-6 no weaken; Windows CI; 10× + co-run | Yes — T2.5 / T2.7 / T3.3 |
| M-01..M-07 RED→restore GREEN; `0 src/**` | Yes — V1–V8 |
| Build + filtered tests + full suite | Yes — V9–V10 |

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

**PASS.** Stage 1 artifacts are complete and internally consistent with **0 critical gaps/contradictions**. Next step after parent GO: `/speckit.implement` with test-only edits under `tests/GameClub.Kiosk.Core.Tests/**`, scratch mutants restored to **`0 src/**`**, and Windows CI proof for AC-4 classification finality. No product `src/**` or `tests/**` edits in this commit.
