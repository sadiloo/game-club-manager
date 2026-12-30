# /speckit.analyze — kick-latch transport flake (`specs/032-kick-latch-transport-flake`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `b7fa28074c20a4f1934013f06fc691cab4b50b9a87affb54cb649395b737a919`  
**Clarify lock:** **0 open business questions** (spec § Clarifications)  
**Base:** `cc05470f1c92c45339d929208c46e0c29b24de53`  
**Verdict:** **PASS** — ready for implement approval only (no test/product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-7** and **M-01..M-05** map cleanly to FRs, design sections, and task IDs. Classification (**CONDITIONAL TEST-ONLY (`t1566`)** — fake `HeartbeatCallCount++` before `HeartbeatHandler`, SyncContext fact waiting on count then reading handler-written `postsAtPromptedInvokeEntry`) is respected: Stage 3 fence is `tests/GameClub.Kiosk.Core.Tests/**` + this specs dir, with **`0 src/**`** unless AC-2 fails with real `PostCount != 0` (PRODUCT reclass), **`0 installer/**`** (Lane 1), **`0 .github/**`**. Plan references **real** symbols and line numbers verified at `cc05470f` (`FakeKioskHubTransport.cs:14`/`:65`/`:74`, PendingKickLatch `:723`/`:791-806`, product fast path `KioskRuntime.cs:539-544`, kick latch `:303`). Full sibling audit marks **1 MUST-FIX** (`:804-806`) and classifies all criteria candidate lines as COUNT-ONLY / ALREADY-OK. Forbidden tactics, scratch RED→GREEN, and mutants are explicit across all three docs. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open business ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Exact fake signal API (TCS-in-handler vs `HeartbeatHandlerEntered` property) not locked | **Accepted** — AC-1 behavioural; plan allows either minimal shape |
| A2 | LOW | Criteria candidate list (~60,201,…) are COUNT-ONLY after audit; only `:804` MUST-FIX | **Accepted** — audit table documents verdicts; AC-4 requires list + fix race-class only |
| A3 | LOW | M-01..M-04 touch product on scratch; M-05 is test-regression | **Accepted** — criteria; TEST-ONLY forbids committing product edits |
| A4 | LOW | AC-6 net48 requires Windows CI (Linux cannot run net48) | **Accepted** — tasks T4.3 / C3; matches AGENTS.md |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 handler-entry wait (not HeartbeatCallCount) | US1 + FR-001 | §1 | T2.3, T2.5, V5 |
| AC-2 keep PostCount==0; real ≠0 → PRODUCT | US1 + FR-002 | §1 + Clarifications | T2.4, T2.6, T5.1 |
| AC-3 Interlocked/Volatile count ± signal | US2 + FR-003 | §2 | T2.1, T2.2 |
| AC-4 sibling audit MUST-FIX / COUNT-ONLY | US3 + FR-004 | §3 full table | T3.1–T3.3 |
| AC-5 no Sleep/timeout/Skip/retry/weaken | US3 + FR-005 | §4 | T3.4, C2 |
| AC-6 class 50× + full Core.Tests | US4 + FR-006 | §5 | T4.1, T4.2, T4.3 |
| AC-7 5/5 exact-SHA CI (win net48+net10) | US4 + FR-007 | §5–6 | C3 |
| RED→GREEN scratch injection | FR-008 + RED→GREEN | §6 | T1.1–T1.3, T2.5 |
| M-01..M-05 | FR-009 + Locked mutants | §7 | V1–V5 |
| Fence 0 src/installer/.github / Lane 1 | Scope + FR-010 | Structure | T001, T003, C1 |
| Business clarify = 0 | Clarifications | Clarifications applied | T002 |
| t1566 TEST-ONLY conditional | Classification + Gate | Summary + Gate | T5.1, Phase 1 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open business questions | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| PO decisions = 0 (criteria) | Clarifications rationale | Summary | T000 gate only |
| Classification CONDITIONAL TEST-ONLY | Goal + Scope | Summary | T5.1 |
| AC-2 reclass trigger | Classification + US1 | Clarifications + §1 | T2.6, T5.1 |

## Scope creep / Lane 1 fence check

| Risk | Status |
|------|--------|
| `src/GameClub.Kiosk.Core/**` committed under TEST-ONLY | **Forbidden** — scratch mutants only; PRODUCT reclass gate |
| `installer/**` / Lane 1 specs | **Forbidden** — overlap 0 |
| `.github/**` CI workflow edits | **Forbidden** |
| Sleep/Delay polling as race fix / timeout bump / Skip / retry | **Forbidden** |
| Weakening `Assert.Equal(0, postsAtPromptedInvokeEntry)` | **Forbidden** |
| Committed scratch injection | **Forbidden** |
| Implementing test/product code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defect = count++ before handler + wait-on-count before handler-written PostCount | Yes |
| `FakeKioskHubTransport.cs:65` before `:74` | Yes |
| Flaky fact `:723` / race `:804-806` / write `:791-796` | Yes |
| Product fast path `:539-544` read-only under TEST-ONLY | Yes |
| AC-4: 1 MUST-FIX; candidates COUNT-ONLY; several ALREADY-OK | Yes |
| AC-1..AC-7 + M-01..M-05 mapped to tasks | Yes |
| t1566 + scratch RED→GREEN + exact-SHA CI | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **32** (T000–T003, T1.1–T1.3, T2.1–T2.6, T3.1–T3.4, T4.1–T4.3, V1–V5, C1–C4, T5.1–T5.3) |

## Required proof checklist (criteria AC/M + gate)

| Proof | Planned? |
|-------|----------|
| AC-1 handler-entry wait | Yes — T2.3 / T2.5 |
| AC-2 PostCount==0 kept; reclass if real ≠0 | Yes — T2.4 / T2.6 |
| AC-3 thread-safe count ± signal | Yes — T2.1 / T2.2 |
| AC-4 sibling audit applied | Yes — T3.1–T3.3 + plan §3 |
| AC-5 no forbidden tactics | Yes — T3.4 / C2 |
| AC-6 50× + full suite | Yes — T4.1 / T4.2 |
| AC-7 5/5 CI win net48+net10 | Yes — C3 |
| Scratch RED→GREEN | Yes — T1.* / T2.5 |
| M-01..M-05 empirical kills | Yes — V1–V5 |
| Fence 0 src/installer/.github | Yes — C1 |
| RED before GREEN | Yes — Phase 1 → Phase 2 |

## Line-number verification (base `cc05470f`)

| Reference in Stage 1 docs | Verified |
|---------------------------|----------|
| `FakeKioskHubTransport.cs:14` `HeartbeatCallCount` | Yes |
| `FakeKioskHubTransport.cs:65` `HeartbeatCallCount++` | Yes |
| `FakeKioskHubTransport.cs:66-75` request/handler await after increment | Yes |
| PendingKickLatch SyncContext fact `:723` | Yes |
| `postsAtPromptedInvokeEntry` `:791-796` | Yes |
| Race wait + asserts `:804-806` | Yes |
| `CountingSynchronizationContext` `:829+` | Yes |
| AC-2 Dekker TCS `:137-163` | Yes |
| AC-5 entered TCS `:327-361` | Yes |
| Candidate COUNT-ONLY lines `:60`, `:201`, `:212`, `:254`, `:305`, `:404`, `:431` | Yes |
| ConnectedKick COUNT-ONLY `:35`, `:77`, `:163`, `:192` | Yes |
| ConnectedKick ALREADY-OK in-flight `:97-134` | Yes |
| Other callers Reconnect `:143-149`/`:444-449`; InternetApply `:315-328` | Yes |
| Product fast path `KioskRuntime.cs:539-544` | Yes |
| Before-publish hook `:531` | Yes |
| `RequestHeartbeatKick` latch `:303` | Yes |
| Collection definition ConnectedKick `:308-309` | Yes |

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

**PASS.** Stage 1 artifacts are complete and internally consistent with **0 critical gaps/contradictions**. Next step: implement approval, then Phase 0→4 under the Core.Tests fence with **`t1566`** evidence (scratch RED→GREEN, AC-1..AC-7, M-01..M-05, exact-SHA 5/5 CI, `0 src/**` unless AC-2 PRODUCT reclass). No test or product code in this commit. **NO PR** this stage.
)
