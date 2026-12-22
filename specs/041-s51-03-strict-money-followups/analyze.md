# /speckit.analyze — S51-03 strict-money follow-ups (`specs/041-s51-03-strict-money-followups`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `6c0e5a9e57aadde8fd8e2a4d16ecc4a56907724459987a2cb9e15135bdeb4af7`, frozen mutants sha256 `f6762e6905b3ede9af3e7cac6cd2e007fdf583c9c42188756c11ee45dc7b5573`  
**Clarify lock:** **0 open clarify questions**; **OC-1..OC-6** locked verbatim (spec § Clarifications)  
**Base:** `9cd993d3e2515c8832be54551d75d626cd97431a`  
**Verdict:** **PASS** (Stage 1). Ready for parent implement approval only. **Do not implement. Do not open a PR.**

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-11**, items **F-1..F-4** + mutants hygiene, pre-locked **OC-1..OC-6**, app mutants **MI-A1..MI-A9**, and test-kill intents **T-F*** map cleanly to FRs, design sections, and task IDs. Classification (**FULL gate / `speed-1`**) is respected: Stage 3 fence is exactly criteria §2 (birthday `WindowKind`, optional service param nullability, PC-rates controller + `OperatorStrictMoneyJson` helpers, `ParsePaymentWires`, `S51_03_*` tests, `specs/009` mutants restore + kill-report, this specs dir) — with **`0` Lane 2 / `wwwroot/**` / `.github/**` / catalog / global model-state factory**. Ground-truth line numbers verified at `9cd993d3`. Stage 1 commit fence is **only** `specs/041-*/**`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Criteria §1 scan also names PUT game-titles as uncovered; OC-5 list names `nightHourlyToman` (typically POST/PUT rates) | **Accepted** — Stage 3 T3.3 re-confirms via grep; one string-token reject covering `nightHourlyToman` satisfies OC-5; add PUT only if still uncovered after reconfirm |
| A2 | LOW | AC-6 string `giftToman` also appears in OC-5 top-up group | **Accepted** — plan says AC-6 string case satisfies that group; do not require a duplicate test |
| A3 | LOW | Exact empty-list type (`Array.Empty` vs `List`) not byte-locked | **Accepted** — behaviour locked: empty `IReadOnlyList<PaymentInput>`, equal to empty-array call |
| A4 | LOW | DB-backed RED/mutants need scratch CI while `.github/**` forbidden | **Accepted** — criteria §6; use existing `agent/scratch/*` mechanisms; exact-SHA PR CI is the gate |
| A5 | LOW | Service `windowKind` → `string?` is optional “if needed” | **Accepted** — only to satisfy `-warnaserror`; validation remains in `RequireBirthdayWindowKind` |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 null windowKind → invalid_policy shape | US1 + FR-001 | §1 + TDD | T1.1, T2.1–T2.2 |
| AC-2 omitted windowKind (OC-4) | US1 + FR-001 | §1 | T1.2, T2.2 |
| AC-3 birthday regressions | US1 + FR-003 | §1 | T2.2 |
| AC-4 PC rates behaviour + Validate gone (OC-1/2) | US2 + FR-004 | §2 | T2.3–T2.4, T2.6 |
| AC-5 direct helper tests | US2 + FR-005 | §2 | T2.5 |
| AC-6 top-up giftToman | US3 + FR-006 | §4 | T3.1 |
| AC-7 birthday tokens | US3 + FR-007 | §4 | T3.2 |
| AC-8 remaining routes (OC-5) | US3 + FR-008 | §4 | T3.3 |
| AC-9 ParsePaymentWires null (OC-3) | US4 + FR-009 | §3 | T1.3, T2.7–T2.8 |
| AC-10 mutants.md restore (OC-6) | US5 + FR-010 | §5 | T4.1–T4.3 |
| AC-11 TDD/DDD/fence/UI=0 | US6 + FR-011 | Forbidden + phases | Phase 0/5/6/7 |
| MI-A1..MI-A9 | Locked mutants + FR-012 | Concrete mutants | V1–V9 |
| T-F* | Locked QA mutants | QA table | V11 |
| OC-1..OC-6 | Clarifications | Clarifications applied | T002 |
| 0 open clarify | Clarifications | Clarifications applied | T002 |
| FULL / speed-1 + CI 5/5 | Classification + FR-013 | Gate + phases | C4 |
| UI copy/design = 0 | Product/UX | Forbidden | T7.2, C2 |
| Lane 2 / wwwroot overlap 0 | Scope fence | Structure | T001, T003, C1 |
| Stage 1 specs-only / no PR | Status + SC-008 | Summary | T000, T7.3 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| OC-1 delete ValidatePcRate + :81–82 | Clarifications + Goal | §2 | T2.4 |
| OC-2 helpers in OperatorStrictMoneyJson | Clarifications | §2 | T2.3 |
| OC-3 null wires → empty list | Clarifications | §3 | T2.7 |
| OC-4 omitted → invalid_policy; anchor OOS | Clarifications | §1 | T2.1–T2.2 |
| OC-5 one string reject per criteria group | Clarifications | §4 | T3.3 |
| OC-6 restore mutants.md + kill-report | Clarifications | §5 | T4.1–T4.3 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| UI = zero new copy | Product/UX | Summary + forbidden | T7.2 |
| Classification FULL / speed-1 | Classification + Gate | Summary + Gate | Phase 6 / C4 |

