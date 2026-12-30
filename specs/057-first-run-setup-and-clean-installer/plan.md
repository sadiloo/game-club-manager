# Implementation Plan: First-run setup and clean installer (`057-first-run-setup-and-clean-installer`)

**Branch**: `cursor/first-run-setup-and-clean-installer` | **Date**: 2026-12-23 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/057-first-run-setup-and-clean-installer/spec.md` (locked **BQ-1..BQ-6**, **Q1=C**, **Q2=C**, **T1..T10**; **0 open clarify questions**).

**Stage 1**: `specify` + `clarify` + `plan` + `tasks` + `analyze` only. **STOP before implement.** **NO PR**. **NO product / test / installer / docs / script code this push.**

**Base**: `main` `e59b7d4c4b92cfe3b5d4555db996f2a925fb98cd`.

## Summary

On base `e59b7d4c`, interactive server setup still creates Manager/Operator/backup pages and writes `{tmp}\checkpoint-accounts.json`. Postinstall requires three accounts. An installed server with empty `operator_users` and no `InitialUsers` throws in `DatabaseSeed.EnsureAsync`. There is no setup API. Secondary backup exists only as `-SecondaryBackupDir` on `CheckpointDailyBackup`.

Stage 3 (after explicit implement approval) will:

1. Write RED tests first (HTTP, seed, jsdom, Windows acceptance).
2. Let installed seed start with zero users when `InitialUsers` is empty, without creating default PINs.
3. Add anonymous `GET /api/operator/setup/status` and loopback-only `POST /api/operator/setup`, with rules in `FirstRunSetupService`.
4. Remove interactive account and secondary-backup pages. Keep `/ACCOUNTS=` and upgrade default-PIN pages. Write Q1 welcome copy and Q2 install-guide copy.
5. Persist secondary backup folder in one new table, mirror it to `backup-settings.json`, and make `backup-daily.ps1` read that file when `-SecondaryBackupDir` is omitted.
6. Add Manager/Owner Settings UI `#backupSecondarySection` and first-run panel UI `#firstRunSetup`.
7. Extend Windows installer acceptance with interactive clean install and silent 0-user setup+login, and recompute the leg-table SHA pin.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# Server net10.0; operator HTML/CSS/JS; Inno Setup `.iss`; Windows PowerShell `.ps1` |
| Primary types | `DatabaseSeed`, new `FirstRunSetupService`, new `BackupSettingsService`, thin controllers, `OperatorAuthorizationMiddleware`, `ApiKeyMiddleware` |
| Storage | PostgreSQL `operator_users` (existing) + one new single-row `branch_backup_settings` table. Sidecar `C:\ProgramData\Checkpoint\config\backup-settings.json` |
| Testing | xUnit via `scripts/agent/test.sh`; 0-user host; `NonLoopbackRemoteIpStartupFilter`; jsdom selftests; Windows `windows-2022 installer` acceptance |
| Target | Ubuntu net10 CI proves Server tests. Windows installer job proves wizard, postinstall, backup-daily, encoding |
| Constraints | Stage 1 = specs only; Stage 3 allow-list only; TDD; DDD; zero regex mutant killers; locked Persian only; one migration |
| Scale | Installer page removal; two setup routes; three backup-settings routes; one migration; panel setup + settings; two new acceptance legs |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **BQ-1** | No auto-login; login + banner + first Manager username + PIN focus | Panel success path never calls `/api/operator/auth/login` |
| **BQ-2** | Keep upgrade default-PIN pages | `InitializeWizard` else-branch default-PIN loop stays |
| **BQ-3** | 1 Manager + 0..9 extra; 1 Operator + 0..9 extra | Service cap 10 Managers and 10 Operators; UI checkboxes + count 1..9 |
| **BQ-4** | Backup Settings Manager and Owner only | `#backupSecondarySection` hidden for Operator; GET/check/PUT return 403 |
| **BQ-5** | Keep `/ACCOUNTS=`; interactive and silent-without-accounts are 0-user | Pages gone; missing accounts file writes no `InitialUsers` |
| **BQ-6** | Loopback only; status two fields; exact LAN message | `RemoteIpAddress` only; spoofed headers ignored; **M-19** |
| **Q1=C** | Exact welcome sentence | `ServerWizard.inc.iss` first-install `BaseWelcome` |
| **Q2=C** | Exact install-guide paragraph | `docs/install/server-install.fa.md` line 39 |
| **T1** | 409 already done; 403 non-loopback | Codes `setup_already_done` / `setup_localhost_only` |
| **T2** | Transaction + advisory lock + re-check | Constant `884_2003` (unused on base; `884_2001`/`884_2002` taken) |
| **T3** | `IsLoopbackAddress(..., false)` | No forwarded-headers middleware |
| **T4** | Exact anonymous paths | Status and POST setup on both allow-lists |
| **T5** | DB row + JSON sidecar; explicit `-SecondaryBackupDir` wins | Daily task registration unchanged |
| **T6** | `/ACCOUNTS=` keeps three-account JSON | Missing file is the 0-user path |
| **T7** | Dev/test default seed stays | First-run tests use a 0-user host |
| **T8** | OpenAPI + drift guard | Setup routes `"security": []`; drift test allow-list updated |
| **T9** | Encoding | `.iss` UTF-8 no BOM + LF; Persian `.ps1`/`.psm1` UTF-8 with BOM |
| **T10** | Three Windows acceptance groups | New legs + pin update; existing B1/R8f/B13 stay |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Stage 1 = `specs/057-*/**` only | PASS |
| TDD RED→GREEN | PASS — tasks require RED first |
| DDD: setup and backup rules in services, thin controllers | PASS |
| Zero regex/source-text mutant killers; locked Persian only | PASS |
| At most one EF migration, named after spec ID | PASS — `057FirstRunSetupAndCleanInstaller` |
| Stage 1 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

