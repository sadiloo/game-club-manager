# Red-green log — S51 show-error-code implement

**Branch**: `cursor/s51-show-code`  
**GO**: APPROVED: implement specs/008-s51-show-error-code

## T010 Format unit tests

### RED
- Stub returned message always → `format_on_approved_example_byte_exact` Assert.Equal failure (expected `… (کد: station_busy)`, actual message only). Log: `/tmp/s51-format-red2.log`
- Stub formatted without C7 → `format_on_missing_code_returns_message_only_c7` Assert.Equal failure (actual `… (کد: )`). Log: `/tmp/s51-format-red3.log`

### GREEN
- `OperatorErrorDisplay.Format` implemented. Passed 3/3. Log: `/tmp/s51-format-green.log`

## T012 JS api() BT-C2/C3/C7

### RED
- Selftest body ran; assert fail: `index.html must contain SHOW_CODE_LABEL verbatim`. Log: `/tmp/s51-js-red.log`

### GREEN
- `formatOperatorErrorDisplay` + `api()` wire + checkbox. Passed jsdom selftest. Log: `/tmp/s51-all-green.log`

## T020–T023 Settings + BT-C4

### RED
- After entity+migration: `shift_state_includes_show_error_code_false` → `state must include showErrorCode`; `manager_put…` KeyNotFound. Log: `/tmp/s51-settings-red3.log`
- Strengthened BT-C4 under middleware leak mutant: Assert.Equal collections differ (`showErrorCodeLeak`). Log: `/tmp/s51-c4-red.log`

### GREEN
- Service/controller wired; BT-C4 asserts exact `{code,error,message}` keys. Settings 5/5 + suite 9/9. Logs: `/tmp/s51-settings-green.log`, `/tmp/s51-suite4.log`

## T030 Label UI

Covered by jsdom selftest label markers (RED then GREEN with T012).

## T040 Free-idle regression

Covered by jsdom freeidle-ok marker; mutant M-FREEIDLE-TOUCHED killed with assert `free-idle must return server message unchanged`.

## Mutants

`bash specs/008-s51-show-error-code/run-mutants.sh` → `ALL MUTANTS KILLED AND REVERTED` (`/tmp/s51-mutants10.log`).
