# Tasks: S51-09 rounding settings

**Input**: [plan.md](./plan.md) (B1–B2 + N1–N5 applied) + locked mutants `M-01..M-19`  
**Branch**: `cursor/s51-09-rounding-settings`  
**Rule**: TDD — red tests first, then green. Map every mutant to a behavioural killer.

## Phase 0 — Plan tighten (done in implement run)

- [x] B1 raw-body parse + manager-first on PUT
- [x] B2 GET as-is direction; PUT normalize + Ordinal compare
- [x] N1–N5 defaults / Stage audit / error-code split / middleware awareness

## Phase 1 — Red tests (no product green yet)

### T1 Domain/service unit (no HTTP) — kills M-01, M-04..M-08, M-10..M-18 partially

- [x] T1.1 Entity + EnsureRow defaults = C1/Q1 (M-01)
- [x] T1.2 Missing each of 6 PUT fields → `invalid_money` (M-06)
- [x] T1.3 Strict money rejects string/decimal/exponent/MaxToman+1 (M-07)
- [x] T1.4 Strict bool rejects `"true"`/`1`/`null` (M-08)
- [x] T1.5 `stepToman` 0/-1 → `invalid_rounding`; 1/MaxToman OK (M-10)
- [x] T1.6 `walletMinBillToman` -1 → `invalid_money`; 0 OK (M-11, M-12)
- [x] T1.7 Direction Nearest/Sideways → `invalid_rounding`; non-string → `invalid_rounding` (M-13, N4)
- [x] T1.8 Direction `up`/`DOWN` → store `"Up"`/`"Down"` (M-14)
- [x] T1.9 Operator Update → 403; Operator Get OK (M-04, M-05)
- [x] T1.10 Changing save → one `rounding.settings` before≠after (M-15)
- [x] T1.11 No-op identical → 0 audit (M-16)
- [x] T1.12 Fail after early field → no DB change, 0 audit (M-17)
- [x] T1.13 Live-read returns DB row after PUT (M-18)
- [x] T1.14 Ordinal: DB `"up"` + PUT `"up"` → persists `"Up"` + audit (B2)

### T2 HTTP integration — kills M-04..M-09, M-14..M-17, M-19

- [x] T2.1 Auth: anon 401; Operator GET 200; Operator PUT 403 catalog forbidden; Manager/Owner OK
- [x] T2.2 Malformed `{bad`, `""`, `[]` → 400 `invalid_money` non-problem+json (M-09, B1)
- [x] T2.3 Operator PUT malformed still 403 (B1 manager-first)
- [x] T2.4 Round-trip flip all 6 fields; separate GET matches (M-19)
- [x] T2.5 Strict/range HTTP mirrors T1 codes
- [x] T2.6 Audit HTTP: change / no-op / fail

### T3 Migration — kills M-02, M-03

- [x] T3.1 Fresh migrate → C1 defaults
- [x] T3.2 Upgrade from `008S51ShowErrorCode` with Step≠5000 Direction=Down → new cols defaults; Step/Direction preserved (M-02)
- [x] T3.3 Idempotent migrate
- [x] T3.4 Down drops exactly 4 new columns (M-03)

### T4 Payment regression — C9/C10

- [x] T4.1 Preview/confirm amounts equal baseline with C1 defaults
- [x] T4.2 Same amounts after non-default new flags (Step/Direction unchanged)

### T5 Compatibility

- [x] T5.1 `Pr4Review1IntegrationTests` rates path still green
- [x] T5.2 `PackageRemoval*` 59/59

## Phase 2 — Green product (allow-list only)

- [x] P2.1 Extend `BranchRoundingEntity` + seed (`DomainServices`)
- [x] P2.2 Migration `011S51RoundingSettings` + snapshot
- [x] P2.3 `RoundingSettingsService` (parse/role/audit/live-read)
- [x] P2.4 Optional `ParseStrictBool` on `OperatorStrictMoneyJson`
- [x] P2.5 `OperatorRoundingSettingsController` (raw body B1)
- [x] P2.6 DI in `ServerApplication.cs`

## Phase 3 — Mutant kill (M-01..M-19)

- [x] Apply each mutant → assert killer fails → revert → assert green
- [x] Record `mutants.md` + keep working tree clean

## Mutant → killer map

| Mutant | Killer task(s) |
| --- | --- |
| M-01 | T1.1, T3.1 |
| M-02 | T3.2 |
| M-03 | T3.4 |
| M-04 | T1.9, T2.1 |
| M-05 | T1.9, T2.1 |
| M-06 | T1.2, T2.5 |
| M-07 | T1.3, T2.5 |
| M-08 | T1.4, T2.5 |
| M-09 | T2.2 |
| M-10 | T1.5, T2.5 |
| M-11 | T1.6, T2.5 |
| M-12 | T1.6, T2.5 |
| M-13 | T1.7, T2.5 |
| M-14 | T1.8, T2.4 |
| M-15 | T1.10, T2.6 |
| M-16 | T1.11, T2.6 |
| M-17 | T1.12, T2.6 |
| M-18 | T1.13 |
| M-19 | T2.4 |
