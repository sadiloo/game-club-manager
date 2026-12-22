# /speckit.clarify — 050-card-to-card-destination-validation (**RESOLVED**)

**Feature dir**: `specs/050-card-to-card-destination-validation`  
**Spec**: `spec.md` § Clarifications — **answers locked** (Q1=B, Q2=A, Q3=A = بن, 2026-12-22 14:19 Asia/Tehran).  
**Round**: clarify complete. This file remains the question roster; do **not** edit options to “pick” winners here. Answers are recorded verbatim in `spec.md`.

**0 open clarify questions.** Proceed through `plan` → `tasks` → `analyze`. **STOP before implement.**

---

## BUSINESS

### Q2. Wallet CardToCard top-up surface — in or out of Issue #6?

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Answer (بن, 2026-12-22 14:19 Asia/Tehran): Q2 = A**

Scope strictly to `payment_lines` (bill confirm + buffet-only confirm, i.e. the exact PR #5 D1 scope). Keep one topic per PR; do **not** touch `OperatorMemberServices.cs` / wallet top-ups in this PR.

**Options** (historical)

- **A)** **Payment_lines only** — session bill confirm + buffet-only confirm. Wallet CardToCard top-up **out of scope**. ← **LOCKED**
- **B)** Payment_lines + wallet CardToCard top-up.
- **C)** Exact allow-list named by بن/صادق.

---

## TECHNICAL

### Q1. Exact error `code` strings for the two locked Persian messages

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 14:19 Asia/Tehran): Q1 = B**

- Missing/blank: `destination_card_required` (HTTP 400, Persian: `کارت مقصد را انتخاب کنید.`)
- Unknown/inactive: `destination_card_invalid` (HTTP 400, Persian: `کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.`)

**Options** (historical)

- **A)** `destination_card_required` + `invalid_destination_card`
- **B)** `destination_card_required` + `destination_card_invalid` ← **LOCKED**
- **C)** بن names exact codes

---

### Q3. Whitespace / trim rules for `destinationCardId`

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 14:19 Asia/Tehran): Q3 = A**

`null` / empty / whitespace-only `destinationCardId` → 400 `destination_card_required`; otherwise `.Trim()` and look up an active (`IsActive == true`) row in `destination_cards`, returning 400 `destination_card_invalid` if missing or inactive, and storing the trimmed id. Non-`CardToCard` payment lines stay unchanged.

**Options** (historical)

- **A)** whitespace-only → required; Trim then lookup; store trimmed ← **LOCKED**
- **B)** whitespace-only → required; no trim (padded → invalid)
- **C)** بن specifies exact normalize rules

---

## PERSIAN UI COPY

None open — both operator-visible sentences locked by `@Ui/Ux` (recorded in `spec.md` § Clarifications).
