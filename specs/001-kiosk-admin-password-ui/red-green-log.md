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

## T049 — existing credential tests (2026-12-03)

`git diff 8c188639a340530af7aeb06aa47bce0a35dc2eed -- tests/GameClub.Server.Tests/KioskCredentialsApiTests.cs tests/GameClub.Server.Tests/KioskSetupVerifyLockTests.cs` → **empty**

Filter `KioskCredentialsApiTests|KioskSetupVerifyLockTests` → green with factory truncate `kiosk_credentials`.