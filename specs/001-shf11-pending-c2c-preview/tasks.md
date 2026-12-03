# Tasks: SHF-11 — Shift-close preview pending card-to-card

**Input**: `spec.md` **v1.0.3** (clarifications بن 04:55); `plan.md` (gate 2 + formatter binding)

**Prerequisites**: Baseline on parent `8c188639` measured — Server.Tests **692** Release & Debug; PackageRemoval **59**; Billing **222**; Kiosk.Core **228**.

**r3 reconciliation (v1.0.4-r3)**: Topic tests **N = 17** = original **12** + r3 **5** (`shf11_destination_cards_omit_card_with_only_pending_c2c`, `shf11_destination_cards_sorted_by_card_id_ordinal`, `shf11_x2c_*`, `shf11_x5_*`, `shf11_x3_post_close_*`). Full Server.Tests: **709 = 692 + 17**, Release == Debug. Jsdom script exercises J1–J7, J-multi, J13, J-F7-ordinal, J4, J5 (wrapped by `shf11_close_preview_jsdom_selftest`).

**Organization**: TDD (RULE 2a): **RED** tasks must fail on base `8c188639` before their GREEN task (log the red run in `red-green-log.md`). **CHARACTERIZATION** tasks must **pass** on base (honest log). DDD: server logic only in `OperatorShiftCloseService.cs`. UI **ignores** `pendingWalletTopUps` (Q2 A); wallet-pending server list untouched (Q7 A).

## Test posture on base `8c188639`

| Kind | Tasks | Expectation on base before fix |
|------|-------|--------------------------------|
| **RED** | T003, T004, T010, T011, T015, T016, **T020** | **FAIL** (if any passes → **STOP**; do not weaken asserts) |
| **RED†** | **T014** | **Measure when authored** → classify **RED** or **CHARACTERIZATION**; record in `red-green-log.md` |
| **CHARACTERIZATION** | T005, T008, T009, T012 | **PASS** (log pass + filter output) |

