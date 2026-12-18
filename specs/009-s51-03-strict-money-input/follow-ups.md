# FOLLOW-UPS — 009-s51-03-strict-money-input

Non-criteria only. Do not treat as LOCK-1. Do not implement in the S51-03 slice unless a later coordinator message widens scope.

## F1 — Birthday `anchor` validation

C4 locks percent, `windowKind`, and `windowDays` only. `BirthdaySettingsBody.Anchor` (`on_and_after` | `around` per `MemberEntities.cs:47`) is stored unchecked today (`OperatorMemberServices.cs:680`). Unknown anchor is not rejected by C4.

## F2 — Operator money routes deferred by clarify Q3

If TECHNICAL Q3 picks A or B, remaining inventory rows in `spec.md` (shift close cash, catalog prices, stock delta, etc.) stay here for a later topic.

## F3 — Kiosk money JSON

Kiosk `AmountToman` / prepaid fields (`KioskControllers.cs`) are out of this criteria footer. Separate topic if product wants the same strict check on kiosk APIs.

## F4 — `GameRateTomanParser` thousand-separator string UX

C1 forbids JSON strings on in-scope money fields. Any product desire to keep grouped digit **strings** as a supported wire format conflicts with C1 and needs an explicit criteria change (not silent).