The repository constitution file is an unfilled template. This plan follows the Stage 1 brief, locked clarify answers, and `AGENTS.md` except where the brief overrides PR handling.

---

## Project structure

### Documentation (this feature)

```text
specs/057-first-run-setup-and-clean-installer/
├── spec.md
├── clarify-questions.md
├── plan.md
├── tasks.md
└── analyze.md
```

### Stage 3 allow-list (planned; **not implemented this Stage 1 push**)

```text
docs/install/server-install.fa.md
installer/README.md
installer/server/ServerWizard.inc.iss
installer/server/ServerPostinstallRun.iss
installer/tools/server-postinstall.ps1
installer/tools/backup-daily.ps1
installer/tools/acceptance/Invoke-AcceptanceCommon.ps1
installer/tools/acceptance/Invoke-B057-InteractiveCleanInstall.ps1          (NEW)
installer/tools/acceptance/Invoke-B057-SilentZeroUserSetup.ps1              (NEW)
installer/tests/ServerWizardStatic.Tests.ps1
installer/tests/BackupDailySettings.Tests.ps1                               (NEW)
scripts/windows/ci-installer-acceptance.ps1
scripts/windows/Test-CiInstallerAcceptanceLedger.ps1
src/GameClub.Server/Services/DomainServices.cs
src/GameClub.Server/Services/BillingExceptionUserMessages.cs
src/GameClub.Server/Setup/FirstRunSetupService.cs                           (NEW)
src/GameClub.Server/Services/BackupSettingsService.cs                       (NEW)
src/GameClub.Server/Controllers/OperatorSetupController.cs                  (NEW)
src/GameClub.Server/Controllers/OperatorBackupSettingsController.cs         (NEW)
src/GameClub.Server/Middleware/OperatorMiddleware.cs
src/GameClub.Server/Middleware/ApiMiddleware.cs
src/GameClub.Server/ServerApplication.cs
src/GameClub.Server/Data/AppDbContext.cs
src/GameClub.Server/Data/Entities/ShiftEntities.cs
src/GameClub.Server/Data/Migrations/*057FirstRunSetupAndCleanInstaller*
src/GameClub.Server/Data/Migrations/AppDbContextModelSnapshot.cs
src/GameClub.Server/openapi.json
src/GameClub.Server/wwwroot/operator/index.html
src/GameClub.Server/wwwroot/operator/app.js
tests/GameClub.Server.Tests/DatabaseSeedInitialUsersValidationTests.cs
tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs
tests/GameClub.Server.Tests/FirstRunSetupTests.cs                           (NEW)
tests/GameClub.Server.Tests/BackupSettingsTests.cs                          (NEW)
tests/GameClub.Server.Tests/FirstRunSetupJsTests.cs                         (NEW)
tests/GameClub.Server.Tests/Scripts/first-run-setup-selftest.mjs            (NEW)
tests/GameClub.Server.Tests/BackupSettingsJsTests.cs                        (NEW)
tests/GameClub.Server.Tests/Scripts/backup-settings-selftest.mjs            (NEW)
specs/057-first-run-setup-and-clean-installer/**
```

