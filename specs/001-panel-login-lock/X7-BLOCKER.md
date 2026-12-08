# X7 without production seam — STOP (r3e / follow-up r3f)

**Requirement (retired as killer):** Removing `lock (entry)` from `RegisterFailure` is the X7 mutation target; there must be **no** writable static hooks in production.

**What we tried (test-only synchronization):**
- `Barrier(N)` then parallel `RegisterFailure` (N=96…1024).
- Many waves (64×2) with strict result shape (1×`NewlyLocked`, 1×`IgnoredWhileLocked`, count=5).
- Dedicated `Thread` per contestant (not thread pool).

**Outcome:** On X7, one thread often completes the fifth failure and sets `LockedUntilUtc` before peers re-enter `RegisterFailure`; peers then correctly return `IgnoredWhileLocked` even **without** the entry mutex. The smoke test passes on the mutant (SURVIVED), including single-run checks after rebuild.

**Why a production seam worked in r3d:** `Monitor.Exit(entry)` at a rendezvous **inside** `RegisterFailure` forced multiple threads into the increment path concurrently. That is exactly what an external `Barrier` cannot guarantee without releasing or removing the entry lock inside production code.

**بن ruling (2026-12-03 16:54):** X7 mutant stays **out of the kill batch**; smoke test `register_failure_parallel_smoke_x7_not_killed` uses **exact** concurrency asserts and is **not counted as a kill** (weak kill only — mutant may SURVIVE). Do not weaken asserts.
