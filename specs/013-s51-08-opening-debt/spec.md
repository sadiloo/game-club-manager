# Feature Specification: S51-08 Member opening debt (server)

**Feature Branch**: `cursor/s51-08-opening-debt` (git); SpecKit dir `specs/013-s51-08-opening-debt`

**Created**: 2026-12-19

**Status**: Clarify locked (Stage-1 Q1–Q3). **Plan written** — do not tasks/implement until the coordinator writes `APPROVED: implement specs/013-s51-08-opening-debt`.

**Input**: KERNEL-SK v1 Checkpoint — S51-08: Member opening debt (server) · Track M (Lane 2) — Stage 2 (`/speckit.clarify` answers + `/speckit.plan` ONLY, STOP before tasks/implement)

**Product / copy**: Artifacts English; operator-visible `message` Persian. Invented Persian = defect. Any new user-visible Persian sentence or copy choice is BUSINESS clarify for صادق (agent must not decide).

**Base commit**: `4a944dfc1d137bb1a3319fce2b21f2e35bf42aa9` (`main`, verified `git rev-parse HEAD` / `git ls-remote`)

**Criteria source**: LOCK-1 `/workspace/briefs/s51-08/criteria.md` (sha256 `dcf524104f1eb66aa9aa01508ec98d3f175ab79f06b06e3a597b7e633e80c779`, revision v1.1) — criteria text supplied verbatim in the Stage 1 checkpoint brief (box path not mounted in this environment). C1–C10 and E1–E15 below are **verbatim**. Do not add, rewrite, or weaken. Anything new → `follow-ups.md` only.

**Related (read-only)**: Track M Lane 2 parallel with S51-09. Rulings O5, O8, B3; defect U16. Split `SPLIT-PROPOSAL.md` lines 59–61. `012-s51-05-wallet-forms` reserved on PR #96. Panel F10 form = S51-07 (out). صادق's 2026-11-16 «no gift to a customer in debt» ruling (relayed by بن): Q2/Q3 settled; manager standalone gift, C2C confirm, and top-up correction intentionally exempt.

---

## Goal

Close server gaps for member opening balance / opening debt: reject invalid `debtToman` and contradictory real+debt inputs, keep signed opening / zero-opening (no 0-toman ledger) / MaxToman / strict JSON behaviour, preserve top-up debt clearance and the 2026-11-16 gift-vs-debt top-up rule with its three exemptions, and prove opening debt/balance is excluded from money-received reporting while subsequent real top-ups that clear that debt are counted — with **zero** EF Core migrations and **zero** panel UI edits.

---

## Preflight (P0) & Orientation (P1)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `4a944dfc1d137bb1a3319fce2b21f2e35bf42aa9`; branch `cursor/s51-08-opening-debt` created from that SHA; `origin/main` matches |
| Criteria LOCK-1 | **PASS** — C1–C10 + E1–E15 copied verbatim from checkpoint LOCK-1 (sha256 `dcf5241…80c779`); box file `/workspace/briefs/s51-08/criteria.md` not present here; text taken from the agent brief |
| Feature dir | **PASS** — NEW `specs/013-s51-08-opening-debt` (`012-s51-05-wallet-forms` reserved) |
| `.specify/` present | **PASS** — present (no edits to `.specify/` this run) |
| EF migration needed? | **NO** — zero schema changes (see Evidence) |
| Goal already met? | **NO** — Defect A (`debtToman < 0` silent ignore), Defect B (non-zero `realToman` + `debtToman > 0` when `realToman < 0`), missing `LifetimeHours < 0` reject, Gap E (no dedicated reporting acceptance proof) |

### LOCK-1 citation verification (confirmed on `4a944dfc`)

Where criteria line ranges were slightly off, the **confirmed** range is stated.