`Register-CheckpointDailyBackup.ps1` stays unchanged: new installs register the task without `-SecondaryBackupDir`; `backup-daily.ps1` reads the sidecar.

### Strictly forbidden in Stage 3

- Kiosk API contracts, `src/GameClub.Kiosk*/**`, `src/GameClub.Billing/**`
- `PackageRemoval*`
- A second EF migration
- Invented Persian copy
- Source-regex mutant killers
- Opening a PR in Stage 1
- Implementation in Stage 1

---

## Architecture

### 1. Seed (`DatabaseSeed.EnsureAsync`)

When `operator_users` is empty:

- If `InitialUsers` has entries, keep today’s validation and seed.
- Else if `allowDefaultDevelopmentUsers` is true, keep `manager`/`1234` and `operator`/`1111`.
- Else leave `operator_users` empty and return. Do **not** throw. Do **not** create default PINs.

Update `DatabaseSeedInitialUsersValidationTests.empty_initial_users_is_refused_and_never_creates_default_pins` and `null_configuration_without_development_defaults_is_refused` to assert success with zero users and no `1234`/`1111` hashes. Keep the other refusal tests.

### 2. First-run service and routes

`FirstRunSetupService` owns status, loopback, validation, lock, hash, and insert.

| Route | Auth | Behaviour |
| --- | --- | --- |
| `GET /api/operator/setup/status` | Anonymous | `{ needsSetup, canSetupHere }` only. `needsSetup` = user count == 0. `canSetupHere` = T3 loopback check |
| `POST /api/operator/setup` | Anonymous + loopback | Create all submitted users or none |

POST body: `{ "users": [ { "username", "pin", "pinConfirm", "role" } ] }`. Hidden UI cards are omitted by the panel.

Validation (installer rules, UI spec §1.7):

- Trim username. Length 3..20. `[A-Za-z0-9_.]` only.
- Normalize Persian/Arabic PIN digits. PIN 4..8 digits. Reject `1234`, `1111`, `0000`, and all-same-digit. Confirm must match.
- At least one `Manager` and one `Operator`. No `Owner`. Extra Managers ≤ 9. Extra Operators ≤ 9.
- Duplicates inside the payload are case-insensitive.

Flow:

1. Non-loopback → 403 `setup_localhost_only`. Message is the BQ-6 sentence. Ignore `Host` and `X-Forwarded-For`.
2. Begin transaction. `SELECT pg_advisory_xact_lock(884_2003)`.
3. Re-count users inside the lock. Count > 0 → 409 `setup_already_done`.
4. Validate all rows. Any failure → rollback, 400, zero inserts.
5. Insert hashed users (`OperatorAuthService.HashPin`) and audit `operator.first_run_setup` with usernames and roles only.
6. Commit. Return 200 `{ "created": <count> }` and **no** session cookie.

