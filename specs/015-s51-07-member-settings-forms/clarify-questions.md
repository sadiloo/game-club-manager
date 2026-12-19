# /speckit.clarify — 015-s51-07-member-settings-forms

**Feature dir**: `specs/015-s51-07-member-settings-forms`  
**Spec**: `spec.md` § Clarifications — **answers locked** (Q1–Q14; see attributions/timestamps there).  
**Round**: clarify complete. This file remains the question roster; do **not** edit options to “pick” winners here.

LOCK-1 criteria C1–C13 are frozen except open slots filled by Q1–Q14 (see `spec.md` amend table). Nothing here adds further criteria.

**Sources**: LOCK-1 clarify candidates Q1–Q8 + ambiguities found on `main` `09dd0f10` during Stage 1 inspection (`app.js`, `cp-layer.js`, `index.html`, `OpeningBalanceMath.cs`, `OperatorMemberServices.cs`, `OperatorStrictMoneyJson.cs`, `Levels.cs`, `BillingExceptionUserMessages.cs`, `OperatorPanelE2eTests.cs`, pinned Ui/Ux v2.8).

**Settled (do not re-ask)** — see `spec.md` § Settled: F16 / `pcInternetConfirmToggle` out of scope; Track P zero C#/Billing/CI/`package*.json`; canonical F10–F14/F17 numbering; locked §11 Persian when already cited in C3–C8; F4 radios non-regression; SHF-11 undisturbed; mutants after plan.

Any new user-visible Persian sentence or copy choice is **BUSINESS** / **PERSIAN UI COPY**.

---

## BUSINESS (صادق via بن)

### Q1. F17 — `O3` vs Ui/Ux spec v2.8 (float required / default / toast)

**Tag**: BUSINESS (صادق)

**Context**: **O3** (`RULINGS.md`, t778s3003) says shift open float is **required** with **default `0`** («تنخواه الزامی است و پیش‌فرضش ۰ است»). Ui/Ux v2.8 §9 F17 (lines 955–963) says float is **optional** (`required: false`), **empty default**, helper `"خالی یعنی ۰ تومان."`, empty submits `0`, **no toast**. Today's `app.js:2079–2084` uses `window.prompt(..., "0")` and `raw || "0"` (cancel opens with `0`). LOCK-1 **C8** defers to this ruling.

**Options**

- **A)** **Ui/Ux v2.8**: empty start, `required: false`, helper `"خالی یعنی ۰ تومان."`, empty → `{ openingFloatToman: 0 }`, success → `refreshShiftState` **without** toast.
- **B)** **`O3`**: prefilled `"0"` with `selectOnFocus`, `required: true`, empty rejected inline (locked §4.2 empty money sentence); success → `refreshShiftState` (toast yes/no still needs Ben if not stated — default **no toast** unless Ben names one from §11).
- **C)** صادق supplies a different exact rule + any exact Persian helper/error/toast sentences (agent must not invent).

**Recommended default**: **A** (matches pinned v2.8 F17 + C8 “no toast” reading of v2.8).

**Trade-off**: A matches the Ui/Ux pin and avoids inventing toast copy; B matches owner ruling O3 but needs empty-reject copy already locked in §4.2; C only if neither document wins.

---

### Q2. F13 — Jalali birth year bounds

**Tag**: BUSINESS (صادق)

**Context**: `SPLIT-PROPOSAL.md` states `1300–now`. Spec v2.8 states "4-digit year". Shipped `cpJalaliIsValidDate` (`cp-layer.js:148–158`) accepts `1000..9999`. Server `PersianCalendar` accepts any valid year. `DEFECTS.md` `U18/D9` flagged a past max-birth-year bug. LOCK-1 **C6** defers year range to this ruling.

**Options**

- **A)** Enforce `1300 <= year <= currentJalaliYear` (computed in **Asia/Tehran**); out-of-range → shared `"تاریخ درست نیست."` (no new sentence).
- **B)** Any **4-digit** year (`1000..9999`) that exists in `PersianCalendar` / `cpJalaliIsValidDate` (matches shipped helper).
- **C)** صادق supplies exact min/max (and timezone if not Tehran) + whether out-of-range reuses `"تاریخ درست نیست."` or a different locked sentence (agent must not invent).

**Recommended default**: **A** (matches SPLIT + closes U18-style future-year slip).

**Trade-off**: A is product-safer for birth dates; B is simpler and matches current helper; C if cafe needs a different window.

---

### Q3. F10 — `debtToman = 0` handling

**Tag**: BUSINESS (صادق)

