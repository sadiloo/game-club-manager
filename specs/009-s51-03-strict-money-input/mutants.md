# Locked mutants — S51-03 strict money input

Freeze sha256: `f6762e6905b3ede9af3e7cac6cd2e007fdf583c9c42188756c11ee45dc7b5573`  
Status: **19/19 KILLED** (0 survivors). Working tree restored after each inject.

| Mutant | Killer test (behavioural) | Result | Failing assertion snippet |
| --- | --- | --- | --- |
| M-ACCEPT-STRING | `ParseMoney_rejects_json_string` (`S51_03_RED_STRING_100`) | KILLED | `Assert.Throws() Failure: No exception was thrown` |
| M-ACCEPT-DECIMAL | `ParseMoney_rejects_decimal_or_exponent` (`S51_03_RED_DECIMAL_10_5`) | KILLED | `Assert.Throws() Failure: No exception was thrown` |
| M-MAXTOMAN-OFF | `ParseMoney_rejects_16_digit_positive` | KILLED | `Assert.Throws() Failure: No exception was thrown` |
| M-NEG-MAXTOMAN-SKIP | `ParseMoney_rejects_negative_beyond_MaxToman_magnitude` | KILLED | `Assert.Throws() Failure: No exception was thrown` (inject skipped neg digit+magnitude caps) |
| M-MAXTOMAN-EQ-REJECT | `ParseMoney_accepts_plus_and_minus_MaxToman` | KILLED | accept `±MaxToman` failed under `>=` reject mutant |
| M-NEG-OPENING-BLOCK | `ParseMoney_accepts_negative_inside_MaxToman` + opening service/HTTP | KILLED | negative `-50000` / opening reject under global-neg-ban |
| M-BDAY-PERCENT | `Birthday_percent_outside_0_100_throws_invalid_cap` | KILLED | `Assert.Throws() Failure: No exception was thrown` |
| M-BDAY-KIND | `Birthday_bad_windowKind_throws_invalid_policy` | KILLED | `Assert.Throws() Failure: No exception was thrown` |
| M-BDAY-DAYS | `Birthday_windowDays_below_1_throws_invalid_window_days` | KILLED | `Assert.Throws() Failure: No exception was thrown` |
| M-BDAY-WRITE-ON-REJECT | `Birthday_percent_outside_0_100_throws_invalid_cap` | KILLED | `Assert.Equal() Failure: Values differ Expected: 10 Actual: 77` |
| M-WRONG-CODE-MONEY | `ParseMoney_rejects_json_string` | KILLED | `S51_03_RED_STRING_100 code was invalid_rate` |
| M-WRONG-MSG-MONEY | `ParseMoney_rejects_json_string` | KILLED | `S51_03_RED_STRING_100 message was عدد معتبر وارد کنید.` |
| M-WRONG-BDAY-CODES | `Birthday_percent_outside_0_100_throws_invalid_cap` | KILLED | `Expected: "invalid_cap" Actual: "invalid_policy"` |
| M-BINDER-REJECT | `TopUp_json_string_amount_returns_400_shape_invalid_money` | KILLED | shape/`invalid_money` asserts fail under `long` binder DTO |
| M-CONTROLLER-PARSE | `TopUp_service_rejects_json_string_amount_without_http` | KILLED | `Assert.Throws() Failure: No exception was thrown` |
| M-PLAYERCOUNT-SKIP | `ParseCount_rejects_string…` + `GameTitle_playerCount_string…` | KILLED | `S51_03_RED_PLAYERCOUNT_STRING` / HTTP `Assert.Throws` no exception |
| M-CORRECTION-SKIP | `CorrectTopUp_service_rejects_string_newAmount` + HTTP correction | KILLED | `Assert.Throws() Failure: No exception was thrown` |
| M-RATE-LEGACY-PARSER | `PcRates_string_rate_returns_invalid_money` | KILLED | HTTP expected 400 `invalid_money`, string accepted |
| M-BILL-PAYMENT-SKIP | `ParsePaymentWires_rejects_string_amount` + bill HTTP | KILLED | `Assert.Throws() Failure: No exception was thrown` |

Logs: `/tmp/s51-03-mutant-M-*.log`, summary `/tmp/s51-03-mutant-results.txt` (NEG re-run after v2 inject).