`MapOperatorMessage` uses `BillingExceptionUserMessages`. Add catalog entries whose Persian text is the UI spec / BQ-6 strings for the new codes (`setup_localhost_only`, `setup_already_done`, username/PIN field codes). Field errors also return `extras.fields`.

Allow-list both setup paths in `OperatorAuthorizationMiddleware` (`:41–42`) and `ApiKeyMiddleware` (`:23–24`). Match exact paths, same style as login/logout.

DI: `AddScoped<FirstRunSetupService>()` in `ServerApplication.ConfigureBuilder`.

0-user test host: isolated `gameclub_test_*` database, migrate, **truncate `operator_users`**, and start the server with `allowDefaultDevelopmentUsers: false` **or** skip the default seed after truncate. Do not reuse the shared factory seed that inserts `manager`/`operator`.

### 3. Localhost-only check (BQ-6, M-19)

```text
canSetupHere = LocalOpenSessionsController.IsLoopbackAddress(
    HttpContext.Connection.RemoteIpAddress,
    allowAnonymousNull: false)
```

Never read `Host`, `X-Forwarded-For`, or `X-Real-IP`. Do not call `UseForwardedHeaders`.

Behavioural tests:

- Non-loopback `RemoteIpAddress` (reuse `NonLoopbackRemoteIpStartupFilter`) → status `canSetupHere=false`; POST 403; zero users.
- Same non-loopback address **plus** `Host: localhost` → still 403.
- Same non-loopback address **plus** `X-Forwarded-For: 127.0.0.1` → still 403.
- Loopback POST succeeds on an empty database.

### 4. Installer

`ServerWizard.inc.iss` (UTF-8 no BOM + LF):

- Stop creating `Manager1Page`, `Manager2Page`, `OperatorPage`, and `BackupDirPage` on first install and on upgrade.
- Keep default-PIN page creation and validation (BQ-2).
- Stop `SaveAccountsJson` on the interactive path.
- `GetAccountsFile` still returns `{param:ACCOUNTS}` when present, else the tmp path. Interactive and silent-without-`/ACCOUNTS=` leave that tmp file absent.
- First-install welcome body becomes the Q1 locked sentence. Keep the existing WebView2 missing line append.
- `UpdateReadyMemo` no longer lists manager names or the backup folder on first install.

`ServerPostinstallRun.iss`: keep passing `-AccountsFile`. No page logic lives here.

`server-postinstall.ps1` (UTF-8 **with BOM**):

- If the accounts file is missing, skip hashing, write `server.json` **without** `InitialUsers`, and do not throw the three-account error.
- If `/ACCOUNTS=` file is present, keep today’s three-account parse, hash, role checks, and invalid-file exit 132.
- If the accounts file contains `secondaryBackupDir`, keep today’s backup registration and flag clear (B3 fixture).
- If secondary is empty, write `backup-secondary-missing.flag` and register the task without `-SecondaryBackupDir`.

Interactive silent `/ACCOUNTS=` CI legs stay on `Install-ServerSetup`, which always passes `/ACCOUNTS=`.

### 5. Backup settings

One migration `057FirstRunSetupAndCleanInstaller` creates `branch_backup_settings`:

- `Id` = 1
- `SecondaryBackupDir` text, empty string default

`BackupSettingsService`:

- GET returns `{ secondaryBackupDir, warnings }` for Manager/Owner.
- POST `/api/operator/settings/backup/check` validates and does not save.
- PUT saves, writes the sidecar JSON `{ "secondaryBackupDir": "..." }`, and updates `backup-secondary-missing.flag` per UI spec §2.7.
- Operator → 403 before body parse, matching rounding settings.
- Validation order from UI spec §2.5. Empty allowed. Same-drive is a warning. Folder is not created. UNC allowed; no same-drive check for UNC.
- Tests may override the ProgramData root and sidecar path.

