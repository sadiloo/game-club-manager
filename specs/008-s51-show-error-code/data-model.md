# Data model — S51 show-error-code

## BranchCafeSettingsEntity (existing → extended)

| Field | Type | Default | Notes |
| --- | --- | --- | --- |
| `Id` | `int` | `1` | Singleton row (unchanged) |
| `ShiftsEnabled` | `bool` | existing | Unchanged |
| `MultiOperatorEnabled` | `bool` | existing | Unchanged |
| `KioskFreeUseIdleMinutes` | `int` | existing | Unchanged |
| **`ShowErrorCode`** | `bool` | **`false`** | **New (C1).** CLR default false; DB column default false on fresh install and upgrade. |

Table: `branch_cafe_settings` (`AppDbContext.cs:406–410`).

## Logical setting

| Name | Storage | Auth (write) | Read surfaces |
| --- | --- | --- | --- |
| Show error code | `BranchCafeSettings.ShowErrorCode` | Manager or Owner (`UpdateSettingsAsync`) | `GET /api/operator/shift/state` → `showErrorCode`; panel cache for `api()` |

## Display derivation (not persisted)

Inputs: `message` (string), `code` (string \| null/undefined), `settingOn` (bool).

| Condition | Output |
| --- | --- |
| `settingOn == false` | `message` unchanged (C2) |
| `settingOn == true` and code missing/empty after trim | `message` only (C7) |
| `settingOn == true` and code non-empty | `message + " (کد: " + code + ")"` (Q1 / `SHOW_CODE_FORMAT`) |

Approved example: message `این ایستگاه الان نمی‌تواند جلسه بگیرد.` + code `station_busy` → `این ایستگاه الان نمی‌تواند جلسه بگیرد. (کد: station_busy)`.

## Migration

One EF migration (spec id in name): add `ShowErrorCode` boolean column **NOT NULL DEFAULT false** (or equivalent EF `defaultValue: false`) so existing rows become OFF without manual backfill (C1).
