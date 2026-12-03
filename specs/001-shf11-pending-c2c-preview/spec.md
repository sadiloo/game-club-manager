# Feature Specification: SHF-11 — Shift-close preview pending card-to-card

**Feature Branch**: `001-shf11-pending-c2c-preview` (Spec Kit directory only; implementation pushes to `cursor/shf11-close-preview-staging`)

**Created**: 2026-12-03

**Status**: Draft v1.0.3 (gate 3 — clarifications resolved; awaiting implement token)

**Input**: Owner ruling PO-Q10 (2026-12-01); QA catalog row SHF-11; brief `shf11-brief.md` sha256 `5300f67001daeedf259669df98ff647a8692c5ecf700a42365d6121a0bc58adc`.

## Traceability

| Source | Location | Role |
|--------|----------|------|
| QA scenario | `/workspace/qa/catalog/SCENARIOS.md` row **SHF-11** (line 317); oracle copy in agent input `oracle-SHF-11-row.txt` | Primary acceptance oracle |
| Owner ruling | PO-Q10 (PLAN.md.v6): pending C2C shown as «در انتظار تأیید», not in close total | Product decision |
| Scope note | `/workspace/specs/step-shift-reports-scope.md` sha256 `68f8e93503f438a24aa54ca3f6be007e793bab19154da626841e2aa5a249b9e4` (pending listed separately, no grand total mixing categories) | Context only |
| UI design | `10-shift-close.js` **r12**, sha256 `f7a2acf0829217cfbc2a9ba9217077351167b8fbbf892adf640667628b8c85e9`, 941 lines (D5) | Layout and caption text |
| Product specs in repo | No shift-close section in `docs/specs/` | **Docs not updated** (see below) |

**Docs not updated**: no shift-close spec exists in `docs/specs`; a separate docs PR will record PO-Q10 (D9).

**Label (user-facing)**: «در انتظار تأیید» — Unicode code points U+062F U+0631 U+0020 U+0627 U+0646 U+062A U+0638 U+0627 U+0631 U+0020 U+062A U+0623 U+06CC U+06CC U+062F (hamza alef + Persian yeh).

## User Scenarios & Testing

### User Story 1 — Fixture E: pending C2C not in card total (Priority: P1)

A manager opens shift-close preview when one console bill (110,000 تومان) is paid as cash 50,000 + card-to-card 40,000 (confirmed) + card-to-card 20,000 (pending) to card-1.

**Why this priority**: This is the QA FAIL (SHF-11): today card-1 total incorrectly shows 60,000.

**Independent Test**: `GET /api/operator/shift/close/preview` with shifts on, fixture E.

**Acceptance Scenarios**:

1. **Given** fixture E, **When** preview loads, **Then** `destinationCards` has one row: card-1 `totalToman` **40,000** (not 60,000); `expected.cardToCardPending` **20,000**; `pendingCardToCard` has one row 20,000 to card-1; `expected.cashExpected` **50,000**; `expected.cardToCardConfirmedExpected` **40,000**.
2. **Given** fixture E, **When** the panel renders `refreshClosePreviewSummary`, **Then** the «مورد انتظار» caption equals the **r12 `previewLine` golden string** (Clarifications Q1/Q6): **`مورد انتظار: نقد 50,000 | کارت‌خوان 0 | کارت‌به‌کارت تأییدشده 40,000 | مقصد: card-1: 40,000`**; the pending caption is exactly **«در انتظار تأیید: 20,000»**; no «معلق» / «C2C معلق»; no **60,000** on «مورد انتظار».

---

### User Story 2 — Status and mixed cards (Priority: P1)

**Acceptance Scenarios**:

1. **Given** a bill with only confirmed C2C 80,000 to card-1, **When** preview loads, **Then** `destinationCards[card-1].totalToman` == 80,000; pending lists empty.
2. **Given** a rejected C2C line, **When** preview loads, **Then** it appears in neither `destinationCards` nor `pendingCardToCard`; `cardToCardPending` == 0.
3. **Given** mixed confirmed/pending/rejected on two cards (per brief test 4), **When** preview loads, **Then** only card-1 appears at 40,000; two pending rows sum 50,000 pending exposure; card-2 absent from `destinationCards`.
4. **Given** a Settled C2C line, **When** preview loads, **Then** it counts like Confirmed in `destinationCards` (80,000).

---

### User Story 3 — Confirm pending moves amount (Priority: P2)

**Given** fixture E, **When** the operator confirms the 20,000 pending line, **Then** `destinationCards[card-1].totalToman` == 60,000; `pendingCardToCard` empty; `cardToCardPending` == 0; `cardToCardConfirmedExpected` == 60,000.

---

### User Story 4 — Working-day (shifts off) and close with pending (Priority: P2)