## Scope creep / Lane 2 fence check

| Risk | Status |
|------|--------|
| Edits outside `WindowKind` / optional service param on birthday path | **Forbidden** |
| Edits outside PC Put parse delegation + helper delete | **Forbidden** |
| Edits outside `ParsePaymentWires` in `OperatorBillService` | **Forbidden** |
| Changing existing methods in `OperatorStrictMoneyJson` beyond adding PC helpers | **Forbidden** |
| `wwwroot/**` / UI copy / design | **Forbidden** |
| `BillingExceptionUserMessages.cs` / `ServerApplication.cs` | **Forbidden** |
| `OperatorBuffetServices.cs` / `OperatorControllers.cs` | **Forbidden** |
| Lane 2 `*TestDatabase*` / leftover-gate / factory / `.github/**` / `specs/003-*` / CI scripts | **Forbidden** — overlap 0 |
| `anchor: null` scope widen | **Forbidden** (OC-4) |
| Skip / weakened asserts / committed mutants | **Forbidden** |
| Implementing product/test code in Stage 1 | **None** — specs only |
| Stage 1 commit outside `specs/041-*/**` | **Forbidden** |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defects = F-1..F-4 + item 5; OC-1..OC-6 locked | Yes |
| Paths = MemberControllers `:145`, MemberServices `:683`, PcRatesController, StrictMoneyJson, BillService `:551–556` | Yes |
| `ValidatePcRate` `:81–82` / `:121–127` deleted | Yes |
| Helpers home = `OperatorStrictMoneyJson` (no new service) | Yes |
| Null wires → empty list (not invalid_money) | Yes |
| Omitted windowKind → invalid_policy; Anchor unchanged | Yes |
| OC-5 groups listed consistently | Yes |
| AC-1..AC-11 + MI-A* + T-F* mapped | Yes |
| TDD RED AC-1/AC-2/AC-9 before GREEN product | Yes |
| OC-6 in Stage 3 only (not Stage 1) | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **48** (T000–T003, T1.1–T1.5, T2.1–T2.8, T3.1–T3.4, T4.1–T4.3, T5.1–T5.5, V1–V11, C1–C4, T7.1–T7.3) |

## Required proof checklist (criteria AC/M + gate)

| Proof | Planned? |
|-------|----------|
| AC-1 null windowKind invalid_policy | Yes — T1.1, T2.1–T2.2 |
| AC-2 omitted windowKind | Yes — T1.2, T2.2 |
| AC-3 birthday regressions | Yes — T2.2 |
| AC-4 PC behaviour + Validate gone | Yes — T2.3–T2.4, T2.6 |
| AC-5 helper unit tests | Yes — T2.5 |
| AC-6 giftToman | Yes — T3.1 |
| AC-7 birthday tokens | Yes — T3.2 |
| AC-8 OC-5 routes | Yes — T3.3 |
| AC-9 ParsePaymentWires null | Yes — T1.3, T2.7–T2.8 |
| AC-10 mutants restore | Yes — T4.1–T4.3 |
| AC-11 process/fence | Yes — Phase 0/5/6/7 |
| MI-A* kills | Yes — V1–V9 |
| T-F* kills | Yes — V11 |
| Fence + CI 5/5 | Yes — C1–C4 |
| Clarify = 0 + OC-1..OC-6 | Yes — T002 |

## Ground-truth spot checks (base `9cd993d3`)

| Claim in docs | Verified at base? |
|---------------|-------------------|
| Criteria sha256 `6c0e5a9e…` | Yes |
| Frozen mutants sha256 `f6762e69…` | Yes |
| `BirthdaySettingsBody` `:145` — `string WindowKind` | Yes |
| Birthday PUT `:147–152` | Yes |
| `UpdateBirthdaySettingsAsync` `:681–699`; `string windowKind` `:683`; kind call `:690` | Yes |
| `RequireBirthdayWindowKind` `:111–119` | Yes |
| `<Nullable>enable</Nullable>` Server + Directory.Build.props | Yes |
| Model-state custom factory only for game-titles (`ServerApplication.cs:125–145`) | Yes |
| PC parse calls `:57,:58,:63,:68`; `ValidatePcRate` `:81–82`; helpers `:94–127` | Yes |
| `ParsePaymentWires` `:551–556`; callers bill `:774,:782,:936`; buffet `:477,:485,:557` | Yes |
| `ConfirmRequest.Payments` non-nullable (`OperatorControllers.cs:275–278`) | Yes |
| Top-up gift omitted-only (`HttpTests:46–61`); no string giftToman | Yes |
| Birthday HTTP percent 101 only; no string/decimal/null percent/days | Yes |
| `ParsePaymentWires_rejects_string_amount` (`ServiceTests:120–130`) | Yes |
| Current `mutants.md` kill report sha256 `aec786dd…` ≠ frozen | Yes |
| `app.js` windowKind default `:2629`; submit sends string `:2684–2692` | Yes |
| Feature dir `041` next free after `040` | Yes |
| No `OperatorPcRatesService` | Yes |

## Final verdict

**PASS** — Stage 1 Spec Kit complete for `041-s51-03-strict-money-followups`. Specs are consistent with locked criteria (incl. **OC-1..OC-6**) and the `9cd993d3` codebase. **0 open clarify questions.** Ready for parent implement approval only. **Do not implement. Do not open a PR in Stage 1.**
