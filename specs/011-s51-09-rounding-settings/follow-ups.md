# FOLLOW-UPS — 011-s51-09-rounding-settings

Non-criteria only. Do not treat as LOCK-1. Do not implement in the S51-09 slice unless a later coordinator message widens scope.

## F1 — Panel settings form (S51-14)

Operator UI to edit rounding settings is explicitly out (C11 / S51-14). No `wwwroot/operator/**` edits in this slice.

## F2 — Wallet-like-cash rounding and short-remainder payment behaviour (S51-10 / S51-11)

Persisting `ApplyToWallet`, `WalletMinBill`, and short-remainder debt does not change allocation in S51-09 (C9/C10). Applying those flags at payment time is later slices.

## F3 — Session snapshot vs live settings (if Q10 = A)

If clarify keeps S51-09 as helper-only, wiring session bill preview/confirm to the live row (and any stale-preview token UX) stays for S51-11.

## F4 — `RoundingScope` / `Nearest` product exposure

Main fixes Scope to WholeInvoice in `BuildRounding` and rejects non-Up/Down on `/api/rates`. Exposing Scope or accepting `Nearest` on the operator settings API beyond clarify Q5 is a product change outside C1–C13.

## F5 — Optimistic concurrency on singleton settings

If Q13 stays last-write-wins, a later topic may add rowversion/ETag for all branch singleton settings (rounding, cafe, member, panel-login IP lock) together.

## F6 — `PUT /api/rates` manager gate

Today RatesController has no manager check. Tightening that gate (independent of Q11 audit/consistency choices) is a separate auth-hardening topic.

## F7 — Requirements Page PA-8 documentation

Split line 124: بن updates Requirements Page PA-8 (technical). Not part of this code slice’s allow-list.

## F8 — Failed PR51 migration / form behaviour

Staging `17a6aa0` / `Pr51R5RoundingSettings` is reference only. Do not revive that migration; implement a new migration from current `008S51ShowErrorCode` head per C2.
