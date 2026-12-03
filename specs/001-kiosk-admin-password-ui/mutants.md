# AC-M mutant table (slice A, r2 handoff)

Recorded **2026-12-03** on agent VM. Each row: apply production mutation → **RED** (filtered killing test) → revert → **GREEN**. Logs under `mutant-logs/`.

| ID | Mutation (production) | Killing test(s) | RED evidence (log:line) |
|----|-------------------------|-----------------|-------------------------|
| M01 | Skip `kiosk_old_password_required` empty check | `oldpw_empty_or_missing_old_when_set_returns_400_kiosk_old_password_required` | `M01-oldpw-required-skip-empty.log:7` (`Failed! 2`) |
| M02 | Skip `PasswordMatches` wrong-old branch | `oldpw_wrong_old_returns_400_kiosk_old_password_wrong_*` | `M02-oldpw-wrong-skip-match.log:3` |
| M03 | Comment out `kiosk.credential_old_password_failed` audit | same as M02 | `M03-oldpw-no-failed-audit.log:3` |
| M04 | Require old for Owner (`Manager \|\| Owner`) | `oldpw_owner_can_change_without_old_and_ignores_wrong_or_empty_old` | `M04-owner-no-bypass.log:3` |
| M05 | Skip `ValidatePasswordFormat` length gate | `ins07_format_rejections_return_400_invalid_password` | `M05-ins07-skip-format.log:3` (`Failed! 3`) |
| M06 | `401` mapper `ClearAllFields = false` | `kioskpw_put_mapper_401_returns_to_login_step_and_clears_fields` | `M06-put-401-no-clear.log:3` (`Assert.True() Failure` on `ClearAllFields`) |
| M07 | `403` uses `ErrGeneric` not `ErrRole` | `kioskpw_put_mapper_403_shows_role_message` | `M07-put-403-swap.log:3` |
| M08 | Swap put offline ↔ generic strings | `kioskpw_put_mapper_server_stopped_*`, `…transient_*` | `M08-put-offline-generic-swap.log:3` |
| M09 | Swap login offline ↔ generic strings | `kioskpw_login_mapper_server_stopped_*`, `…transient_*` | `M09-login-offline-generic-swap.log:3` |
| M10 | Drift `OldPasswordMessages.Wrong` | `oldpw_server_400_messages_exact_match_kioskpw_err_oldEmpty_and_oldWrong_v271` | `M10-server-400-message.log:3` |

**Test strengthen (r2):** `kioskpw_put_mapper_401_*` now asserts `mapped.ClearAllFields` (kills M06 without production change).