1. **Given** fixture E with shifts off, **When** preview loads, **Then** same card/pending asserts as fixture E (cash expected 50,000).
2. **Given** fixture E, **When** close succeeds with actual cash 50,000, **Then** the 20,000 line stays **Pending** (SHF-06 regression).

---

### User Story 5 — Confirmed wallet C2C in card totals (Priority: P1, D7-a)

**Given** a **confirmed** C2C wallet top-up of 100,000 to card-1 (no unapproved wallet top-ups exist — صادق 2026-12-03 04:38 Tehran), **When** preview loads, **Then** `destinationCards[card-1].totalToman` == 100,000. Do not assert or simulate pending wallet top-ups; `pendingWalletTopUps` API shape and server list logic are **out of scope** for this feature.

---

### User Story 6 — Void invoice excluded (Priority: P1, D7-b)

**Given** fixture E, **When** a manager voids the invoice with a reason, **Then** `destinationCards` empty; `pendingCardToCard` empty. History, audit, and invoice-detail UI are **unchanged** (item 10 closed: amount and reason already in «تاریخچه»/CSV).

---

### User Story 7 — Shifts-off stamped invoice (Priority: P1, D7-c)

**Given** shifts off, a confirmed C2C invoice closed and stamped with `CloseRecordId`, **When** `IssuedAtUtc` is moved after period start but stamp remains, **Then** preview `destinationCards` empty (must filter `CloseRecordId == null`).

---

### Edge Cases

- Card with **only** pending or rejected C2C lines: **omit** from `destinationCards`; amounts appear only on «در انتظار تأیید» (D4).
- **Zero** pending invoice C2C: pending caption text exactly **«در انتظار تأیید: 0»** (r12; jsdom **J3**).
- XSS: preview sets text via `textContent` only; malicious card ids render as literal text (jsdom J4).
- After close handler clears summary: no stale preview/pending/received captions (J5); `refreshClosePreviewSummary()` clears children when `closePreviewMeta` is null.
- **No unit-note caption** in production UI (r12 `UNIT_NOTE` is designer annotation only; r3 F2).

## Requirements

### Functional Requirements

- **FR-R1** (`R1`): `destinationCards[].totalToman` MUST sum only card-to-card with `ConfirmationStatus` **Confirmed** or **Settled** (invoice lines and confirmed C2C wallet top-ups). Pending and Rejected excluded (D2, D7-a).
- **FR-R2** (`R2`): All preview JSON fields except `destinationCards[].totalToman` values and `pendingCardToCard` membership (void rows dropped only) MUST match base shape and semantics; `pendingWalletTopUps` unchanged on base (D3).
- **FR-R3** (`R3`): Panel MUST render **invoice C2C pending only** on the dedicated muted caption under «مورد انتظار». Caption text is **exactly** «در انتظار تأیید: » + `latNum(expected.cardToCardPending)` with **no** per-item suffix, **no** `|`, **no** wallet copy (صادق 04:38). Zero case: exactly **«در انتظار تأیید: 0»** (D5, r12; jsdom **J3**). Below that, a **separate muted caption** MUST show base «دریافتی» / «هدیه داده‌شده» / «تعدیل اصلاح شارژ (موقت)» facts (r3 F1; same labels as base `8c188639`, `latNum`, `textContent` only).
- **FR-R4** (`R4`): Pending amounts MUST NOT enter any card or expected total; user-facing close-preview MUST NOT show «معلق» or «C2C معلق» or wallet-pending itemization; money uses Latin digits, comma thousands, no unit (D5).
- **FR-R5** (`R5`): DOM updates via `textContent` only; close handler must not leave stale caption elements.
- **FR-R6** (`R6`): **Confirmed** C2C wallet top-ups in `destinationCards` totals (D7-a). Unapproved / pending wallet top-ups are **not a product scenario** (صادق 04:38); do not add UI or tests for them.
- **FR-R7** (`R7`): Void invoices excluded from `destinationCards` and `pendingCardToCard`; no data deletion or history changes (D7-b).
- **FR-R8** (`R8`): In shifts-off mode, `DestinationBreakdownAsync` MUST filter `CloseRecordId == null` like pending list and expected totals (D7-c).

### Non-Goals (out of scope)

No changes to `BuildExpectedAsync`, `BuildReceivedAsync`, `CloseAsync`, `ShiftIncomeMath`, Billing, migrations, kiosk, `index.html`, daily/monthly reports, history/report/audit/invoice-detail paths, `OperatorShiftControllers.cs`, or PR51-unrelated files. No new API fields or endpoints (D3).

### Implementation scope (for plan/tasks; gated by approval token)

