# /speckit.clarify — 010-s51-04-cp-layer (unanswered)

**Feature dir**: `specs/010-s51-04-cp-layer`  
**Spec**: `spec.md` (draft until answers land in § Clarifications)  
**Round**: clarify — **do not answer here**. Only صادق answers **BUSINESS**; بن answers **TECHNICAL**. Record verbatim answers (msg id + time) into `spec.md` § Clarifications in a later turn.

LOCK-1 criteria C1–C17 are frozen. These questions only choose values C1–C17 leave open (breakpoint, copy, toast lifetime, error mapping, Jalali scope, tests, wiring). Nothing here adds or weakens a criterion. Agent must not pick an option.

Any new user-visible Persian sentence or copy choice is **BUSINESS**.

---

## 1. Breakpoint: 600 px vs 768 px

**Tag**: TECHNICAL (بن)

**Context**: C1 leaves the sheet↔dialog breakpoint to clarify. Conflict on the pinned sources:

- **600 px** — OQ-1, SPLIT-PROPOSAL S51-04, بن's brief
- **768 px** — Ui/Ux v2.8 §3.1 and §7 («کمتر از 768» = phone bottom sheet; «از 768 به بالا» = centred dialog)

**Options**

- **A)** **600 px** — below 600 = bottom sheet; ≥ 600 = centred dialog (OQ-1 / SPLIT-PROPOSAL).
- **B)** **768 px** — below 768 = bottom sheet; ≥ 768 = centred dialog (Ui/Ux v2.8 §3.1 / §7).
- **C)** Ben names a third numeric breakpoint (exact integer px) that overrides both; agent must not invent one.

**Trade-off**: A matches the S51 split brief; B matches the pinned visual spec and §7 table; C only if neither document wins.

---

## 2. Copy for cancel-bill, delete-game, and queue-reject danger confirms

**Tag**: BUSINESS (صادق)

**Context**: C13 locks **force-logout** copy to F19. Ui/Ux v2.8 gives **no** title/body/confirmLabel for:

- «لغو صورتحساب» (`#cancelBillBtn`, `app.js:1351–1356`)
- «حذف» game title (`ss14DeleteManagerTitle`, `app.js:2784–2792`)
- «رد» in pending queues (C2C + wallet; see Q3)

Invented Persian = defect. Today there is no confirm text — only the button labels above and shared «انصراف».

**Options**

- **A)** **Label-only reuse**: for each flow, title = today's exact button label + «؟»; body empty; confirmLabel = today's exact button label; cancelLabel = «انصراف». No new sentences beyond adding «؟» to the existing label.
- **B)** صادق supplies **exact** Persian `title`, `body` (may be empty), and `confirmLabel` for each of the three families (cancel-bill, delete-game, queue-reject). Agent must not draft alternatives beyond what you write.
- **C)** Defer cancel-bill / delete-game / queue-reject **copy** to a follow-up topic, but still ship the danger-confirm **behaviour** in S51-04 using option A temporarily until B is answered — **only if** صادق explicitly chooses C (otherwise do not ship invented or temporary copy).

**Trade-off**: A reuses visible button strings; B is authoritative product copy; C blocks or soft-ships copy.

---

## 3. Does «رد در صف‌ها» cover both pending card-to-card and pending wallet top-up rejects?

**Tag**: TECHNICAL (بن) — product scope of C13 reject confirms; copy still BUSINESS via Q2

**Context**: C13 names «رد» in the pending card-to-card **and** pending wallet top-up queues. Brief Q3 asks whether that coverage is intentional.

Evidence on main:

- C2C reject: `app.js:974–977` → `POST /api/operator/payments/{id}/reject`
- Wallet pending reject: `app.js:1397–1400` → `POST /api/operator/members/wallet/pending/{id}/reject`
- Shared guard: `bindPendingListAction` `app.js:907–951`

**Options**

- **A)** **Both queues** get danger confirms in S51-04 (literal C13 reading).
- **B)** **Card-to-card only** in S51-04; wallet pending «رد» stays one-click as today → wallet reject confirm becomes FOLLOW-UP.
- **C)** **Wallet pending only** in S51-04; C2C «رد» stays one-click → C2C reject confirm becomes FOLLOW-UP.

**Trade-off**: A matches LOCK-1 text; B/C narrow if product meant one queue.

---

## 4. Error toast lifetime

**Tag**: TECHNICAL (بن) — unless Ben chooses new operator-visible copy, then BUSINESS

