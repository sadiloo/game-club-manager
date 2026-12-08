# /speckit.analyze — k-race-monotonic-offer (r2)

**Inputs**: `spec.md` v1.0.1, `plan.md` r2, `tasks.md` r2  
**Date**: 2026-12-04

## Severity summary

| Severity | Count |
|----------|------:|
| CRITICAL | **0** |
| HIGH | **0** |
| MEDIUM | **1** |
| LOW | **1** |

---

## CRITICAL / HIGH

*(none)*

---

## MEDIUM

### M1 — v2 success must stay authoritative after synthetic stale v1

**Finding**: Q3=B publishes a v1 `rejected_stale` report; risk of masking v2 in `LastInternetReport` / heartbeat payload.

**Resolution**: **Scheduled** — explicit **T004b** RED before GREEN; implement must use `PublishInternetReport` finality rules (newer guard-decided version not replaced by older-version stale synth).

---

## LOW

### L1 — `clarify-questions.md` vs spec Clarifications

**Resolution**: **Justified** — spec § Clarifications authoritative.

### L2 — Baseline count

**Resolution**: **Closed** — measured **228/228** on `0855ea0` (`/tmp/agent-test-487I.log`).

---

## Server characterization (e)

| Check | Outcome |
|-------|---------|
| v1 listed/pending after v2 + stale v1 report? | **No** — `IsPending` false; grid `internetPending` false |
| Business STOP? | **No** |

---

## Q8 removal validation

Q3=B + server char **PASS** → Q8 removal stands.

---

## Coverage vs tasks

| Area | Tasks |
|------|-------|
| Q1/Q7 watermark paths | T006–T008, T017 |
| Q2 | T005 |
| Q3 + M1 | T004, T004b, T016 |
| Q4 | T009–T010, T018 |
| Q5 | T011, T019 |
| Q6 | T012–T013, T020 |
| FR/regression | T014, T022–T025 |

**RED count (kiosk)**: 12 + T004b before GREEN. **Implement token**: **missing** — STOP.

## Prerequisites

| Artifact | Status |
|----------|--------|
| spec.md | ✓ |
| plan.md r2 | ✓ |
| tasks.md r2 | ✓ |
| Server char test | ✓ PASS |
| Product code | **Not started** |
