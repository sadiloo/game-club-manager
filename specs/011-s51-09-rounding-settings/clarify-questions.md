# /speckit.clarify — 011-s51-09-rounding-settings (unanswered)

**Feature dir**: `specs/011-s51-09-rounding-settings`  
**Spec**: `spec.md` (draft until answers land in § Clarifications)  
**Round**: clarify — **do not answer here**. Only صادق answers **BUSINESS**; بن answers **TECHNICAL**. Record verbatim answers (msg id + time) into `spec.md` § Clarifications in a later turn.

LOCK-1 criteria C1–C13 are frozen. These questions only choose defaults/copy/route/mechanism details that C1–C13 leave open. Nothing here adds or weakens a criterion. Agent must not pick an option.

Sources: criteria.md Q1–Q13, plus new ambiguities found on `main` `3d7a9b76` (Q14–Q17).

---

## 1. Defaults of the new flags (Enabled, ApplyToWallet, WalletMinBill, short-remainder)

**Tag**: BUSINESS (صادق)

**Context**: C1 requires stored defaults that “reproduce main exactly”: Enabled = on, ApplyToWallet = on, WalletMinBill = 5,000, short-remainder debt = allowed. Failed PR51 used the same defaults. Any other default changes upgrade behaviour or contradicts “defaults reproduce main”.

**Options**

- **A)** Confirm C1 / criteria defaults: Enabled=on, ApplyToWallet=on, WalletMinBill=5_000, short-remainder debt=allowed.
- **B)** Same as A except one named flag differs (answer must name which flag and its exact default).
- **C)** صادق supplies a full default table for all four new fields (agent must not invent values).

**Trade-off**: A matches main + failed PR51 and keeps upgrade silent; B/C change product behaviour on upgrade and need explicit product ownership.

---

## 2. Short-remainder debt default and meaning

**Tag**: BUSINESS (صادق)

**Context**: Criteria folds this into Q1 if identical. On failed PR51 the flag was `AllowWalletShortBalanceDebt = true` (operator may record the short remainder as debt). O9/O11: short balance takes the whole balance; remainder is cash or debt by operator choice. Payment behaviour itself is S51-10/11; this slice only stores the setting.

**Options**

- **A)** Default **allowed** (= true), same meaning as old `AllowWalletShortBalanceDebt`: operator may choose debt for the short remainder (when payment path later reads it).
- **B)** Default **not allowed** (= false): operators cannot offer debt for short remainder once payment path reads it (upgrade changes future payment UX vs failed PR51).
- **C)** صادق supplies exact product meaning + default boolean, including whether “allowed” means “offer debt” vs “auto-debt” (agent must not invent).

**Trade-off**: A preserves PR51/main-intent continuity; B is safer for cafes that never want debt; C is needed if the product meaning is not the old flag.

---

## 3. Route and verb

**Tag**: TECHNICAL (بن)

**Context**: C3/C4 leave route and PUT vs PATCH to clarify. Failed PR51 used `GET/PUT /api/operator/settings/rounding` (full replace). Sibling settings use various paths (`/api/operator/shift/settings`, `/api/operator/panel-login-lock/ip-settings`, …).

**Options**

- **A)** `GET` + `PUT /api/operator/settings/rounding` (full replace) — same as failed PR51.
- **B)** `GET` + `PATCH /api/operator/settings/rounding` (partial update; pairs with Q6 partial).
- **C)** `GET` + `PUT` under another path بن names in the answer (must stay under `/api/operator/...` for middleware/catalog behaviour).

**Trade-off**: A matches prior staging and is simplest; B enables partial updates; C avoids path collision if Lane 1 claims `/settings/*`.

---

## 4. Who may GET

**Tag**: TECHNICAL (بن)

**Context**: C3: unauthenticated → 401; who may GET is open. Failed PR51 allowed any logged-in operator to GET (PUT manager/owner). Payment screen S51-13 may need to read settings. On main, panel-login IP lock GET has **no** role gate (`PanelLoginIpLockSettingsService.cs:14–18`), while PC rates GET is manager-only (`OperatorPcRatesController.cs:129–134`).

**Options**

