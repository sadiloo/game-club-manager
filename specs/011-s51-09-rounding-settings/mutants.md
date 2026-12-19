# Locked mutants — S51-09 rounding settings

Freeze sha256: `26030674002f2d78cb9c96fb5a1a7d79962ede3c446f3086cd9bf1f5d80089d4`  
Status: **19/19 KILLED** (0 survivors). Working tree restored from `/tmp/s51-09-pristine` after each inject (touch mtimes so incremental build recompiles).

Runner: `/tmp/s51-09-kill3.py` → console `/tmp/s51-09-mutant-console3.log` → detail `/tmp/s51-09-mutants3.log`  
Summary line: `==== SUMMARY 19/19 killed ====`

| Mutant | Killer test (behavioural) | Result | Inject |
| --- | --- | --- | --- |
| M-01 | `S51_09_RoundingSettingsDomainTests.entity_defaults_match_c1_q1` | KILLED | `ApplyToWallet` default `true`→`false` (entity + seed + EnsureRow) |
| M-02 | `…MigrationTests.upgrade_from_008_preserves_step_direction_and_applies_defaults` | KILLED | `WalletMinBillToman` migration `defaultValue: 5000L`→`0L` |
| M-03 | `…MigrationTests.down_removes_only_new_columns` | KILLED | Omit `DropColumn(AllowWalletShortBalanceDebt)` in `Down` |
| M-04 | `…HttpTests.operator_get_200_put_403_catalog` | KILLED | Allow `UserRole.Operator` in `RequireManager` |
| M-05 | `…HttpTests.operator_get_200_put_403_catalog` | KILLED | Add `RequireManager()` to `GetAsync` |
| M-06 | `…DomainTests.parse_missing_required_field_invalid_money` | KILLED | Default missing `walletMinBillToman` to `5000` |
| M-07 | `…DomainTests.parse_step_strict_money_rejects` | KILLED | Accept JSON string money via `long.TryParse` |
| M-08 | `…DomainTests.parse_bool_rejects_non_json_bool` | KILLED | Accept `"true"` / `1` in `ParseStrictBool` |
| M-09 | `…HttpTests.manager_malformed_or_non_object_body_invalid_money` | KILLED | Drop empty-body + `JsonException`→`invalid_money` mapping |
| M-10 | `…DomainTests.parse_step_non_positive_invalid_rounding` | KILLED | `step <= 0` → `step < 0` |
| M-11 | `…DomainTests.parse_wallet_min_negative_invalid_money` | KILLED | Remove `walletMin < 0` check |
| M-12 | `…DomainTests.parse_wallet_min_zero_ok` | KILLED | `walletMin < 0` → `walletMin <= 0` |
| M-13 | `…DomainTests.parse_bad_direction_invalid_rounding` | KILLED | Accept any non-null direction string |
| M-14 | `…DomainTests.parse_direction_normalizes` | KILLED | Return raw casing instead of `"Up"`/`"Down"` |
| M-15 | `…ServiceTests.changing_put_stages_rounding_settings_audit_with_before_after` | KILLED | Skip `audit.Stage(...)` |
| M-16 | `…ServiceTests.noop_put_writes_zero_audit` | KILLED | Remove `IsNoOp` early return |
| M-17 | `…ServiceTests.failing_put_after_enabled_false_does_not_persist_or_audit` | KILLED | Persist `enabled:false` before validation |
| M-18 | `…ServiceTests.live_read_returns_updated_row_not_hardcoded_defaults` | KILLED | Hardcode C1 defaults in `GetLiveAsync` |
| M-19 | `…HttpTests.manager_and_owner_put_round_trip_all_six_fields` | KILLED | Omit `AllowWalletShortBalanceDebt` persist |

Post-run: `git status --porcelain` product files match pristine (no mutant residue).  
`diff` pristine vs working tree for service/controller/migration: empty.
