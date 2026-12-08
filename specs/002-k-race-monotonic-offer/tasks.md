# Tasks: k-race-monotonic-offer (r3 fix round)

**Input**: `spec.md` B3 clarification 2026-12-08; r2 gate verdict sha256 `8eaf5142…`; base TREE `36276c27` @ `9145178`.

**Prerequisites**: Branch `cursor/k-race-fix-r3` from `9145178`. **APPROVED: implement** (r3, 2026-12-08).

**Organization**: **TDD** per task (RED in `red-green-log.md` before GREEN). **DDD** — republish/stale in `InternetOfferMonotonicGate`; `KioskRuntime` wires only.

---

## R3 tasks (T-r3-1 … T-r3-9)

- [x] **T-r3-1 (R1)** [RED→GREEN] B3 highest-final republish in `InternetOfferMonotonicGate.TryOffer`; spec.md clarification; P9/P6 gate behaviour; no stale overwrite of newer verdict on offer/dequeue republish paths.
- [x] **T-r3-2 (R2)** [RED→GREEN] Restore v1→v2→v1 sequences (`guardCalls` 2); pinned P9/P6 + same-version republish + dequeue-path equivalents; gate lower-version `RejectSyntheticStale` test.
- [x] **T-r3-3 (R3)** [RED→GREEN] Remove `TestBypassOfferMonotonicGateForTests`; rename `HighestFinalVersionForTests` → production name; trim `InternalsVisibleTo` production entries; re-express X7 on gate condition.
- [x] **T-r3-4 (R4)** [RED→GREEN] net48 compiles/runs monotonic tests; `KRACE_TEST_FRAMEWORK` probe + table checker; cell scripts grep probe (no pwsh-host check).
- [x] **T-r3-5 (R5)** [RED→GREEN] `k-race-repro.yml` shard offset in shell; `actionlint` 0 findings.
- [x] **T-r3-6 (R6)** [RED→GREEN] 4×50 shards every cell, timeouts, per-iteration executed==1, shard summaries, aggregate `validated=200 fail=0`; local Linux dry-run + negative controls.
- [x] **T-r3-7 (R7)** [RED→GREEN] Kill M1-noprev, N2, X6 (+ N4 proof); update `mutants.md`, `run-mutants.sh`, RED/GREEN logs.
- [x] **T-r3-8 (R8)** Final newline on all files touched vs `0af6267`.
- [x] **T-r3-9 (R9)** `red-green-log.md` complete; handoff bundle (no push until GO).

---

## Legacy r2 task list (reference — completed on r2 base; do not reopen)

See git history on `cursor/k-race-r2-base` for T001–T027.
