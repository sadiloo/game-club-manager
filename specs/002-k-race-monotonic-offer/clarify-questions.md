# /speckit.clarify — k-race-monotonic-offer (unanswered)

Generated from `spec.md` draft 2026-12-03.  
**Owner / coordinator answer only** — agent did not resolve these.

---

## Q1 — Monotonic watermark definition (per epoch)

**Spec reference**: FR-001; Edge case “Decided vs applied”.

**Type**: TECHNICAL

**Question**: Which kiosk state defines the highest version *V* such that offers with `version <= V` are dropped?

- **A)** Highest version for which `PublishInternetReport` was called with `guardDecided: true` (includes success, `apply_failed`, and guard JSON errors).
- **B)** Highest version with `guardDecided: true` **and** empty `Error` on the report only.
- **C)** Highest version that ever reached the guard apply path (increment apply counter watermark), regardless of `guardDecided`.

**Recommended**: **A** — matches existing comments on final guard verdicts and aligns with Guard `appliedVersion` after a decided outcome.

---

## Q2 — Transport error vs monotonic watermark

**Spec reference**: FR-004; Edge case “Transport error then newer version”.

**Type**: TECHNICAL

**Question**: A report published with `guardDecided: false` (pipe/connect/io timeout): does it advance the per-epoch watermark?

- **A)** No — watermark advances only on `guardDecided: true`; transport errors remain retryable for that version until decided or superseded by a higher guard-decided version.
- **B)** Yes — any published report advances the watermark (would block legitimate same-version retries).
- **C)** No for watermark, but once any **higher** version is guard-decided, lower versions are permanently non-offerable even if they only had transport errors.

**Recommended**: **A** with **C** for stale **older** versions after a higher guard-decided version (combine A + the second clause of C).

---

## Q3 — Dropped stale offer: server visibility

**Spec reference**: AC-1 vs AC-4; User Story 1.

**Type**: TECHNICAL

**Question**: When the kiosk drops an offer at `OfferInternetCommand` because `version <= watermark`, what should the server see on subsequent heartbeats?

- **A)** Silent drop — no new `InternetApplied` report; server may keep re-listing the command until operator/server abandons it.
- **B)** Kiosk synthesizes/publishes `rejected_stale` for that `(epoch, version)` without calling the guard (new report path).
- **C)** Do not drop at offer — still enqueue so Guard returns `rejected_stale` (preserves pin 3 shape but allows extra worker generations unless worker exits cheaply).

**Recommended**: **B** if the product requires server acknowledgement for stale replays; **C** if avoiding new report semantics is mandatory and worker spawn cost is acceptable. **Prefer B** for parity with Guard contract without duplicate firewall applies.

---

## Q4 — Stale commands already in the FIFO queue

**Spec reference**: Edge case “Concurrent offers”; FR-001.

**Type**: TECHNICAL

**Question**: Version 1 is queued but not started; version 2 is offered, applied, and guard-decided. Version 1 is still in `_internetApplyQueue`. What happens?

- **A)** On watermark advance, purge queued commands with `version <= watermark` before the worker dequeues.
- **B)** Leave queue intact; dequeue runs but Offer-time drop prevents **new** v1 offers only (v1 might still apply from queue — regression risk).
- **C)** Leave in queue; at dequeue, skip without guard call and optionally publish stale (same as Q3).

**Recommended**: **A** or **C** — **A** is simpler for “no extra apply” guarantees; **C** if server must see `rejected_stale` per command.

---

## Q5 — Heartbeat restart vs process restart

**Spec reference**: Edge case “Heartbeat restart” / “Process dispose”.

**Type**: TECHNICAL

**Question**: Where must the monotonic watermark survive?

- **A)** Same `KioskRuntime` instance across `StartAsync` heartbeat restarts only (in-memory); new process starts watermark at 0 until first guard-decided report in that instance.
- **B)** Also persist across full kiosk process restart (requires new persistence — likely out of scope).
- **C)** Heartbeat restart resets watermark (would re-open stale apply window).

**Recommended**: **A** — matches current `_lastInternetReport` lifetime; rely on Guard persistence on Windows for process-level stale after restart.

---

## Q6 — New server epoch with low version numbers

**Spec reference**: Edge case “Epoch / version reset”; `InternetCommandAdmission` cross-epoch rule.

**Type**: TECHNICAL

**Question**: Server sends a new `Epoch` with `Version == 1` after the kiosk applied `Version == 50` in the old epoch. Kiosk offer gate should:

- **A)** Track watermark per `Epoch` independently; epoch change resets offer monotonic to 0 for the new epoch.
- **B)** Reject new-epoch v1 at offer time if `IssuedAtUtc` is not newer than last applied payload (mirror Admission cross-epoch stale).
- **C)** Both A and B.

**Recommended**: **C** — per-epoch queue keys already use epoch; cross-epoch stale should stay consistent with Guard admission.

---

## Q7 — `apply_failed` and monotonic

**Spec reference**: User Story 3; Q1 option A.

**Type**: TECHNICAL

**Question**: Guard-decided `apply_failed` for version 5: is version 3 offered later dropped at the kiosk?

- **A)** Yes — any guard-decided outcome for v5 raises watermark to 5; v3 offers drop without apply.
- **B)** No — only successful `On` applies raise watermark; failed versions can be retried via new offers.
- **C)** Yes for same epoch, but server will never re-offer lower versions (kiosk drop is defensive only).

**Recommended**: **A** — Guard records version before apply; admission uses `appliedVersion` after failure too.

---

## Q8 — Operator-facing impact of silent stale drops

**Spec reference**: Q3 option A; BUSINESS visibility.

**Type**: BUSINESS

**Question**: If stale internet commands are dropped at the kiosk without a report, is it acceptable that the operator dashboard may show a pending command until the server times it out?

- **A)** Acceptable — rare race; server retry will eventually stop.
- **B)** Not acceptable — kiosk must publish a terminal stale outcome for operator UX parity.
- **C)** Acceptable only if server stops listing the command within one heartbeat after v2 succeeds.

**Recommended**: **B** if operators act on `InternetApplied` errors; else **A** with server-side cleanup (**C**).