**Jsdom ID map (v1.0.3):** **T020** = RED (`shf11-close-preview-selftest.mjs`); **T021** = GREEN (C# wrapper `shf11_close_preview_jsdom_selftest`); **T022** = GREEN (`refreshClosePreviewSummary`); **T023** = GREEN (jsdom pass).

---

## Phase 1: Setup

- [ ] **T001** Confirm VM: `dotnet` 10.0.403, PostgreSQL **localhost:55432**, `pwsh` 7+, `GAMECLUB_TEST_DATABASE` includes `Database=gameclub_test_<unique>`.

- [ ] **T001b** **Q4 preflight on base**: `GET` close preview fixture E — `expected.cardToCardPending` **must equal** sum of `pendingCardToCard[].amountToman`. **Mismatch → STOP** (Clarifications Q4 C).

- [ ] **T002** Create test scaffolding with real failing asserts (no `Skip`): `tests/GameClub.Server.Tests/ShiftClosePreviewPendingC2cTests.cs` (`[Collection("server")]`), `tests/GameClub.Server.Tests/Shf11ClosePreviewJsTests.cs`, `tests/GameClub.Server.Tests/Scripts/shf11-close-preview-selftest.mjs` (skeleton). No `src/` edits yet.

---

## Phase 2: User Story 1 — Fixture E (P1)

### Tests

- [ ] **T003** [US1] **RED**: `shf11_fixture_e_pending_c2c_not_in_destination_card_total` — **expect FAIL** on base.

- [ ] **T004** [US1] **RED**: `shf11_working_day_mode_preview_excludes_pending` — **expect FAIL** on base.

- [ ] **T005** [US1] **CHARACTERIZATION**: `shf11_close_with_pending_c2c_succeeds_and_line_stays_pending` — **expect PASS** on base; log in `red-green-log.md`.

### Implementation (GREEN)

- [ ] **T006** [US1] **GREEN**: `OperatorShiftCloseService.DestinationBreakdownAsync` — filter C2C lines to **Confirmed | Settled** only; omit empty cards (D2, D4). *Do not* touch `BuildExpectedAsync`. Run T003–T004 **PASS**; T005 still **PASS**.

- [ ] **T007** [US1] **GREEN**: `OperatorShiftCloseService.ListPendingC2cForPeriodAsync` — void-invoice exclusion if needed for T003. Re-run T003–T005.

---

## Phase 3: User Story 2 — Status matrix (P1)

### Tests

- [ ] **T008** [P] [US2] **CHARACTERIZATION**: `shf11_confirmed_c2c_is_included_in_destination_card_total` — **expect PASS** on base; log.

- [ ] **T009** [P] [US2] **CHARACTERIZATION**: `shf11_settled_c2c_line_is_included_in_destination_card_total` (DbContext sets Settled) — **expect PASS** on base; log.

- [ ] **T010** [P] [US2] **RED**: `shf11_rejected_c2c_is_excluded_from_total_and_pending` — **expect FAIL** on base.

- [ ] **T011** [P] [US2] **RED**: `shf11_mixed_confirmed_pending_rejected_two_cards` — **expect FAIL** on base.

- [ ] **T012** [US2] **CHARACTERIZATION**: `shf11_confirming_pending_moves_amount_into_total` — **expect PASS** on base; log.

### Implementation (GREEN)

- [ ] **T013** [US2] **GREEN**: Adjust `DestinationBreakdownAsync` for any RED still failing (Settled, rejected, two-card mix). All **RED** tests **PASS**; CHARACTERIZATION tests stay green.

---

## Phase 4: D7-a/b/c (P1)

### Tests

- [ ] **T014** [US5] **RED†**: `shf11_confirmed_c2c_wallet_topup_is_included_in_destination_card_total` — **only confirmed** 100,000 to card-1 in `destinationCards`; **no** `Pending` wallet row in DB (Q3 C: create+confirm **or** seed confirmed). **Measure on base when first authored**; label RED or CHARACTERIZATION in `red-green-log.md`.

- [ ] **T015** [US6] **RED**: `shf11_void_invoice_c2c_is_excluded_from_cards_and_pending` — **expect FAIL** on base. If `expected.*` would need `BuildExpectedAsync` changes → **STOP**.

- [ ] **T016** [US7] **RED**: `shf11_shifts_off_destination_cards_exclude_stamped_close_record` — **expect FAIL** on base.

### Implementation (GREEN)

- [ ] **T017** [US5] **GREEN**: Extend `DestinationBreakdownAsync` with **confirmed** C2C wallet top-ups union (read-only; D7-a).

- [ ] **T018** [US6] **GREEN**: Void exclusion in **both** `DestinationBreakdownAsync` and `ListPendingC2cForPeriodAsync` (D7-b).

- [ ] **T019** [US7] **GREEN**: Add `CloseRecordId == null` to `DestinationBreakdownAsync` in shifts-off mode (D7-c). Re-run T014–T016 **PASS**.

---

## Phase 5: UI — r12 captions (P1)

### Tests (RED)

- [ ] **T020** [P] [US1] **RED**: Author `tests/GameClub.Server.Tests/Scripts/shf11-close-preview-selftest.mjs` — extract `app.js` slice `closeBaseExpectedCash`…`recalcCloseExpectedCash`; exact `===` for caption strings (no `startsWith` / `includes` for J1, J2, J3):

  | Case | Assert |
  |------|--------|
  | **J2** | `=== 'مورد انتظار: نقد 50,000 | کارت‌خوان 0 | کارت‌به‌کارت تأییدشده 40,000 | مقصد: card-1: 40,000'` **and** deny «معلق», «C2C معلق», `60,000`, `60000` (Q1/Q6) |
  | **J1** | `pendingCaption.textContent === 'در انتظار تأیید: 20,000'` |
  | **J3** | `=== 'در انتظار تأیید: 0'` |
  | J4, J5, J7 | Per spec AC-8 |

  Run script (or via wrapper once wired) — **expect FAIL** on base.

### Implementation (GREEN)

- [ ] **T021** [US1] **GREEN**: Add `Shf11ClosePreviewJsTests.shf11_close_preview_jsdom_selftest` — `NodeScriptRunner.RunScriptAsync` for `shf11-close-preview-selftest.mjs`, `AssertOk(r, "ok")`.

- [ ] **T022** [US1] **GREEN**: Rewrite `src/GameClub.Server/wwwroot/operator/app.js` **`refreshClosePreviewSummary` only**: three muted captions (`textContent`), r12 order; «مورد انتظار» = r12 `previewLine` shape; pending caption = `در انتظار تأیید: ` + `latNum(expected.cardToCardPending)` only; **ignore** `pendingWalletTopUps` entirely (Q2 A); remove user-facing «معلق»/«C2C معلق».

- [ ] **T023** [US1] **GREEN**: Re-run `shf11_close_preview_jsdom_selftest` — **expect PASS**.

---

## Phase 6: Verification & handoff (no push)

- [ ] **T024** Run all **17** SHF-11 named tests — **17/17 PASS** (16 API + jsdom wrapper).

- [ ] **T025** Full `GameClub.Server.Tests` Release **and** Debug — count **709** (692+17), 0 failed; log must show `bin/Release` / `bin/Debug` output paths; `PackageRemoval*` **59/59**; `GameClub.Billing.Tests` **222**; `GameClub.Kiosk.Core.Tests` **228** unchanged.

- [ ] **T026** Apply mutants **M1–M12**, **MF1**, **MF3**, **MF7**, **MX2c**, **MX3**, **MX5** per `mutants.md`; each needs RED log + `*-green.log` under `mutant-logs/` (M12 → J1; MF1 → J13; MF3 → J-multi; MF7 → sort test; MX* → r3 boundary tests).

- [ ] **T027** `git diff` against base **8c188639** — **only** allowed paths: `specs/001-shf11-pending-c2c-preview/**` (pre-token docs only on branch policy), then after token: `OperatorShiftCloseService.cs` (`DestinationBreakdownAsync`, `ListPendingC2cForPeriodAsync` only), `wwwroot/operator/app.js` (`refreshClosePreviewSummary` only), `ShiftClosePreviewPendingC2cTests.cs`, `Shf11ClosePreviewJsTests.cs`, `Scripts/shf11-close-preview-selftest.mjs`. **No** hunks in `BuildExpectedAsync`, `BuildReceivedAsync`, `CloseAsync`, `ShiftIncomeMath`, Billing, migrations, `index.html`, wallet-pending list code.

- [ ] **T028** **AC-13 (informational only)**: `git merge-tree` pair vs `17a6aa0d`; record baseline 7 + SHF-11-added conflict names; **do not** resolve PR51. Write `red-green-log.md` + handoff patch; **WAIT** for GO push.

---

## Dependencies & Execution Order

```text
T001 → T001b → T002
  → RED/CHAR tests T003–T016, T020
  → GREEN T006–T007 → T013 → T017–T019 → T021–T023
  → T024–T028
```

**Parallel**: T008–T011 can be authored together once T006 exists.

---

## Test inventory (N = 17)

| # | Test | Posture on base |
|---|------|-----------------|
| 1 | `shf11_fixture_e_pending_c2c_not_in_destination_card_total` | RED |
| 2 | `shf11_confirmed_c2c_is_included_in_destination_card_total` | CHAR |
| 3 | `shf11_rejected_c2c_is_excluded_from_total_and_pending` | RED |
| 4 | `shf11_mixed_confirmed_pending_rejected_two_cards` | RED |
| 5 | `shf11_settled_c2c_line_is_included_in_destination_card_total` | CHAR |
| 6 | `shf11_confirming_pending_moves_amount_into_total` | CHAR |
| 7 | `shf11_working_day_mode_preview_excludes_pending` | RED |
| 8 | `shf11_close_with_pending_c2c_succeeds_and_line_stays_pending` | CHAR |
| 9 | `shf11_confirmed_c2c_wallet_topup_is_included_in_destination_card_total` | RED† (measure) |
| 10 | `shf11_void_invoice_c2c_is_excluded_from_cards_and_pending` | RED |
| 11 | `shf11_shifts_off_destination_cards_exclude_stamped_close_record` | RED |
| 12 | `shf11_close_preview_jsdom_selftest` | RED (via T020 script; exercised in T023) |
| 13 | `shf11_destination_cards_omit_card_with_only_pending_c2c` | CHAR (r3) |
| 14 | `shf11_destination_cards_sorted_by_card_id_ordinal` | RED (r3) |
| 15 | `shf11_x2c_wallet_c2c_from_prior_shift_not_in_destination_cards` | CHAR (r3) |
| 16 | `shf11_x5_invoice_c2c_from_prior_shift_not_in_destination_cards` | RED (r3) |
| 17 | `shf11_x3_post_close_wallet_ledger_c2c_excluded_from_destination_cards` | RED (r3) |

---

## `red-green-log.md` (template — create at implement token)

Each task row: `task_id`, `test_name(s)`, `kind` (RED|CHAR|GREEN), `command`, `base_result` (FAIL|PASS), `after_green` (PASS), `log_path`.

---

## Notes

- Token: `APPROVED: implement specs/001-shf11-pending-c2c-preview` (**spec v1.0.3**).
- If any listed **RED** is green on base → **STOP**. If any **CHARACTERIZATION** fails on base → **STOP**. If T001b fails → **STOP**.