**Context**: Spec v2.8 states «صفر در «بدهی» یعنی «نفرست»» (omit `debtToman` when `0`, matching `U16` "no 0-toman debt line"). `OpeningBalanceMath.ResolveMoneyPlan` treats `debtToman: 0` like no debt (`realDelta` from `realToman` or `0`). LOCK-1 **C3** sends positive `debtToman` and omits blanks; defers `=== 0` to this question.

**Options**

- **A)** **Omit** `debtToman` from POST when empty **or** `0`. If only `debtToman = 0` was entered and the other three fields are empty → `"دست‌کم یک خانه را پر کنید."`, 0 POSTs.
- **B)** **Send** `debtToman: 0` when the operator explicitly typed zero (empty still omitted).
- **C)** صادق supplies a different exact omit/send rule (agent must not invent).

**Recommended default**: **A** (matches v2.8 / U16).

**Trade-off**: A avoids a useless 0 debt line; B preserves “I typed zero” literally but is a no-op on the server today.

---

### Q6. F10 post-success feedback & F13 `!linked` messaging

**Tag**: BUSINESS (صادق) for toast / F13 message choice; TECHNICAL (بن) only if Ben chooses “literal C3/C6 with no new Persian”

**Context**: Spec v2.8 §9 F10: success → `refreshWalletBalance`, **no toast**. Today's F10 has no toast. F13 today (`app.js:2009`) silently returns when unlinked; F10 uses `showError("عضو پیوسته نیست.")` (`:1970`). C6 says open **no sheet** and 0 requests when unlinked, but does not name `showError`. Invented Persian = defect.

**Options**

- **A)** F10: **no toast** (v2.8); F13 `!linked`: **silent return** (match today's `app.js:2009` / literal C6).
- **B)** F10: **no toast**; F13 `!linked`: same `showError("عضو پیوسته نیست.")` as F10 (harmonize linked-customer UX; reuse existing string — not invented).
- **C)** صادق names whether F10 gets a toast (exact §11 sentence or none) **and** exact F13 unlinked behaviour/copy (agent must not invent a new toast).

**Recommended default**: **B** (no F10 toast per v2.8; reuse existing F10 unlinked string for F13).

**Trade-off**: A is minimal/literal; B improves consistency without new copy; C if a toast for F10 is desired.

---

### Q13. `#mgrLadderBtn` visible label — drop `(JSON)`?

**Tag**: BUSINESS / PERSIAN UI COPY (صادق)

**Context**: `index.html:242` button text is `جدول سطح‌ها (JSON)`. Locked §11 / C7 title is `جدول سطح‌ها` (no JSON). After F14 leaves the JSON prompt, the `(JSON)` suffix is misleading. Changing the button label is a user-visible Persian/UI copy change inside the Track P allow-list (`index.html`).

**Options**

- **A)** Change button label to **`جدول سطح‌ها`** (exact §11 / C7 title; drop ` (JSON)`).
- **B)** **Leave** `جدول سطح‌ها (JSON)` unchanged this slice (sheet title still `جدول سطح‌ها`).
- **C)** صادق supplies the **exact** button label string (agent must not draft further alternatives).

**Recommended default**: **A** (matches locked title; removes obsolete JSON hint).

**Trade-off**: A is clearer; B is zero copy churn; C if a different label is wanted.

---

### Q14. F10 — gift + debt both `> 0`

**Tag**: BUSINESS (صادق)

**Context**: Server on this base **allows** opening with both `giftToman > 0` and `debtToman > 0` (S51-08 clarify Q1=A; `OpeningBalanceMath` only blocks non-zero `realToman` with `debtToman > 0`). LOCK-1 **C3** blocks real+debt and negative gift, but is silent on gift+debt. Ui/Ux F10 does not add a gift+debt client rule.

**Options**

- **A)** **Allow** gift+debt together in the UI (match server / S51-08 Q1=A); only real+debt and format rules from C3.
- **B)** **Block** in UI when both `giftToman > 0` and `debtToman > 0` with a Persian inline error — **only if** صادق supplies the **exact** sentence (none is locked in C3/§11 for this combo; agent must not invent).
- **C)** صادق supplies a different exact rule + exact Persian error (or confirms A).

**Recommended default**: **A** (matches server; no new Persian).

**Trade-off**: A needs no new copy and matches S51-08; B needs authoritative Persian before implement.

---

## TECHNICAL (بن)

### Q4. F12 birthday percent upper bound

**Tag**: TECHNICAL (بن)

