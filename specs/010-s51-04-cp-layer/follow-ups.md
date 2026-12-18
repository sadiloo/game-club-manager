# FOLLOW-UPS — 010-s51-04-cp-layer

Non-criteria only. Do not treat as LOCK-1. Do not implement in the S51-04 slice unless a later coordinator message widens scope or a clarify answer explicitly moves an item in.

## F1 — Money forms (F01–F03, F05–F17)

Full migration of remaining `window.prompt` money/number flows to `cpPrompt`/`cpForm`, including FieldSpec money widgets if deferred by clarify Q11. Out of S51-04 by C16.

## F2 — Payment screen + void invoice (F05/F06 family)

Payment line prompts and void-invoice danger form stay on today's behaviour until a later topic.

## F3 — Remaining `window.alert` / `window.confirm`

Including F03 success alert (`app.js:544`) and `pcInternetConfirmToggle` (`app.js:3105–3112`). PC internet confirm is explicitly unchanged by C13.

## F4 — `#pllSettingsSaved` → toast

C15 leaves the inline IP-lock saved message unchanged unless clarify Q10 picks migration.

## F5 — Client Jalali↔Gregorian call-site switch

If clarify Q8 picks A (leap/day-count only) or C (helpers without call-site switch), moving `app.js` date conversions off the server endpoints is a later topic.

## F6 — Nested session-panel sheet

If clarify Q15 picks A/C, true host-sheet nesting (session panel as cp-layer) waits until that panel is redesigned as a sheet.

## F7 — Queue-reject scope narrowing

If clarify Q3 picks B or C, the deferred queue's danger confirm lands here.

## F8 — package.json / package-lock

C16 forbids dependency manifest edits unless a later answer requires a new test dependency beyond existing `jsdom` in `tests/GameClub.Server.Tests/Scripts/package.json`.
)
