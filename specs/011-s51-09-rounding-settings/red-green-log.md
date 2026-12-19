# Red→green log — S51-09 rounding settings

Branch: `cursor/s51-09-rounding-settings` (from plan commit `c74d231`)  
Protocol: behavioural tests first; product green; then inject locked mutants M-01..M-19 (kill → restore).

## Domain / service / HTTP / migration / payment (S51_09_*)

### RED (isolation / fixture before ResetRounding helpers)

```bash
export PATH="$HOME/.dotnet:$PATH"
export GAMECLUB_TEST_DATABASE="Host=127.0.0.1;Port=55432;Database=gameclub_test_ci_template;Username=gameclub;Password=gameclub"
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj \
  --filter "FullyQualifiedName~S51_09_Rounding"
```

```
Failed!  - Failed:     5, Passed:    58, Skipped:     0, Total:    63, Duration: 14 s
  Failed …failing_put_after_enabled_false_does_not_persist_or_audit
    Assert.True() Failure Expected: True Actual: False
  Failed …get_returns_c1_defaults
    Assert.True() Failure Expected: True Actual: False
  Failed …operator_get_ok_put_forbidden
    Assert.Equal() Expected: 5000 Actual: 2500
  Failed …noop_put_writes_zero_audit
    Assert.Equal() Expected: 0 Actual: 1
  Failed …MigrationTests.fresh_latest_has_c1_defaults
    Assert.True() Failure Expected: True Actual: False
full log: /tmp/agent-test-ppAa.log
```

### GREEN (after ResetRoundingRow / migration isolation + product green)

```bash
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj \
  --filter "FullyQualifiedName~S51_09_Rounding"
```

```
Passed!  - Failed:     0, Passed:    63, Skipped:     0, Total:    63, Duration: 15 s
full log: /tmp/agent-test-jSAx.log
```

Also green: `Pr4Review1IntegrationTests` 14/14; `PackageRemoval*` 59/59.

---

## Mutant kill (M-01..M-19) — each inject is RED, restore is GREEN

```bash
python3 /tmp/s51-09-kill3.py
# console: /tmp/s51-09-mutant-console3.log
```

Representative RED under inject (mutant_rc=1), then GREEN after restore (green_rc=0):

| Mutant | RED assertion (inject) |
| --- | --- |
| M-01 | `entity_defaults_match_c1_q1` — `Assert.True` ApplyToWallet Expected True Actual False |
| M-02 | upgrade test — Expected WalletMin 5000 Actual 0 |
| M-03 | down test — Expected column count 0 Actual 1 |
| M-04 | operator PUT — Expected Forbidden Actual OK |
| M-09 | malformed body — shape/`invalid_money` fails under problem+json fallthrough |
| M-15 | audit Stage skipped — audit count not +1 |
| M-18 | live read hardcoded — Expected Enabled False Actual True |
| M-19 | round-trip — Expected allowDebt False Actual True |

```
OK M-01 .. OK M-19  (each mutant_rc=1 green_rc=0)
==== SUMMARY 19/19 killed ====
```

Working tree restored to pristine after final mutant; no survivors.

---

## Full suite (Linux)

```bash
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj \
  --filter "Category!=MutantRed&Category!=WindowsServer"
```

```
Passed!  - Failed:     0, Passed:  1336, Skipped:     0, Total:  1336, Duration: 10 m 31 s
full log: /tmp/agent-test-0by6.log
```

Note: `PcInternetRatesMigrationTests.BuildLegacySnapshotJsonAsync` switched to SQL reads of `StepToman`/`Direction` so pre-011 Down schemas do not 42703 against the expanded `BranchRoundingEntity` (S51-09 columns).