- **A)** Any authenticated operator (Owner/Manager/Operator) may GET; write remains Manager/Owner only (failed PR51 / panel-IP-lock GET pattern).
- **B)** Manager/Owner only for GET and write (PC-rates pattern).
- **C)** GET allowed for Operator **read-only fields needed at payment time** (بن lists which), other fields manager-only — only if بن specifies the field split in the answer.

**Trade-off**: A unblocks S51-13 payment UI; B is stricter; C is more complex and needs an explicit field list.

---

## 5. Direction (and Scope) on the S51-09 API

**Tag**: TECHNICAL (بن)

**Context**: Direction is already writable via `PUT /api/rates` (`RateConfigService.cs:58–62`, `:74`). Scope is fixed `WholeInvoice` in `BuildRounding` (`RateConfigService.cs:173–179`). C3 says GET returns direction; whether write accepts direction is open. Billing enum also has `Nearest` (`Invoicing.cs:9–10`) but `/api/rates` rejects it.

**Options**

- **A)** GET returns `direction`; write **accepts** `direction` with the same Up/Down (case-insensitive) rule as `/api/rates`. Scope not exposed.
- **B)** GET returns `direction` (read-only on this API); write body must **omit** direction (or reject if present). Direction changes stay on `PUT /api/rates` only.
- **C)** GET returns `direction`; write accepts Up/Down **and** `Nearest` (would widen beyond `/api/rates`; still no Scope field).

**Trade-off**: A unifies writers; B minimises dual-writer conflict (see Q11); C expands product surface and needs BuildRounding changes later (out of Billing-untouched if engine must honour Nearest from string — follow carefully).

---

## 6. Missing fields in the write body

**Tag**: TECHNICAL (بن)

**Context**: C5: every field named in the contract must be present unless clarify picks partial update.

**Options**

- **A)** Full replace: every contract field required; missing → 400; no silent keep.
- **B)** Partial: omitted fields keep current stored values; present fields validated; pairs naturally with PATCH (Q3-B).
- **C)** Full replace for booleans + money fields, but `direction` optional if Q5-B (read-only direction).

**Trade-off**: A is strictest and easiest to test; B is nicer UX for managers; C is a hybrid if direction stays on `/api/rates`.

---

## 7. WalletMinBill = 0 allowed?

**Tag**: BUSINESS (صادق)

**Context**: C6: `walletMinBillToman` must be `>= 0`, and whether 0 is allowed follows this question. Upper bound MaxToman. Failed PR51 form allowed 0; review rr-heads B-3 flagged a 0-threshold inconsistency. O12/B8: exact only when strictly < WalletMinBill; equal rounds.

**Options**

- **A)** Allow 0 (threshold “always round wallet-like amounts”; equal-to-0 still rounds per B8).
- **B)** Require `>= 1` (reject 0 with catalog/reuse message per Q8).
- **C)** Allow 0 only when ApplyToWallet is false; otherwise `>= 1` (answer must confirm this coupling).

**Trade-off**: A matches old form; B avoids the B-3 inconsistency class; C is more product logic in validation.

---

## 8. Persian messages for new rejections

**Tag**: BUSINESS (صادق)

**Context**: C7 forbids inventing Persian. Existing catalog candidates (confirmed):

- `invalid_money` → «مبلغ را درست وارد کنید.» (`BillingExceptionUserMessages.cs:67`)
- `invalid_rounding` → «گام گرد کردن باید بیشتر از صفر باشد.» (`BillingExceptionUserMessages.cs:76`)
- `forbidden` → «شما اجازهٔ این کار را ندارید.» (`BillingExceptionUserMessages.cs:36`) — already locked by C4 for 403

New reject cases may include: bad boolean, missing field, bad WalletMinBill, bad direction (if writable).

**Options**

- **A)** Reuse only existing sentences: type/MaxToman → `invalid_money`; step ≤ 0 → `invalid_rounding`; bad direction → `invalid_rounding`; missing/bad boolean/WalletMinBill floor → `invalid_money` (or `invalid_rounding` where بن maps in implement — same Persian only).
- **B)** Reuse step/money as in A; صادق supplies **exact** new Persian + code names for bad boolean / missing field / WalletMinBill (agent must not draft beyond what صادق writes).
- **C)** صادق supplies a full code→Persian table for every new rejection (agent must not invent).