**Context**: C15 locks Success toast ~4 s + tap-to-dismiss + replace-not-queue. Error lifetime is open:

- **OQ-23**: error stays until the next user action or manual close
- **Ui/Ux v2.8 §5.7**: every toast lasts 4 s (tap closes earlier)

**Options**

- **A)** **Sticky error (OQ-23)**: Error toast stays until tap/close **or** until any subsequent user action that replaces/dismisses it; Success/Info stay ~4 s.
- **B)** **Uniform 4 s (§5.7)**: Error toast also auto-dismisses after ~4 s (tap still closes earlier); replace-not-queue still applies.
- **C)** Error auto-dismisses after a Ben-named duration other than 4 s (exact ms/s in the answer); Success stays ~4 s.

**Trade-off**: A keeps errors visible for ops; B matches the visual spec's single toast rule; C custom.

---

## 5. Busy + Back: keep / re-push the layer history entry?

**Tag**: TECHNICAL (بن)

**Context**: C9d — Back during busy neither closes the layer nor leaves `/operator/`, and leaves **no dead entry** afterwards (U8). C6 — Back does nothing while busy. Mechanism is unspecified.

Ui/Ux §5.4: open → `history.pushState`; dismiss via buttons → `history.back()` with a guard flag.

**Options**

- **A)** **Re-push on busy Back**: while busy, `popstate` is intercepted and the layer **immediately `pushState`s again** so after busy ends one Back still cancels the layer; no dead entry remains.
- **B)** **Ignore popstate while busy without re-push**, then on busy-end **reconcile** history (push or replace) so one Back cancels and no dead entry remains — exact reconcile algorithm named by بن in the answer.
- **C)** **ReplaceState-only open** (no extra entry while busy can fire) — only if بن confirms this still satisfies C9a (open adds exactly one entry) and C9d; agent must not invent a scheme that drops C9a.

**Trade-off**: A is the common pattern matching §5.4 spirit; B more flexible; C risks fighting C9a unless carefully designed.

---

## 6. Pairing-code alert and Back (normal layer under C9?)

**Tag**: TECHNICAL (بن)

**Context**: C14 — pairing success is `cpAlert` Info until user closes («بستن», close, Esc, scrim, Back). C9 applies to layers; C9f says toasts never take history. Confirm the info box is a **normal layer**.

**Options**

- **A)** **Yes — normal layer**: opening the pairing `cpAlert` adds exactly one history entry; Back closes it as cancel/dismiss; dismiss paths remove the entry (full C9).
- **B)** **No history entry** for Info alerts (including pairing); Back with the alert open leaves `/operator/` behaviour unchanged as if no layer — **only if** بن explicitly weakens “Back” in C14 relative to C9 (agent must not assume).
- **C)** Pairing alert uses history like A, but **other** future Info alerts differ — بن lists which.

**Trade-off**: A is consistent with C9 + C14 mentioning Back; B would need an explicit C9 carve-out; C splits alert kinds.

---

## 7. Error text in the layer: raw `api()` message vs §5.6 mapping

**Tag**: TECHNICAL (بن) — if a new Persian fallback sentence is chosen, that sentence is BUSINESS for صادق

**Context**: C7 — Persian server messages shown as they are; SHOW_CODE unchanged; if English can reach the layer, no English is shown (mechanism open).

- Ui/Ux §5.6 / §5.6الف: map `err.code` via table; unknown + English → generic «کار انجام نشد. دوباره تلاش کنید.»; English only to `console`
- Main after S51-02: `api()` already surfaces Persian `message` (+ optional SHOW_CODE suffix `formatOperatorErrorDisplay`, `app.js:98–102`, `:142–144`)

**Options**

- **A)** **Pass-through**: show exactly what `api()` / thrown `err.message` produces today (including SHOW_CODE suffix when on). If the string is detected as English-only, show a **existing** Persian string already on main (name the exact string in the answer) or the §5.6 generic if بن confirms that string is already product-approved — do not invent.
- **B)** **Apply §5.6الف mapping** inside the layer (code → table text; Persian server message when code unmapped; English never shown). SHOW_CODE suffix behaviour: بن says whether the mapped text still appends `(کد: …)` when the setting is on.
- **C)** Hybrid: pass-through when `err.message` is Persian; only when English/unknown, use §5.6 generic (and optionally log English). SHOW_CODE as today on the Persian path.

