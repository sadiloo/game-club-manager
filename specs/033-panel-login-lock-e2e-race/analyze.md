# /speckit.analyze — panel-login-lock E2E race (`specs/033-panel-login-lock-e2e-race`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `1c781533bb9b0450d51644da15ea644ce4ff8e81683c031992deeb4c7b99dbc5`  
**Clarify lock:** **0 open clarify questions** (spec § Clarifications)  
**Base:** `17b8871e8ca93a9184fab010a9020a4799b4c41d`  
**Verdict:** **PASS** — ready for implement approval only (no test/product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-8** and **M-01..M-05** map cleanly to FRs, design sections, and task IDs. Classification (**TEST-ONLY (`t1566`)** — late `page.Request +=` after `LoginAsAsync`, unlock does not re-GET client-ips) is respected: Stage 3 fence is `tests/GameClub.Server.Tests/**` + this specs dir, expected diff `PanelLoginLockUiE2eTests.cs` only, with **`0 src/**`**, **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`**, **0** Lane 1 PR #123 overlap. Plan references **real** symbols and line numbers verified at `17b8871e` (`LoginAsAsync` `:85-94`, late attach `:154`, Assert `:199`, unlock OK `:173`, sibling OK sites, `app.js` `:1017`/`:5141`/`:5473`/`:5533`). Sibling audit marks **exactly 1 LATE** site. Forbidden tactics, scratch RED→GREEN, and mutants are explicit across all three docs. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Exact AC-1 shape (inline split vs LoginAsAsync hook vs WaitForRequestAsync) not locked to one API | **Accepted** — AC-1 behavioural; plan allows any minimal shape that arms before Goto/login |
| A2 | LOW | AC-7 ≥20 local vs CI-only when Playwright unavailable on box | **Accepted** — criteria allows either; tasks T4.1 document path |
| A3 | LOW | M-02/M-03 are reviewer-detection mutants, not necessarily empirical RED | **Accepted** — criteria text; tasks V2/V3 record detection |
| A4 | LOW | Product escalate path if GET never fires after arming | **Accepted** — T2.5 STOP; not a silent src patch |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 listener before Goto/login click | US1 + FR-001 | §1 | T2.1, T2.4, V1, V5 |
| AC-2 preserve asserts; GET+client-ips | US2 + FR-002 | §2 | T2.2, V2, V3 |
| AC-3 other tests / unlock / callers | US2 + FR-003 | §2 | T2.3 |
| AC-4 sibling audit; 1 LATE; no other files | US2 + FR-004 | §3 full table | T3.1, T3.2, T003 |
| AC-5 scratch delay RED→GREEN | US1 + FR-005 | §1 table | T1.1–T1.3, T2.4 |
| AC-6 forbidden tactics | US3 + FR-006 | §4 | T3.3, C2 |
| AC-7 ≥20 local or CI; suite unaffected | US3 + FR-007 | §5 | T4.1, T4.2 |
| AC-8 5/5 exact-SHA CI; ubuntu net10 executed | US3 + FR-008 | §5 | C3 |
| M-01..M-05 | FR-009 + Locked mutants | §6 | V1–V5 |
| Fence 0 src/installer/scripts/.github / Lane 1 | Scope + FR-010 | Structure | T001, T003, C1 |
| Clarify = 0 | Clarifications | Clarifications applied | T002 |
| t1566 TEST-ONLY | Classification + Gate | Summary + Gate | T5.1, Phase 1 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| PO decisions = 0 (criteria §7) | Clarifications rationale | Summary | T000 gate only |
| Classification TEST-ONLY | Goal + Scope | Summary | T5.1 |
| Escalate if GET absent | Edge Cases + Assumptions | Risks | T2.5 |

## Scope creep / Lane 1 fence check

| Risk | Status |
|------|--------|
| `src/**` committed under TEST-ONLY | **Forbidden** — escalate only; no lane patch |
| `installer/**` / `scripts/**` / Lane 1 `031-*` / PR #123 | **Forbidden** — overlap 0 |
| `.github/**` CI workflow edits | **Forbidden** |
| Committed Delay as race fix / timeout bump / Skip / retry | **Forbidden** |
| Weakening GET+client-ips Assert.Contains | **Forbidden** |
| Manufactured `#pllRefreshBtn` GET | **Forbidden** |
| Editing sibling OK listener files | **Forbidden** — AC-4 |
| Committed scratch delay | **Forbidden** |
| Implementing test/product code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defect = late `page.Request +=` after `LoginAsAsync`; unlock no second GET | Yes |
| Flaky fact `:136` / late `:154` / assert `:199` / unlock OK `:173` | Yes |
| `LoginAsAsync` `:85-94` triggers login before return | Yes |
| Product evidence `app.js:1017` / `:5141` / `:5473` / `:5533` read-only | Yes |
| AC-4: exactly 1 LATE; all other Request/Response/WaitFor* OK | Yes |
| AC-1..AC-8 + M-01..M-05 mapped to tasks | Yes |
| t1566 + scratch RED→GREEN + exact-SHA CI | Yes |
| Expected Stage 3 diff `PanelLoginLockUiE2eTests.cs` only | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **32** (T000–T003, T1.1–T1.3, T2.1–T2.5, T3.1–T3.3, T4.1–T4.2, V1–V5, C1–C4, T5.1–T5.3) |

## Required proof checklist (criteria AC/M + gate)

| Proof | Planned? |
|-------|----------|
| AC-1 arm before Goto/login | Yes — T2.1 / T2.4 |
| AC-2 asserts + GET+client-ips kept | Yes — T2.2 / V2 / V3 |
| AC-3 other tests / callers | Yes — T2.3 |
| AC-4 sibling audit applied | Yes — T3.1–T3.2 + plan §3 |
| AC-5 scratch RED→GREEN | Yes — T1.* / T2.4 |
| AC-6 no forbidden tactics | Yes — T3.3 / C2 |
| AC-7 ≥20 or CI + suite | Yes — T4.1 / T4.2 |
| AC-8 5/5 CI + ubuntu net10 executed | Yes — C3 |
| M-01..M-05 kills/detections | Yes — V1–V5 |
| Fence 0 src/installer/scripts/.github | Yes — C1 |
| RED before GREEN | Yes — Phase 1 → Phase 2 |

## Line-number verification (base `17b8871e`)

| Reference in Stage 1 docs | Verified |
|---------------------------|----------|
| `PanelLoginLockUiE2eTests.cs:136-200` flaky fact | Yes |
| `LoginAsAsync` `:85-94` | Yes |
| `NewPanelPageAsync` `:36-83` | Yes |
| Late collector `:152-160` / `:154` | Yes |
| Unlock listener before click `:173-181` | Yes |
| Assert.Contains GET+client-ips `:199` | Yes |
| Owner/operator early attach `:217-231` / `:220` | Yes |
| `S51_16_UsersUnlockPanelE2eTests.cs:212` before Goto | Yes |
| `OperatorPanelE2eTests.cs:902` before transfer click | Yes |
| `S51_13_14_PaymentAndSettingsE2eTests.cs:432` before confirm | Yes |
| `S51_17_KioskPasswordsPanelE2eTests.cs:179` before save | Yes |
| WaitFor* sites OperatorPanel `:413-1142`, S51_13_14 `:435`/`:477`, S51_05 `:301`/`:345` created before trigger | Yes |
| `app.js:1017` pllRefreshForRole after login | Yes |
| `app.js:3873-3874` alternate pllRefreshForRole | Yes |
| `app.js:5141` pllRefreshForRole definition | Yes |
| `app.js:5533` GET client-ips | Yes |
| `app.js:5473` unlock POST (no second GET) | Yes |

## Spec Kit stage gate

| Step | Status |
|------|--------|
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open clarify questions**; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |
| `/speckit.implement` | **STOPPED** — not started |

## Final verdict

**PASS.** Stage 1 artifacts are complete and internally consistent with **0 critical gaps/contradictions**. Next step: implement approval, then Phase 0→4 under the Server.Tests fence with **`t1566`** evidence (scratch RED→GREEN, AC-1..AC-8, M-01..M-05, exact-SHA 5/5 CI with ubuntu net10 test execution, `0 src/**`). No test or product code in this commit. **NO PR** this stage.
