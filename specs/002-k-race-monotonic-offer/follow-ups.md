# Follow-ups — k-race-monotonic-offer (r9)

From r8 review `REPORT.md` (sha256 `27d0a6315d3bf5aef2c106ea2f1bffa1e0c2f6cda2e3e1082b3954fcc9694fc5`). No code in this round for N1–N4/N6. N5 rejected by بن.

## N1 — TEST, minor

Surviving mutants A7, A8 and A10 (review):

- **A7:** `IsIssuedAtUtcValid` treating `Unspecified` as invalid survives (`InternetOfferMonotonicGate.cs` IssuedAt validity). Not pinned whether a server JSON timestamp without `Z` is valid; add a test with `DateTimeKind.Unspecified` and `Local`.
- **A8:** the watermark can be lowered (`RecordGuardDecided` path). Masked by dequeue guard; pin with a gate unit test.
- **A10:** purge keeps an equal version. Masked by dequeue guard; pin with a gate unit test.

## N2 — PRODUCT, nit

`_finalGuardReports` and `_epochArrivalSequence` grow without bound for the runtime's lifetime, and `HighestFinalGuardVersion` / unlocked scan is O(n) on every heartbeat re-offer. Keep only the highest final per epoch.

## N3 — nit

`TryOffer` returns `Accept` for a foreign `StationId`, which is a misleading name. Pre-existing behaviour (the Guard rejects it). Consider a `PassThroughForeignStation` decision.

## N4 — TEST, minor

Kiosk.Core.Tests net48 target excludes 38 files (`tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj`), including `KioskRuntimeInternetVerdictTests.cs`, and `NoWarn NU1903` hides a vulnerable-package warning for SignalR.Client on net48. Document why, or trim it.

## N5 — process — REJECTED

Rebase onto main was **rejected** by بن (2026-12-08). Integration with main is by **merge only**, done later by the coordinator at PR time. Agents never rebase and do not merge main into the branch.

## N6 — docs

`k-race-repro.yml` would land on main pointing at dead branch names. Retarget it to `workflow_dispatch` only, or remove it, **before** merging to main. (r9 only added `cursor/k-race-ab` to the push trigger plus the `krace-r7-flake` job; full retarget is deferred.)

## r10 follow-ups

- N-r10-1: Windows `krace-r7-flake` 100-run outcome is the coordinator's after GO push (PENDING CI).
- N-r10-2: `pwsh` was missing on the Linux agent VM; PowerShell parse check not run locally (actionlint OK).
