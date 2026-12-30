# Data model — S51-03 strict money input

No new EF entities or migrations are required for this slice (validation-only). Existing money columns and birthday settings columns keep their types.

## Logical tokens (wire → domain)

### StrictMoneyToken

| Attribute | Rule |
| --- | --- |
| Wire | JSON number, raw text matching optional-sign ASCII digits only |
| Reject | JSON string; decimal/exponent/non-integer number raw; absolute digit length > 15; magnitude > `MaxToman` |
| Result | `long` (may be negative when product rules allow) |
| Error | `invalid_money` / «مبلغ را درست وارد کنید.» |

`MaxToman` = `999_999_999_999_999` (`OperatorMoneyValidation.MaxToman`).

### StrictCountToken (game-title `playerCount` only)

Same JSON-kind / decimal / >15-digit rejects as money (`invalid_money`). Then existing game-tariff player-count product rules apply.

### BirthdaySettingsWrite

| Field | Storage (existing) | Validation this slice |
| --- | --- | --- |
| `Percent` | `BranchMemberSettings.BirthdayPercent` | JSON int then ∈ [0,100] else `invalid_cap` |
| `WindowKind` | `BirthdayWindowKind` | Exact ∈ {`exact_day`,`birth_month`,`day_window`} else `invalid_policy` |
| `WindowDays` | `BirthdayWindowDays` | JSON int then ≥ 1 else `invalid_window_days` |
| `Anchor` | `BirthdayWindowAnchor` | Unchanged / unchecked (FOLLOW-UP) |

On any C4 reject: **no** property assignment persisted (`SaveChanges` not reached with dirty birthday fields).

## Existing entities touched only via validation

- Wallet ledger / member wallet rows — unchanged schema; bad writes never land.
- `BranchMemberSettingsEntity` birthday columns — write gated by C4.
- Rate line tables / catalog / shift close records — unchanged schema; money fields gated by C1/C2.

## Relationships

```text
JsonElement (controller)
    → OperatorStrictMoneyJson / OperatorMoneyValidation helper (domain)
    → long / int
    → existing service method business rules (unchanged math)
    → EF entities (unchanged)
```
