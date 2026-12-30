# /speckit.analyze — Card-to-card destination validation (`specs/050-card-to-card-destination-validation`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, clarify answers Q1=B / Q2=A / Q3=A (بن, 2026-12-22 14:19 Asia/Tehran)  
**Clarify lock:** **0 open clarify questions**; **Q1=B / Q2=A / Q3=A** + `@Ui/Ux` Persian locked verbatim (spec § Clarifications)  
**Base:** `daf6016d2efe85b1a91268ae214e42ddbb7737a9`  
**Verdict:** **PASS** — Stage 2 complete; ready for Stage 3 implement **only after** explicit `APPROVED: implement 050-card-to-card-destination-validation`; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks are consistent with Issue **#6** behavioural criteria **BC-1..BC-5**, acceptance **AC-1..AC-14**, locked clarify answers, and `@Ui/Ux` Persian for `destination_card_required` / `destination_card_invalid`. Classification (**FULL Money gate**) is respected: Stage 2 fence is **`specs/050-card-to-card-destination-validation/**` only**; planned Stage 3 fence matches payment_lines recording/service allow-list (`CounterPaymentRecording`, `OperatorBillService` / `SessionCloser`, catalog, two new Server.Tests files, specs). **Zero** `OperatorControllers.cs` / `OperatorMemberServices.cs` / `wwwroot/**` / migrations / `PackageRemoval*` overlap. **Zero** invented Persian. **Zero** source-regex AC proofs planned. Reachable **MI-1..MI-13** have named behavioural killers. Symbols and line anchors verified against `daf6016d`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | No deactivate-destination API on base for AC-4 | **Accepted** — tests seed `IsActive=false` via DbContext insert (plan Risks) |
| A2 | LOW | Exact English `ApiException` constructor strings not locked | **Accepted** — operator clients see catalog Persian; codes + status locked |
| A3 | LOW | Placement split between `OperatorBillService` vs `SessionCloser` for active lookup | **Accepted** — plan prefers `CreateInvoiceAsync` chokepoint; either allow-list path OK if bill+buffet covered (AC-8/AC-9 / MI-10) |
| A4 | LOW | Three `BuildPaymentLines` branches must each honor blank/trim | **Accepted** — MI-12 + tasks P2.2 / V12 require all branches |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix (AC-1..AC-14)

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 Missing null/omit → required | US1 + FR-001 | Phase A/B + MI-1/3/11 | T1.1, P2.1–P2.2, V1/V3/V11 |
| AC-2 Empty/whitespace → required | US1 + Q3 | MI-2 | T1.2, T1.4, V2 |
| AC-3 Unknown → invalid not 500 | US2 + FR-002 | MI-4/6 | T1.5, P2.3, V4/V6 |
| AC-4 Inactive → invalid | US2 + Q3 | MI-5 | T1.6, V5 |
| AC-5 Active happy path | US3 + FR-006 | MI-13 | T1.9, V13 |
| AC-6 Trim store | US3 + Q3 | MI-7 | T1.10, P2.2, V7 |
| AC-7 Multi-tender atomic | Edge + FR-004 | MI-9 | T1.7, V9 |
| AC-8 Buffet missing | US1 + Q2 | MI-10 | T1.3, P2.3, V10 |
| AC-9 Buffet unknown/inactive | US2 + Q2 | MI-10 | T1.8, V10 |
| AC-10 Cash unchanged | US3 + FR-007 | MI-8 | T1.11, P2.4, V8 |
| AC-11 Spurious dest on non-C2C | US3 + BC-4 | MI-8 | T1.12, T1.14, V8 |
| AC-12 DDD / fence | FR-010 / scope | Fence table | T004, P2.5, T3.1, T3.6 |
| AC-13 TDD RED first | FR-011 | Phase A | Phase 1 checkpoint |
| AC-14 No migration / mutants / PackageRemoval | FR-009/011 | Phase C | P2.5, V14, T3.3–T3.5 |

## Mutant coverage matrix (MI-1..MI-13)

