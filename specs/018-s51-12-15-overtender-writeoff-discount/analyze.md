# /speckit.analyze — S51-12 + S51-15 (`specs/018-s51-12-15-overtender-writeoff-discount`)

**Date:** 2026-12-20  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, `clarify-questions.md` (roster; answers locked in spec), criteria sha256 `3c3b7d734f8d86a948cb359eb3dbe743b09df4aa8bc5cbc57728508c935f2bf7`, stage2 brief sha256 `e50b861019cf35773e30531f385c97fe320e8963bf0914695dfdb23a16cbcac4`  
**Clarify lock:** Q1–Q6 = **A** (صادق BUSINESS Q1–Q4; بن TECHNICAL Q5–Q6), **2026-12-20**  
**Base:** `0e4941e2cb08e14a3e29c423840c3a083423ae45`; Stage 1 `ef8f2afcc05b5e3b3aee2f9dad1120a8c3728b3a`  
**Verdict:** **PASS** — ready for implement gate only (no product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **C1..C12** and DDD rows **E1–E18** (plus clarifying sub-rows E10b/E12b/E14b/E15b) are fully mapped. Locked Q1–Q6 appear in Clarifications, plan consequence tables, write-off matrix, change plumbing, O17 algorithm, and RED/GREEN tasks. Lane 1 file fence honored (zero `wwwroot/operator/**`, zero member discount-cap controllers/services, zero EF, zero `.github`). **No CRITICAL** findings. **No blockers** for the Stage 2 deliverable set. Stage 3 still waits on review mutant lock + `APPROVED: implement …`.

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, contradicts locked clarify, or allows implement outside Lane 1 fence |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Criteria MI list is high-level; concrete mutants not yet review-locked | **Expected** — Stage 3 waits for review + `mutants.md` |
| A2 | LOW | Buffet preview nests money under `bill` while session is top-level; Q6 says “matching session shape” | **Documented** — plan places `changeToman` on buffet nested `bill` next to `collectibleToman` (session keeps top-level); tasks T203–T205 |
| A3 | LOW | Sub-rows E10b/E12b/E14b/E15b are not in original criteria E numbering | **Accepted** — clarifying locks for Q1/Q2/Q4; parent C* still cite E1–E18 |
| A4 | MEDIUM | Pre-O17 Server oracle `PcInternetBillOracleTests` L590 currently asserts full-gross 10% discount | **Planned** — T041 intentional flip to Q3=A; must not Skip/delete |

**CRITICAL / HIGH:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| C1 cash over + change | § C1 / E1 | O34 plumbing Q5 | T010, T020, T100–T101, T203–T204 |
| C2 mixed over + Q1 | § C2 / E2 / E15b | Q1 reject | T011, T013, T021, T024, T100–T101, T202 |
| C3 non-cash over + Extras | § C3 / E3–E7 | Reject rules | T012, T023, T100–T101, T202 |
| C4 under-tender + Extras | § C4 / E9 | ValidatePayments | T023, T026, T202 |
| C5 PO-3 lift | § C5 / E8 | Keep lift; change 0 | T014, T025, T100–T101 |
| C6 changeToman parity | § C6 / E18 / Q6 | DTO contracts | T022, T203–T205, T300 |
| C7 O35 + Q2 | § C7 / E10–E11 / E10b | Write-off matrix | T027–T028, T200–T201 |
| C8 O36 + Q4 | § C8 / E12–E13 / E12b | Matrix any Wallet exact | T029, T200 |
| C9 O16 F1 | § C9 / E14–E14b | ApplyToWallet=false exact | T030, T200 |
| C10 O17 Q3=A | § C10 / E16–E17 | Settle algorithm | T015–T016, T040–T041, T103, T350–T351 |
| C11 surface consistency | § C11 | Reporting/bill/invoice | T031, T350 |
| C12 DDD/TDD/locks | § C12 | Constitution + phases | Phase 0/6/7; T406 |

## Locked clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| Q1 A reject 100% non-cash + Cash | Clarifications + E15b | Validate/Allocator reject | T013, T024, T100–T101, T202 |
| Q2 A empty GET 15,500 | Clarifications + E10b | Matrix empty→exact | T028, T042, T201 |
| Q3 A covered-gross | Clarifications + E16 | O17 algorithm | T015, T040–T041, T103, T350–T351 |
| Q4 A wallet-only write-off exact | Clarifications + E12b | Matrix any Wallet exact | T029, T200 |
| Q5 A effective cash in Billing | Clarifications | TenderResult effective; no Server re-trim | T010–T011, T100–T101, T206 |
| Q6 A top-level changeToman | Clarifications + E18 | Session + buffet DTO | T020–T022, T203–T205, T300 |

## Scope creep check

| Risk | Status |
|------|--------|
| `wwwroot/operator/**` | Absent / forbidden |
| `OperatorMemberControllers.cs` / `OperatorMemberServices.cs` | Forbidden |
| EF migrations / ModelSnapshot | Forbidden |
| `.github/**` / Kiosk* | Forbidden |
| Rounding settings ownership rewrite | Forbidden (read live policy only) |
| Invented Persian | None |
| Answering clarify in Stage 1 style | Locked A recorded; no open NEEDS CLARIFICATION |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Q1–Q6 = A | Yes |
| Write-off matrix (empty / CounterOnly / Wallet / ApplyToWallet) | Yes |
| ChangeToman in Billing then DTO projection | Yes |
| O17 numbers 50,000 / 5,556 / 44,444 | Yes |
| TDD order RED → GREEN → verify → mutants | Yes |
| Allow-list vs forbid list | Yes |
| `[NEEDS CLARIFICATION]` remaining in spec | **None** |

## Recommended follow-ups (non-blocking)

- Review locks concrete mutants from `plan.md` MI-01..MI-14 (+ Q1/Q2/Q4 candidates) before Stage 3.
- At implement: assert Q1 before computing effective cash == 0.
- Prefer one shared helper for change detection used by Split and Allocate to avoid MI-01/MI-05 drift.
- When flipping L12 oracle, keep conservation assert and cite Q3=A in the test name/comment.

## Analyze sign-off

**READY FOR IMPLEMENT GATE:** pending review mutant lock + `APPROVED: implement specs/018-s51-12-15-overtender-writeoff-discount` only.  
**BLOCKED:** none.  
**HARD STOP** before `/speckit.implement` / push / PR.

**Verdict: PASS**
)