**Trade-off**: A ships without new copy; B/C need Ui-Ux/صادق before implement.

---

## 9. No-op save (identical values)

**Tag**: BUSINESS (صادق)

**Context**: C8: successful save that changes at least one value logs once; no-op save behaviour is this question. Review proposes: no entry. Contrast: cafe settings always audits (`OperatorShiftCloseService.cs:94–98`) even without change detection; panel IP lock stages every update (`PanelLoginIpLockSettingsService.cs:35–43`).

**Options**

- **A)** No audit row on no-op (review proposal; matches C8 wording “changes at least one value”).
- **B)** Always write one audit row with identical before/after.
- **C)** No audit row on no-op, and return 200 with current settings (same as A) vs 200 with an explicit `unchanged: true` flag (answer must pick response shape if choosing C).

**Trade-off**: A keeps audit_log meaningful; B matches cafe.settings noise; C needs a response-contract choice.

---

## 10. O14.1 live read wiring in S51-09

**Tag**: TECHNICAL (بن)

**Context**: C9 requires a service live read of the rounding settings row for payment-time use. Session bills today use the session-start snapshot (`OperatorBillService.cs:89–91`, `:644` via compute). Switching now can change amounts for sessions started before a step change and touches S51-11 files. Catalog already has unused `stale_rounding_preview` (`BillingExceptionUserMessages.cs:122`).

**Options**

- **A)** **Helper only**: add live read on `RoundingSettingsService`; do **not** switch session bill preview/confirm in this PR (wire in S51-11). Payment regression still proves defaults/non-default flags do not change amounts.
- **B)** Switch session bill preview/confirm to the live row now; prove with C1 defaults every preview/confirm/invoice amount equals main; accept that mid-session step changes affect open sessions.
- **C)** Switch to live row **and** introduce stale-preview detection using existing `stale_rounding_preview` message (widens scope; must still prove default-path equality).

**Trade-off**: A keeps C11 allow-list smallest; B delivers O14 earlier with amount-proof burden; C is largest and overlaps S51-11.

---

## 11. Two writers of Step/Direction

**Tag**: TECHNICAL (بن)

**Context**: `PUT /api/rates` can change step/direction without manager check and audits `rate.change` with new step only, no before (`RateConfigService.cs:95`). S51-09 adds a PA-8 before/after writer. C10: existing `/api/rates` path keeps its behaviour unless this clarify changes consistency rules.

**Options**

- **A)** Keep `PUT /api/rates` behaviour **byte-identical** (including audit shape and no manager gate). S51-09 API is the PA-8 path; document dual writers.
- **B)** Keep `/api/rates` able to change step/direction, but upgrade its audit to PA-8 before/after when step/direction change (may touch `RateConfigService` — confirm allow-list exception in answer).
- **C)** Keep `/api/rates` for rates lines only; step/direction writes on `/api/rates` start returning 400 directing clients to the new settings route (breaking for any client still sending rounding fields).

**Trade-off**: A is safest for C10; B improves audit consistency but expands file touch; C is a breaking change.

---

## 12. JSON / CLR field names

**Tag**: TECHNICAL (بن)

**Context**: C3 lists conceptual fields; failed PR51 used `enabled`, `stepToman`, `direction`, `applyToWallet`, `walletMinBillToman`, `allowWalletShortBalanceDebt`. Criteria also says `roundingEnabled` as an alternate for enabled. Entity today uses `StepToman` / `Direction` (`Entities.cs:459–466`).

**Options**

- **A)** Wire JSON: `enabled`, `stepToman`, `direction`, `applyToWallet`, `walletMinBillToman`, `allowWalletShortBalanceDebt` (failed PR51). CLR/DB names follow the same words (e.g. `Enabled` or `RoundingEnabled` — بن picks one consistent pair in the answer if A).
- **B)** JSON `roundingEnabled` instead of `enabled`; short-remainder `allowWalletShortBalanceDebt`; include `direction` on GET (and write per Q5).
- **C)** بن supplies an exact JSON property table + CLR/DB column names in the answer (agent must not invent names beyond options).