`backup-daily.ps1` (UTF-8 **with BOM**):

- If `-SecondaryBackupDir` is passed and non-empty, keep today’s behaviour (B-3 flags).
- Else read `secondaryBackupDir` from `C:\ProgramData\Checkpoint\config\backup-settings.json` when that file exists.
- If the resolved secondary is empty, write `backup-secondary-missing.flag` with `پوشهٔ دوم پشتیبان انتخاب نشده است.` and finish the primary dump successfully.
- If the resolved secondary is set, copy or write the unavailable flag exactly as today.

Panel `#backupSecondarySection` is inserted in `#managerPanel` after `#usersAdminSection` (fallback `#kioskPasswordsSection`, else end of `#managerPanel`). Copy is UI spec §2.4 verbatim. Warnings follow §2.6.

### 6. Panel first-run

On `/operator` load, call `GET /api/operator/setup/status` before showing `#login`.

| Status | UI |
| --- | --- |
| `needsSetup && canSetupHere` | Show `#firstRunSetup`; hide `#login` |
| `needsSetup && !canSetupHere` | Hide setup form; show the BQ-6 sentence |
| `!needsSetup` | Today’s login |
| Status request fails | Today’s login + «وضعیت راه‌اندازی خوانده نشد. صفحه را تازه کنید.» + «تلاش دوباره» |

Form layout, copy, validation, extra-card rules, and submit states follow UI spec §1, except `setup.securityNote` is omitted (BQ-6). Success follows BQ-1. Race 409 shows «حساب‌ها قبلاً روی این سرور ساخته شده‌اند. با حساب خودتان وارد شوید.»

jsdom tests assert visible text and behaviour. They do not grep source.

### 7. OpenAPI

Add the five new routes to `src/GameClub.Server/openapi.json`. Setup GET/POST use `"security": []`. Backup settings use `OperatorSession`.

`OpenApiOperatorRoutesDriftTests` currently allows empty security only for login and logout POST (`:345–351`). Stage 3 extends that exception to `GET /api/operator/setup/status` and `POST /api/operator/setup`. Primary success for POST setup is `200`. Backup PUT/GET/check are `200`.

### 8. Encoding (mandatory)

- Every edited or new `.iss` file: **UTF-8 without BOM + LF**.
- Every edited or new `.ps1` / `.psm1` that contains Persian: **UTF-8 with BOM**. `server-postinstall.ps1` and `backup-daily.ps1` already have BOM; preserve it. New acceptance scripts that contain Persian flag text must be saved with BOM.
- Spec markdown: LF + trailing newline.

### 9. Windows CI (`windows-2022 installer`)

Job: `.github/workflows/ci.yml` `windows-2022 installer` → `scripts/windows/ci-installer.ps1 -Phase Acceptance` → `ci-installer-acceptance.ps1`.

Add two legs after `Reset-2` and before `B1`, each preceded by a reset if needed so `B1` still starts from a clean `/ACCOUNTS=` install:

| Leg | Script | Proof |
| --- | --- | --- |
| `Reset-057-Interactive` | `Reset-InstallerAcceptanceMachine.ps1` | Clean machine |
| `B057-InteractiveClean` | `Invoke-B057-InteractiveCleanInstall.ps1` | Start setup **without** `/VERYSILENT` and **without** `/ACCOUNTS=`. Drive Welcome → Next → Ready → Install → Finish with UI Automation. Assert wizard captions `حساب مدیر اول`, `حساب مدیر دوم`, `حساب اپراتور`, and `پوشهٔ دوم پشتیبان` never appear. Assert welcome body equals the Q1 sentence. Assert exit 0, no runtime-error dialog, services running, `operator_users` count 0 |
| `Reset-057-Silent` | `Reset-InstallerAcceptanceMachine.ps1` | Clean machine |
| `B057-SilentZeroUser` | `Invoke-B057-SilentZeroUserSetup.ps1` | `/VERYSILENT` **without** `/ACCOUNTS=`. Assert `InitialUsers` empty/omitted, server running, loopback status `{needsSetup:true, canSetupHere:true}` with exactly two fields, loopback POST setup of one Manager + one Operator, login with those PINs |

