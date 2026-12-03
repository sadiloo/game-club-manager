# red-green-log.md (slice A)

Base commit for characterization: **`8c188639a340530af7aeb06aa47bce0a35dc2eed`**

## CHARACTERIZATION — Shell.Tests baseline (before T030)

Release **105/105**, Debug **105/105** (logs `/tmp/agent-test-3M0c.log`, `/tmp/agent-test-rfNa.log`).

## BASE_ABSENT

New topic tests absent on base (`No test matches` for `FullyQualifiedName~kioskpw`, `oldpw_*`, `kio17_*`).

## RED / GREEN (implementation)

| Task | Test(s) | Red (summary) | Green (summary) | Log |
|------|---------|---------------|-----------------|-----|
| T010 | `oldpw_server_400_messages_exact_match_*` | 400 without Persian messages (product) | Service literals + pass | `/tmp/agent-test-6hhf.log` |
| T011 | `oldpw_*` (9) | 400/403/204 wrong without oldPassword branch | `SetCredentialAsync` old-password branch | `/tmp/agent-test-6hhf.log` |
| T012 | `ins07_*` (6 + theories) | N/A credential row pollution on shared DB | Truncate `kiosk_credentials` in `ResetAsync` + pass | `/tmp/agent-test-htUh.log` |
| T013 | `kio17_*` | 409/429 lock pollution full suite | Lock clear in reset helper + pass | `/tmp/agent-test-htUh.log` |
| T014 | `acl18_*` | absent on base | pass | `/tmp/agent-test-6hhf.log` |
| T020 | `kio17_verifier_*` | absent on base | pass **229/229** | `/tmp/agent-test-LMj4.log` |
| T030–T031 | `kioskpw_*` (32 rows) | absent on base | pass **137/137** R+D | `/tmp/agent-test-25lS.log` |
| T040–T042 | Windows compile | N/A Linux | `build.sh` Shell net48 ok; Windows **NOT RUN** locally | `/tmp/agent-build-s5gt.log` |
| T049 | `KioskCredentialsApiTests` unchanged diff | — | empty diff vs `8c188639`; pass with truncate | `/tmp/agent-test-WEmo.log` |
| T050 | Full gates | — | Server **719/719** R+D, PackageRemoval **59/59**, Kiosk.Core **229**, Shell **137/137**, Billing unchanged | `/tmp/agent-test-htUh.log` |
| T051 | AC-M mutants | 10 production mutants → RED on named tests | reverted → GREEN | `mutant-logs/*.log`, `mutants.md` |
| r2 | `kioskpw_put_mapper_401_*` strengthen | — | asserts `ClearAllFields` (kills M06) | `M06-put-401-no-clear.log` |

## r3 (review `26c03a5` → one commit on top)

| Task | Test(s) | Red | Green | Log |
|------|---------|-----|-------|-----|
| F10 | `oldpw_parallel_manager_puts_with_same_old_only_one_succeeds` | absent on base | `ExecuteUpdate` conditional hash + pass | `/tmp/agent-test-UHGi.log` |
| T1 | hash asserts in `KioskPasswordUiContractTests` | stale tracked reads | `AsNoTracking` + fresh scope | `/tmp/agent-test-UHGi.log` |
| T2 | WPF operator login | mapper-only stub | stub `HttpMessageHandler` + real window | NOT RUN Linux; build net48 ok |
| T4 | setup lock IP | `unknown` | fixed TEST-NET IP | `/tmp/agent-test-UHGi.log` |
| T5 | `KioskPasswordDialogServiceTests` (S1,S2,S3,S8) | absent on base | pass | `/tmp/agent-test-Flhr.log` |
| F1–F9 | `KioskPasswordDialogService` + window | review gaps | Shell build + 144 Shell tests | `/tmp/agent-test-xiFY.log`, `/tmp/agent-build-c4X7.log` |
| Gate | full | — | Server **733/733** R+D, Shell **154/154** R+D, Billing **222**, Kiosk.Core **229**, PackageRemoval **59** | `handoff/kioskpw-a-r3d/logs/` |

Detail table: [`per-test-red-r3.md`](./per-test-red-r3.md). Handoff logs mirrored under agent store `handoff/kioskpw-a-r3/`.

## r3d (`262ea28` → docs/evidence + S-1 + new≠current)

| Item | Notes |
|------|--------|
| Q6 S-1 | `KioskCredentialOldPasswordLockTracker` (5 / 15 min, per role, 429 Persian lock message) |
| Q7 | `kiosk_new_password_same_as_current` after old verify, before cross-role differ |
| F11 | Removed redundant `[JsonIgnore]` on `PutBody.OldPassword` |
| Lock id | Stable `RoleAdvisoryLockId` (no `HashCode.Combine`) |
| Evidence | RED on `26c03a5` for Srv-P1/P2/L129 + S-1/new-same characterization; `handoff/kioskpw-a-r3d/logs/` |

## r3c (`481ef8c` → fix, parent `9216e95`)

| Area | Change | Green |
|------|--------|-------|
| Spec conflict | Restored 400 `kiosk_old_password_required` for omitted `oldPassword` when row existed at request start; concurrent create losers use advisory lock + `roleExistedAtStart` snapshot (409 only on lost insert race) | `oldpw_empty_or_missing_*` unchanged vs `26c03a5`; parallel 20×1+7 |
| Handoff | `format-patch 9216e95..HEAD` (two patches), not `-1 9216e95` | `handoff/kioskpw-a-r3c/` |

## RED / GREEN (r3 review, parent `26c03a5`)

| Area | Test(s) | Red (on 26c03a5) | Green | Log |
|------|---------|------------------|-------|-----|
| F10 first-time race | `oldpw_parallel_first_time_manager_create_only_one_succeeds` | Parallel losers 500 or 400 wrong | 1×204, 7×409 conflict | see handoff `agent-test-*.log` |
| Max 128 | `oldpw_password_length_*`, `kioskpw_validator_accepts_password_length_*` | No cap / client accepts 129 | 128 ok, 129 `invalid_password` + length message / `ErrTooLong` | `handoff/kioskpw-a-r3d/logs/red-*.log` |
| Dialog blockers | `kioskpw_dialog_service_login_when_server_stopped_*`, transient failure, `parallel_save_sends_exactly_one_put` | Missing `KioskPasswordDialogService` | pass | handoff |
| P-7 | `kioskpw_dialog_service_after_first_create_shows_old_field_without_relogin` | Stale `ShowOldField` | `RefreshOldFieldVisibility` after 204 | handoff |

## T049 — existing credential tests (2026-12-03)

`git diff 8c188639a340530af7aeb06aa47bce0a35dc2eed -- tests/GameClub.Server.Tests/KioskCredentialsApiTests.cs tests/GameClub.Server.Tests/KioskSetupVerifyLockTests.cs` → **empty**

Filter `KioskCredentialsApiTests|KioskSetupVerifyLockTests` → green with factory truncate `kiosk_credentials`.