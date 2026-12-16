# LOCKED mutants — S51 show-error-code

Locked at implement GO (صادق via بن, 2026-12-16 23:39 Tehran). App code only. Each killed by a named behavioural test (not a source-regex).

| Id | Fault | Killing test |
| --- | --- | --- |
| M-DEFAULT-ON | CLR or migration default `ShowErrorCode = true` | `show_error_code_entity_defaults_off` / GET state false |
| M-FORMAT-WHILE-OFF | Format applied when setting OFF | BT-C2-OFF-BYTE-IDENTICAL (`s51_show_error_code_jsdom_selftest`) |
| M-FORMAT-WRONG | ON format ≠ `message + " (کد: " + code + ")"` | BT-C3-ON-BYTE-EXACT |
| M-C7-REMOVED | ON + missing code still appends code/`undefined`/empty brackets | BT-C7-NO-CODE |
| M-AUTH-REMOVED | Update allowed without Manager/Owner | `operator_cannot_put_show_error_code` |
| M-MIDDLEWARE-CHANGED | ApiMiddleware / JSON shape changes with setting | BT-C4-API-UNCHANGED |
| M-STATE-OMIT | `GetLiveStateAsync` omits `showErrorCode` | `shift_state_includes_show_error_code_false` |
| M-PUT-DROP | PUT ignores `showErrorCode` | `manager_put_show_error_code_persists` |
| M-FREEIDLE-TOUCHED | Free-idle fetch formats code when ON | free-idle regression in js selftest |
| M-LABEL-WRONG | Label ≠ «نمایش کد خطا» or helper text added | label assert in js selftest / HTML |

Mutant runner: `specs/008-s51-show-error-code/run-mutants.sh` (separate script, not YAML).