| LOCK-1 claim | Confirmed on main |
| --- | --- |
| Controller `POST .../opening-balance` → `RecordOpeningBalanceAsync` + `Ok(GetWalletAsync)` | `OperatorMemberControllers.cs:95–100` (criteria said `:89–95`; gift route occupies `:87–93`) |
| `MaxToman = 999_999_999_999_999L` | `OperatorMoneyValidation.cs:5` |
| `ParseMoney` / `ParseOptionalMoney` signed strict ints, 15 digits, `\|v\| ≤ MaxToman` → `400 invalid_money` | `OperatorStrictMoneyJson.cs:16–62` |
| Opening DTO + one-time + gift&lt;0 + hours+level + real&gt;0∧debt&gt;0 + no 0-toman ledger + accepts negative real | `OperatorMemberServices.cs:505–648` |
| **Defect A**: `debtToman < 0` parsed, ignored (`debt > 0` gate), `HasOpeningBalance = true`, 200 | `:580–602` |
| **Defect B**: `realToman < 0 && debtToman > 0` bypasses `:531` (`realToman is > 0 && debtToman is > 0`); debt overwrites/ignores negative real | `:531–584` |
| Debt+gift opening allowed today (Round1/2/3 a6) | `WalletLoyaltyFixRound1Tests.round1_a6`, `WalletLoyaltyFixRound2Tests.round2_a6_fresh_debt_and_gift_opening_matches_ledger`, `WalletLoyaltyFixRound3Tests.round3_a6_debt_opening_gift_and_prior_cash_conserve_spendable` |
| Negative opening HTTP OK | `S51_03_StrictMoneyHttpTests.Opening_balance_negative_still_ok_http` |
| `ApplyRealTopUp` clears debt first | `MemberWalletMapper.cs:31–69` |
| `ValidateGiftNotBlockedByDebt` in `TopUpCoreAsync` only | `OperatorMemberWalletGiftCorrection.cs:56–71`; calls at `OperatorMemberServices.cs:186`, `:280` |
| Exemptions: `IssueGiftCoreAsync` (no debt check), `ConfirmPendingTopUpAsync` (no re-check), `CorrectTopUpAsync` (`giftDelta > 0` not debt-blocked) | `:444–476`, `:356–404`; correction `:275–335` |
| Reporting filters exclude `OpeningBalance` | `ShiftIncomeMath.cs:22–81`; `OperatorReportingService.Cu8WalletReportsAsync` `:188–198` (`Max(0, RealToman)`); gift issued = `TopUpGift \|\| Correction` |
| Catalog codes | `BillingExceptionUserMessages.cs`: `gift_not_allowed_with_debt` `:45`, `invalid_gift` `:59`, `invalid_money` `:67` (criteria said `:62`), `invalid_opening` `:70`, `opening_exists` `:104`, `forbidden` `:36` |
| Schema: bigint money columns, `HasOpeningBalance` bool, `WalletLedgerKind.OpeningBalance = 4`, no CHECK constraints | `MemberEntities.cs`; `AppDbContext.cs:347–361`; Migrations/** |
| `LifetimeHours < 0` | **Gap** — no reject today; `:565–568` assigns `h * 60` unchecked (C2/Q6 require `400 invalid_opening`) |

---

## Scope allow-list (later implement; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Server/Operator/OperatorMemberServices.cs` | Opening-balance validation only (C1, C2, C9) |
| `src/GameClub.Server/Operator/MemberWalletMapper.cs` | Only if a pure domain helper is added/tightened (C4, C9) |
| `src/GameClub.Server/Operator/OperatorReportingService.cs` | Only if a reporting leak is found (C6) |
| `src/GameClub.Server/Operator/WalletCommandSupport.cs` | Only if needed |
| `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` | Only if a clarify answer requires a new code (C7) |
| `tests/GameClub.Server.Tests/**` | Behavioural tests from E1–E15 + C10 |
| `specs/013-s51-08-opening-debt/**` | This feature dir |

`OperatorMemberWalletGiftCorrection.cs` is **not expected** to change (2026-11-16 exemptions); touching it needs justification.

### Out of scope / non-goals (forbidden in implement diff)

- **ZERO** EF Core migrations / database schema changes (C8; schema already supports negative real).
- **ZERO** edits under `src/GameClub.Server/wwwroot/operator/**` (F10 panel UI = S51-07).
- **ZERO** kiosk, Guard, Shell, installer, CI/workflow, or `package*.json` edits.
- Do **not** add debt checks to `IssueGiftCoreAsync`, `ConfirmPendingTopUpAsync`, or `CorrectTopUpAsync` (2026-11-16 exemptions).
- Do **not** invent Persian copy; any new user-visible Persian sentence is BUSINESS (صادق).
- Do **not** change the top-up debt rule already correct on main (`TopUpCoreAsync:186, 280`).

### Hard rules for later implement (must remain true in this spec)

- **R2a TDD / R2b DDD (Stage 3)**: Opening-balance validation, signed-debt resolution, and gift-vs-debt guards live in pure domain/helper functions testable without HTTP/DB; controllers only delegate. Tests written from the DDD example table **first** (red → green). Never delete, skip, or loosen tests to get green.
- **Zero schema change**: no migration, no column/CHECK changes.
- **Invented Persian = defect.** Reuse existing catalog codes/messages (C7).

---

## GO criteria (LOCK-1 — VERBATIM)

Source: `/workspace/briefs/s51-08/criteria.md` sha256 `dcf524104f1eb66aa9aa01508ec98d3f175ab79f06b06e3a597b7e633e80c779`

### Observable Behavioural Criteria (`C1..C10`)

- **C1. Signed opening balance, opening debt, and zero opening (`O8`, `U16`):**
  - `POST /api/operator/members/customers/{customerId}/opening-balance` requires Manager/Owner (`403 forbidden` for Operator) and is one-time per member (`409 opening_exists` on a second call).
  - **Positive opening (`realToman > 0`):** adds `+realToman` to `RealToman`, writes one `WalletLedgerKind.OpeningBalance` row (`RealDeltaToman = +realToman`, `GiftDeltaToman = giftToman ?? 0`, `Method = null`, `ShiftId = null`, `WorkingDayYear/Month/Day = null`), sets `HasOpeningBalance = true`.
  - **Opening debt (`debtToman > 0` or `realToman < 0`):** subtracts magnitude from `RealToman`, writes one `WalletLedgerKind.OpeningBalance` row (`RealDeltaToman = -magnitude`, `Method = null`, `ShiftId = null`, `WorkingDayYear/Month/Day = null`), sets `HasOpeningBalance = true`.
  - **Zero opening (`debtToman = 0` and/or `realToman = 0`, with `giftToman` omitted or `0`):** returns `200 OK`, leaves `RealToman` unchanged, sets `HasOpeningBalance = true`, and writes **ZERO** `WalletLedger` rows (no 0-toman ledger line — `U16`).

- **C2. Contradictory & invalid opening inputs rejected (`400`):**
  - `LifetimeHours < 0` → `400 invalid_opening` (Q6); DB unchanged.
  - `debtToman < 0` → `400` (`invalid_opening`, see Q5); DB unchanged (`HasOpeningBalance` remains `false`, 0 ledger rows).
  - Non-zero `realToman` (`> 0` OR `< 0`) combined with `debtToman > 0` → `400 invalid_opening`; DB unchanged.
  - `giftToman < 0` → `400 invalid_gift`; DB unchanged.
  - `LifetimeHours` and `LevelName` both supplied → `400 invalid_opening`.
  - Empty payload (no money fields, no `LifetimeHours`, no `LevelName`) → `400 invalid_opening`.

- **C3. `MaxToman` enforced on magnitude & `S51-03` strict JSON integers:**
  - `RealToman`, `GiftToman`, and `DebtToman` are parsed via `OperatorStrictMoneyJson.ParseOptionalMoney`:
    - Accepted boundaries: `+MaxToman` (`999_999_999_999_999L`), `-MaxToman` (`-999_999_999_999_999L` for `realToman`), `MaxToman` for `debtToman`, `0`.
    - Rejected: `+(MaxToman + 1)` (`1_000_000_000_000_000L`), `-(MaxToman + 1)`, string `"5000"`, float `5000.5` or `5000.0`, boolean `true`, overflow → `400 invalid_money` (`"مبلغ را درست وارد کنید."`).
  - Checked arithmetic (`MoneyMath.CheckedAdd`) guards balance updates against `long` overflow.

- **C4. Wallet top-ups pay debt first (`O8`):**
  - For a member with `RealToman = -D` (`D > 0`) receiving a real top-up `A > 0` (`Cash`, `CardReader`, or confirmed `CardToCard`):
    - `A < D`: `RealToman = -(D - A)`, `GiftToman` unchanged, `BasisRealToman = 0`.
    - `A == D`: `RealToman = 0`, `GiftToman` unchanged.
    - `A > D`: `RealToman = +(A - D)` (spendable real credit), spend basis refreshed.
  - `WalletLedgerKind.TopUpReal` records `RealDeltaToman = +A` with payment `Method` and shift context.

- **C5. Gift never pays debt; 2026-11-16 «no gift to a customer in debt» ruling (top-up only) preserved:**
  - **Top-up with gift (`POST .../wallet/top-up`, every role):**
    - `giftToman > 0` and `RealToman + amountToman < 0` → whole top-up rejected `409 gift_not_allowed_with_debt` (Cash, CardReader, and C2C at registration); wallet unchanged, 0 ledger/pending rows.
    - `giftToman > 0` and `RealToman + amountToman >= 0` (operator gift cap still applies) → allowed; `amountToman` clears debt first, `giftToman` goes only into `GiftToman`.
  - **Exempt paths (pinned by regression tests, no new debt check added):**
    - Manager standalone gift (`POST .../wallet/gift`) to a member with `RealToman < 0` → `200 OK`; `GiftToman += gift`, `RealToman` unchanged (gift never pays debt).
    - `ConfirmPendingTopUpAsync`: a C2C top-up accepted at registration adds its gift on confirm even if the member's debt changed meanwhile.
    - `CorrectTopUpAsync`: corrections with `giftDelta > 0` are not blocked by debt.
  - **Opening debt + opening gift (clarify Q1 = A, locked):** keep allowing legacy debt + gift in the same opening-balance call; gift never reduces real debt (`RealToman = -debt`, `GiftToman = +gift`). Round1/2/3 a6 tests remain intact.

- **C6. Reporting exclusion for opening debt/balance & inclusion of subsequent real top-ups (`O8`):**
  - Opening balance/debt (`WalletLedgerKind.OpeningBalance`) MUST NOT count as money received or gift issued in:
    1. Shift close preview & close record expected totals (`Cash`, `CardReader`, `CardToCard`),
    2. Daily income report (`walletTopUpToman`, `giftIssuedToman`, `received.*`),
    3. Monthly income report & Jalali working-day list (must not create a ghost working day),
    4. Wallet liability report (`Cu8WalletReportsAsync`: negative `RealToman` contributes `0` to `realMoneyLiabilityToman`, never reduces other members' liability; opening gift excluded from `giftsIssuedToman`).
  - Subsequent real top-ups (`Cash`, `CardReader`, confirmed `CardToCard`) that pay off opening debt **ARE** counted as money received in shift/daily/monthly reporting under their payment method and amount `A`.

- **C7. Error codes & Persian messages:**
  - Use existing server error codes and Persian messages (`invalid_money`, `invalid_opening`, `opening_exists`, `invalid_gift`, `gift_not_allowed_with_debt`, `forbidden`). No new English-only operator-visible errors.

- **C8. Scope guard:**
  - Zero edits under `src/GameClub.Server/wwwroot/operator/**`, zero migrations, zero kiosk/Shell/CI edits.

- **C9. DDD & TDD:**
  - Opening-balance validation, signed-debt resolution, and gift-vs-debt guards live in pure domain/helper functions testable without HTTP/DB; controllers only delegate. Tests written from the DDD example table first (red → green).

- **C10. Test proof:**
  - Pure unit tests for every row of the DDD example table, `MaxToman` / strict-JSON boundaries, `ValidateGiftNotBlockedByDebt`, and `ApplyRealTopUp`.
  - Real DB-backed HTTP integration tests for opening debt/zero/negative/contradictory/boundaries, top-up partial/exact/over debt clearance, top-up-with-gift rejection while debt not fully cleared, manager standalone gift exemption (succeeds, debt unchanged), reporting exclusion (shift/daily/monthly/liability) + post-debt real top-up inclusion.
  - Zero `Skip =`; all existing `WalletLoyaltyFixRound*`, `PackageRemoval*`, and `S51_03_*` tests remain green. Clarify Q1 = A: Round1/2/3 a6 debt+gift opening assertions stay unchanged (no ruling-changed test edits).

---

## DDD Example Table (LOCK-1 — VERBATIM)

| # | Ruling | Initial Member State | Action / Input | HTTP / Error Code | Resulting `RealToman` / `GiftToman` | `WalletLedger` Rows Added | Reporting Impact (Shift / Daily / Monthly / Liability) |
|---|---|---|---|---|---|---|---|
| E1 | O8 | Fresh (`0 / 0`) | `POST opening-balance { realToman: 50_000 }` | `200 OK` | `+50_000 / 0` | 1 `OpeningBalance` (`RealDelta: +50_000`, `Method: null`, `ShiftId: null`) | Received `0`; `realLiability += 50_000` |
| E2 | O8 | Fresh (`0 / 0`) | `POST opening-balance { debtToman: 40_000 }` | `200 OK` | `-40_000 / 0` | 1 `OpeningBalance` (`RealDelta: -40_000`, `Method: null`, `ShiftId: null`) | Received `0`; `realLiability += 0` (clamped ≥ 0); no working day |
| E3 | O8 | Fresh (`0 / 0`) | `POST opening-balance { realToman: -40_000 }` | `200 OK` | `-40_000 / 0` | 1 `OpeningBalance` (`RealDelta: -40_000`, `Method: null`, `ShiftId: null`) | Received `0`; `realLiability += 0` |
| E4 | U16 | Fresh (`0 / 0`) | `POST opening-balance { debtToman: 0 }` (or `{ realToman: 0 }`) | `200 OK` | `0 / 0` (`HasOpeningBalance = true`) | **0 rows** (no 0-toman ledger line) | Received `0` |
| E5 | O5/O8 | Fresh (`0 / 0`) | `POST opening-balance { debtToman: -1 }` | `400 invalid_opening` (Q5) | `0 / 0` (`HasOpeningBalance = false`) | **0 rows** | None |
| E6 | O8 | Fresh (`0 / 0`) | `POST opening-balance { realToman: -10_000, debtToman: 5_000 }` (or `realToman: 10_000, debtToman: 5_000`) | `400 invalid_opening` | `0 / 0` (`HasOpeningBalance = false`) | **0 rows** | None |
| E7 | O8/S51-03 | Fresh (`0 / 0`) | `POST opening-balance { debtToman: 999_999_999_999_999 }` | `200 OK` | `-MaxToman / 0` | 1 `OpeningBalance` (`-MaxToman`) | Received `0` |
| E8 | O8/S51-03 | Fresh (`0 / 0`) | `POST opening-balance { debtToman: 1_000_000_000_000_000 }` or `realToman: -1_000_000_000_000_000` or `"5000"` or `5000.5` | `400 invalid_money` (`"مبلغ را درست وارد کنید."`) | `0 / 0` (`HasOpeningBalance = false`) | **0 rows** | None |
| E9 | O8 | Opening debt `-40_000 / 0` | `POST wallet/top-up { method: "Cash", amountToman: 25_000, giftToman: 0 }` | `200 OK` | `-15_000 / 0` (partial debt clearance) | 1 `TopUpReal` (`+25_000`, `Cash`) | Cash received `+25_000`; `walletTopUpToman += 25_000` |
| E10 | O8 | Opening debt `-40_000 / 0` | `POST wallet/top-up { method: "Cash", amountToman: 40_000, giftToman: 0 }` | `200 OK` | `0 / 0` (exact debt clearance) | 1 `TopUpReal` (`+40_000`, `Cash`) | Cash received `+40_000`; `walletTopUpToman += 40_000` |
| E11 | O8 | Opening debt `-40_000 / 0` | `POST wallet/top-up { method: "CardReader", amountToman: 60_000, giftToman: 0 }` | `200 OK` | `+20_000 / 0` (debt cleared, excess credit) | 1 `TopUpReal` (`+60_000`, `CardReader`) | CardReader received `+60_000`; `realLiability += 20_000` |
| E12 | O8 | Opening debt `-40_000 / 0` | `POST wallet/top-up { method: "Cash", amountToman: 30_000, giftToman: 3_000 }` | `409 gift_not_allowed_with_debt` | `-40_000 / 0` (unchanged) | **0 rows** | Received `0` |
| E13 | O8, 11-16 | Opening debt `-40_000 / 0` | `POST wallet/top-up { method: "Cash", amountToman: 40_000, giftToman: 4_000 }` (cap ≥ 4k) | `200 OK` (Q2 settled) | `0 / +4_000` (real clears debt; gift stays in gift pocket) | 1 `TopUpReal (+40_000)` + 1 `TopUpGift (+4_000)` | Cash received `+40_000`; `giftIssuedToman += 4_000` |
| E14 | 11-16 (exempt) | Opening debt `-40_000 / 0` | Manager `POST wallet/gift { giftToman: 5_000 }` | `200 OK` | `-40_000 / +5_000` (gift does not pay debt) | 1 `TopUpGift` (`GiftDelta: +5_000`) | Gift issued `+5_000`; received `0` |
| E15 | O8 | Already has opening | Second `POST opening-balance { debtToman: 10_000 }` | `409 opening_exists` | Unchanged | **0 rows** | None |

---

## Settled prior rulings (LOCK-1 criteria numbering — not Stage-1 clarify Q#)

Traced from LOCK-1 v1.1 + صادق's 2026-11-16 ruling + main behaviour. These are **not** the Stage-1 `clarify-questions.md` IDs.

| ID (criteria) | Status | Ruling |
| --- | --- | --- |
| **Criteria Q2** | Settled = `main` | Top-up with gift that does not fully clear debt (`realToman + amountToman < 0`) → `409 gift_not_allowed_with_debt` whole; full clearance (`>= 0`) → gift allowed in same top-up, into `GiftToman` only. Applies to every role. Confirmed: `ValidateGiftNotBlockedByDebt` at `TopUpCoreAsync:186, 280`. |
| **Criteria Q3** | Settled = exempt | Manager standalone gift is exempt from the debt rule; not blocked when `RealToman < 0`. Confirmed: `IssueGiftCoreAsync` has no debt check. |
| **C2C confirm** | Settled = exempt | Judged at registration → `ConfirmPendingTopUpAsync` adds gift on confirm without re-checking debt. |
| **Top-up correction** | Settled = exempt | `CorrectTopUpAsync`: `giftDelta > 0` not blocked by debt. |
| **Criteria Q4** | Settled (TECHNICAL) | Accept both `debtToman > 0` and `realToman < 0` as negative opening (`RealDeltaToman = -magnitude`); reject `debtToman < 0` and any non-zero `realToman` combined with `debtToman > 0`. |
| **Criteria Q5** | Settled (TECHNICAL) | `debtToman < 0` → `400 invalid_opening` (existing Persian catalog entry). |
| **Criteria Q6** | Settled (TECHNICAL) | `LifetimeHours < 0` → `400 invalid_opening`. (Old Q6 parts adding debt checks to confirm/correct are dropped per 2026-11-16.) |

Stage-1 clarify answers (Q1–Q3 from `clarify-questions.md`): see § Clarifications below (locked).

---

## Clarifications

Recorded from locked answers file `/workspace/briefs/s51-08/clarify-answers.md` (sha256 `9ce621c2fc3a9ea28203456fcc56307775be1c73631aab94dc96bb0df6220b15`), LOCKED 2026-12-19 09:52 Asia/Tehran. Answers below are **verbatim** from that file. Numbering matches `clarify-questions.md` (not LOCK-1 criteria Q2–Q6).

### BUSINESS (صادق)

#### Q1. Opening debt + opening gift in the same initial call

Q1 (BUSINESS, صادق `t1688s6699` 2026-12-19 09:52 Asia/Tehran): **Option A** — Keep allowing legacy debt + gift in the same opening-balance call (`RealToman = -debt`, `GiftToman = +gift`; gift never reduces debt). Existing `WalletLoyaltyFixRound1/2/3Tests` `a6` tests remain intact.

Verbatim ruling: «در موجودی اولیه، ثبت همزمان بدهی و هدیه مجاز بماند (بدهی منفی و هدیه مثبت جدا ذخیره شوند و هدیه بدهی را کم نکند).»

**Locked consequence**: C5 opening debt+gift stays allowed; C10 does **not** rewrite Round1/2/3 a6; pure helper must accept `debtToman > 0` (or `realToman < 0`) together with `giftToman > 0` and emit separate pockets (`RealDelta` negative magnitude, `GiftDelta` positive).

### TECHNICAL (بن)

#### Q2. Pure domain helper placement for opening money resolution (C9)

Q2 (TECHNICAL, بن 2026-12-19 09:52 Asia/Tehran): **Option A** — Place opening-balance validation and signed-debt/ledger-delta resolution in a dedicated pure static helper class under `src/GameClub.Server/Operator/` (sibling to `MemberWalletMapper` / `WalletGiftCapMath`) that takes parsed values and returns accept/reject + ledger deltas, testable without HTTP/DB. `OperatorMemberWalletService.RecordOpeningBalanceAsync` delegates to it and applies EF/ledger persistence.

**Locked consequence**: New file `OpeningBalanceMath.cs` (exact name locked in `plan.md`); controller stays delegation-only; service does not keep money-resolution logic inline.

#### Q3. Check order when opening already exists and the body is also invalid

Q3 (TECHNICAL, بن 2026-12-19 09:52 Asia/Tehran): **Option A** — Validate the request body first (all `C2`/`C3` rejects → `400` before member write lock); only an otherwise-valid body proceeds inside the member write lock to check `HasOpeningBalance` → `409 opening_exists`.

**Locked consequence**: `debtToman < 0`, contradictory real+debt, `LifetimeHours < 0`, empty payload, `giftToman < 0`, hours+level both set, and strict-money rejects all fire **pre-lock** as `400`; a second valid opening hits `409` inside the lock only.

---

## DONE LIST

| ID | Maps to |
| --- | --- |
| D1 | C1 (signed / debt / zero opening + role + one-time) |
| D2 | C2 (invalid / contradictory inputs) |
| D3 | C3 (MaxToman + strict JSON) |
| D4 | C4 (top-up pays debt first) |
| D5 | C5 (gift never pays debt; exemptions; opening debt+gift Q1=A) |
| D6 | C6 (reporting exclusion + post-debt top-up inclusion) |
| D7 | C7 + C8 (catalog errors + scope guard / zero migration) |
| D8 | C9 + C10 (DDD/TDD + example-table + HTTP proof) |

---

## Evidence from main (`4a944dfc`) — confirmed file:line

### Schema & EF (zero migration)

| Piece | Confirmed |
| --- | --- |
| `CustomerMemberEntity` money/`LifetimePlayMinutes` as `long`; `HasOpeningBalance` bool; no CHECK | `MemberEntities.cs:62–89` |
| `WalletLedgerKind.OpeningBalance = 4`; ledger deltas `long`; Method/ShiftId/WorkingDay nullable | `MemberEntities.cs:5–13`, `:92–126` |
| EF maps `customer_members` / `wallet_ledger` (Kind as string); no CHECK | `AppDbContext.cs:347–361` |
| Negative `RealToman` / `RealDeltaToman` already persist (S51-03 HTTP test) | `S51_03_StrictMoneyHttpTests.cs:194–207` |
| Latest migrations on this SHA include rounding settings; **S51-08 still adds none** | `Migrations/20261218221559_011S51RoundingSettings.*` present; S51-08 allow-list forbids new migrations |

### Opening balance path

| Piece | Confirmed |
| --- | --- |
| HTTP route + delegate | `OperatorMemberControllers.cs:95–100` |
| `EnsureManager` → 403 `forbidden` | `OperatorMemberServices.cs:514`, `:827–832` |
| Parse via `ParseOptionalMoney` | `:517–519`, `:640–648` |
| `giftToman < 0` → `invalid_gift` | `:521–524` |
| Hours + level → `invalid_opening` | `:526–529` |
| Only `realToman > 0 && debtToman > 0` contradiction today (Defect B gap for negative real) | `:531–534` |
| Empty payload → `invalid_opening` | `:536–540` |
| `opening_exists` | `:544–547` |
| Debt branch only when `debt > 0` (Defect A: negative debt ignored) | `:580–593` |
| No ledger when both deltas 0 (U16) | `:604–616` |
| Opening ledger leaves Method/ShiftId/WorkingDay unset (null) | `:606–615` |

### Top-up / gift / exemptions

| Piece | Confirmed |
| --- | --- |
| `ApplyRealTopUp` debt-first | `MemberWalletMapper.cs:31–69` |
| `ApplyGiftTopUp` gift pocket only | `:72–86` |
| `ValidateGiftNotBlockedByDebt` | `OperatorMemberWalletGiftCorrection.cs:56–71` |
| Called at C2C register + Cash/Card top-up | `OperatorMemberServices.cs:186`, `:280` |
| `IssueGiftCoreAsync` manager gift, no debt check | `:444–476` |
| `ConfirmPendingTopUpAsync` applies locked gift without debt re-check | `:356–404` |
| `CorrectTopUpAsync` giftDelta&gt;0 without debt block | `OperatorMemberWalletGiftCorrection.cs:311–314` |

### Reporting exclusion

| Piece | Confirmed |
| --- | --- |
| `WhereWalletMoneyTopUpOrCorrection` / `WhereWalletMoneyExpected` = TopUpReal \| Correction only | `ShiftIncomeMath.cs:22–27` |
| `SumWalletTopUpReceived` requires Method not null | `:60–81` |
| Cu8 liability clamps real ≥ 0; gifts = TopUpGift \| Correction | `OperatorReportingService.cs:188–198` |
| **Gap E**: no dedicated end-to-end test proving opening excluded from shift/daily/monthly/liability while post-debt top-up is included | (search of tests: Round/PackageRemoval cover wallet math, not C6 reporting matrix) |

### Persian catalog

| Code | Persian (existing) | Line |
| --- | --- | --- |
| `forbidden` | شما اجازهٔ این کار را ندارید. | `:36` |
| `gift_not_allowed_with_debt` | مشتری بدهی دارد و این شارژ بدهی را کامل صاف نمی‌کند. شارژ را بدون هدیه دوباره ثبت کنید. | `:45` |
| `invalid_gift` | هدیه نمی‌تواند منفی باشد. | `:59` |
| `invalid_money` | مبلغ را درست وارد کنید. | `:67` |
| `invalid_opening` | ماندهٔ افتتاحیه درست نیست. مبلغ، ساعت بازی و سطح را بررسی کنید. | `:70` |
| `opening_exists` | ماندهٔ افتتاحیهٔ این عضو قبلاً ثبت شده است. | `:104` |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Manager records opening balance / debt / zero (Priority: P1)

A Manager/Owner posts opening-balance once: positive real, debt (via `debtToman` or negative `realToman`), or zero money. Operator is forbidden. Second call conflicts. Zero money sets the flag without a ledger row.

**Why this priority**: C1, E1–E4, E7, E15; core O8/U16.

**Independent Test**: Domain unit tests for resolution; HTTP tests for role, one-time, ledger shape, `HasOpeningBalance`.

**Acceptance Scenarios**:

1. **Given** fresh member, **When** `{ realToman: 50_000 }`, **Then** E1 (C1).
2. **Given** fresh member, **When** `{ debtToman: 40_000 }` or `{ realToman: -40_000 }`, **Then** E2/E3 (C1).
3. **Given** fresh member, **When** `{ debtToman: 0 }` or `{ realToman: 0 }`, **Then** E4 — flag true, 0 ledger rows (C1, U16).
4. **Given** Operator role, **When** opening-balance, **Then** 403 `forbidden` (C1, C7).
5. **Given** already opened, **When** second post, **Then** E15 `409 opening_exists` (C1).

### User Story 2 — Invalid opening inputs rejected (Priority: P1)

Contradictory and invalid opening bodies return 400 with catalog codes; DB and flag unchanged.

**Why this priority**: C2, Defect A/B, E5–E6, E8.

**Independent Test**: Pure validation tests + HTTP assert zero ledger / `HasOpeningBalance = false`.

**Acceptance Scenarios**:

1. **Given** `{ debtToman: -1 }`, **When** post, **Then** E5 `400 invalid_opening` (C2, Q5).
2. **Given** non-zero `realToman` with `debtToman > 0`, **When** post, **Then** E6 (C2, Defect B fix).
3. **Given** `LifetimeHours < 0`, **When** post, **Then** `400 invalid_opening` (C2, Q6).
4. **Given** `giftToman < 0` / both hours+level / empty body, **When** post, **Then** 400 with existing codes (C2, C7).
5. **Given** MaxToman+1 / string / float money tokens, **When** post, **Then** E8 `400 invalid_money` (C3).

### User Story 3 — Top-up clears debt; gift rules + exemptions (Priority: P1)

Real top-ups clear opening debt first. Top-up+gift blocked until debt fully cleared. Manager gift / C2C confirm / correction stay exempt.

**Why this priority**: C4, C5, E9–E14; 2026-11-16.

**Independent Test**: `ApplyRealTopUp` / `ValidateGiftNotBlockedByDebt` units; HTTP for E9–E14; regression that exempt paths stay open.

**Acceptance Scenarios**:

1. **Given** opening debt −40_000, **When** Cash 25k / 40k / CardReader 60k, **Then** E9–E11 (C4, C6 reporting amounts).
2. **Given** debt −40_000, **When** Cash 30k + gift 3k, **Then** E12 (C5).
3. **Given** debt −40_000, **When** Cash 40k + gift 4k, **Then** E13 (C5, Q2 settled).
4. **Given** debt −40_000, **When** manager gift 5k, **Then** E14 (C5, Q3 settled).

### User Story 4 — Reporting exclusion + post-debt inclusion (Priority: P1)

Opening ledger never counts as received money or gift issued; a later real top-up that pays the opening debt does count under its method.

**Why this priority**: C6, Gap E; O8 cash discipline.

**Independent Test**: Dedicated DB-backed HTTP (or service) acceptance covering shift close preview, daily income, monthly income / working-day list, and Cu8 liability in one coherent fixture (C10).

**Acceptance Scenarios**:

1. **Given** only opening debt/balance, **When** shift/daily/monthly/liability read, **Then** received/gift-issued unchanged by opening; liability clamps negative real to 0; no ghost working day (C6, E2).
2. **Given** opening debt then Cash/Card/C2C top-up amount A, **When** same reports, **Then** method totals / `walletTopUpToman` include +A (C6, E9–E11).

### Edge Cases

- Opening debt + opening gift together: **clarify Q1 = A** — allowed; gift never reduces `RealToman` (C5).
- `debtToman = MaxToman` accepted (E7); `MaxToman + 1` rejected (E8).
- Prior cash then debt opening (existing Round2/3): spendable conservation stays green; Round a6 debt+gift assertions unchanged (Q1=A).
- Opening ledger `Label` already Persian (`مانده‌ی افتتاحیه`) — do not invent new copy.
- Invalid body + already opened: **clarify Q3 = A** — `400` from body validation wins before lock; `409 opening_exists` only for otherwise-valid second calls.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST support signed positive opening, opening debt (`debtToman > 0` or `realToman < 0`), and zero opening with no 0-toman ledger row; Manager/Owner only; one-time (`HasOpeningBalance`) (C1).
- **FR-002**: System MUST reject C2 invalid/contradictory inputs with catalog 400 codes and leave DB unchanged (C2, Q4–Q6 settled).
- **FR-003**: System MUST parse opening money fields via `OperatorStrictMoneyJson.ParseOptionalMoney` with MaxToman bounds (C3).
- **FR-004**: System MUST keep `ApplyRealTopUp` debt-first behaviour for Cash/CardReader/confirmed C2C (C4).
- **FR-005**: System MUST keep top-up gift-vs-debt rule and the three 2026-11-16 exemptions unchanged; opening debt+gift **allowed** (clarify Q1=A) with separate pockets (C5).
- **FR-010**: Opening money validation/resolution MUST live in pure static `OpeningBalanceMath` (clarify Q2=A); `RecordOpeningBalanceAsync` delegates (C9).
- **FR-011**: All C2/C3 body rejects MUST run before the member write lock; `HasOpeningBalance` → `409` only inside the lock for otherwise-valid bodies (clarify Q3=A).
- **FR-006**: System MUST exclude `OpeningBalance` from money-received / gift-issued reporting surfaces and include subsequent real top-ups that clear opening debt (C6).
- **FR-007**: System MUST reuse existing error codes/Persian messages; no invented Persian (C7).
- **FR-008**: Implement diff MUST obey C8 allow-list; **zero** EF migrations / schema changes.
- **FR-009**: Validation/resolution MUST be DDD-testable without HTTP/DB; TDD red→green from E1–E15 (C9, C10).

### Key Entities *(runtime; no schema change)*

- `CustomerMemberEntity` — `RealToman`, `GiftToman`, spend basis fields, `HasOpeningBalance`.
- `WalletLedgerEntryEntity` — `Kind = OpeningBalance | TopUpReal | TopUpGift | …`, deltas, Method/ShiftId/WorkingDay nullable.
- Existing catalog entries in `BillingExceptionUserMessages`.

---

## Success Criteria *(mandatory)*

- **SC-001**: Every E1–E15 row has a failing-then-passing pure unit test (and HTTP coverage where C10 requires DB).
- **SC-002**: Defect A and Defect B are closed; `LifetimeHours < 0` rejected; existing Round/PackageRemoval/S51_03 suites green (Round1/2/3 a6 unchanged — Q1=A).
- **SC-003**: Gap E reporting proof exists and passes.
- **SC-004**: Implement diff contains zero migrations, zero `wwwroot/operator/**`, zero kiosk/Shell/CI/`package*.json` edits.
- **SC-005**: Controllers remain delegation-only; `OpeningBalanceMath` covers C9 (Q2=A); pre-lock body validation order matches Q3=A.

---

## Assumptions

- Base remains `4a944dfc1d137bb1a3319fce2b21f2e35bf42aa9` until Stage 3 starts.
- Stage-1 clarify Q1–Q3 are locked (A/A/A). LOCK-1 criteria Q2–Q6 / 2026-11-16 exemptions stay as tabulated.
- Mutants are locked by **review** from `plan.md` before Stage 3 implement (not this run).
- S51-07 owns panel opening-debt UI; this slice is server-only.

---

## Out of scope (footer)

Panel F10 form (S51-07); EF migrations; kiosk/Shell/CI/installer/`package*.json`; inventing Persian; adding debt checks to exempt gift/confirm/correct paths; mutants lock file (post-plan).
