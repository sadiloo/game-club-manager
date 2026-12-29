# /speckit.clarify — 065-change-my-password (**RESOLVED**)

**Feature dir**: `specs/065-change-my-password`
**Spec**: `spec.md` § Clarifications — **Q1 locked** (Ben → develop, 2026-12-29 04:37, relaying updated `@Ui/Ux` binding specs).
**0 open clarify questions.** Stage 1 continues through `plan` → `tasks`. **STOP before implement.**

---

## Q1 — Entry placement for «تغییر رمز من» (RESOLVED)

**Tag**: UI / NAV

**Answer (Ben → develop, 2026-12-29 04:37, relaying binding `CHANGE-MY-PASSWORD-SPEC.md` sha256 `630c776e…` and `00-navigation-shell.md` sha256 `e5db8a64…`):**

| Surface | Locked placement |
| --- | --- |
| Desktop (≥1024px) | **44×44** key icon `button#changeMyPasswordBtn` inside sidebar **user card** `216×48` `#navSidebarUser`; **Manager only**; accessible name «تغییر رمز من». |
| Mobile (<1024px) | Row in «بیشتر» **before** theme row; **Manager only**; visible text «تغییر رمز من» (`#changeMyPasswordMobileBtn`). Sheet **not** built in 065 — **PR-R5** (`specs/061`) wires the row. |
| Operator | **No** desktop button and **no** mobile row in DOM (not hidden). API **403**. |

**Plan consequence**: 065 implements desktop card + dialog opener exports; mobile row tests are **stubbed** until PR-R5. See `plan.md` § Pipeline.

---

## Other resolutions (not open questions)

Recorded in `spec.md` § Clarifications (owner decision, PATCH pin, rate limit). KIOSKPW («ساختن رمز») documented as **out-of-scope finding** only — not 065.