**Trade-off**: A minimises client dictionaries; B matches the Ui/Ux form client; C is middle ground.

---

## 8. Jalali helpers: leap/day-count only vs client Jalali↔Gregorian conversion

**Tag**: TECHNICAL (بن)

**Context**: C11 requires pure leap-year/day-count helpers matching `.NET PersianCalendar.IsLeapYear` (U11). Today conversion is a **server** call (`jalaliToGregorian` / `gregorianToJalali`, `app.js:1742–1747`). Money-form date UIs that need conversion are out of S51-04 scope.

**Options**

- **A)** **Leap/day-count (+ month length / year digits) only** in S51-04. Leave `jalaliToGregorian` / `gregorianToJalali` as server calls. Conversion move = FOLLOW-UP.
- **B)** **Also move Jalali↔Gregorian conversion to pure client helpers** in `cp-layer.js` in S51-04, and switch existing `app.js` call sites to the client helpers (still no money-form UI migration).
- **C)** Ship conversion helpers in `cp-layer.js` but **do not** switch existing `app.js` call sites in this slice (dead API until a later topic).

**Trade-off**: A matches minimal C11 reading; B removes network for dates now; C prepares API without behaviour change at call sites.

---

## 9. May S51-04 add C# wrappers + Playwright test files under `tests/GameClub.Server.Tests`?

**Tag**: TECHNICAL (بن)

**Context**: C16/C17 allow tests (`Scripts/*.mjs`, C# wrappers, Playwright). Harness already exists: `NodeScriptRunner.cs`, e.g. `S51_02_OperatorErrorsJsTests.cs`; Playwright in `OperatorPanelE2eTests.cs`. Q9 asks permission to **add** new test files (tests only, no product C#).

**Options**

- **A)** **Yes** — add new `*.mjs` selftests, new `*Tests.cs` NodeScriptRunner wrappers, and new or extended Playwright tests under `tests/GameClub.Server.Tests/` as needed for C17. No product C#. No `package.json` change unless a separate answer allows it.
- **B)** **mjs + extend existing Playwright files only** — new selftests + wrappers OK; Back/history and F4 updates must live inside existing `OperatorPanelE2eTests.cs` (or named existing files), no new Playwright `*Tests.cs`.
- **C)** **mjs selftests + wrappers only** — Chromium Back/history proof deferred to FOLLOW-UP (would leave C17 phone/desktop Back tests unmet unless بن redefines C17 proof venue).

**Trade-off**: A fully enables C17; B limits file sprawl; C conflicts with C17 unless criteria change.

---

## 10. cpToast production call sites in S51-04

**Tag**: TECHNICAL (بن)

**Context**: C15 requires shipping `cpToast`. C16 keeps money forms (including F03 success `window.alert` at `app.js:544`) and leaves `#pllSettingsSaved` unchanged unless the spec says so. On main there is **no** other generic toast call site in the non-money allow-list.

**Options**

- **A)** **API + tests only** — implement `cpToast` and prove it in selftests; **no** production `app.js` call site wired in S51-04.
- **B)** Wire **pairing-code success** to also `cpToast` Success (in addition to or instead of staying on `cpAlert` only) — **conflicts with C14** unless بن explicitly says toast **plus** alert is required (agent must not assume).
- **C)** Migrate **`#pllSettingsSaved`** success text to `cpToast` Success and remove/hide the inline node — only if بن overrides C15's “not changed unless the spec says so” by answering C.

**Trade-off**: A matches non-money scope + C15 infrastructure; B/C need explicit product override.

---

## 11. FieldSpec / money-number field UI surface in S51-04

**Tag**: TECHNICAL (بن) — Persian validation sentences for money/number fields are BUSINESS if new

**Context**: C10 ships the **pure** money parser in `cp-layer.js` without changing `ss14ParseTomanInput`. Money **forms** are out of scope. Ui/Ux §8.1 still lists money/number FieldSpecs and §4.2 Persian validation messages. F4 needs radio list + checkbox, not money fields.

**Options**

- **A)** **Minimal UI**: S51-04 implements layer chrome + APIs needed for F4 / confirms / alert / toast / showError routing, plus **pure** money/number/Jalali helpers (C10–C11). Money/number **input widgets** and their under-field Persian messages wait for money-form slices.
- **B)** **Full FieldSpec now**: implement money/number/text/… field widgets + validation message display in `cp-layer.js` in S51-04 even without migrating money forms (messages must be existing Ui/Ux §4.2 strings or BUSINESS-supplied — no invention).
- **C)** Minimal UI **plus** money/number widgets, but validation failures surface only via reject-reason codes to tests/callers (no operator-visible Persian validation sentences in this slice).

