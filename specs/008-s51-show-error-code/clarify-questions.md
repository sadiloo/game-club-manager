# Clarify questions — S51 show-error-code setting

**Feature dir**: `specs/008-s51-show-error-code`  
**Spec**: `spec.md` (draft until answers land in § Clarifications)  
**Round**: clarify — **do not answer here**. Only صادق answers **BUSINESS**; بن answers **TECHNICAL**. Record verbatim answers (msg id + time) into `spec.md` § Clarifications in a later turn.

LOCK-1 criteria C1–C7 are frozen. These questions only choose copy/layout/scope details that C1–C7 leave open. Nothing here adds or weakens a criterion. Agent must not pick an option.

---

## 1. C3 ON display format (Persian message + server `code`)

**Tag**: BUSINESS (صادق)

**Context**: When the setting is ON, the operator panel must show the same Persian `message` plus the server's `code` (C3). Exact format/label is user-visible copy. Example inputs: `message` = «این ایستگاه الان نمی‌تواند جلسه بگیرد.» and `code` = `station_busy`. Invented text = defect — pick one concrete pattern (or supply your own string pattern in the answer).

**Options**

- **A)** Message, then space + parentheses with label «کد:»:  
  `این ایستگاه الان نمی‌تواند جلسه بگیرد. (کد: station_busy)`
- **B)** Message, then Persian em dash, then bare code (no label word):  
  `این ایستگاه الان نمی‌تواند جلسه بگیرد. — station_busy`
- **C)** Bare code, then colon + space, then message:  
  `station_busy: این ایستگاه الان نمی‌تواند جلسه بگیرد.`

**Trade-off**: A is explicit for operators who do not know English codes; B is shortest; C puts the code first for support/debug scanning. C7 still applies for all: if `code` is missing/empty, show message only (never `undefined` or empty brackets).

---

## 2. Which existing settings store / API to extend

**Tag**: TECHNICAL (بن)

**Context**: C6 requires persistence through the **existing** operator settings mechanism with existing authorised-role checks. Main has no dedicated “show error code” row. Closest stores (evidence in `spec.md` § Evidence):

- `BranchCafeSettings` / `PUT /api/operator/shift/settings` / `#cafeSettings` — Manager/Owner (`OperatorShiftCloseService.cs:62–64`)
- `PanelLoginIpLockSettings` pattern — separate singleton + `GET/PUT .../panel-login-lock/ip-settings` — Manager/Owner

**Options**

- **A)** **Extend `BranchCafeSettings`**: add boolean default `false`; expose on `GET /api/operator/shift/state` and `PUT /api/operator/shift/settings` (or a small sibling PUT under `/api/operator/shift/settings/...`); UI checkbox inside `#cafeSettings`; one EF migration with DB default OFF.
- **B)** **New singleton entity + service + GET/PUT**, same shape as panel-login IP lock (Manager/Owner in service; controller delegates); UI near other manager settings; one EF migration with default OFF.
- **C)** **Extend `BranchCafeSettings` data**, but **dedicated** `GET/PUT /api/operator/shift/settings/show-error-code` (still same entity/auth/audit family as cafe settings; keeps `PUT /settings` body unchanged).

**Trade-off**: A is fewest new types and matches “cafe settings” UI; B isolates the preference from shift flags; C avoids widening the existing settings DTO while still reusing the same table/auth. Client-only / localStorage is **not** offered (fails C6).

---

## 3. Which operator panel paint sites show the code when ON

**Tag**: TECHNICAL (بن)

**Context**: Today the primary path is `api()` → `showError` / `#error` (`app.js:121–133`, `89–92`). Several catches re-paint `e.message` on `#error` or other elements; kiosk free-idle uses a separate `fetch`; login paints `#loginError` (`app.js:749`). C2 OFF must stay byte-identical on every site left in scope. C5 is operator panel only (kiosk **client** still out).

**Options**

- **A)** **Central `api()` only**: when ON, format once inside `api()` (so `showError` and any `e.message` re-paint that used `api()` inherit the C3 string). Leave independent `fetch` (free-idle `app.js:2829–2844`) and any non-`api()` paths as today. Login inherits if it keeps using `api()`.
- **B)** **All operator error surfaces that already show a server `message`**, including independent free-idle fetch and dedicated err elements (SS14 / PC rates / pll form errors when they display server `message`), using the same C3 helper. Still no kiosk **client** project files.
- **C)** **`#error` / `showError` path only**: format only when calling `showError` from `api()`; secondary catches that set other elements’ `textContent` stay message-only even when ON; login `#loginError` stays message-only.

**Trade-off**: A is smallest and covers most flows; B is consistent for operators everywhere a server message appears; C is the narrowest `#error` claim for C3 and needs care so OFF remains byte-identical.

---

## 4. Settings control Persian label (checkbox / toggle)

**Tag**: BUSINESS (صادق)

**Context**: The panel needs a control so an authorised manager can turn the setting on/off (FR-007). That label is user-visible Persian. English artifacts may keep the name “show error code”; the UI must not invent copy.

**Options**

- **A)** `نمایش کد خطا`
- **B)** `نمایش کد خطا کنار پیام`
- **C)** `نمایش کد خطای سرور`

**Trade-off**: A is shortest; B mirrors the approved product phrasing (“next to the message”); C stresses that the value is the server code. Helper/description text beyond the control label stays out unless you supply it in the answer (would be copy beyond C3 → only if you explicitly approve it here).
