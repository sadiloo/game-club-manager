# Implementation Plan: PR #185 — operator invoice, buffet and station controls (#166–#169)

**Branch**: `codex/panel-fixes-166-169` | **Task**: `TASK-2026-185` | **Lane**: `MONEY_SERVER`  
**Base**: `main` (after R1 #171 merge)

## Summary

Close review/QA/Ui-Ux NO-GO items for #166–#169: invoice load staleness, buffet catalog concurrency on `UpsertItemAsync`, HTTP and jsdom killers for surviving mutants, custom sale amount guards, broken-station start refusal coverage, and locked minor copy (V-4–V-7; excludes V-1/V-2 repair/broken UI scope).

## Decision IDs followed

| ID | Use in this PR |
| --- | --- |
| D-449 | Release scope #166–#169 |
| D-450 | Reject zero/invalid catalog and sale-time amounts |
| D-452 | TimedTable keeps pause/bill/transfer; console-only prepaid controls |
| D-454 | `ServiceCustom` catalog price `null`; legacy zero-price items not sold |
| D-456 | Sale-time custom amount prompt copy exception |
| D-029 | Money paths serialized under PostgreSQL row locks |

## Product changes

1. **`OperatorCatalogService.UpsertItemAsync`**: single transaction; `SELECT … FOR UPDATE` on existing `catalog_items` row; `ReloadAsync` before mutate; `catalog_busy` on lock timeout.
2. **`app.js`**: buffet catalog validation copy; `hideId` on kind radios; custom amount `helper` + `errorMessages`; start-session hint per spec §11:106.
3. **`cp-layer.js`**: `aria-required="true"` on required money/number/text inputs.

## Concurrency paths

| Path | Lock order |
| --- | --- |
| Session / open-sale line add | `open_sales` / session lock → `catalog_items` `FOR UPDATE` → stock decrement |
| Catalog upsert (this PR) | `BEGIN` → `catalog_items` `FOR UPDATE` (updates only) → save → `COMMIT` |
| Invoice void (#166, prior PR) | unchanged; UI stale-load guard at `app.js` `invoiceVersion` |

## Mutant list (product)

| ID | Target | Killer |
| --- | --- | --- |
| M-166-4 | `app.js` stale invoice guard | `ux019a-void-modal-selftest.mjs` deferred GET |
| M-167-4 | `ServiceCustom` `unitPriceToman` projection | `S3bBuffetAcceptanceTests.catalog_requires_positive_fixed_price_and_explicit_stock_fields` |
| M-167-6 | `renderBuffetCategories` disable 0-price stocked | `ux019a-void-modal-selftest.mjs` |
| M-169-3 | `UpsertItemAsync` kind enum guard | `catalog_requires_positive…` `Save("0")` / `Save("99")` |
| Z4 | `AddLineCoreAsync` custom amount `<= 0` | `custom_amount_zero_negative_and_null_rejected…` |
| B1 | `DomainServices` broken station start | `ss4_scenario_07_fault_path_marks_source_broken` start assertions |
| Upsert lock | missing `FOR UPDATE` on upsert | `S3bCatalogUpsertConcurrencyTests` |

## Tests added/extended

- `S3bBuffetAcceptanceTests` — catalog null projection, invalid kinds, custom amount matrix
- `S3bCatalogUpsertConcurrencyTests` — external catalog row lock vs upsert/sale
- `SessionTransferAcceptanceTests.ss4_scenario_07_*` — operator/manager start on broken source
- `ux019a-void-modal-selftest.mjs` — stale invoice, buffet UI, renderBuffetCategories

## Out of scope (separate tasks)

- V-1 / V-2 broken station pill, repair UI, «قیمت هنگام فروش» admin display (TASK-2026-190)
- Stale absolute stock on manager catalog PUT (pre-existing; QA FU-6)
