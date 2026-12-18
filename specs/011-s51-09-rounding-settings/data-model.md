# Data model — S51-09 rounding settings

## BranchRoundingEntity (existing → extended)

Table: `branch_rounding` (`AppDbContext.cs:321–325`). Singleton row `Id = 1`.

| CLR / DB column | Type | Default | Notes |
| --- | --- | --- | --- |
| `Id` | `int` | `1` | Existing singleton key |
| `StepToman` | `long` | seeded `5000` | Existing; preserved on upgrade |
| `Direction` | `string` | seeded `"Up"` | Existing; preserved on upgrade; S51-09 PUT normalizes to `"Up"`/`"Down"` (Q15 B) |
| **`Enabled`** | `bool` | **`true`** | **New (C1 / Q1)** |
| **`ApplyToWallet`** | `bool` | **`true`** | **New (C1 / Q1)** |
| **`WalletMinBillToman`** | `long` | **`5000`** | **New (C1 / Q1)**; range ≥ 0 (Q7 A) |
| **`AllowWalletShortBalanceDebt`** | `bool` | **`true`** | **New (C1 / Q1 / Q2)**; stored flag only in S51-09 |

No `Scope` column (fixed WholeInvoice in `BuildRounding` today; Q5).

No concurrency / rowversion column (Q13 A).

## JSON DTO (GET response / PUT body / PUT response)

CamelCase JSON (ASP.NET defaults), six fields (Q12 A):

| JSON | CLR | Kind |
| --- | --- | --- |
| `enabled` | `Enabled` | boolean |
| `stepToman` | `StepToman` | integer |
| `direction` | `Direction` | string `"Up"` \| `"Down"` (canonical on store/return via this API) |
| `applyToWallet` | `ApplyToWallet` | boolean |
| `walletMinBillToman` | `WalletMinBillToman` | integer |
| `allowWalletShortBalanceDebt` | `AllowWalletShortBalanceDebt` | boolean |

PUT is full replace: all six required (Q6 A).

## Audit log (PA-8)

| Field | Value |
| --- | --- |
| Table | `audit_log` (append-only) |
| `Action` | `rounding.settings` (Q14 A) |
| `ActorUserId` | from `OperatorContext` via `AuditService.Stage` |
| `AtUtc` | from `IClock` via Stage |
| `DetailsJson` | `{ "before": {…6 fields…}, "after": {…6 fields…} }` |

Written only when at least one stored value changes (Q9 A). Same `SaveChangesAsync` as the entity update (C8).

## Live payment-time read model (O14.1)

Same six fields as the DTO, loaded from the **live** singleton row (not `RateCardSnapshot` JSON). Not consumed by `OperatorBillService` in S51-09 (Q10 A).

## Migration

One EF migration class **`011S51RoundingSettings`** (Q17 A):

- **Up:** add four new NOT NULL columns with DB defaults matching C1; leave `StepToman`/`Direction` untouched.
- **Down:** drop only those four columns.
- Head before this migration: `20261216201505_008S51ShowErrorCode`.
