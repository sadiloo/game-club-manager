# /speckit.analyze — kiosk heartbeat slow-apply residual proof gap (`specs/034-kiosk-heartbeat-slow-apply-flake`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `774862ce333b92aea7bf705dea5050094ae07209a06a4c0451d0395fbec4e730`  
**Clarify lock:** **0 open clarify questions** (spec § Clarifications)  
**Base:** `e59d6734fbfb3c26169c5737c9b01a190e46a756`  
**Verdict:** **PASS** — ready for implement approval only (no test/product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-7**, residual defects **R-1** / **R-2** / **R-3**, and mutants **M-01..M-06** map cleanly to FRs, design sections, and task IDs. Classification (**TEST-ONLY (`t1566`)**, `0 src/**`) is respected: Stage 3 fence is `KioskRuntimeInternetApplyTests.cs` (+ additive-only `FakeKioskHubTransport.cs` if needed) + this specs dir, with **`0 src/**`** unless Stage 3 escalates a real product defect to بن, **`0 installer/**` / `scripts/**` / `.github/**`**, **`0 tests/GameClub.Server.Tests/**` / `specs/033-*/**`** (Lane 2 / PR #124 overlap **0**). Plan references **real** symbols and line numbers verified at `e59d6734` (target fact `:262-341`, fake `:64-75`, product piggyback `:482`, offer `:485`/`:590+`, publish `:838+`). Forbidden tactics, scratch RED-A / RED-B, and mutants are explicit across all three docs. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Counter source Option A (handler-local via RequestHandler) vs Option B (additive fake completed count) not byte-locked | **Accepted** — AC-5 behavioural; plan prefers A; either OK if single-source |
| A2 | LOW | Exact request-log collection type (ConcurrentQueue vs locked List) not locked | **Accepted** — AC-2/AC-3 care about observed payloads, not collection type |
| A3 | LOW | M-01..M-06 needles are intent-locked in Stage 1; Stage 2 may pin hunks | **Accepted** — criteria §10; plan table is implement-binding intent |
| A4 | LOW | AC-7 ≥50× Windows net10.0 + net48 require Windows / CI (Linux cannot run net48) | **Accepted** — tasks T4.1 / T4.3 / C3; matches AGENTS.md |
| A5 | LOW | Issue #79 human comment is Stage 3/develop, not this push | **Accepted** — criteria §11; tasks T5.3 |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 ≥3 event-driven beats while apply blocked | US3 + FR-006 | §1 + § design AC-1 | T2.3 |
| AC-2 null `InternetApplied` while blocked + LastInternetReport null + LastSuccessfulHeartbeatAckUtc | US1 + FR-002 | §1 steps 3 | T2.4, T2.3 |
| AC-3 later-beat exact InternetApplied E/1/false/null (closes R-1) | US1 + FR-003 | §1 steps 6 | T2.6, T2.7 |
| AC-4 keep LastInternetReportForTests asserts | US1 + FR-004 | §1 step 5 | T2.5 |
| AC-5 single counter source (closes R-2) | US2 + FR-005 | §2 | T2.2 |
| AC-6 other 8 facts unchanged; Fake additive | US4 + FR-007 | §3 | T3.1–T3.2 |
| AC-7 5/5 CI + ≥50× Windows net10.0 | US4 + FR-008 | §5 | T4.1–T4.3, C3 |
| R-3 keep drain hook, not sole proof | Gaps + FR-004 | Summary + §1 | T2.5 |
| RED-A / RED-B scratch demos | FR-009 | RED→GREEN section | T1.1–T1.4, T2.7 |
| M-01..M-06 | FR-010 + Locked mutants | Concrete mutants table | V1–V6 |
| Fence 0 src/installer/scripts/.github/Server/033 / other Core tests | Scope + FR-011 | Structure | T001, T003, C1 |
| Business clarify = 0 | Clarifications | Clarifications applied | T002 |
| t1566 TEST-ONLY | Classification + Gate | Summary + Gate | T5.1, Phase 0 |
| Non-weakening / forbidden fixes | Non-weakening + §8 | §4 | T3.4, C2 |
| Lane 2 / PR #124 overlap 0 | Scope fence | Summary | T001, T003, C1 |
| Issue #79 comment (develop/بن) | SC-006 | Complexity / phases | T5.3 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| PO decisions = 0 (criteria) | Clarifications rationale | Summary | T000 gate only |
| Classification TEST-ONLY (`t1566`) | Goal + Scope | Summary | T5.1 |
| Escalate if product defect | Classification | Summary + T2.8 | T2.8, T5.1 |

## Scope creep / Lane 2 fence check

| Risk | Status |
|------|--------|
| `src/GameClub.Kiosk.Core/**` committed under TEST-ONLY | **Forbidden** — scratch mutants only; PRODUCT escalate gate |
| `tests/GameClub.Server.Tests/**` / `specs/033-*/**` (Lane 2 / PR #124) | **Forbidden** — overlap 0 |
| Other Kiosk.Core test files (WaitUntilAsync siblings) | **Forbidden** — follow-up only |
| `installer/**` / `scripts/**` / `.github/**` | **Forbidden** |
| Sleep/Delay polling as race fix / timeout bump / Skip / retry / Trait quarantine | **Forbidden** |
| Lowering ≥3 / removing field asserts | **Forbidden** |
| Committed scratch injection / mutants | **Forbidden** |
| Implementing test/product code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defect = residual R-1 (no later-beat InternetApplied assert) + R-2 (count skew); wall-clock already fixed in PR #120 | Yes |
| Target fact `KioskRuntimeInternetApplyTests.cs:262-341` | Yes |
| Fake pre-handler increment `FakeKioskHubTransport.cs:66` before handler `:67-75` | Yes |
| Product piggyback `KioskRuntime.cs:482`; offer `:485` / `:590+`; publish `:838+` | Yes |
| AC-1..AC-7 + M-01..M-06 mapped to tasks | Yes |
| Preferred observation = `HeartbeatRequestHandler` (VerdictTests pattern) | Yes |
| t1566 + scratch RED-A/RED-B + exact-SHA CI + ≥50× | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **38** (T000–T003, T1.1–T1.4, T2.1–T2.8, T3.1–T3.4, V1–V6, T4.1–T4.3, C1–C4, T5.1–T5.4) |

## Required proof checklist (criteria AC/M + gate)

| Proof | Planned? |
|-------|----------|
| AC-1 ≥3 event-driven beats while blocked | Yes — T2.3 |
| AC-2 null while blocked | Yes — T2.4 |
| AC-3 later-beat exact payload (R-1) | Yes — T2.6 / T2.7 |
| AC-4 internal field asserts kept | Yes — T2.5 |
| AC-5 single counter source (R-2) | Yes — T2.2 |
| AC-6 siblings + additive fake | Yes — T3.1–T3.2 |
| AC-7 5/5 CI + ≥50× Windows net10.0 | Yes — T4.1 / C3 |
| RED-A historical wall-clock | Yes — T1.1–T1.2 |
| RED-B M-02 gap proof | Yes — T1.3 / T2.7 |
| M-01..M-06 empirical kills | Yes — V1–V6 |
| Fence 0 src/installer/scripts/.github/Server/033 | Yes — C1 |
| Clarify = 0 | Yes — T002 |
| Issue #79 comment (develop) | Yes — T5.3 (post-implement) |

## Ground-truth spot checks (base `e59d6734`)

| Claim in docs | Verified at base? |
|---------------|-------------------|
| Target fact lines `:262-341` | Yes |
| `HeartbeatCallCount` used for beatTarget / after assert `:315-328` | Yes |
| Handler-local `beat` `:273-278` | Yes |
| No `InternetApplied` request assert after reportReady | Yes |
| Fake increment-before-handler `:66` then handler await | Yes |
| `HeartbeatRequestHandler` already exists on fake | Yes |
| Product `InternetApplied = Volatile.Read(ref _lastInternetReport)` `:482` | Yes |
| `OfferInternetCommand` does not await apply `:590-632` | Yes |
| Drain hook after publish path `:721-724` | Yes |
| 9 facts in file; 0 WaitUntilAsync in this file | Yes |
| Criteria sha256 matches store file | Yes — `774862ce333b92aea7bf705dea5050094ae07209a06a4c0451d0395fbec4e730` |

## Final verdict

**PASS** — Stage 1 Spec Kit complete for `034-kiosk-heartbeat-slow-apply-flake`. Specs are consistent with locked criteria and the `e59d6734` codebase. **0 open clarify questions.** Ready for parent implement approval only. **Do not implement. Do not open a PR in Stage 1.**
