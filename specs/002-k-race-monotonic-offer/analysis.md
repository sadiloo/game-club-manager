# /speckit.analyze — k-race-monotonic-offer (post-clarify)

**Inputs**: `spec.md` v1.0.1, `plan.md`, `tasks.md`  
**Date**: 2026-12-04

## Severity summary

| Severity | Count |
|----------|------:|
| CRITICAL | **0** |
| HIGH | **0** |
| MEDIUM | **1** |
| LOW | **2** |

---

## CRITICAL

*(none)*

## HIGH

*(none)*

---

## MEDIUM

### M1 — Last report vs heartbeat payload after synthetic stale (Q3=B)

**Finding**: Publishing `rejected_stale` for v1 after v2 success may set `LastInternetReportForTests` to v1 while operator cares about v2 on-state.

**Resolution**: **Acceptable** — `PublishInternetReport` already blocks overwriting guard-decided same version; implement must **not** let stale v1 report replace v2 success (generation/version ordering rules in existing `PublishInternetReport`). Add explicit test assert: after stale v1 synthetic report, v2 success remains authoritative for `On` **or** stale publish uses separate per-version finality — **tasks T004/T006** must assert coordinator intent (v2 success not overwritten).

---

## LOW

### L1 — `clarify-questions.md` still shows unanswered options

**Resolution**: **Justified** — audit trail; `spec.md` § Clarifications is authoritative (v1.0.1).

### L2 — Baseline test count not re-measured on this VM (dotnet absent)

**Resolution**: **Justified** — use **228** from repo history; implement agent re-runs `scripts/agent/test.sh`.

---

## Q8 / Q3 terminality

| Check | Status |
|-------|--------|
| `rejected_stale` new UI text? | **No** — existing `app.js` map |
| Server pending command stuck? | **No** — `ApplyReportAsync` no-op when `version <= applied` |
| Q8 removal valid? | **Yes** |

**STOP**: Not required.

---

## Coverage

| Spec | Tasks |
|------|-------|
| FR-001–FR-009 | T004–T012, T016–T017 |
| AC-1–AC-6 | T004–T011, T013–T015 |
| User stories US1–US5 | Phases 2–4 |
| Out of scope (Guard/Billing) | T019 allow-list |

**Estimated new tests**: **N = 6** RED + characterization existing suite.

## Prerequisites gate

| Artifact | Status |
|----------|--------|
| `spec.md` + Clarifications | ✓ |
| `plan.md` | ✓ |
| `tasks.md` | ✓ |
| Implement token | **Missing** — STOP before T006+ |