| Layer | Symbol | Change |
|-------|--------|--------|
| Server | `OperatorShiftCloseService.DestinationBreakdownAsync` | Status, void, wallet, `CloseRecordId` filters |
| Server | `OperatorShiftCloseService.ListPendingC2cForPeriodAsync` | Void-invoice exclusion |
| Client | `app.js` `refreshClosePreviewSummary` | r12 three-caption layout |
| Tests | `ShiftClosePreviewPendingC2cTests.cs` (11) | API oracles |
| Tests | `Shf11ClosePreviewJsTests.cs` + `shf11-close-preview-selftest.mjs` | jsdom J1–J5, J7 (no wallet-pending case) |

**Money / ledger STOP (D1)**: If implementation would require Billing, ledger writes, or changing `expected.*`/`received.*` builders, stop and ask. Preview number changes from D7-a/b/c are allowed without touching those builders.

### Key Entities

- **Close preview JSON**: `destinationCards[]`, `pendingCardToCard[]`, `pendingWalletTopUps[]`, `expected.*` (read-only semantics except D3/D7-b membership).
- **Payment line**: `ConfirmationStatus` Settled (0), Pending (1), Confirmed (2), Rejected (3).
- **Invoice**: `Status` confirmed vs void; `CloseRecordId` for shifts-off stamping.

## Success Criteria

| ID | Criterion | Verification |
|----|-----------|--------------|
| AC-1 | Fixture E card total 40,000, pending 20,000 separate | `shf11_fixture_e_pending_c2c_not_in_destination_card_total` |
| AC-2 | Confirmed and Settled C2C counted | `shf11_confirmed_c2c_*`, `shf11_settled_c2c_*` |
| AC-3 | Rejected excluded | `shf11_rejected_c2c_*` |
| AC-4 | Mixed two-card scenario | `shf11_mixed_confirmed_pending_rejected_two_cards` |
| AC-5 | Confirm moves 20k into total | `shf11_confirming_pending_moves_amount_into_total` |
| AC-6 | Shifts off same as E | `shf11_working_day_mode_preview_excludes_pending` |
| AC-7 | Close with pending succeeds | `shf11_close_with_pending_c2c_succeeds_and_line_stays_pending` |
| AC-8 | UI r12 text and order; **J2** exact golden «مورد انتظار» (fixture E) + deny-list; **J1** `=== 'در انتظار تأیید: 20,000'`; **J3** `=== 'در انتظار تأیید: 0'` | `shf11_close_preview_jsdom_selftest` |
| AC-9 | Diff only allowed paths | `git diff` at handoff |
| AC-10 | **Confirmed** C2C wallet top-up in `destinationCards` (D7-a only) | `shf11_confirmed_c2c_wallet_topup_is_included_in_destination_card_total` |
| AC-11 | Void clears cards and pending list | `shf11_void_invoice_c2c_*` |
| AC-12 | Stamped invoice omitted shifts-off | `shf11_shifts_off_destination_cards_exclude_stamped_close_record` |
| AC-13 | Trial merge with PR51 tip `17a6aa0d` (**informational only** — record conflict list; not a merge gate; do not resolve PR51 conflicts) | `git merge-tree` vs baseline 7 files |
| AC-M | Mutants **M1–M12** each kill named tests (M12 = wrong pending caption formatter, killed by J1/J3) | Recorded in handoff |

**Suite delta**: **N = 12** (original) + **5** (r3) = **17** topic tests; GameClub.Server.Tests **base 692 + 17 = 709**, Release == Debug. Named tests:

1. `shf11_fixture_e_pending_c2c_not_in_destination_card_total`
2. `shf11_confirmed_c2c_is_included_in_destination_card_total`
3. `shf11_rejected_c2c_is_excluded_from_total_and_pending`
4. `shf11_mixed_confirmed_pending_rejected_two_cards`
5. `shf11_settled_c2c_line_is_included_in_destination_card_total`
6. `shf11_confirming_pending_moves_amount_into_total`
7. `shf11_working_day_mode_preview_excludes_pending`
8. `shf11_close_with_pending_c2c_succeeds_and_line_stays_pending`
9. `shf11_confirmed_c2c_wallet_topup_is_included_in_destination_card_total`
10. `shf11_void_invoice_c2c_is_excluded_from_cards_and_pending`
11. `shf11_shifts_off_destination_cards_exclude_stamped_close_record`
12. `shf11_close_preview_jsdom_selftest` (jsdom **J1**, **J3**, J2, J-multi, J13, J4, J5, J7)
13. `shf11_destination_cards_omit_card_with_only_pending_c2c` (F4)
14. `shf11_destination_cards_sorted_by_card_id_ordinal` (F7)
15. `shf11_x2c_wallet_c2c_from_prior_shift_not_in_destination_cards`
16. `shf11_x5_invoice_c2c_from_prior_shift_not_in_destination_cards`
17. `shf11_x3_post_close_wallet_ledger_c2c_excluded_from_destination_cards`

