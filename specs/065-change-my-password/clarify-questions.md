# /speckit.clarify — 065-change-my-password (**RESOLVED**)

**Feature dir**: `specs/065-change-my-password`
**Spec**: `spec.md` § Clarifications — **Q1 locked** (Ben → develop, 2026-12-29 04:37).
**0 open clarify questions.** Stage 1 **plan r6** (REPORT-r5). **STOP before implement.**

**Follow-up (not clarify):** **BQ-065-2** — global operator CSRF hardening in a separate lane (065 uses endpoint-scoped check only).

---

## Q1 — Entry placement for «تغییر رمز من» (RESOLVED)

**Tag**: UI / NAV

**Answer (Ben → develop, 2026-12-29 04:37, binding `CHANGE-MY-PASSWORD-SPEC.md` `630c776e…` and `00-navigation-shell.md` `277d972e6eea80ba761ce741aa8435e3ece0e282e1282e1b20bad01344ffae0e`):**

| Surface | Locked placement |
| --- | --- |
| Desktop (≥1024px) | **44×44** key icon `button#changeMyPasswordBtn` inside sidebar **user card** `216×48` `#navSidebarUser`; **Manager only**; accessible name «تغییر رمز من». |
| Mobile (<1024px) | Row in «بیشتر» **before** theme row; **Manager only**; `#changeMyPasswordMobileBtn`. Sheet **PR-R5** (`specs/061`). |
| Operator | **No** desktop button and **no** mobile row in DOM. API **403**. |

**Plan consequence**: 065 footer innards only; **064 r3** owns overlap grid + **dynamic** footer-band reservation; **T-UI-8 / T-UI-10 / T-UI-11** on 064-merged tree (REPORT-r2 addendum).

---

## Other resolutions (not open questions)

Owner decision, PATCH pin, shared rate limit, token legacy epoch, REPORT-r3 blockers in `plan.md`. KIOSKPW out of scope. Mobile gap until PR-R5 (F-13).
