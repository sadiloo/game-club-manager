# Spec analysis: S51-C1 Windows integration harness

**Phase**: P6 (`speckit.analyze`)  
**Read-only** review of `spec.md`, `plan.md`, `tasks.md` @ `b609901`+  
**Date**: 2026-12-03

## Verdict

| Severity | Count |
| --- | ---: |
| CRITICAL | **0** |
| HIGH | **0** |
| MEDIUM | 0 |
| LOW | 2 |

Proceed to P7 checklist / await `APPROVED: implement specs/001-s51-c1-win-harness`.

---

## Requirement → task traceability

| Req / AC | Task IDs | Notes |
| --- | --- | --- |
| R1 / AC-1 | T006–T008 | pwsh resolution |
| R2 / AC-2 | T003–T005, T009–T011, T020–T022 | Schedule numbers match plan |
| R3 / AC-3 | T012–T013 | Firewall console |
| R4 / AC-4 | T016–T017 | Port + T27 wpf-stability |
| R5 / AC-5 | T018–T019 | OOP DB / 55432 |
| R6 / AC-6 | T014–T015 | PHASE_INVENTORY |
| AC-M | T024 | Revert entries per AC |
| SC-001–003 | T023, T015, T019 | Docs + inventory + DB |

All **6** FR rows and **7** AC rows (incl. AC-M) map to at least one task.

---

## Timeout parity (tasks vs plan)

| Item | plan.md | tasks.md | Match |
| --- | --- | --- | --- |
| Main step min | 88 | 88 | yes |
| Firewall step min | 51 | 51 | yes |
| Kiosk job min | 161 | 161 | yes |
| Shell step min | 79 | 79 | yes |
| Shell job min | 91 | 91 | yes |
| Main deadman/global/step (s) | 5160/5220/5280 | T003/T004/T010 | yes |
| Firewall chain (s) | 2940/3000/3060 | T003/T011 | yes |
| Shell chain (s) | 4620/4680/4740 | T003/T022 | yes |
| Main sum_cap_s | 4935 | T003 | yes |

---

## TDD / behavioural coverage

| Story | RED tasks | GREEN tasks |
| --- | --- | --- |
| US2 | T003, T006, T009 | T004–T005, T007–T011, T020–T022 |
| US1 | T012, T014 | T013, T015 |
| US3 | T016, T018 | T017, T019 |

Every behavioural FR has a RED task before GREEN.

---

## Constitution / project rules

| Check | Result |
| --- | --- |
| Additive-only (spec scope) | pass — tasks avoid `src/**` |
| Rule 2a red-green | pass — `red-green-log.md` T001 |
| Test counts in tasks | pass — 692/59/222/228/105 + 28 Pester |
| Plan constitution block | N/A template; plan workstreams align |

---

## LOW findings (non-blocking)

| ID | Finding | Suggestion |
| --- | --- | --- |
| L1 | `WinHarnessCommon.ps1` path not in pre-plan allowed-path examples | Already covered by `scripts/ci/*` in spec allowed paths |
| L2 | Pester **28** is pre-implementation estimate | Adjust count in T026 if tests split/merge; keep ≥1 revert per AC |

---

## Duplication / gaps

- No duplicate tasks for the same FR.
- **Idle deadman** correctly deferred (spec follow-ups only).
- **Main-step n=3 re-measure** in spec follow-ups; no implement task (intentional).

---

## Open items

None blocking P6.