## Assumptions

1. Base commit `8c188639a340530af7aeb06aa47bce0a35dc2eed` matches remote `main` and reproduces the SHF-11 defect in `DestinationBreakdownAsync` (no status filter).
2. PR51 file-level overlap on `OperatorShiftCloseService.cs` and `app.js` is acceptable; edits stay inside the three named functions (A5, item 17).
3. `BuildExpectedAsync` on base already returns oracle values for void and wallet tests; if not, implementation stops rather than changing builders (D7-b test 10 note).
4. Existing jsdom dependency in `tests/GameClub.Server.Tests/Scripts/package.json` is sufficient; package files are not edited (D8).
5. Constitution on main remains unfilled; plan will record “no ratified constitution; AGENTS.md + KERNEL-SK” (D10).

## Clarifications

*(بن ruling 2026-12-03 04:55 Asia/Tehran — resolves `clarify-questions.md` Q1–Q7)*

### Q1 — «مورد انتظار» copy

**بن ruling 2026-12-03 04:55 Tehran.** **A:** «مورد انتظار» uses the r12 **`previewLine`** format exactly; design source **`10-shift-close.r12.js`** (input bundle sha256 `f7a2acf0…c85e9`) is the source of truth for caption copy. Fixture E golden «مورد انتظار» (jsdom **J2**): `مورد انتظار: نقد 50,000 | کارت‌خوان 0 | کارت‌به‌کارت تأییدشده 40,000 | مقصد: card-1: 40,000` (r12 :649–652 with `faMoney` / `latNum` amounts and confirmed-only card total).

### Q2 — `pendingWalletTopUps` in API vs UI

**بن ruling 2026-12-03 04:55 Tehran.** **A:** The UI **ignores** `pendingWalletTopUps` entirely. **صادق t1176u (04:38):** «شارژ کیف بدون تایید نداریم پس در انتظار هم نداریم» — pending wallet rows cannot exist.

### Q3 — Confirmed wallet top-up test data (AC-10)

**بن ruling 2026-12-03 04:55 Tehran.** **C:** Test #9 may **create+confirm** or **seed** a confirmed row; **no `Pending` wallet row** may exist in the DB for that test.

### Q4 — `expected.cardToCardPending` vs `pendingCardToCard`

**بن ruling 2026-12-03 04:55 Tehran.** **C:** `expected.cardToCardPending` and the sum of `pendingCardToCard` amounts **must match**. If they do **not** on base when measured at preflight, **STOP** and report (do not implement).

### Q5 — Brief vs spec authority

**بن ruling 2026-12-03 04:55 Tehran.** **A:** **spec/plan/tasks v1.0.3** supersede `shf11-brief.md` Part B (closes analysis **C1**). The implement token will name **1.0.3**.

### Q6 — jsdom J2

**بن ruling 2026-12-03 04:55 Tehran.** **B:** **J2** = exact golden «مورد انتظار» string (fixture E above) **plus** negative asserts: must not contain «معلق», «C2C معلق», `60,000`, or `60000`.

### Q7 — Wallet-pending server list

**بن ruling 2026-12-03 04:55 Tehran.** **A:** Wallet-pending server list and queries **fully untouched**. **صادق t1176u (04:38).**

### Q8 — `totalToman > 0` on destination cards (r3 F4)

**بن ruling 2026-12-03 07:12 Tehran.** **A:** Cards with **only** pending/rejected invoice C2C MUST be **omitted** from `destinationCards` (`Where(totalToman > 0)` after confirmed/settled sums). صادق ruling — pending exposure belongs on «در انتظار تأیید» only.

### Q9 — Multiple destination cards separator (r3 F3)

**بن ruling 2026-12-03 07:12 Tehran.** **A:** Multi-card «مقصد» segment uses base **`؛ `** (U+061B + space) between cards, not `|`.

## Changelog

| Version | Date | Note |
|---------|------|------|
| 1.0.1 | 2026-12-03 | AC-M **M1–M13** (+M13 formatter mutant); AC-13 informational only (بن 04:17 / 04:28 Asia/Tehran). |
| 1.0.2 | 2026-12-03 | No pending wallet top-ups in scope; pending caption = invoice C2C only (صادق 04:38 Asia/Tehran); mutants **M1–M12** (drop prior M10 pending-wallet). |
| 1.0.3 | 2026-12-03 | Clarifications Q1–Q7 resolved (بن 04:55); J2 golden «مورد انتظار»; Q4 preflight STOP; authority spec **1.0.3**. |
| 1.0.4-r3 | 2026-12-03 | بن 07:12 fix round: restore received caption (F1); drop unit note (F2); `؛ ` dest separator (F3); Q8/Q9 clarifications. |

## Open Questions

None. Clarifications Q1–Q7 closed (بن 04:55).