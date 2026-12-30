# /speckit.clarify — 054-operator-security-logout-expiry (**RESOLVED**)

**Feature dir**: `specs/054-operator-security-logout-expiry`  
**Spec**: `spec.md` § Clarifications — **answers locked** (Q1–Q4 + locked `@Ui/Ux` copy = بن / `@Ui/Ux`, 2026-12-23 05:47 Tehran, `ask-52jntg`).  
**Round**: clarify complete. This file remains the question roster; do **not** edit options to “pick” winners here. Answers are recorded verbatim in `spec.md`.

**0 open clarify questions.** Stage 1 continues through `plan` → `tasks` → `analyze`. **STOP before implement.**

Live inspection of `main` @ `b9936997f807d2758b4b6577957e952829f4564f` raised **no** new business/product ambiguity beyond Q1–Q4 and `stage0-criteria.md`. Technical design choices (token wire format, config key name, cookie `MaxAge` matching `exp`, `ApiKeyMiddleware` logout exemption, OpenAPI anonymous logout) are specified in `plan.md` as consequences of the locked ACs, not as open product questions.

---

## BUSINESS

### Q1. Session token lifetime & sliding vs fixed expiry

**Tag**: BUSINESS

**Answer (بن / `@Ui/Ux`, 2026-12-23 05:47 Tehran, `ask-52jntg`):**

Token lifetime is **12 hours fixed** and configurable via server config (default `12h`).

**Options** (historical, Stage 0)

- **A)** 12 hours fixed — recommended for a game-club shift ← **LOCKED** (fixed 12h, configurable, default `12h`)
- **B)** 8 hours fixed
- **C)** 24 hours fixed
- Sliding vs fixed was part of the Stage 0 question; lock is **fixed**.

### Q2. Server-side revocation on logout

**Tag**: BUSINESS / SECURITY

**Answer (بن / `@Ui/Ux`, 2026-12-23 05:47 Tehran, `ask-52jntg`):**

**Option B** — clear cookie + in-memory `jti` denylist until `exp` (no DB migration; immediate server-side replay invalidation).

**Options** (historical, Stage 0)

- **A)** Clear the `HttpOnly` cookie only (stateless expiry)
- **B)** Clear the cookie **AND** immediately revoke the logged-out token server-side (in-memory `jti` denylist keyed until `exp`, zero DB migration) ← **LOCKED**

### Q3. Legacy non-expiring token compatibility

**Tag**: TECHNICAL

**Answer (بن / `@Ui/Ux`, 2026-12-23 05:47 Tehran, `ask-52jntg`):**

**Option A** — immediately reject legacy 2-part tokens without `exp` with `401`.

**Options** (historical, Stage 0)

- **A)** Reject immediately (`401`, forcing one fresh login after update) ← **LOCKED**
- **B)** Accept pre-upgrade 2-part tokens

### Q4. Scope confirmation on already-resolved items (a), (b), (d)

**Tag**: BUSINESS

**Answer (بن / `@Ui/Ux`, 2026-12-23 05:47 Tehran, `ask-52jntg`):**

Items (a), (b), and (d) are already solved on `main` → regression tests only, zero behavior change.

**Options** (historical, Stage 0)

- Confirm (a) seeded creds + `index.html` prefill, (b) Production fail-start on default HMAC secret, and (d) `GET /api/operator/users` Manager/Owner-only are already resolved on `main` @ `b9936997` ← **LOCKED**

---

## PERSIAN UI COPY

### Locked `@Ui/Ux` Persian Copy & UI

**Tag**: PERSIAN UI COPY (`@Ui/Ux`)

**Answer (بن / `@Ui/Ux`, 2026-12-23 05:47 Tehran, `ask-52jntg`):**

Exact strings and styling from `stage0-criteria.md` (`#logoutBtn` with label `خروج` and `aria-label="خروج از حساب"` in `#app` header, and amber/yellow `role="alert"` banner with exact text `نشست شما منقضی شد. دوباره وارد شوید.` beneath `<h1>ورود اپراتور</h1>`). Zero invented Persian copy.

---

## Stop condition

**0 open clarify questions.** Stage 1 `plan` / `tasks` / `analyze` follow. **STOP before implement.**