**Trade-off**: A maximises continuity with failed PR51; B matches “RoundingEnabled” migration naming; C is authoritative if product wants Persian-facing docs to use other English keys.

---

## 13. Concurrency (two managers saving at once)

**Tag**: TECHNICAL (بن)

**Context**: No row version / ETag on `branch_rounding` today. Other singleton settings use last-write-wins.

**Options**

- **A)** Last write wins (acceptable; no concurrency token).
- **B)** Add a concurrency token / `rowVersion` and return 409 on conflict (extra column → must fit C2 “no other table changes” carefully — only if answer explicitly widens C2 via coordinator, else not offered as silent scope break).
- **C)** Last write wins, but require clients to send an `expectedUpdatedAt` / etag in a later slice (FOLLOW-UP); S51-09 stays A.

**Trade-off**: A matches existing singletons and C2; B needs criteria/scope change; C defers optimistic concurrency.

---

## 14. Exact audit `Action` string for PA-8 rounding settings

**Tag**: TECHNICAL (بن)

**Context**: C8 requires an action for rounding settings but does not name it. Precedents: `cafe.settings`, `panel_login_ip_lock.settings_changed`, `rate.change`, failed PR51 `rounding.settings`. Actor is already on `AuditLogEntry.ActorUserId` via `AuditService.Stage` (`DomainServices.cs:32–40`); panel IP lock also duplicates `actorUserId` inside DetailsJson.

**Options**

- **A)** `rounding.settings` with DetailsJson `{ before, after }` (failed PR51; actor via column only).
- **B)** `rounding.settings` with DetailsJson `{ actorUserId, before, after }` / `{ previous, current }` mirroring panel IP lock.
- **C)** Ben-named string distinct from `rate.change` (exact string in the answer), with before/after of every field.

**Trade-off**: A/B keep one recognizable action; C avoids collision with any future `rate.change` enrichment (Q11-B).

---

## 15. Direction string case when stored via S51-09

**Tag**: TECHNICAL (بن)

**Context**: `/api/rates` stores direction **as sent** (`RateConfigService.cs:74`) while validating case-insensitively. `BuildRounding` compares with `OrdinalIgnoreCase` for `"Down"`. Seed uses `"Up"`.

**Options**

- **A)** Store as sent (same as `/api/rates`).
- **B)** Normalize to canonical `"Up"` / `"Down"` before store.
- **C)** Reject any casing other than exact `"Up"` / `"Down"` (stricter than `/api/rates`).

**Trade-off**: A stays consistent with existing writer; B makes GET stable; C is strictest API hygiene.

---

## 16. `stale_rounding_preview` when Q10 switches (or not)

**Tag**: TECHNICAL (بن)

**Context**: Message exists (`BillingExceptionUserMessages.cs:122`) with **no caller** on main. If Q10-A (helper only), detection is naturally deferred. If Q10-B/C, whether S51-09 must emit this code is unclear.

**Options**

- **A)** Do **not** introduce stale-preview detection in S51-09 regardless of Q10 (leave message unused; S51-11 owns it).
- **B)** Only if Q10 is B or C: compare preview token / stored step+direction to live row and return `stale_rounding_preview` when mismatched.
- **C)** Always add a preview token on bill preview responses in S51-09 (larger contract change; FOLLOW-UP unless بن explicitly wants it here).

**Trade-off**: A keeps scope smallest; B ties to Q10; C is a contract expansion.

---

## 17. EF migration class / name

**Tag**: TECHNICAL (بن)

**Context**: AGENTS.md: at most one EF migration per PR, named after the spec ID. Latest on main: `20261216201505_008S51ShowErrorCode`. Feature **dir** is `011-s51-09-rounding-settings` (011 avoids Lane 1 `010` collision); product id is **S51-09**.

**Options**

- **A)** Name after SpecKit dir number: `011S51RoundingSettings` / `_011S51RoundingSettings`.
- **B)** Name after product slice: `009S51RoundingSettings` (S51-09) even though feature dir is 011.
- **C)** Ben-exact migration class name string in the answer (agent must not invent).

**Trade-off**: A matches folder numbering; B matches product id S51-09; C removes ambiguity.