**Context**: LOCK-1 **C5** already requires UI `min: 0, max: 100` with `"درصد باید بین ۰ و ۱۰۰ باشد."` matching `OperatorStrictMoneyJson.ParseBirthdayPercent` (`invalid_cap`, B2/U10). Older Ui/Ux v2.8 F12 prose said the server had no bound and UI should not cap — **stale vs this base** (S51-03). Confirm implement follows C5 / server, not the stale note.

**Options**

- **A)** **Enforce `0..100`** in UI per C5 / `ParseBirthdayPercent` / locked range sentence (stale v2.8 “unbounded” note ignored for this slice).
- **B)** **No upper bound** in UI (literal old v2.8 note); rely on server `invalid_cap` — would conflict with C5 unless LOCK-1 is amended.
- **C)** بن names a different exact UI bound + which locked error sentence applies; agent must not invent.

**Recommended default**: **A** (matches C5 and live server).

**Trade-off**: A is consistent with S51-03; B only if criteria are revised.

---

### Q5. F11 & F13 prefill without GET

**Tag**: TECHNICAL (بن)

**Context**: On `09dd0f10` there is **no** `GET …/settings/debt-floor` and **no** customer-birthday GET (wallet DTO omits birth). Track P **forbids** C# edits. Spec v2.8 says “if current value available, prefill” / “if birth exists, prefill”. C4/C6 do not require prefill when no API exists.

**Options**

- **A)** F11 and F13 **start empty** (no prefill) this slice; document that prefill waits for a future non-Track-P endpoint.
- **B)** Prefill only if a **read-only value is already in client memory** from some existing payload (Ben names exact source fields); otherwise empty. Still zero new C# endpoints.
- **C)** بن requires adding GET endpoints — **out of Track P**; would need a separate server slice / LOCK-1 change (not silently in S51-07).

**Recommended default**: **A** (strict Track P; matches “no GET” fact).

**Trade-off**: A is safest for C10; B only if a real in-memory source exists; C is a different PR.

---

### Q7. F14 `cp-layer` hosting & CSS

**Tag**: TECHNICAL (بن)

**Context**: C7 requires F14 inside cp-layer chrome (panel/scrim/focus-trap/history/busy/scroll-lock) with desktop table / mobile cards. Today's `cpForm` is flat fields only. C10 allows minimal `index.html` CSS for F11/F13/F14. Confirm API shape so implement does not invent a third host.

**Options**

- **A)** Add a reusable **`cpCustom` / `cpDialog` host** in `cp-layer.js` (caller supplies body mount + primary/cancel/busy wiring) and scoped CSS classes `.cp-ladder-*`, `.cp-date-row`, `.cp-neg-prefix` (and F11 sign / F13 row as needed) in `index.html` only.
- **B)** **Extend `cpForm` only** with new field kinds / slots (no separate `cpCustom`); still add the same scoped CSS as needed.
- **C)** بن names an exact host API + exact CSS class list that still satisfies C7/C10; agent must not invent a third shape.

**Recommended default**: **A** (keeps flat `cpForm` simple; isolates F14 complexity).

**Trade-off**: A is clearer separation; B fewer entry points but denser `cpForm`; C if Ben wants a specific name.

---

### Q8. F12 `anchor` fallback & hidden fields

**Tag**: TECHNICAL (بن)

**Context**: C5 / v2.8: when `windowKind` is `birth_month` or `exact_day`, PUT still sends `windowDays` and `anchor` because the endpoint requires all four fields. Confirm fallbacks and whether switching back to `day_window` restores values into visible controls.

**Options**

- **A)** When `windowKind !== "day_window"`, submit `cur.windowDays ?? 1` and `cur.anchor || "on_and_after"` from the GET payload (or those defaults if missing). Switching to `day_window` **restores** those values into the visible controls.
- **B)** Same submit fallbacks as A, but switching to `day_window` **resets** visible `windowDays`/`anchor` to empty / first radio (does not restore).
- **C)** بن names exact fallback values + restore/reset behaviour; agent must not invent.

**Recommended default**: **A** (matches C5 wording and v2.8 “previously loaded”).

**Trade-off**: A preserves operator intent; B is simpler but loses day-window edits when toggling kinds.

---

### Q9. F14 add-row defaults — C7 “blank” vs v2.8 last+1 / percent 0

**Tag**: TECHNICAL (بن)

**Context**: LOCK-1 **C7** says add row appends a **new blank row** and focuses `نام سطح`. Ui/Ux v2.8 F14 says new row gets empty name, `minimumLifetimeHours = last+1` (or `0` if empty table), and `discountPercent = 0` (PR behaviour). These conflict for hours/percent initial values.

**Options**

