# FOLLOW-UPS — 012-s51-05-wallet-forms

Non-criteria only. Do not treat as LOCK-1. Do not implement in the S51-05 slice unless a later coordinator message widens scope.

## F1 — Remaining money / prompt flows (F1, F5–F8, F10–F14, F16, F17)

C12 migrates only F2, F3, F9, F15. Other `window.prompt` / `window.alert` call sites in `app.js` (catalog custom amount, payment lines, void reason, prepaid, opening balance, debt floor, birthday, ladder JSON, corrections list alert, shift open float, …) stay on today’s behaviour for later S51 topics.

## F2 — Payment screen + void invoice

Payment draft prompts and void-invoice danger form remain out (same boundary as S51-04 follow-up F2).

## F3 — `pcInternetConfirmToggle` `window.confirm`

Explicitly unchanged (S51-04 C13 / C16). Not part of Track P wallet forms.

## F4 — Server pending top-up behaviour

صادق 2026-12-03 forbids pending top-up **UI** in F2. Whether CardToCard (or other methods) still create server-side pending rows is a server/product topic outside this zero-server-change slice.

## F5 — Broader FieldSpec surface (password, Jalali triple, nested host sheets)

Clarify Q3 A (if chosen) keeps primitives to what F2/F3/F9/F15 need. Extra Ui/Ux §4 kinds wait for later panel form slices.

## F6 — `package.json` / `package-lock.json`

C12 forbids manifest edits. Existing `jsdom` under `tests/GameClub.Server.Tests/Scripts/package.json` (S51-04) is enough unless a later APPROVED says otherwise.

## F7 — Mutants

Concrete mutants deferred to after `plan` / before `implement` (brief). Not selected in this Stage 1 run.
