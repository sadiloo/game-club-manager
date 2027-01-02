# Implementation Plan: PR #183 review regressions (`062-review-regressions`)

**Branch**: `fix/review-regressions` | **Lane**: `MONEY_SERVER` (`TASK-2026-183`)  
**Base after #171**: `main` @ `68182992`

## Summary

Nine money/session/kiosk regressions (wallet void concurrency, preview token customer binding, C2C on voided invoices, buffet line merge by price, prepaid/guest validation, TimedTable billing, start tariff guard, free-band kiosk lease cap). PR #171 merged to `main` first; this branch rebases/merges `main` so the diff is only these fixes plus tests and this plan.

## Decision IDs followed

| ID | Source | Use in this PR |
|---|---|---|
| S51-10 / S51-11 | `specs/016-s51-11-settlement-rounding-wiring` | `previewToken` includes `customerId`; `409 stale_preview` on drift |
| S51-03 | `specs/009-s51-03-strict-money-input` | `invalid_minutes` / `invalid_amount` on guest prepaid |
| UX-019A | `specs/060-ux-019a-voidasync` | Invoice `FOR UPDATE` on void and C2C confirm/reject; `InvoiceRowLockBarrier` + `Ux019aPgLockWait` in tests (no sleeps) |
| Domain tariff | `README.md` Domain | Non-PC start requires resolvable tariff snapshot (`409 tariff_not_found`) |

No new EF migrations. No `PackageRemoval*` edits. No invented Persian API copy.

## Product changes (by fix)

| # | Area | Change |
|---|---|---|
| F1 | `OperatorBillService.VoidAsync` | Already on `main` via #171 |
| F2 | `RoundingSettingsService`, session + buffet confirm | `customerId` in `ComputePreviewToken` |
| F3 | C2C list/confirm/reject | Exclude void invoices; `invoice_voided` |
| F4 | `OperatorBuffetServices` merge | `UnitPriceToman` on `ServiceFixed` lines |
| F5 | `OperatorPrepaidService` | `minutes <= 0` → 400 |
| F6 | `KioskServices.StartGuestAsync` | Duration/Amount validation |
| F7 | `OperatorBillService` | `OpenConsoleBillAsync` + **`OpenBillForCloseSettleAsync`** for `TimedTable` |
| F8 | `DomainServices` | Start tariff snapshot check |
| F9 | `KioskServices` lease | Free band cap `min(NextPaidBandStart, checkpoint+DeadPcMonitor.Timeout)` |

## Tests (TDD killers)

| Test | Kills |
|---|---|
| `ReviewRegressionTests.DuplicateVoid` | Void double-apply wallet (barrier, no `Task.Delay`) |
| `ReviewRegressionTests.ChangedCustomer` | Session `stale_preview` |
| `ReviewRegressionTests.ChangedCustomerBuffetOnly` | Buffet `sale.CustomerId` in token (M-F2b) |
| `WalletRoundingWriteOffCapUnitTests.m02_preview_token_differs_by_customer_id` | Token without `customerId` (M-F2b) |
| `ReviewRegressionTests.VoidPending` | C2C on voided invoice |
| `ReviewRegressionTests.VoidPending_confirm_waits_on_invoice_for_update` | Drop C2C invoice `FOR UPDATE` (M-F3c) |
| `ReviewRegressionTests.PriceChange` | Price-merge mutant |
| `ReviewRegressionTests.ZeroDuration` | `0` and `-1` → `invalid_minutes` |
| `ReviewRegressionTests.GuestMissingAmount` | Amount + Duration missing/`0` → `invalid_minutes` |
| `ReviewRegressionTests.TableBill` / `TableBillCloseSettle` | TimedTable open + close-settle path |
| `ReviewRegressionTests.MissingTariff` | `409` + `tariff_not_found` |
| `ReviewRegressionTests.FreeBand` | 04:00 timeout, 08:25→08:30, debtPlay checkpoint-only (M-F9b) |

## Mutant list (product)

| Mutant | Revert | Killer |
|---|---|---|
| M-F2b | Omit `sale.CustomerId` in buffet `ComputePreviewToken` | `ChangedCustomerBuffetOnly`, unit test |
| M-F3c | Omit invoice `FOR UPDATE` in `ConfirmCardToCardAsync` / `RejectCardToCardAsync` | `VoidPending_confirm_waits_on_invoice_for_update` |
| M-F5c | `minutes < 0` only (allow `0` through) | `ZeroDuration` (`minutes=-1`) |
| M-F6b | Drop Duration null/`<=0` guard | `GuestMissingAmount` |
| M-F8b/c | Drop catch or use 400 | `MissingTariff` status + code |
| M-F7-CS | `OpenBillForCloseSettle` console-only | `TableBillCloseSettle` |
| M-F9b | `authorizedUntil = deadline` only | `FreeBand` @ 08:25 |
| M-F9c | `authorizedUntil = boundary` only | `FreeBand` @ 04:00 |
| M-F9d | Drop `&& !debtPlay` | `FreeBand_debt_play` |

## Concurrency paths

1. **Parallel void** — external `InvoiceRowLockBarrier` + N× `POST …/void`; wallet/ledger/oracle once.  
2. **Void vs C2C confirm** — barrier holds invoice; void + confirm both block on invoice `FOR UPDATE` until release; voided invoice → confirm `409 invoice_voided`.  
3. **Prepaid race** — pre-existing: concurrent prepaid POST → `500` (follow-up, not this PR).

## Out of scope (follow-up)

- Concurrent prepaid: map `DbUpdateConcurrencyException` → `409 prepaid_exists`.
- TDD commit order on historical commits.
