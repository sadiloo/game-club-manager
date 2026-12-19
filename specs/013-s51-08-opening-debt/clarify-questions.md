# /speckit.clarify — 013-s51-08-opening-debt (unanswered)

**Feature dir**: `specs/013-s51-08-opening-debt`  
**Spec**: `spec.md` (draft until answers land in § Clarifications)  
**Round**: clarify — **do not answer here**. Only صادق answers **BUSINESS**; بن answers **TECHNICAL**. Record verbatim answers (msg id + time) into `spec.md` § Clarifications in a later turn.

LOCK-1 criteria C1–C10 and E1–E15 are frozen. These questions only choose details that C1–C10 leave open. Nothing here adds or weakens a criterion. Agent must not pick an option.

**Settled (do not re-ask)** — see `spec.md` § Settled clarifications:

- **Q2 / Q3** (2026-11-16): top-up gift-vs-debt rule as on `main`; manager standalone gift exempt; C2C confirm and top-up correction exempt.
- **Q4 / Q5 / Q6**: accept `debtToman > 0` and `realToman < 0` as opening debt; `debtToman < 0` → `400 invalid_opening`; `LifetimeHours < 0` → `400 invalid_opening`.

Sources: LOCK-1 clarify candidates + ambiguities found on `main` `4a944dfc` during P1 orientation.

---

## 1. Opening debt + opening gift in the same initial call

**Tag**: BUSINESS (صادق)

**Context**: C5 leaves this to clarify. On `main` `4a944dfc`, `POST .../opening-balance` allows `{ debtToman: 10_000, giftToman: 5_000 }` together: stores `RealToman = -10_000`, `GiftToman = +5_000`; gift never pays debt. Asserted by:

- `WalletLoyaltyFixRound1Tests.round1_a6_opening_debt_appears_in_ledger`
- `WalletLoyaltyFixRound2Tests.round2_a6_fresh_debt_and_gift_opening_matches_ledger`
- `WalletLoyaltyFixRound3Tests.round3_a6_debt_opening_gift_and_prior_cash_conserve_spendable`

The 2026-11-16 «no gift to a customer in debt» ruling applies to **top-up** (and names standalone gift / C2C confirm / correction exemptions). It does **not** by itself say whether legacy opening may still seed debt and gift in one call. If reject is chosen, C5/C10 say use `400 invalid_opening` and update only those explicitly ruling-changed tests (with citation).

**Options**

- **A)** **Keep allowing** legacy debt + gift in the same opening-balance call (`RealToman = -debt`, `GiftToman = +gift`; gift never reduces debt). Round1/2/3 a6 tests stay as-is.
- **B)** **Reject** when opening debt is present (`debtToman > 0` or `realToman < 0`) **and** `giftToman > 0` → `400 invalid_opening`; DB unchanged (`HasOpeningBalance` false, 0 ledger rows). Update only the Round1/2/3 a6 tests that assert debt+gift opening, with citation to this answer.
- **C)** صادق supplies a different exact rule (e.g. allow gift only when `debtToman = 0` and `realToman >= 0`, or allow gift with negative `realToman` spelling but not with `debtToman` field) — agent must not invent beyond what صادق writes.

**Trade-off**: A preserves main + existing loyalty-fix tests and treats opening as a one-time seed distinct from top-up gift policy; B aligns opening with the spirit of «no gift while in debt» at the cost of changing three Round a6 tests; C only if neither A nor B matches product intent.

---

## 2. Pure domain helper placement for opening money resolution (C9)

**Tag**: TECHNICAL (بن)

**Context**: C9 requires opening-balance validation and signed-debt resolution in pure domain/helper functions testable without HTTP/DB; controller stays delegation-only. On main today, all opening logic lives inline in `OperatorMemberWalletService.RecordOpeningBalanceAsync` (`OperatorMemberServices.cs:512–638`). Sibling pure helpers already exist as `MemberWalletMapper.ApplyRealTopUp` and `WalletGiftCapMath.ValidateGiftNotBlockedByDebt`. Allow-list permits `MemberWalletMapper.cs` and/or keeping logic beside the service if extracted to static pure functions.

**Options**

- **A)** New static helper type next to wallet math (e.g. on/near `MemberWalletMapper` or a small dedicated static class under `Operator/`) that takes parsed longs and returns accept/reject + ledger deltas; `RecordOpeningBalanceAsync` only applies the result and writes EF rows.
- **B)** Private/static pure functions **inside** `OperatorMemberWalletService` (same file), still unit-tested without HTTP/DB; no new type file unless needed later.
- **C)** بن names an exact type/file path in the answer (must stay inside the S51-08 allow-list); agent must not invent a third home.

**Trade-off**: A maximises reuse/visibility next to `ApplyRealTopUp`; B minimises file churn; C removes naming ambiguity.

---

## 3. Check order when opening already exists and the body is also invalid

**Tag**: TECHNICAL (بن)

**Context**: E15 requires second opening → `409 opening_exists`. C2 requires `debtToman < 0`, contradictory real+debt, `LifetimeHours < 0`, etc. → `400` with DB unchanged. On main, money/role/empty validations run **before** the member write lock; `HasOpeningBalance` is checked **inside** the lock (`OperatorMemberServices.cs:536–547`). After Defect A/B fixes, an already-opened member could post `{ debtToman: -1 }` (or other C2-invalid body). C1/C2/E15 do not say which status wins when both apply.

**Options**

- **A)** **Validate body first** (all C2 / C3 rejects) → `400`; only a body that would otherwise be acceptable hits `409 opening_exists` (matches today's pre-lock validation shape once debt/hours checks are added beside existing ones).
- **B)** **One-time flag first** once the member row is loaded → `409 opening_exists` even if the body is C2-invalid (skip further validation).
- **C)** Ben-specified order table (exact: which codes checked before lock vs inside lock); agent must not invent.

**Trade-off**: A gives clearer client feedback on bad money tokens even on repeat calls; B makes “already opened” the single dominant conflict; C only if a mixed order is required for middleware/catalog reasons.
