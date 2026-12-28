# /speckit.clarify — 060-pr-r5-od-06-mobile-bottomnav (**OPEN**)

**Feature dir**: `specs/060-pr-r5-od-06-mobile-bottomnav`  
**Spec**: `spec.md`  
**Round**: 1 — awaiting صادق / بن answers. **Do not answer these in implement plan until locked here and mirrored in `spec.md` § Clarifications.**

**Open count**: **7** business/product/design questions. **STOP** — no `plan.md` / `tasks.md` until **0 open**.

---

## Q1. «بیشتر» sheet layout — theme toggle and row order

**Tag**: DESIGN / PRODUCT (صادق / بن)

**Why it blocks**: LD-01 locks **which destinations** appear, not **order** or whether **تم** and **خروج** sit inside the sheet. UX spec §5.2 marks the full layout as **پیشنهاد پیش‌فرض UX** (not owner-locked). Live code (`navOpenMoreSheet`) lists reports → manager destinations → logout and has **no theme row** while sidebar theme is hidden below 1024px.

**Options**

- **A)** UX §5.2 default: destination rows (sidebar order: گزارش‌ها و فاکتورها؛ then Manager-only rows), then visual separator, then theme toggle row, then «خروج».
- **B)** Keep current live ordering: destinations then «خروج» only — **no** theme control in sheet (post-login mobile theme unchanged unless user uses pre-auth toggle).
- **C)** Destinations + «خروج» only, but add a **separate** fixed theme control elsewhere on &lt;1024 layouts (not in sheet) — specify where in a follow-up.

---

## Q2. Width scope for OD-06 bottom nav vs today’s 1023px breakpoint

**Tag**: PRODUCT / TECHNICAL (صادق / بن)

**Why it blocks**: UX PR-R5 scope text says bottom nav primary at **&lt;600px**, but `index.html` shows `#navBottomNav` for **max-width: 1023px**. **AC-NV15** forbids changing **600–1023px** tablet behavior without approval. PR-R5 must choose what to fix at which widths.

**Options**

- **A)** **AC-NV15 strict**: keep bottom nav visible through **1023px** as today; apply **only** locked tab order/labels/sheet rules at **&lt;600px**; at 600–1023 «بیشتر» keeps today’s cp-layer **center dialog** mode (not mobile sheet semantics).
- **B)** Apply tab order/labels/ARIA for **all** widths where bottom nav shows (≤1023), but do **not** change media queries; sheet stays dialog at ≥600.
- **C)** **Approved breakpoint change**: move bottom-nav visibility from 1023→**599** in this PR (explicitly accepts AC-NV15 exception and may require Wave 1 test updates at 768px).

---

## Q3. Theme toggle visible label (if Q1 includes theme in sheet)

**Tag**: COPY / PRODUCT (صادق)

**Why it blocks**: UX §6 marks «تم تیره» / «تم روشن» as **(متن موقت)**. Implementation must not invent Persian; need approval or alternate allowed strings.

**Options**

- **A)** Use UX table verbatim: visible label «تم تیره» when current theme is light, «تم روشن» when dark (sheet stays open after toggle per UX §5.3 پیشنهاد).
- **B)** Reuse existing control pattern only: single label «تغییر تم» (or current pre-auth aria) without state-specific visible text.
- **C)** Icon-only theme control in sheet with Persian `aria-label` stating target theme («تم تیره» / «تم روشن») but no visible text.

*If Q1 = B, mark Q3 **N/A**.*

---

## Q4. Bottom nav visibility while «بیشتر» (or any cp-layer) is open

**Tag**: UX / PRODUCT (صادق / بن)

**Why it blocks**: Today `body.cp-layer-open #navBottomNav { display: none }`. UX §5.4 **پیشنهاد** says bottom nav may stay under scrim and must return after close — conflicts with current CSS.

**Options**

- **A)** Keep today: any open cp-layer hides bottom nav entirely.
- **B)** UX پیشنهاد: bottom nav remains in DOM under scrim; only scrim/panel cover content; after close nav returns with correct «بیشتر» state.
- **C)** Hide bottom nav for **confirm/danger** layers only; for «بیشتر» pick sheet use option B.

---

## Q5. Active-tab non-colour indicator on bottom nav

**Tag**: UX / A11Y (صادق / بن)

**Why it blocks**: **AC-NV7** requires more than colour. UX §4.3 **پیشنهاد** adds 3px top bar; today only background/weight differ (sidebar already uses 3px inline-end bar).

**Options**

- **A)** Bold weight + `aria-current="page"` only — no new bar chrome.
- **B)** Add 3px top inset bar `--cp-primary` on active tab (match sidebar spirit).
- **C)** Option B **and** drop `aria-current="false"` — omit attribute when inactive (UX §4.7).

---

## Q6. Pending-tab badge colour token

**Tag**: VISUAL / UX (صادق / بن)

**Why it blocks**: UX §4.4 prefers badge background `--cp-error-dot` with text `--cp-on-primary` (or `--cp-text` if contrast fails). Live CSS uses `--cp-danger` for `.nav-pending-badge`.

**Options**

- **A)** Switch badge to `--cp-error-dot` / `--cp-on-primary` per UX table; adjust in Visual QA if contrast fails.
- **B)** Keep `--cp-danger` until Visual QA explicitly approves token swap (document as known delta).
- **C)** Use `--cp-error-dot` background but keep current `--cp-surface` text token from live CSS.

---

## Q7. `nav#navBottomNav` accessible name

**Tag**: COPY / A11Y (صادق)

**Why it blocks**: UX §4.7 proposes `aria-label="ناوبری اصلی"` (**متن موقت**). Live markup uses `ناوبری پایین`.

**Options**

- **A)** Change to «ناوبری اصلی» per UX spec.
- **B)** Keep «ناوبری پایین» (no copy change).
- **C)** Defer: use «ناوبری اصلی» only in implement phase after صادق confirms temp copy.

---

*After answers: update this file to **RESOLVED**, append a **Clarifications** section in `spec.md`, then proceed to `plan.md` + `tasks.md`.*