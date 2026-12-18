# Research — S51-09 rounding settings

## Current behaviour (`main` `3d7a9b76`)

- `BranchRoundingEntity` stores only `StepToman` + `Direction` (`Entities.cs:459–466`); table `branch_rounding` singleton Id=1.
- Seed: migration InsertData Id=1, Step=5000, Direction `"Up"` (`20261104133959_Step2ServerScope.cs:60–63`); runtime seed-if-missing (`DomainServices.cs:1275–1283`).
- `RateConfigService.BuildRounding` always `RoundingPolicy.Create` → Enabled=true, Scope=WholeInvoice; non-`"Down"` → Up (`RateConfigService.cs:173–179`).
- Step/Direction writer today: `PUT /api/rates` (`ApiControllers.cs:63–79` → `RateConfigService.UpdateAsync:51–97`) — no manager gate; audit `rate.change` new step only.
- Session bills use session-start snapshot Step/Direction (`OperatorBillService.cs:89–91`); buffet-only uses live rates (`:53`).
- Manager-only settings precedents: panel IP lock Stage+same SaveChanges (`PanelLoginIpLockSettingsService.cs:24–43`); cafe settings before/after (`OperatorShiftCloseService.cs:67–98`).
- S51-03 strict money: `OperatorStrictMoneyJson.ParseMoney` (`OperatorStrictMoneyJson.cs:17–52`); MaxToman (`OperatorMoneyValidation.cs:5`).
- Catalog: `invalid_money`, `invalid_rounding`, `forbidden` already present (`BillingExceptionUserMessages.cs:36,:67,:76`).
- `stale_rounding_preview` catalog-only, no caller (`BillingExceptionUserMessages.cs:122`).
- Latest migration: `20261216201505_008S51ShowErrorCode`.

## Clarify decisions (locked)

See `spec.md` § Clarifications (Q1–Q17). Plan consequences summarized in `plan.md` § Clarifications applied.

## Why not alternatives

| Rejected | Why |
| --- | --- |
| Switch session bills to live settings now (Q10 B/C) | Widens into S51-11; can change mid-session amounts; Q10 A locks helper-only |
| Change `/api/rates` audit or remove dual writer (Q11 B/C) | C10 / Q11 A require byte-identical rates path |
| Invent new Persian codes for missing/bool/WalletMinBill | Q8 A forbids; reuse `invalid_money` / `invalid_rounding` |
| PATCH / partial update | Q3 A + Q6 A = full-replace PUT |
| Concurrency token column | Q13 A last-write-wins; C2 no other table changes |
| Panel form in this slice | C11 / S51-14 |
| Touch Billing to honour Enabled/ApplyToWallet | C10; payment behaviour is S51-10/11 |

## TDD / DDD placement

- **Domain/service:** `RoundingSettingsService` owns parse, ranges, role, no-op detection, Stage audit, live read.
- **Controller:** `OperatorRoundingSettingsController` only routes `JsonElement` ↔ service.
- **Migration:** one `011S51RoundingSettings` + snapshot.
- **Forbidden surfaces:** Billing, wwwroot/operator, rates writer, OperatorBillService, kiosk/Shell/CI.

## Existing test anchors to extend (patterns)

- `Pr4Review1IntegrationTests` rates validation (`:323–336`) — pattern for bad step/direction (do not change rates tests’ expected behaviour).
- Panel login IP lock / cafe settings forbidden + audit tests — copy auth + Stage audit patterns.
- Migration tests used by prior S51 settings slices (fresh + upgrade from previous head).

## Out of scope confirmation

No wallet-like-cash allocation change; no short-remainder payment UX; no stale-preview token; no Requirements Page PA-8 doc edits (FOLLOW-UP F7).
