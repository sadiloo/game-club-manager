# per-test-red-r3.md

Parent RED baseline: **`26c03a5023e85e216648e740f72b949504ef37ce`**. GREEN head: r3 squashed commit on that parent.

Evidence paths (handoff bundle): `handoff/kioskpw-a-r3d/logs/red-*.log` and `green-*.log` (RED captured on `26c03a5` with r3 server tests checked out).

| ID | Test | RED on 26c03a5 | GREEN on head | RED log | GREEN log |
|----|------|----------------|---------------|---------|-----------|
| Srv-P1 | `oldpw_parallel_first_time_manager_create_only_one_succeeds` | Missing / 500 mix | 1×204, 7×409 | `logs/red-oldpw_parallel_first_time.log` | `logs/green-oldpw_parallel_first_time.log` |
| Srv-P2 | `oldpw_parallel_manager_puts_with_same_old_only_one_succeeds` | Absent (no F10) | 1×204, 1×400 | `logs/red-oldpw_parallel_manager.log` | `logs/green-oldpw_parallel_manager.log` |
| Srv-L128 | `oldpw_password_length_128_accepted` | No cap path | 204 | `logs/red-oldpw_password_length_128.log` | `logs/green-oldpw_password_length_128.log` |
| Srv-L129 | `oldpw_password_length_129_rejected_invalid_password` | 204 (no max) | 400 `invalid_password` + Persian length | `logs/red-oldpw_password_length_129.log` | `logs/green-oldpw_password_length_129.log` |
| Sh-P3 | `kioskpw_dialog_service_parallel_save_sends_exactly_one_put` | No service / no guard | 1 PUT | `logs/red-dialog_parallel_put.log` | `logs/green-dialog_parallel_put.log` |
| Sh-F1 | `kioskpw_dialog_service_login_when_server_stopped_shows_offline_without_throw` | Unhandled / wrong mapper path | `ErrOffline`, no throw | `logs/red-dialog_offline.log` | `logs/green-dialog_offline.log` |
| Sh-F6 | `kioskpw_dialog_service_step2_only_after_credentials_get_succeeds` | Step 2 before GET gate | Stays Login on GET fail | `logs/red-dialog_get_gate.log` | `logs/green-dialog_get_gate.log` |
| Sh-128 | `kioskpw_validator_accepts_password_length_128_rejects_129_with_too_long_error` | Client accepts 129 | `ErrTooLong` at 129 | `logs/red-shell_max128.log` | `logs/green-shell_max128.log` |

## Full-suite gates (head only)

| Log | Suite | Config | Expected |
|-----|-------|--------|----------|
| `logs/server-rel-Release.log` | Server.Tests | Release | 733/733 |
| `logs/server-dbg-Debug.log` | Server.Tests | Debug | 733/733 |
| `logs/shell-rel-Release.log` | Shell.Tests | Release | 154/154 |
| `logs/shell-dbg-Debug.log` | Shell.Tests | Debug | 154/154 |
| `logs/pkg-Release.log` | PackageRemoval* | Release | 59/59 |
| `logs/bill-Release.log` | Billing.Tests | Release | 222/222 |
| `logs/core-Release.log` | Kiosk.Core.Tests | Release | 229/229 |