| MI | Reachable? | Killer task(s) | Notes |
|----|------------|----------------|-------|
| MI-1 | Yes | V1 ← T1.1 | Drop blank check |
| MI-2 | Yes | V2 ← T1.2 | Whitespace misclassified |
| MI-3 | Yes | V3 ← T1.1 | Wrong missing code/status |
| MI-4 | Yes | V4 ← T1.5 | Drop existence → 500/success |
| MI-5 | Yes | V5 ← T1.6 | Ignore IsActive |
| MI-6 | Yes | V6 ← T1.5/T1.6 | Wrong invalid code |
| MI-7 | Yes | V7 ← T1.10 | Skip Trim |
| MI-8 | Yes | V8 ← T1.11/T1.12 | Apply rules to Cash |
| MI-9 | Yes | V9 ← T1.7 | Partial persist |
| MI-10 | Yes | V10 ← T1.3/T1.8 | Buffet bypass |
| MI-11 | Yes | V11 ← T1.1/T1.5 | Catalog Persian |
| MI-12 | Yes | V12 ← T1.4 + branch unit | One BuildPaymentLines branch only |
| MI-13 | Yes | V13 ← T1.9 | Happy-path Pending/id |

**Zero source-regex killers planned.** All reachable MIs map to behavioural asserts (HTTP, DB row counts, or unit `ApiException`).

## Ground-truth symbol verification (`daf6016d`)

| Symbol / claim | Verified |
|----------------|----------|
| `CounterPaymentRecording.BuildPaymentLines` no dest validation | Yes (`CounterPaymentRecording.cs:10–121`) |
| Amount-only throw `payment_invalid` | Yes (`:18–21`) |
| `SessionCloser.CreateInvoiceAsync` → `BuildPaymentLines` | Yes (`DomainServices.cs:386–390`) |
| `SaveChangesAsync` after invoice add (bill/buffet) | Yes (`:302`, `:338`) |
| payment_lines FK → destination_cards | Yes (`AppDbContext.cs:279`) |
| `DestinationCardEntity.IsActive` | Yes (`Entities.cs:397–404`) |
| `ListAsync` filters active | Yes (`OperatorAuthService.cs:376–377`) |
| `ValidatePayments` no destination rules | Yes (`OperatorBillService.cs:421–525`) |
| ConfirmBill / ConfirmBuffetOnly thin | Yes (`OperatorControllers.cs:303–322`, `:519–539`) |
| Catalog lacks destination codes | Yes (`BillingExceptionUserMessages.cs`) |
| Wallet pending has no dest FK | Yes (snapshot); **out of scope Q2=A** |

## Lane / fence audit

| Check | Result |
|-------|--------|
| Stage 2 files only under `specs/050-*/**` | PASS (this push) |
| Stage 3 plans **0** `OperatorControllers.cs` | PASS |
| Stage 3 plans **0** `OperatorMemberServices.cs` / wallet | PASS (**Q2=A**) |
| Stage 3 plans **0** `wwwroot/**` | PASS |
| Stage 3 plans **0** migrations / AppDbContext model | PASS (**BC-5**) |
| `PackageRemoval*` untouched | PASS |
| Issue #22 not widened | PASS |

## Consistency checks

| Check | Result |
|-------|--------|
| Q1=B codes match AC/FR/plan/tasks/catalog sketch | PASS |
| Q2=A payment_lines-only matches allow-list + forbidden wallet | PASS |
| Q3=A blank/trim/active/store trimmed matches AC-2/AC-4/AC-6 + MI-2/5/7 | PASS |
| Persian strings identical across spec/plan/tasks | PASS |
| TDD RED-before-GREEN ordered in tasks | PASS |
| DDD placement OFF controllers | PASS |
| analyze vs plan MI lists | PASS (MI-1..MI-13 aligned) |

## Open questions

**None.** Clarify resolved. Implement blocked only on parent `APPROVED: implement 050-card-to-card-destination-validation`.

## Verdict

**PASS** — Stage 2 Spec Kit for Issue #6 Lane B Money is complete (`specify` + `clarify` + `plan` + `tasks` + `analyze`). Ready for Stage 3 after explicit implement approval. **Do not open a PR from this Stage 2 push.**
