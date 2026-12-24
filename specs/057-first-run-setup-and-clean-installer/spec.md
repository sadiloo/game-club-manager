# Feature Specification: First-run setup and clean installer (`057-first-run-setup-and-clean-installer`)

**Feature Branch**: `cursor/first-run-setup-and-clean-installer` (git); SpecKit dir `specs/057-first-run-setup-and-clean-installer`

**Created**: 2026-12-23

**Status**: Stage 1 Spec Kit — **`specify` + `clarify` + `plan` + `tasks` + `analyze`**. Clarify **Q1=C**, **Q2=C**, **T1..T10 approved** (`@Ui/Ux` locked copy via بن, `ask-wpy2zo`, `2026-12-24 03:09 UTC+3:30`). **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO product / test / installer / docs / script code this push**.

**Input**: Stage 1 brief for feature `057-first-run-setup-and-clean-installer` — simplify server installer + first-run account setup in the operator panel + move secondary backup folder to Settings.

**Base commit (branch root)**: `e59b7d4c4b92cfe3b5d4555db996f2a925fb98cd` (`main`, Merge PR #148).

**Stage 0 criteria**: `/cursor/stores/bot/briefs/first-run-setup-and-clean-installer/stage0/REPORT.md` sha256 `e1eb221092ce90efe07e5d205e82949d5497efe22e461f431939f87ea1b580df`.

**UI/UX spec**: `/cursor/stores/bot/briefs/first-run-setup-and-clean-installer/spec-mvp-panel-firstrun-backup.md` sha256 `a61392ced6b1fdd0fa071a1fc53a7ce5e07ff7e542bf95b60f01c1cf700ef108`.

**Classification (planned Stage 3, after implement approval)**: installer + server + operator panel. TDD RED→GREEN. DDD: first-run rules in `FirstRunSetupService`; backup-folder rules in `BackupSettingsService`; thin controllers. At most one EF migration, named after this spec ID. Zero invented Persian copy.

**Scope fence**:

### Stage 1 (this push) — ONLY

- `specs/057-first-run-setup-and-clean-installer/**`

### Strictly forbidden in Stage 1

- Any edit under `src/**`, `tests/**`, `installer/**`, `docs/**`, or `scripts/**`
- Opening / closing / merging a PR
- Implementation

---

## Goal

On live `main` (`e59b7d4c`), a first install still asks for Manager 1, Manager 2, Operator, and a secondary backup folder, then writes `{tmp}\checkpoint-accounts.json`. Silent `/ACCOUNTS=` skips those pages. Postinstall `accounts` requires exactly three accounts and writes `InitialUsers` into `C:\ProgramData\Checkpoint\config\server.json`. If `operator_users` is empty and `InitialUsers` is missing, an installed server throws and does not start. There is no first-run API and no panel backup setting. Secondary backup lives only as `-SecondaryBackupDir` on scheduled task `CheckpointDailyBackup`.

After this feature (Stage 3, after implement approval):

1. Interactive install, and silent install without `/ACCOUNTS=`, show no account pages and no secondary-backup page. `InitialUsers` stays empty. The server starts with zero panel users (`0-user setup mode`).
2. On the server machine, `/operator` offers first-run account setup. After submit, the panel does **not** auto-login.
3. Silent `/ACCOUNTS=` still seeds the fixture accounts. Invalid `/ACCOUNTS=` still exits 132. Upgrade default-PIN pages stay.
4. Manager and Owner set the secondary backup folder in Settings. Operator receives 403. Daily backup uses the saved folder without reinstall.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `e59b7d4c4b92cfe3b5d4555db996f2a925fb98cd` |
| Stage 0 sha256 | **PASS** — `e1eb221092ce90efe07e5d205e82949d5497efe22e461f431939f87ea1b580df` |
| UI/UX sha256 | **PASS** — `a61392ced6b1fdd0fa071a1fc53a7ce5e07ff7e542bf95b60f01c1cf700ef108` |
| Feature dir | **PASS** — `specs/057-first-run-setup-and-clean-installer` |
| Git branch | **PASS** — `cursor/first-run-setup-and-clean-installer` |
| Spec Kit | **PASS** — `.specify/` present; constitution is an unfilled template |
| `docs/CONTEXT.md` | Unfilled. README Domain through Still open has no installer / first-run / backup-folder rule |
| Goal already met on base? | **NO** — seed still throws; wizard still creates account and backup pages; no setup routes |
| Clarify | **PASS** — **0 open**; Q1=C, Q2=C, T1..T10 approved |
| Stage 1 fence | **PASS** — specs only |

### Observed `main` (`e59b7d4c`) ground truth (read-only)

| Claim | Confirmed on `e59b7d4c` |
| --- | --- |
| First-install pages | `InitializeWizard` creates `Manager1Page`, `Manager2Page`, `OperatorPage`, `BackupDirPage` (`ServerWizard.inc.iss:1135–1171`) |
| Silent skip | `ShouldSkipPage` skips those four pages when `/ACCOUNTS` is set (`:857–860`) |
| Upgrade backup page | `NeedUpgradeBackupPage` when not first install and `backup-secondary-missing.flag` exists (`:499–502`, `:1192–1214`) |
| Upgrade default-PIN pages | Created in `InitializeWizard` else-branch (`:1174–1189`); silent `/DEFAULTPINS=` |
| First-install welcome | `ServerWizard.inc.iss:1100` still says accounts are created in later steps |
| Accounts JSON | `SaveAccountsJson` writes manager1/manager2/operator + `secondaryBackupDir` (`:690–704`) |
| Accounts file path | `GetAccountsFile` prefers `{param:ACCOUNTS}` else `{tmp}\checkpoint-accounts.json` (`:1295–1301`) |
| Postinstall accounts arg | `ServerPostinstallRun.iss` always passes `-AccountsFile` from `GetAccountsFile` (`:6–8`, `:61`) |
| Three-account rule | `server-postinstall.ps1:307–308` throws unless `InitialUsers.Count` is 3 |
| Empty secondary flag | Backup phase writes `backup-secondary-missing.flag` with `پوشهٔ دوم پشتیبان انتخاب نشده است.` (`:357–358`) |
| Task registration | `Register-CheckpointDailyBackup.ps1` appends `-SecondaryBackupDir` only when non-empty; task `CheckpointDailyBackup`, SYSTEM, 09:00 Tehran |
| Daily copy | `backup-daily.ps1:62–71` copies only when `-SecondaryBackupDir` is non-empty; missing dir writes `پوشهٔ دوم پشتیبان در زمان اجرا در دسترس نیست.` and throws. Empty secondary does **not** write the missing flag |
| Seed throw | `DatabaseSeed.EnsureAsync` throws when users are empty, `InitialUsers` is empty, and `allowDefaultDevelopmentUsers` is false (`DomainServices.cs:1515–1564`) |
| Seed tests today | `DatabaseSeedInitialUsersValidationTests.empty_initial_users_is_refused_and_never_creates_default_pins` and `null_configuration_without_development_defaults_is_refused` expect that throw |
| Dev/test seed | Development or `gameclub_test_*` seeds `manager`/`1234` and `operator`/`1111` (`ServerApplication.cs:37–51`, `DomainServices.cs:1565–1572`) |
| Login | `POST /api/operator/auth/login` (`OperatorControllers.cs:18–34`); username lookup is exact (`OperatorLoginUsername.NormalizeForLoginLookup`) |
| Create user | `OperatorAuthService.CreateAsync` requires non-blank username/PIN, valid role, exact duplicate check; no installer PIN policy (`:384–416`) |
| Unique index | `IX_operator_users_Username` is case-sensitive (`AppDbContext.cs:288–293`) |
| Operator auth allow-list | `OperatorAuthorizationMiddleware` exempts only `/api/operator/auth/login` and `/api/operator/auth/logout` (`OperatorMiddleware.cs:41–42`) |
| API-key allow-list | `ApiKeyMiddleware` exempts `/operator`, login, logout (`ApiMiddleware.cs:21–27`) |
| Operator error map | `MapOperatorMessage` replaces operator API messages with `BillingExceptionUserMessages.ForCode` (`ApiMiddleware.cs:144–154`) |
| No forwarded headers | No `UseForwardedHeaders` in server source. Loopback helper: `LocalOpenSessionsController.IsLoopbackAddress` (`:49–66`) |
| Test non-loopback | `NonLoopbackRemoteIpStartupFilter` sets `Connection.RemoteIpAddress` |
| Advisory locks in use | `884_2001` (`OpenShiftAdvisoryLock`), `884_2002` (`WorkingDayCloseAdvisoryLock` and `OperatorMemberServices.cs:264`) |
| Panel login | `#login` in `index.html:240–246`; `loginBtn` posts login then shows `#app` (`app.js:1086–1149`) |
| Manager panel | `#managerPanel` shown for Manager and Owner (`app.js:1107–1108`). `#usersAdminSection` is inserted after `#kioskPasswordsSection` (`app.js:6815–6831`) |
| Settings pattern | Manager-only routes such as `GET/PUT /api/operator/settings/rounding` (`OperatorRoundingSettingsController`) |
| Backup UI today | No backup settings API. `#serverStatusChip` only |
| Latest migration | `20261222162335_053AuditActorSweepMachineStop` |
| OpenAPI drift | `OpenApiOperatorRoutesDriftTests` requires every live `/api/operator/*` route except login/logout POST to use `OperatorSession`; login/logout use `"security": []` |
| CI installer job | `.github/workflows/ci.yml` job `windows-2022 installer` runs `scripts/windows/ci-installer.ps1 -Phase Acceptance` |
| Leg table pin | `scripts/windows/ci-installer-acceptance.ps1:91–126`; pin `15ff5b7a49b449ef9845da60d3f587f6123de038784b93e62ba8ced4c6264442` |
| Ledger self-check | `scripts/windows/Test-CiInstallerAcceptanceLedger.ps1` `$markers` must list every acceptance `Invoke-*.ps1` |
| Unused-script gate | Acceptance folder `Invoke-*.ps1` / `Reset-*.ps1` not named in the leg table fails the driver (`ci-installer-acceptance.ps1:137–143`) |
| B1 | Silent `/ACCOUNTS=` ; asserts `InitialUsers.Count -eq 3` and fixture login (`Invoke-B1-CleanServerInstall.ps1`) |
| Invalid accounts | `Invoke-R8f-InvalidAccounts.ps1` expects exit 132 |
| Silent accounts fixture | `installer/ci/accounts-silent.json` includes `secondaryBackupDir` `C:\ProgramData\Checkpoint\backups\secondary-ci` |
| B13 | Silent upgrade with `/DEFAULTPINS=` (`Invoke-B13-DefaultPinUpgrade.ps1`) |
| Encoding today | `.iss` UTF-8 no BOM + LF. `server-postinstall.ps1`, `backup-daily.ps1`, `Register-CheckpointDailyBackup.ps1` UTF-8 **with BOM** + LF |
| Install guide | `docs/install/server-install.fa.md:39` says an empty initial-user list means install failure. Copied into the installer payload (`CheckpointServer.iss:65`) |
| English installer README | `installer/README.md:38` says empty `InitialUsers` makes the server refuse to start |
| Listen URL | Installed `server.json` sets `Urls` `http://0.0.0.0:5000` (`server-postinstall.ps1:305`) |
| Service identity | `New-Service CheckpointServer` with no custom account (LocalSystem default) (`server-postinstall.ps1:337`) |
| Acceptance helper | `Install-ServerSetup` always passes `/ACCOUNTS=` (`Invoke-AcceptanceCommon.ps1:548–549`) |
| InitialUsers repair | `Invoke-AcceptanceCommon.ps1:961–962` throws if `server.json` `InitialUsers` is missing |

---

## Clarifications

### Locked owner decisions (verbatim)

- **`BQ-1`:** After first-run setup submits, do **NOT** auto-login; redirect to the login screen with the confirmation banner, pre-fill the first Manager's username, and focus the PIN/password field (per `@Ui/Ux` spec).
- **`BQ-2`:** Preserve the `Default-PIN` pages in the installer **upgrade** path.
- **`BQ-3`:** 1 required Manager + optional checkbox & count selector for `1..9` extra Managers; 1 required Operator + optional checkbox & count selector for `1..9` extra Operators (per `@Ui/Ux` spec).
- **`BQ-4`:** The Backup section (`#backupSecondarySection` inside `#managerPanel` after `#usersAdminSection`) is strictly `Manager` and `Owner` only (Operator receives `403`).
- **`BQ-5`:** Keep `/ACCOUNTS=` for silent `/VERYSILENT` installs (backward compatibility for existing CI legs); in interactive installs (and silent installs without `/ACCOUNTS=`), show NO account pages and NO secondary backup folder page, leave `InitialUsers` empty, and start the server cleanly in `0-user setup mode`.
- **`BQ-6` (explicit owner decision by صادق):** First-run setup is allowed **ONLY from the server machine itself (`localhost` / `IPAddress.IsLoopback(context.Connection.RemoteIpAddress)`)** — NEVER trust `Host` or `X-Forwarded-For` headers:
  - `POST /api/operator/setup` MUST return `403` for any non-loopback request.
  - `GET /api/operator/setup/status` MUST return `{ "needsSetup": true|false, "canSetupHere": true|false }` (only these two minimal fields — never leak user count or usernames) so that when a non-server device opens `/operator` before accounts exist, instead of the setup form it sees this exact Persian message:
    `راه‌اندازی اولیه فقط از خود رایانهٔ سرور قابل انجام است. پنل را روی رایانهٔ سرور باز کنید و حساب‌ها را بسازید.`
    (This explicitly overrides and replaces any phone/LAN setup note in the `@Ui/Ux` spec.)
  - Include dedicated behavioural tests AND an explicit must-kill app-code mutant (`M-19`) for this localhost-only security check (including spoofed `Host: localhost` / `X-Forwarded-For: 127.0.0.1` headers).

### Locked clarify answers (verbatim) — `@Ui/Ux` via بن, `ask-wpy2zo`, `2026-12-24 03:09 UTC+3:30`

1. **`Q1` (`installer/server/ServerWizard.inc.iss:1100` — Option C, exact locked copy):**
   `این برنامه سرور چک‌پوینت، پایگاه داده و پنجرهٔ پیشخوان را روی این رایانه نصب می‌کند. پس از پایان نصب، در اولین اجرای پنل روی همین رایانه، حساب‌های مدیر و اپراتور را می‌سازید.`

2. **`Q2` (`docs/install/server-install.fa.md:39` — Option C, exact locked copy):**
   `سرور نصب‌شده هرگز رمزهای پیش‌فرض ۱۲۳۴/۱۱۱۱ نمی‌سازد. در نصب تازه بدون /ACCOUNTS= (با فهرست کاربران خالی)، سرور در حالت راه‌اندازی اولیه بالا می‌آید تا در اولین اجرای پنل (/operator) روی خود رایانهٔ سرور، حساب‌های مدیر و اپراتور را بسازید. اگر /ACCOUNTS= با فهرست کاربر داده شود، باید دست‌کم یک مدیر (Manager) داشته باشد و نقش فقط با نام پذیرفته می‌شود (Owner، Manager، Operator؛ عددهایی مثل 0 رد می‌شوند).`

3. **Localhost-only message in `#firstRunSetup` (confirmed verbatim):**
   `راه‌اندازی اولیه فقط از خود رایانهٔ سرور قابل انجام است. پنل را روی رایانهٔ سرور باز کنید و حساب‌ها را بسازید.`

4. **Technical defaults `T1..T10`:** Approved as written.

### UI spec items closed by the locked decisions or by the UI spec itself

| UI spec item | Ruling |
| --- | --- |
| §1.1.5 and §1.3 phone/LAN setup note `setup.securityNote` | **Replaced by BQ-6.** The setup form on the server machine does not show `این کار را همان روز نصب و روی رایانهٔ سرور یا گوشی خودتان انجام دهید.` A non-server device with `needsSetup=true` and `canSetupHere=false` shows only the BQ-6 sentence. |
| §1.1 status shape `setupRequired` | **Replaced by BQ-6** field names `needsSetup` and `canSetupHere`. |
| §1.8 example path `POST /api/operator/setup/first-run` | **Replaced by BQ-6** path `POST /api/operator/setup`. |
| ب-۱ LAN setup | **BQ-6** |
| ب-۲ extra-account cap | **BQ-3** (`1..9`) |
| ب-۳ case-insensitive duplicate | UI spec §1.7 / §1.8 already requires case-insensitive duplicate detection for first-run. Login lookup stays exact, matching live `LoginAsync`. |
| ب-۴ installer username/PIN rules on setup | UI spec §1.7 / §1.8 already requires the installer rules on the setup endpoint. |
| ب-۵ upgrade secondary-backup page | **BQ-5** “interactive installs” includes upgrade. The upgrade secondary-backup page is not shown. Existing installs set the folder in Settings. |
| §1.11 no auto-login | **BQ-1** |
| Panel strings marked «متن تازه» in the UI spec | Used **verbatim** from the UI spec. |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Clean interactive install starts with zero users (Priority: P1)

A cafe owner runs the server installer on the server PC and clicks through Welcome → Ready → Install → Finish. No manager, operator, or secondary-backup page appears. The welcome body is the Q1 locked sentence. The service starts. `operator_users` is empty.

**Why this priority**: Without a running 0-user server, first-run setup cannot happen.

**Independent Test**: Windows interactive acceptance leg plus server test that installed-mode seed with empty `InitialUsers` leaves zero users and does not throw.

**Acceptance Scenarios**:

1. **Given** a clean machine, **When** interactive server setup runs Next → Install, **Then** account pages and the secondary-backup page are absent, setup exits 0 with no runtime error, `CheckpointServer` is running, and `operator_users` count is 0. (**AC-1**)
2. **Given** silent `/VERYSILENT` without `/ACCOUNTS=`, **When** setup finishes, **Then** `server.json` has empty or omitted `InitialUsers`, the server is running, and `GET /api/operator/setup/status` from loopback is `{ "needsSetup": true, "canSetupHere": true }` with no other fields. (**AC-3**)

---

### User Story 2 — First-run setup on the server machine (Priority: P1)

On the server PC, `/operator` shows «تنظیمات اولیهٔ حساب‌ها و رمزها» when no panel user exists. The owner creates one Manager and one Operator, optionally 1..9 extra of each. Submit creates every account or none. The panel returns to login, does not sign in, shows the success banner, fills the first Manager username, and focuses the PIN field.

**Why this priority**: This is the replacement for installer account pages.

**Independent Test**: HTTP tests against a 0-user host, plus jsdom coverage of the setup form.

**Acceptance Scenarios**:

1. **Given** zero users and a loopback client, **When** `/operator` loads, **Then** `#firstRunSetup` is shown and `#login` stays hidden. (**AC-4**)
2. **Given** a valid payload with 1 Manager + 1 Operator, **When** loopback `POST /api/operator/setup` succeeds, **Then** both users exist with hashed PINs, status `needsSetup` is false, and each user can log in with the submitted PIN. (**AC-5**)
3. **Given** a successful setup, **When** the panel handles the response, **Then** it does not call login, shows «حساب‌ها ساخته شد. با نام کاربری و رمز یکی از مدیرها وارد شوید.», prefills the first Manager username, and focuses `#pin`. (**BQ-1**, **AC-5**)
4. **Given** missing Manager or Operator, bad username, case-insensitive duplicate, weak/short/non-digit/mismatched PIN, or more than 9 extras, **When** setup is posted, **Then** the response is 400, field errors are returned, and zero users are written. (**AC-6**)

---

### User Story 3 — Setup is localhost-only and permanently locked after the first user (Priority: P1)

A phone on the cafe LAN can open `/operator` before accounts exist, but it cannot create them. After any user exists, setup stays closed.

**Why this priority**: Whoever reaches an empty database first would otherwise own the cafe.

**Independent Test**: HTTP tests with `NonLoopbackRemoteIpStartupFilter`, including spoofed `Host` and `X-Forwarded-For`.

**Acceptance Scenarios**:

1. **Given** zero users and a non-loopback `RemoteIpAddress`, **When** `GET /api/operator/setup/status` runs, **Then** the body is exactly `{ "needsSetup": true, "canSetupHere": false }`. (**BQ-6**)
2. **Given** the same client, **When** `/operator` loads, **Then** the setup form is not shown and the page shows exactly `راه‌اندازی اولیه فقط از خود رایانهٔ سرور قابل انجام است. پنل را روی رایانهٔ سرور باز کنید و حساب‌ها را بسازید.` (**BQ-6**)
3. **Given** a non-loopback client, **When** `POST /api/operator/setup` runs, including with `Host: localhost` or `X-Forwarded-For: 127.0.0.1`, **Then** the response is 403 and no user is created. (**BQ-6**, **M-19**)
4. **Given** at least one user, **When** loopback `POST /api/operator/setup` runs, **Then** the response is 409 and no extra user is created. Status `needsSetup` is false. (**AC-7**)
5. **Given** N concurrent valid loopback setup posts on an empty database, **When** they finish, **Then** exactly one succeeds, the others return 409, and the database contains only the winner’s users. (**AC-8**)

---

### User Story 4 — Silent `/ACCOUNTS=`, upgrade, and kept-data reinstall stay compatible (Priority: P1)

Existing silent CI installs still seed the three fixture users. Upgrade still asks for replacement of default PINs. Reinstall that keeps PostgreSQL data keeps existing users and does not offer setup.

**Why this priority**: BQ-2 and BQ-5 keep current CI and upgrade behaviour.

**Independent Test**: Existing B1 / R8f-InvalidAccounts / B13 legs, plus upgrade and reinstall assertions.

**Acceptance Scenarios**:

1. **Given** silent setup with valid `/ACCOUNTS=`, **When** install finishes, **Then** the three fixture users exist and manager login works. (**AC-2**)
2. **Given** silent setup with invalid `/ACCOUNTS=`, **When** setup runs, **Then** exit code is 132. (**AC-2**)
3. **Given** an upgrade with users still on 1234/1111, **When** interactive upgrade runs, **Then** default-PIN pages still appear and are applied. Setup is not offered. (**AC-9**, **BQ-2**)
4. **Given** reinstall with kept PostgreSQL data and existing users, **When** the server starts, **Then** those users remain and setup is not offered. (**AC-10**)

---

### User Story 5 — Manager sets the secondary backup folder in Settings (Priority: P2)

After login, Manager or Owner sees «پشتیبان‌گیری» in `#managerPanel` after `#usersAdminSection`. They can check and save a folder on the server. Operator does not see the section and receives 403 from the API. Daily backup copies to the saved folder without reinstall.

**Why this priority**: The installer no longer asks for this folder.

**Independent Test**: HTTP role tests, path-validation tests, backup-daily behavioural test, jsdom warning tests.

**Acceptance Scenarios**:

1. **Given** a Manager or Owner session, **When** GET/PUT backup settings run, **Then** the secondary folder can be read and saved. An Operator session receives 403. (**AC-11**, **BQ-4**)
2. **Given** an empty saved folder, **When** Settings loads, **Then** the empty warning is shown and save of empty is allowed. A folder on the same drive as `C:\ProgramData` shows the same-drive warning and can still be saved. Relative or malformed paths return 400. (**AC-11**, **AC-13**)
3. **Given** a saved secondary folder, **When** daily backup runs, **Then** the dump is copied there. Clearing the folder stops the copy and writes the missing flag. (**AC-12**)
4. **Given** a saved folder, **When** the Manager reloads Settings, **Then** the path and live warnings persist. (**AC-13**)

---

### Edge Cases

- Status read failure: show today’s login form plus «وضعیت راه‌اندازی خوانده نشد. صفحه را تازه کنید.» and «تلاش دوباره». Do not hide login.
- Persian and Arabic digits in a PIN are normalized to Latin digits before validation, matching the installer.
- Hidden extra-account cards are not submitted and not validated.
- `canSetupHere` is true only when `IPAddress.IsLoopback` is true for `Connection.RemoteIpAddress` (including IPv4-mapped IPv6). Null remote address is not loopback on an installed server.
- `/ACCOUNTS=` silent install may still carry `secondaryBackupDir` from the accounts file, so existing B1 / B3 legs keep their fixture folder.
- Interactive install and silent install without `/ACCOUNTS=` leave the secondary folder empty and write the missing flag.
- Development and `gameclub_test_*` databases keep the existing default-user seed unless a test host opts into 0-user mode.
- UNC paths are accepted; same-drive warning is skipped for UNC, matching the installer.
- The server does not create the secondary folder. A missing folder is an error on check/save.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Interactive first install and interactive upgrade MUST NOT show Manager, Operator, or secondary-backup pages. (**AC-1**, **BQ-5**)
- **FR-002**: Silent install without `/ACCOUNTS=` MUST succeed with empty `InitialUsers` and zero users. (**AC-3**, **BQ-5**)
- **FR-003**: Silent install with valid `/ACCOUNTS=` MUST still seed the accounts file users. Invalid `/ACCOUNTS=` MUST still exit 132. (**AC-2**, **BQ-5**)
- **FR-004**: Installed-server seed MUST start with zero users when `InitialUsers` is empty. It MUST NOT create default PINs. (**AC-1**, **AC-3**)
- **FR-005**: Upgrade MUST keep default-PIN pages and MUST preserve existing users and PINs. (**AC-9**, **BQ-2**)
- **FR-006**: Reinstall with kept PostgreSQL data MUST keep existing users and MUST NOT offer setup. (**AC-10**)
- **FR-007**: `GET /api/operator/setup/status` MUST be anonymous and MUST return only `needsSetup` and `canSetupHere`. (**AC-3**, **BQ-6**)
- **FR-008**: `POST /api/operator/setup` MUST be allowed only when `operator_users` is empty and the connection is loopback. Non-loopback MUST return 403. The check MUST use `Connection.RemoteIpAddress` only. (**BQ-6**)
- **FR-009**: Setup MUST require exactly the visible accounts: 1 Manager and 1 Operator, plus 0..9 extra Managers and 0..9 extra Operators. Roles MUST be `Manager` or `Operator`. `Owner` MUST NOT be created. (**BQ-3**)
- **FR-010**: Setup MUST apply installer username and PIN rules, trim usernames, normalize Persian/Arabic PIN digits, and reject duplicates case-insensitively within the submission. Any validation failure MUST write zero users. (**AC-6**)
- **FR-011**: Setup MUST hash PINs with the existing `OperatorAuthService.HashPin` and MUST store no plaintext PIN. (**AC-5**)
- **FR-012**: Concurrent setup MUST create users for exactly one winner. (**AC-8**)
- **FR-013**: After setup, the panel MUST follow BQ-1 and MUST NOT auto-login.
- **FR-014**: When `needsSetup` is true and `canSetupHere` is false, `/operator` MUST show the BQ-6 Persian sentence and MUST NOT show the setup form.
- **FR-015**: Backup settings GET, path check, and PUT MUST allow Manager and Owner and MUST return 403 for Operator. (**BQ-4**, **AC-11**)
- **FR-016**: Secondary folder validation MUST follow UI spec §2.5. Empty is allowed. Same-drive is a warning. The folder is not auto-created.
- **FR-017**: Daily backup MUST use the saved secondary folder without reinstall. Clearing the folder MUST stop copying and MUST write `backup-secondary-missing.flag`. (**AC-12**)
- **FR-018**: Panel backup warnings and saved path MUST match UI spec §2.6 and MUST survive reload. (**AC-13**)
- **FR-019**: Every user-visible Persian string MUST be copied verbatim from the UI spec, BQ-6, Q1, Q2, or an existing live panel/installer string already cited by the UI spec. No new Persian sentence may be invented.
- **FR-020**: `.iss` edits MUST stay UTF-8 without BOM and LF. Any edited `.ps1` / `.psm1` that contains Persian MUST stay UTF-8 with BOM.
- **FR-021**: First-install welcome body MUST be the Q1 locked sentence. `docs/install/server-install.fa.md` line 39 MUST be the Q2 locked paragraph.

### Key Entities

- **Operator user**: existing `operator_users` row (`Username`, `PinHash`, `Role`, `IsActive`).
- **Backup settings**: persisted secondary folder path, empty when unset. Daily backup reads the same value the Settings API writes.
- **Setup status**: `{ needsSetup, canSetupHere }` only.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Interactive clean install reaches a running server with zero users and no account/backup wizard pages. (**AC-1**)
- **SC-002**: Silent `/ACCOUNTS=` and invalid `/ACCOUNTS=` keep today’s CI outcomes. (**AC-2**)
- **SC-003**: Loopback first-run creates the requested Manager and Operator accounts; those accounts can log in. (**AC-5**)
- **SC-004**: Non-loopback setup POST is 403 even with spoofed localhost headers, and status leaks neither count nor usernames. (**BQ-6**)
- **SC-005**: After one user exists, setup POST creates nothing. (**AC-7**)
- **SC-006**: Manager can change the secondary folder and the next daily backup uses it. Operator cannot. (**AC-11**, **AC-12**)
- **SC-007**: Windows installer CI and ubuntu CI are green on the implementation SHA, with Persian text encoding preserved. (**AC-14**)

### Stage 0 acceptance map

| ID | Covered by |
| --- | --- |
| AC-1 | US1, FR-001, FR-004, FR-021, SC-001 |
| AC-2 | US4, FR-003, SC-002 |
| AC-3 | US1, FR-002, FR-007 |
| AC-4 | US2, FR-014 |
| AC-5 | US2, FR-009, FR-011, FR-013, SC-003 |
| AC-6 | US2, FR-010 |
| AC-7 | US3, FR-008, SC-005 |
| AC-8 | US3, FR-012 |
| AC-9 | US4, FR-005 |
| AC-10 | US4, FR-006 |
| AC-11 | US5, FR-015, FR-016 |
| AC-12 | US5, FR-017, SC-006 |
| AC-13 | US5, FR-018 |
| AC-14 | SC-007, FR-020 |
| BQ-6 localhost AC | US3, FR-007, FR-008, FR-014, SC-004 |

### Candidate mutants

| ID | Mutant |
| --- | --- |
| M-1 | Seed throws on 0 users / no `InitialUsers` |
| M-2 | Setup allowed when users exist |
| M-3 | Advisory lock removed or count re-checked outside the lock |
| M-4 | Partial commit on validation failure |
| M-5 | Drop ≥1 Operator requirement |
| M-6 | Drop ≥1 Manager requirement |
| M-7 | Skip PIN policy (accept 1234) |
| M-8 | Skip PIN confirm match |
| M-9 | Case-sensitive duplicate check |
| M-10 | Status leaks count or usernames |
| M-11 | Status endpoint requires auth (401) |
| M-12 | Store plaintext PIN |
| M-13 | Backup settings PUT allowed for Operator |
| M-14 | Same-drive or empty warning never shown |
| M-15 | `backup-daily` ignores configured secondary |
| M-16 | Panel always shows login, never setup |
| M-17 | Installer still creates BackupDirPage or account pages |
| M-18 | Accounts phase still requires 3 accounts when no file |
| M-19 | Localhost-only check trusts `Host` or `X-Forwarded-For`, or allows non-loopback POST |

---

## Assumptions

- Panel Persian copy comes from the UI spec, except where BQ-6 replaces the phone/LAN note and the status field names.
- `POST /api/operator/setup` returning 409 when users already exist matches the UI spec race banner. The 403 in BQ-6 is the non-loopback case.
- `/ACCOUNTS=` keeps accepting the current three-account JSON, including optional `secondaryBackupDir`, so current silent CI legs stay valid.
- One EF migration may add the backup-settings row. First-run setup needs no new user table.
- `docs/CONTEXT.md` is unfilled; README Domain through Still open does not change this feature.
- Stage 3 allow-list, Windows CI legs, and mutant killers are in `plan.md` and `tasks.md`.

## Out of scope

- Creating an `Owner` account during first-run
- Auto-login after setup
- Trusting proxy headers for the localhost check
- Changing kiosk API contracts
- Implementing product code in Stage 1
