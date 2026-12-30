# FOLLOW-UPS — 010-s51-04-cp-layer

Non-criteria only. Do not treat as LOCK-1. Do not implement in the S51-04 slice unless a later coordinator message widens scope.

## F1 — Money forms (F01–F03, F05–F17) + FieldSpec money/number widgets

Clarify Q11 A defers money/number input widgets to S51-05..07. Full migration of remaining `window.prompt` money/number flows stays out of S51-04 by C16.

## F2 — Payment screen + void invoice (F05/F06 family)

Payment line prompts and void-invoice danger form stay on today's behaviour until a later topic.

## F3 — Remaining `window.alert` / `window.confirm`

Including F03 success alert (`app.js:544`) and `pcInternetConfirmToggle` (`app.js:3105–3112`). PC internet confirm is explicitly unchanged by C13.

## F4 — `#pllSettingsSaved` → toast

Clarify Q10 A: `cpToast` is API + tests only; inline IP-lock saved message unchanged.

## F5 — Client Jalali↔Gregorian conversion

Clarify Q8 A: leap/day-count only. Moving `jalaliToGregorian` / `gregorianToJalali` off the server endpoints is a later topic.

## F6 — Nested session-panel sheet

Clarify Q15 C: `#sessionActions` remains ordinary page content in S51-04 (single cp-layer scrim). True host-sheet nesting waits until the session panel itself becomes a cp-layer sheet.

## F7 — package.json / package-lock

C16 + Q9 A: no dependency manifest edits. Existing `jsdom` in `tests/GameClub.Server.Tests/Scripts/package.json` is enough.