- **A)** **Literal C7**: all three cells blank; focus name.
- **B)** **Literal v2.8**: name blank; hours = last row hours + 1 (or `0` if none); percent = `0`; focus name.
- **C)** بن names exact defaults for name/hours/percent on add; agent must not invent.

**Recommended default**: **B** (matches pinned Ui/Ux editor UX; still focuses name).

**Trade-off**: A matches C7 wording strictly; B matches v2.8/PR affordance; if B wins, treat it as the C7 add-row clarification (not a silent criteria rewrite).

---

### Q10. F14 dialog width & layout breakpoint

**Tag**: TECHNICAL (بن)

**Context**: C7 / v2.8: desktop **560px** dialog at **≥768px**; mobile cards at **<768px**. Shipped cp-layer chrome uses **600px** sheet/dialog switch and desktop width `min(440px, …)` (`index.html:46–63`, S51-04 Q1 A). Widening only F14 vs changing global chrome affects C9 non-regression.

**Options**

- **A)** **F14-only** wide host: F14 uses **560px** at **≥768px** and cards below 768; other forms keep 600/440 chrome unchanged.
- **B)** Reuse **global 600px** breakpoint; F14 still targets **560px** width on desktop (≥600), cards below 600 (deviate from C7’s 768 number but keep 560 width).
- **C)** بن names exact breakpoint + width matrix that still satisfies C7 intent without regressing S51-04/05/06; agent must not invent.

**Recommended default**: **A** (honours C7/v2.8 numbers without changing global chrome).

**Trade-off**: A is criteria-faithful and scoped; B less CSS branching but weaker vs C7’s 768; C if a house breakpoint standard is preferred.

---

### Q11. Server-error Persian — §5.6الف vs catalog (no C# edits)

**Tag**: TECHNICAL (بن); becomes **PERSIAN UI COPY** if Ben chooses sheet strings that differ from both catalog and already-locked §5.6الف / §11

**Context**: Ui/Ux §5.6الف lists preferred sheet strings (e.g. `invalid_floor` «سقف نسیه باید صفر یا منفی باشد.»; `invalid_date` «تاریخ درست نیست.»; `invalid_level` without leading «سطح یا…»; `invalid_opening` English-variant branching). On `09dd0f10`, `BillingExceptionUserMessages` already returns **different** Persian for several codes, and `api()` + `normalizeLayerError` show that Persian as-is. There is **no** `ERROR_MAP` in shipped `cp-layer.js`. Track P forbids C# catalog edits. S51-06 locked **Q11 A = no ERROR_MAP port** for bill forms.

**Options**

- **A)** **No new ERROR_MAP** this slice: rely on server catalog Persian via `api()` + `normalizeLayerError` (same as S51-06). Client-side validation uses locked C3–C8 / §11 strings; server fall-through shows catalog text.
- **B)** Add a **minimal client map** only for F10–F14/F17 codes that C2 must show inside the sheet, using **exact** §5.6الف / §11 sentences already pinned (no invented Persian); catalog still used for unmapped codes.
- **C)** بن names exact per-code display rule (catalog vs §5.6الف vs pass-through) without C# edits; agent must not invent strings.

**Recommended default**: **A** (Track P + prior S51-06 precedent; client validation already covers the common cases).

**Trade-off**: A avoids copy forks and scope creep; B matches Ui/Ux sheet table more closely but duplicates strings; C if Ben wants a hybrid list.

---

### Q12. F12 GET failure surface

**Tag**: TECHNICAL (بن)

**Context**: C5 requires GET birthday settings before/on open; if GET fails, do not open a broken form / “shows error cleanly”. Today's handler never GETs. `showError` paints `#error` unless layer is busy (`app.js:91–97`). Confirm the exact failure UX.

**Options**

- **A)** On GET failure: **do not open** the sheet; surface via existing page `showError` with the `api()` Persian/`normalize` message (no new sentence).
- **B)** Open sheet in a **load-error** state (like F14) with inline error + retry; primary disabled until GET succeeds.
- **C)** بن names exact open/not-open + error chrome; agent must not invent Persian.

**Recommended default**: **A** (smallest; matches “do not open a broken form”).

**Trade-off**: A is simple; B matches F14 load-error pattern but is more UI; C if a toast/page hybrid is required.

---

## End of roster

**Q1–Q8**: from locked `criteria.md` clarify candidates.  
**Q9–Q14**: new ambiguities verified on `main` `09dd0f10` during Stage 1 inspection.

**Answers locked** in `spec.md` § Clarifications (2026-12-19 Tehran). Do not change option text above. Next: `/speckit.implement` only after `APPROVED: implement specs/015-s51-07-member-settings-forms` + review-locked mutants.
