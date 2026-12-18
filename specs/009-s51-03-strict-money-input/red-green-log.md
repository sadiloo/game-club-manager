# Red→green log — S51-03 strict money input

Implement model: plain Auto (صادق 2026-12-18 10:37 Tehran, card `t1631s6508`)  
Branch: `cursor/s51-03-strict-money` from `2f45ee6a443c7f4ce126f28ab3f4941555ed928d`

## Protocol

Each behaviour: RED command + uniquely identifiable assertion failure → GREEN command + pass. Mutants: inject → kill → revert.

---

## Domain parser (T010–T016)

### RED

```bash
export PATH="$HOME/.dotnet:$PATH"
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj \
  --filter "FullyQualifiedName~S51_03_StrictMoneyDomainTests"
```

Stub `OperatorStrictMoneyJson` accepted strings/decimals and skipped MaxToman.

```
Failed!  - Failed:    10, Passed:     3, Skipped:     0, Total:    13
Failed …ParseMoney_rejects_json_string(… marker: "S51_03_RED_STRING_100")
  Assert.Throws() Failure: No exception was thrown
Failed …ParseMoney_rejects_json_string(… marker: "S51_03_RED_STRING_GROUPED")
Failed …ParseMoney_rejects_decimal_or_exponent(… marker: "S51_03_RED_DECIMAL_10_5")
Failed …ParseMoney_rejects_decimal_or_exponent(… marker: "S51_03_RED_DECIMAL_10_0")
Failed …ParseMoney_rejects_decimal_or_exponent(… marker: "S51_03_RED_EXPONENT_1e3")
Failed …ParseMoney_rejects_16_digit_positive
Failed …ParseMoney_rejects_negative_beyond_MaxToman_magnitude
Failed …ParseCount_rejects_string_decimal_over_digits(… "S51_03_RED_PLAYERCOUNT_STRING")
Failed …ParseCount_rejects_string_decimal_over_digits(… "S51_03_RED_PLAYERCOUNT_DECIMAL")
Failed …ParseCount_rejects_string_decimal_over_digits(… "S51_03_RED_PLAYERCOUNT_16DIGITS")
full log: /tmp/agent-test-vzLe.log /tmp/s51-03-domain-red.log
```

### GREEN

```bash
scripts/agent/test.sh … --filter "FullyQualifiedName~S51_03_StrictMoneyDomainTests"
Passed!  - Failed:     0, Passed:    13, Skipped:     0, Total:    13
full log: /tmp/agent-test-prhe.log
```

---

## Birthday C4 (T030–T034)

### RED

Temporarily skipped percent 0–100 range in `ParseBirthdayPercent`:

```bash
scripts/agent/test.sh … --filter "FullyQualifiedName~Birthday_percent_outside"
Failed!  - Failed:     2, Passed:     0, Total:     2
Failed …Birthday_percent_outside_0_100_throws_invalid_cap(percent: -1)
  Assert.Throws() Failure: No exception was thrown
Failed …Birthday_percent_outside_0_100_throws_invalid_cap(percent: 101)
full log: /tmp/s51-03-bday-red.log
```

### GREEN

Restored parser; same filter:

```
Passed!  - Failed:     0, Passed:     2, Total:     2
full log: /tmp/s51-03-bday-green.log
```

Full birthday domain suite green under targeted S51_03 run (103 passed incl. HTTP/service).

---

## HTTP / wiring

Service + HTTP tests authored against JsonElement service boundaries; green under:

```bash
GAMECLUB_TEST_DATABASE=Host=127.0.0.1;Port=55432;… \
scripts/agent/test.sh … --filter "FullyQualifiedName~S51_03_|…Ss14FixR1|…PcRatesApiTests"
Passed!  - Failed:     0, Passed:   103, Skipped:     0, Total:   103
```

---

## Mutants 19/19

See `mutants.md`. All injected, killed by behavioural tests, reverted. Working tree clean of mutant edits.
