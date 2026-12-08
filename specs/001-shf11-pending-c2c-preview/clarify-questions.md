# /speckit.clarify — SHF-11 (unanswered)

Generated from `spec.md` v1.0.2 (sha256 `24f2aea9e10c114dcbe30b2970b45fb811578d4b99ae89a0338906ff96a94964`).  
**Owner / coordinator answer only** — agent did not resolve these.

---

## Q1 — «مورد انتظار» copy vs `destinationCards`

**Spec reference**: User Story 1, acceptance scenario 2 (spec.md ~line 38); FR-R4 (~line 98).

**Question**: How should confirmed card-1 **40,000** appear on the «مورد انتظار» caption?

- **A)** r12 `previewLine` shape: pipe-separated totals including «کارت‌به‌کارت تأییدشده 40,000» and «مقصد: card-1: 40,000» (or equivalent Latin amounts).
- **B)** Aggregates only, no per-card ids on «مورد انتظار» (card breakdown only in JSON/tests).
- **C)** Match current base `app.js` destination snippet formatting except pending/old labels removed.

---

## Q2 — `pendingWalletTopUps` in API vs UI (صادق 04:38)

**Spec reference**: FR-R2 (~line 96); FR-R3 (~line 97); FR-R6 (~line 100); User Story 5 (~line 68).

**Question**: If preview JSON still contains a non-empty `pendingWalletTopUps` array on base, what may `refreshClosePreviewSummary` do?

- **A)** Ignore it entirely in UI (no user-facing wallet strings anywhere in close preview).
- **B)** Leave legacy rendering in «مورد انتظار» only (not on «در انتظار تأیید» caption) — unchanged from base.
- **C)** Treat as data defect / out of scope; tests must not seed pending wallet rows.

---

## Q3 — Confirmed wallet top-up test data path (AC-10)

**Spec reference**: User Story 5 (~lines 66–68); AC-10 (~line 139).

**Question**: How should test #9 obtain a **confirmed** C2C wallet top-up without implying unapproved wallet flows?

- **A)** POST create + confirm in one test flow (only confirmed state in DB at assert time).
- **B)** DbContext / factory seed of an already-confirmed ledger row only.
- **C)** Either A or B; forbid any `Pending` wallet state in the test DB snapshot.

---

## Q4 — Zero caption when `expected.cardToCardPending` is 0 but `pendingCardToCard` is non-empty

**Spec reference**: FR-R3 (~line 97); Edge case (~line 87); AC-8 J3 (~line 137).

**Question**: Can `pendingCardToCard` and `expected.cardToCardPending` disagree on base for void-filter work (D7-b)?

- **A)** J3 uses **only** `expected.cardToCardPending` for the caption amount (list may differ until server fix).
- **B)** Caption must use sum of `pendingCardToCard` rows (would break exact J3 when list non-empty and expected 0).
- **C)** After void filter, they must always match; if not on base → STOP before implement.

---

## Q5 — Brief `shf11-brief.md` vs spec v1.0.2

**Spec reference**: none (process / traceability).

**Question**: Which source binds at implement time for wallet/D6/J6 text still in the launch brief?

- **A)** Spec/plan/tasks v1.0.2 only; brief wallet clauses ignored.
- **B)** Coordinator reissues brief sha256 before token.
- **C)** Token text must name spec changelog **1.0.2** as overriding brief D6.

---

## Q6 — jsdom J2 expectations (AC-8 partial)

**Spec reference**: AC-8 (~line 137); suite-delta (~line 158).

**Question**: What are the **exact** pass/fail rules for J2 («مورد انتظار» must not show 60,000 / «معلق»)?

- **A)** Documented substring deny-list only (as brief J2).
- **B)** Exact full-string equality for «مورد انتظار» caption (derive from r12).
- **C)** J2 stays negative asserts only; no exact «مورد انتظار» golden string in this feature.

---

## Q7 — `ListPendingWalletForPeriodAsync` / server list for wallet pending

**Spec reference**: Implementation scope table (~line 112); User Story 5 (~line 68).

**Question**: Is **any** change to wallet-pending **server list** endpoints or queries forbidden even if list returns rows?

- **A)** Yes — completely untouched; UI omission is enough.
- **B)** May filter list in preview JSON assembly only if required for AC (would touch code outside named functions → STOP).
- **C)** Confirm with owner whether pending wallet rows can exist in production DB at all.