**Trade-off**: A smallest and matches non-money slice; B front-loads form kit; C avoids copy but still builds widgets.

---

## 12. Pending «رد» confirm vs `bindPendingListAction` in-flight timing

**Tag**: TECHNICAL (بن)

**Context**: C13 — reject confirms must keep the existing in-flight/timeout guard (`bindPendingListAction`, `app.js:907–951`). Unspecified: when the guard starts relative to the danger confirm.

**Options**

- **A)** Click «رد» → open danger confirm **first** (no in-flight yet). On confirm → run the same `run(signal)` path / guard as today (disable row buttons, AbortSignal, timeout). Cancel → zero requests, row stays enabled.
- **B)** Click «رد» → enter in-flight / disable buttons **immediately**, then open confirm; cancel → clear in-flight and re-enable without request; confirm → request under the already-held guard.
- **C)** Replace `bindPendingListAction` for reject buttons with layer `onConfirm` busy/timeout only (C6), dropping the per-row `pendingRowInFlight` set for rejects — **only if** بن accepts behaviour change vs today's row-level guard.

**Trade-off**: A preserves “cancel never disables”; B prevents double-open while confirm is up; C shifts timeout UX to the layer.

---

## 13. F19 / F4 station display: which tile field is «نام ایستگاه» / row name?

**Tag**: TECHNICAL (بن) — if a new fallback Persian label is invented when name is empty, that label is BUSINESS

**Context**: C13 F19 title «خروج اجباری ⁨{نام ایستگاه}⁩؟». C12 rows show **name and id**. Grid DTO has both `id` and `name` (`OperatorGridService` / `OperatorBillService.cs:1062–1065`). Today's UI labels sessions with **`t.id`** only (`app.js:846–848`, `:1169`).

**Options**

- **A)** Use `tile.name` when non-empty; otherwise `tile.id` (no new words).
- **B)** Always `tile.id` (matches today's session label / tile title).
- **C)** Always `tile.name` (even if empty string — show empty); id still shown separately on F4 rows as C12 requires.

**Trade-off**: A safest for empty names; B matches current operator-visible station chrome; C matches “name” literally.

---

## 14. F4 “target error” code set that refreshes the destination list

**Tag**: TECHNICAL (بن)

**Context**: C12 — on a **target error code**, re-read grid, refresh list, show message above footer. Ui/Ux §5.6الف lists destination-ish codes: `same_station` / `transfer_type` / `inactive` / `target_unavailable` / `no_group` / `station_busy`, and separately session-ish `stale_version` / `session_busy` / … with a different Persian sentence.

**Options**

- **A)** Refresh list for the **destination set** exactly as §5.6الف F04 destination row: `same_station`, `transfer_type`, `inactive`, `target_unavailable`, `no_group`, `station_busy`. Session-ish codes close/refresh as today's transfer `finally refreshGrid()` without requiring in-sheet list rebuild beyond that.
- **B)** Refresh list for **every** non-OK transfer response (any `err.code` or any throw from the transfer `api()` call).
- **C)** بن supplies an exact allow-list of codes (table in the answer).

**Trade-off**: A matches Ui/Ux; B simplest; C precise product control.

---

## 15. Session panel + single scrim (C8) on main today

**Tag**: TECHNICAL (بن)

**Context**: C8 — “A form opened from the session panel adds no second scrim.” On main, `#sessionActions` is an ordinary panel (`index.html:97–117`), not a cp-layer sheet with its own scrim.

**Options**

- **A)** **Page content**: session panel is not a layer; F4/confirm opens the **one** cp-layer scrim over the page. No special dual-sheet logic in S51-04.
- **B)** Implement explicit “host sheet” nesting now (session panel promoted or wrapped) so C8's dual-sheet rule is structurally real in this slice.
- **C)** Document A for S51-04 and put true nested sheets on FOLLOW-UP when the session panel itself becomes a cp-layer sheet.

**Trade-off**: A/C match current DOM; B is larger UI restructuring outside the named allow-list flows.

---

## Stop

Clarify round complete when this file lists unanswered questions only. **Do not** answer here. **Do not** run plan / tasks / implement. **No push. No PR.**
)