Keep existing legs:

- `B1` silent `/ACCOUNTS=` seeds 3 users
- `R8f-InvalidAccounts` exit 132
- `B13` default-PIN upgrade
- `B2` / `B4` upgrade and reinstall-kept-pg

After editing the leg table, recompute `$script:AcceptanceLegNamesSha256` from the ordered leg names. Update `Test-CiInstallerAcceptanceLedger.ps1` `$markers` with the new scripts. Every new `Invoke-*.ps1` must appear in the leg table.

Interactive automation is behavioural: it observes window captions and the live database. It does not grep `.iss` source.

Ubuntu CI runs `scripts/agent/test.sh all` and covers seed, setup HTTP, backup HTTP, OpenAPI drift, and jsdom.

### 10. Mutant killers (behavioural only)

| Mutant | Killer |
| --- | --- |
| M-1 | Installed-mode seed with empty `InitialUsers` starts and leaves 0 users |
| M-2 | After one user exists, POST setup → 409 and user count unchanged |
| M-3 | Concurrent POST setup: one 200, others 409, only winner rows |
| M-4 | Invalid second account → 400 and user count stays 0 |
| M-5 | Payload with Manager only → 400, 0 users |
| M-6 | Payload with Operator only → 400, 0 users |
| M-7 | PIN `1234` → 400, 0 users |
| M-8 | PIN confirm mismatch → 400, 0 users |
| M-9 | `Boss` and `boss` in one payload → 400, 0 users |
| M-10 | Status JSON has exactly `needsSetup` and `canSetupHere` |
| M-11 | Anonymous GET status → 200, not 401 |
| M-12 | Stored `PinHash` is not the plaintext PIN; login with that PIN works |
| M-13 | Operator PUT backup settings → 403; stored path unchanged |
| M-14 | jsdom: empty field shows empty warning; `C:\...` path shows same-drive warning |
| M-15 | Windows: save secondary via API (or write sidecar), run `backup-daily.ps1` with no `-SecondaryBackupDir`, dump file appears in that folder |
| M-16 | jsdom: `needsSetup=true, canSetupHere=true` shows `#firstRunSetup` and hides `#login` |
| M-17 | Interactive acceptance leg: account/backup captions never appear; install still succeeds with 0 users |
| M-18 | Silent install without `/ACCOUNTS=` exits 0 and server stays running |
| M-19 | Non-loopback POST with spoofed `Host: localhost` and with `X-Forwarded-For: 127.0.0.1` → 403, 0 users |

Temporary local mutant injection in Stage 3 is allowed only to prove RED, then fully reverted before commit.

---

## Implementation order

1. RED tests (seed, setup HTTP including M-19, backup HTTP, jsdom).
2. Seed allowance + setup service/controller/middleware/OpenAPI.
3. Backup table/service/controller + sidecar + `backup-daily.ps1`.
4. Panel setup + settings.
5. Installer pages, postinstall, Q1/Q2 copy, encoding check.
6. Windows acceptance legs + pin + ledger markers.
7. Targeted tests, then one full `scripts/agent/test.sh all`. Windows installer CI on the implementation SHA.

## Complexity tracking

| Item | Why needed | Simpler alternative rejected because |
| --- | --- | --- |
| JSON sidecar beside the DB row | `backup-daily.ps1` already reads files; task rewrite needs admin | Daily script querying PostgreSQL would put DB credentials into a second reader path |
| Drift-test security exception | Live drift guard treats every non-login operator route as session-only | Leaving setup routes undocumented fails OpenAPI drift |
| Interactive UI Automation leg | AC-1 / M-17 require observing the real wizard | Source regex on `.iss` is forbidden as a mutant killer |
