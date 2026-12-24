# Feature Specification: Selectable install path (`058-selectable-install-path`)

**Feature Branch**: `cursor/selectable-install-path` (git); SpecKit dir `specs/058-selectable-install-path`

**Created**: 2026-12-24

**Status**: Stage 1 Spec Kit — **`specify` + `clarify`**. Clarify found **open BUSINESS and PERSIAN UI COPY questions**. **STOP before `plan` / `tasks` / `analyze` / `implement`**. **NO PR**. **NO product / test / installer / docs / script code this push**.

**Input**: Stage 1 brief for feature `058-selectable-install-path` — make the Checkpoint server install location selectable; the chosen folder is the root for the application, PostgreSQL, data, backups, logs, and tools.

**Base commit (branch root)**: `7c3d1e3742d0eeda2d8d2a8e7e75e0425e58b142` (`main`, Merge PR #149).

**Stage 0 criteria**: `/cursor/stores/bot/058-selectable-install-path/stage0/REPORT.md` sha256 `e9c459686ae91517a6021b1063217d56f515558c0dcfc20f6c4c1da7270cbee2`.

**UI/UX spec**: `/cursor/stores/bot/058-selectable-install-path/spec-mvp-installer-select-dir.md` sha256 `847c070a7e9b02f275ff4b5e074d6f6a88ecf7faccc86eb7c814c55eb682d3dd`.

**Classification (planned Stage 3, after implement approval)**: server installer + postinstall/tools + Server/Shell runtime + operator panel backup settings + Windows acceptance harness. TDD RED→GREEN. DDD for backend path/backup rules. Zero invented Persian copy. Kiosk installer out of scope (`BQ-6`).

**Scope fence**:

### Stage 1 (this push) — ONLY

- `specs/058-selectable-install-path/**`

### Strictly forbidden in Stage 1

- Any edit under `src/**`, `tests/**`, `installer/**`, `docs/**`, or `scripts/**`
- Opening / closing / merging a PR
- Implementation
- `plan.md` / `tasks.md` / `analyze.md` while BUSINESS or PERSIAN UI COPY questions remain open

---

## Goal

On live `main` (`7c3d1e37`), the server installer hides the directory page (`DisableDirPage=yes`) and uses a split layout: binaries in `C:\Program Files\Checkpoint\Server`, PostgreSQL in `C:\Program Files\Checkpoint\PostgreSQL`, and data in `C:\ProgramData\Checkpoint\{config,pgdata,backups,logs}`. Uninstall deletes `{app}` (`...\Checkpoint\Server`) and leaves PostgreSQL binaries and ProgramData. Runtime, Shell, panel backup copy, daily backup, restore, and the Windows acceptance harness all hardcode those roots.

After this feature (Stage 3, after implement approval):

1. A fresh interactive install shows `wpSelectDir`. Default is `C:\Checkpoint` with `AppendDefaultDirName=no`. The chosen `{app}` is the root for `Server`, `PostgreSQL`, `tools`, `docs`, `pgdata`, `config`, `backups`, and `logs`.
2. Path validation applies the 13 UI/UX rules in order. Non-Latin/Persian paths are rejected. Upgrade hides/locks the directory page and rejects a different `/DIR=`.
3. Fresh installs place binaries and data under `{app}`. Legacy split upgrades keep ProgramData and do not move the database (`BQ-3`).
4. Uninstall never deletes `{app}` as a whole. It removes only binaries/services/scheduled task (`Server`, `PostgreSQL`, `tools`, `docs`, `_thirdparty`) and always preserves `pgdata`, `config`, `backups`, `logs` (`BQ-10`).
5. ACL hardening disables inheritance on the chosen root, including non-system drives. Same-drive backup warning uses the real primary backup drive. `GET /api/operator/settings/backup` returns `primaryBackupDir`.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `7c3d1e3742d0eeda2d8d2a8e7e75e0425e58b142` |
| Stage 0 sha256 | **PASS** — `e9c459686ae91517a6021b1063217d56f515558c0dcfc20f6c4c1da7270cbee2` |
| UI/UX sha256 | **PASS** — `847c070a7e9b02f275ff4b5e074d6f6a88ecf7faccc86eb7c814c55eb682d3dd` |
| Feature dir | **PASS** — `specs/058-selectable-install-path` |
| Git branch | **PASS** — `cursor/selectable-install-path` |
| Spec Kit | **PASS** — `.specify/` present; constitution is an unfilled template |
| `docs/CONTEXT.md` | Unfilled. README Domain through Still open has no installer-path rule |
| Goal already met on base? | **NO** — `DisableDirPage=yes`; split Program Files / ProgramData layout; `[UninstallDelete] {app}` |
| Clarify | **OPEN** — BUSINESS and PERSIAN UI COPY questions in `clarify-questions.md` |
| Stage 1 fence | **PASS** — specs only |

### Observed `main` (`7c3d1e37`) ground truth (read-only)

| Claim | Confirmed on `7c3d1e37` |
| --- | --- |
| Dir page hidden | `installer/server/CheckpointServer.iss:31` `DisableDirPage=yes` |
| Default dir | `CheckpointServer.iss:30` `DefaultDirName={pf}\Checkpoint\Server` |
| PostgreSQL payload | `CheckpointServer.iss:61` `DestDir: "{pf}\Checkpoint\PostgreSQL"` |
| Data dirs | `CheckpointServer.iss:69–73` `[Dirs] {commonappdata}\Checkpoint{,\config,\pgdata,\backups,\logs}` `Permissions: admins-full` |
| Uninstall wipe | `CheckpointServer.iss:95` `[UninstallDelete] filesandordirs {app}` |
| First-install detect | `ServerWizard.inc.iss:105` `{commonappdata}\Checkpoint\config\server.json` |
| Kept/refuse pgdata | `ServerWizard.inc.iss:157–197` `{commonappdata}\Checkpoint\pgdata`; exit 130 message |
| Same-drive wizard | `ServerWizard.inc.iss:682–687` compares with `C:\ProgramData` |
| Upgrade PIN / session probes | `ServerWizard.inc.iss:727` and `:873` `{pf}\Checkpoint\Server\...` |
| Ready memo | `ServerWizard.inc.iss:1173–1174` hardcoded Program Files / ProgramData |
| Welcome copy | `ServerWizard.inc.iss:1100` and `:1110–1111` match UI/UX §1 |
| Postinstall roots | `server-postinstall.ps1:8,19–23` Program Files / ProgramData defaults |
| icacls unquoted | `CheckpointInstall.Common.psm1:309` `icacls $ConfigPath ...` |
| Task XML unescaped | `Register-CheckpointDailyBackup.ps1:9,35` |
| PG PATH fallback | `CheckpointDbConfig.ps1:49–54` |
| Server config/logs | `WindowsServiceHosting.cs:9–15` ProgramData defaults |
| SetupCli | `SetupCli.cs:97` ProgramData `server.json` |
| Backup primary | `BackupSettingsService.cs:44–45`; same-drive is letter `C` (`:265–270`) |
| Backup GET | `OperatorBackupSettingsController.cs:16` returns only `secondaryBackupDir` and `warning` |
| Panel copy | `app.js:7295` hardcoded `C:\ProgramData\Checkpoint\backups` |
| Shell paths | `ShellPaths.cs:13–16` ProgramData |
| B057 interactive walk | `Invoke-B057-InteractiveCleanInstall.ps1:125–132` Welcome → «انتخاب کار» → «آماده برای نصب» |
| Install guide | `docs/install/server-install.fa.md:5–8` «مسیرها ثابت‌اند» |
| Encoding today | `.iss` UTF-8 no BOM + LF. Shipped Persian `.ps1/.psm1` UTF-8 with BOM + LF |

---

## Clarifications

### Locked owner decisions (verbatim)

1. **BQ-1 (Default path):** `C:\Checkpoint` with `AppendDefaultDirName=no` (per UI/UX spec; user can choose any valid drive/folder such as `D:\Checkpoint`).
2. **BQ-2 (Subfolder layout inside `{app}`):** `Server`, `PostgreSQL`, `tools`, `docs`, `pgdata`, `config`, `backups`, `logs` (so `{app}\backups` matches the Ready page in the UI/UX spec verbatim).
3. **BQ-3 (Upgrading legacy installs):** When upgrading an existing legacy split install (`Program Files` + `ProgramData`), preserve the existing data path and do NOT move the database mid-upgrade; all fresh installs place both app binaries and data under `{app}`.
4. **BQ-4 (Path locked on upgrade):** On Upgrade, `wpSelectDir` is hidden/locked (`UsePreviousAppDir=yes`) and passing a different `/DIR=` is rejected with the exact Persian error message from the UI/UX spec.
5. **BQ-5 (Non-Latin/Persian paths):** Reject non-Latin/Persian paths with the exact Persian error message from the UI/UX spec (for PostgreSQL on Windows compatibility).
6. **BQ-6 (Scope):** Server installer (`CheckpointServer`) + scripts/services/runtime code of Server, Shell, and panel backup settings ONLY. Kiosk installer is explicitly out of scope.
7. **BQ-7 (Path validation):** Implement all 13 validation rules from the UI/UX spec in their exact specified order (reject UNC/network, drive root, removable/non-NTFS, non-empty folder on fresh install, etc.).
8. **BQ-8 (Same-drive backup warning):** Compare against the actual drive of the install / primary backup folder, and add `primaryBackupDir` to `GET /api/operator/settings/backup` (per UI/UX spec).
9. **BQ-9 (Reinstall after Uninstall at a new path):** Treat as a fresh install at the new path and leave any leftover data at the old path completely untouched.
10. **BQ-10 (Data preservation on Uninstall):** Uninstall must NEVER delete `{app}` as a whole; remove ONLY binaries/services/scheduled task (`Server`, `PostgreSQL`, `tools`, `docs`, `_thirdparty`) and ALWAYS preserve `pgdata`, `config`, `backups`, `logs`.

### Open clarify questions (not answered here)

See `clarify-questions.md`. Stage 1 **must not** proceed to `plan` until these are locked:

- **Q1 BUSINESS** — interactive reinstall after uninstall when kept Checkpoint data exists: lock `wpSelectDir` (UI/UX §2.5.2) versus allow a new path (`BQ-9`).
- **Q2 BUSINESS** — reinstall after uninstall of a **legacy split** install, when leftover data is still in `C:\ProgramData\Checkpoint` and the new default is `C:\Checkpoint`.
- **Q3 PERSIAN UI COPY** — user-visible rejection text for a **fixed non-NTFS** volume (`BQ-7` / Stage 0 AC-17). The 13 UI/UX rules have no such sentence.
- **Q4 PERSIAN UI COPY** — user-visible rejection text for a **junction / reparse** install path (Stage 0 `MI-24`). The 13 UI/UX rules have no such sentence.

Technical items the UI/UX spec already assigns to develop (exit codes, required free-space megabytes, layout marker / resolver) are **not** owner questions. They stay undecided until `plan`, after Q1–Q4 lock.

### UI spec items closed by the locked decisions or by the UI spec itself

| UI spec item | Ruling |
| --- | --- |
| §2.3 default path proposal `C:\Checkpoint` | **BQ-1** |
| §0.3 “develop names subfolders” | **BQ-2** (`backups` confirmed) |
| §2.5.4 legacy upgrade data move vs keep | **BQ-3** keep ProgramData; do not migrate mid-upgrade |
| §2.5.1 / §2.5.3 upgrade dir lock and `/DIR=` | **BQ-4** + UI/UX upgrade `/DIR=` sentence |
| §3 row 8 non-Latin | **BQ-5** |
| Kiosk | **BQ-6** out of scope |
| §3 thirteen rules | **BQ-7** |
| §5.1 same-drive + `primaryBackupDir` | **BQ-8** |
| Welcome §1 | unchanged existing copy |
| Ready §4 labels and `{app}\backups` | UI/UX verbatim; **BQ-2** |
| Panel §5.1 and install-guide §5.3 replacement sentences | UI/UX verbatim |
| `(متن تازه)` strings in the UI/UX spec | Required verbatim for this feature; this brief forbids invented Persian |

---

## User Scenarios & Testing

### User Story 1 — Fresh install chooses the root (Priority: P1)

A cafe owner runs the server installer on a clean machine, sees «محل نصب», accepts `C:\Checkpoint` or types another valid folder such as `D:\Checkpoint`, and Finish leaves binaries and data under that root.

**Why this priority**: This is the owner requirement (t2252u).

**Independent Test**: Interactive or silent fresh install to default and to a custom path; assert layout, services, and Ready copy.

**Acceptance Scenarios**:

1. **Given** a clean machine, **When** interactive fresh install accepts the default, **Then** `wpSelectDir` appears after Welcome, the field is `C:\Checkpoint`, and the install succeeds with B057 clean semantics (**AC-1**, **AC-20**).
2. **Given** a clean machine, **When** the user types a custom dir, **Then** `Server`, `PostgreSQL`, `config\server.json`, `pgdata`, `backups`, and `logs` exist under that dir and nothing new is created under `C:\Program Files\Checkpoint` or `C:\ProgramData\Checkpoint` except unrelated kiosk/guard paths (**AC-2**).
3. **Given** `/VERYSILENT /DIR="<custom>"`, **When** setup runs, **Then** placement matches AC-2 and exit is 0 (**AC-3**).

---

### User Story 2 — Invalid paths are refused in order (Priority: P1)

On Next, the installer normalizes the path and applies the 13 UI/UX rules from top to bottom, showing the first matching Persian `mbError`. Silent invalid `/DIR=` fails with a log reason and non-zero exit.

**Why this priority**: Wrong roots (UNC, drive root, removable, non-empty foreign folder) cause data loss or an unsecurable install.

**Independent Test**: Drive each of the 13 rows; silent UNC/root/relative.

**Acceptance Scenarios**:

1. **Given** each invalid row in UI/UX §3, **When** the user clicks Next, **Then** the exact row text is shown, the page does not change, and focus returns to the path field with SelectAll (**AC-17**).
2. **Given** a non-empty folder with no Checkpoint data, **When** Next is clicked, **Then** install is blocked with row 12; no “continue?” prompt; a missing folder is not asked about (`DirExistsWarning=no`).
3. **Given** silent `/DIR=` that fails a rule, **When** setup runs, **Then** it exits non-zero, writes the reason to the log, and installs/deletes nothing elsewhere (**AC-17**).

---

### User Story 3 — Upgrade keeps the installed root (Priority: P1)

An installed server upgrades in place. The directory page is hidden. A different `/DIR=` is rejected. Legacy split installs keep ProgramData.

**Why this priority**: Relocating on upgrade would move or orphan `pgdata`.

**Independent Test**: Silent and interactive upgrade of a custom-path install; silent upgrade of a legacy split install; `/DIR=` mismatch.

**Acceptance Scenarios**:

1. **Given** an installed custom-path server, **When** upgrade runs, **Then** `wpSelectDir` is not offered, `{app}` stays, binaries update, pgdata listing hash is stable except runtime files, and the pre-upgrade dump is in the chosen backups (**AC-9**, **AC-11**).
2. **Given** upgrade with `/DIR=` pointing elsewhere, **When** setup starts, **Then** it stops with `در ارتقا نمی‌توان محل نصب را عوض کرد. چک‌پوینت در ⁨{مسیر نصب‌شده}⁩ نصب است.` and does not create a second install (**AC-11**).
3. **Given** a legacy Program Files + ProgramData install, **When** upgrade runs, **Then** data stays in ProgramData, the database is not moved, and services keep running (**AC-10**, **BQ-3**).

---

### User Story 4 — Uninstall keeps data; later install does not destroy leftovers (Priority: P1)

Uninstall removes services, the daily task, the firewall rule, and binary folders only. Data folders remain. Reinstall at the same custom dir reuses kept pgdata. Reinstall at a new path is a fresh install and leaves the old path untouched (`BQ-9`, `BQ-10`). Interactive lock-versus-edit after uninstall is **Q1**. Legacy leftover ProgramData on reinstall is **Q2**.

**Why this priority**: Trap 1 — `[UninstallDelete] {app}` would wipe customer data once data lives under `{app}`.

**Independent Test**: Uninstall a custom-path install; reinstall same dir; reinstall new dir.

**Acceptance Scenarios**:

1. **Given** a custom-path install, **When** uninstall completes, **Then** services/task/firewall/binaries are gone and `pgdata`, `config`, `backups`, `logs` remain; `{app}` itself is not deleted (**AC-12**, **BQ-10**).
2. **Given** uninstall that kept a valid cluster, **When** the user reinstalls on the **same** custom dir, **Then** kept pgdata is reused, a `pre-reinstall-kept` dump is created, and row counts stay (**AC-13**).
3. **Given** leftover data at the old path, **When** install runs at a **new** path, **Then** the new path is a fresh install and the old path is untouched (**BQ-9**). Whether the interactive page allows choosing that new path is **Q1**.

---

### User Story 5 — Runtime, backup, Shell, and ACL follow the chosen root (Priority: P1)

After install, the server, daily task, restore, panel backup settings, and Shell read the chosen root. Non-admin users cannot write binaries or read secrets. Paths with spaces, `&`, and `[]` work.

**Why this priority**: Traps 2 and 4; otherwise a `D:\` install is a local privilege-escalation hole and quoting bugs break backup.

**Independent Test**: Custom-path install; non-admin ACL probes; daily backup; restore; panel GET backup settings; Shell API-key/flag read.

**Acceptance Scenarios**:

1. **Given** a custom-path install, **When** services start, **Then** `sc qc` binPath / `-D` point inside the chosen dir (**AC-4**); daily task runs `<chosen>\tools\backup-daily.ps1` and writes dumps/logs under the chosen root (**AC-5**); `restore.ps1` uses the chosen root (**AC-6**).
2. **Given** the panel Settings backup section, **When** GET `/api/operator/settings/backup` returns, **Then** `primaryBackupDir` is the real `{app}\backups` (or legacy ProgramData backups), the body uses that path, and the same-drive warning compares that drive (**AC-7**, **BQ-8**).
3. **Given** a parent folder pre-created with `Authenticated Users:(OI)(CI)M`, **When** install finishes, **Then** a non-admin cannot modify binaries/tools/PostgreSQL/config/pgdata/backups and cannot read `server.json`, `.install-secrets.json`, `backup-settings.json`, pgdata, or backups; services still run (**AC-15**). Proof is an OS-built ACL behavioural test, not crafted SDDL bytes.

---

### User Story 6 — Existing default-path CI stays green; new legs cover traps (Priority: P2)

Existing B1–B4, B13, B057, R8f, and Q5 legs keep the default path. `B057-InteractiveClean` gains a Dir-page step. New legs cover custom path, upgrade lock, uninstall data preservation, ACL, quoting, and invalid `/DIR=`.

**Why this priority**: Trap 5.

**Independent Test**: Windows `windows-2022 installer` acceptance.

**Acceptance Scenarios**:

1. **Given** current default-path legs, **When** CI runs, **Then** they stay green (**AC-19**).
2. **Given** `B057-InteractiveClean`, **When** the Dir page is enabled, **Then** the leg accepts the default on «محل نصب» and does not time out waiting for «انتخاب کار» immediately after Welcome.
3. **Given** new SP-* legs, **When** CI runs, **Then** custom path, upgrade lock, uninstall keep-data, ACL, quoting, and invalid-dir refusals pass.

---

### Edge Cases

- Trailing backslash `/DIR="D:\Checkpoint\"` is normalized; `D:\` is rejected (rule 4).
- Relative `/DIR=foo` is rejected (rule 2).
- Persian/Arabic digits in the path are normalized to Latin before checks (UI/UX §3).
- Choosing `C:` needs no extra installer warning; the same-drive warning lives in panel backup settings (UI/UX §3).
- Invalid existing `pgdata` still exits 130; paths in that message use FSI/PDI (rule 13).
- Failed upgrade recovery command log path follows the real logs root (**AC-14**).
- Non-ASCII path is refused (**AC-18**, **BQ-5**); no Windows CI claim of success.
- Junction/reparse rejection message is **Q4**.
- Fixed non-NTFS rejection message is **Q3**.
- Repair is not a separate product mode on this installer; re-running setup on an installed product is upgrade (`BQ-4`).

---

## Requirements

### Functional Requirements

- **FR-001**: Fresh interactive server install MUST show `wpSelectDir` (`DisableDirPage=no`) after Welcome. Upgrade MUST hide/lock it (`UsePreviousAppDir=yes`) (`BQ-4`).
- **FR-002**: Default fresh path MUST be `C:\Checkpoint` with `AppendDefaultDirName=no` (`BQ-1`).
- **FR-003**: Fresh installs MUST place `Server`, `PostgreSQL`, `tools`, `docs`, `pgdata`, `config`, `backups`, `logs` under `{app}` (`BQ-2`). `_thirdparty` stays under the Server payload as today and is removed on uninstall (`BQ-10`).
- **FR-004**: Path validation MUST apply UI/UX §3 rules 1–13 in that order, after the specified normalization. First failure wins. Interactive errors use `mbError`. After dismiss, focus returns to the path field and the text stays selected.
- **FR-005**: Non-Latin/Persian paths MUST be rejected with UI/UX rule 8 (`BQ-5`).
- **FR-006**: Upgrade `/DIR=` that differs from the installed path MUST abort with `در ارتقا نمی‌توان محل نصب را عوض کرد. چک‌پوینت در ⁨{مسیر نصب‌شده}⁩ نصب است.` (`BQ-4`).
- **FR-007**: Legacy split upgrade MUST keep ProgramData and MUST NOT move the database (`BQ-3`). Runtime MUST resolve legacy versus new layout so upgrade is not classified as first install (`MI-18`, `MI-19`).
- **FR-008**: Uninstall MUST NOT delete `{app}` as a whole. It MUST remove services, `CheckpointDailyBackup`, the firewall rule, and only `Server`, `PostgreSQL`, `tools`, `docs`, `_thirdparty`. It MUST preserve `pgdata`, `config`, `backups`, `logs` (`BQ-10`).
- **FR-009**: Reinstall after uninstall at a new path MUST be a fresh install at that path and MUST leave leftover data at the old path untouched (`BQ-9`). Same-path reinstall with valid kept pgdata MUST reuse that cluster (`AC-13`).
- **FR-010**: After choosing `{app}`, the installer MUST disable inheritance and apply strict ACLs (SYSTEM + Administrators full; Users no write on binaries; no Users read on `config`/`pgdata`/`backups`). Apply on fresh install, upgrade, and repair. icacls paths MUST be quoted (`MI-12`–`MI-14`).
- **FR-011**: Server, SetupCli, Shell, postinstall, backup-daily, restore, and PostgreSQL helpers MUST resolve the real install/data roots. They MUST NOT keep Program Files / ProgramData defaults on a custom-path install (`MI-1`–`MI-10`, `MI-20`–`MI-22`).
- **FR-012**: `GET /api/operator/settings/backup` MUST include `primaryBackupDir`. Same-drive warning MUST compare the secondary folder with the drive of the real primary backup folder (`BQ-8`).
- **FR-013**: User-visible Persian MUST be verbatim from the UI/UX spec or from existing locked installer/panel copy. Paths in Persian sentences MUST use FSI/PDI (`U+2068`/`U+2069`). The Inno path field MUST be LTR.
- **FR-014**: Ready memo MUST show the real install root and real daily backup folder. Fresh install MUST use UI/UX §4.1. Legacy upgrade that keeps ProgramData MUST show real program and data locations (UI/UX §4.2) (`AC-20`, `MI-25`).
- **FR-015**: Welcome copy MUST stay exactly as UI/UX §1.
- **FR-016**: Panel backup body MUST use the UI/UX dynamic sentence with `primaryBackupDir`. Until GET returns, the panel MUST show the UI/UX sentence without a path.
- **FR-017**: `docs/install/server-install.fa.md` MUST replace «مسیرها ثابت‌اند» with the UI/UX §5.3 sentence. Recovery commands in that guide MUST name the real root or `<محل نصب>`.
- **FR-018**: Quoting MUST survive spaces, `&`, parentheses, `'`, and `[]` across Inno, PowerShell, service binPath, scheduled-task XML, PostgreSQL, and .NET (`AC-16`, `MI-14`–`MI-16`). Use `-LiteralPath` where `-Path` would glob. XML-escape task arguments.
- **FR-019**: Silent invalid `/DIR=` MUST apply the same rules, write the reason to the log, and exit non-zero. Exit code is a develop choice after clarify lock.
- **FR-020**: Windows acceptance MUST update `B057-InteractiveClean` for the Dir page and MUST add legs for non-default path, upgrade path lock, and uninstall data preservation, plus ACL and quoting as required by AC-15/AC-16. Existing default-path legs stay green (`AC-19`). Harness reset MUST find the uninstaller from the uninstall registry `InstallLocation`.
- **FR-021**: Kiosk installer and kiosk runtime paths MUST stay unchanged (`BQ-6`).
- **FR-022**: `.iss` files MUST stay UTF-8 without BOM + LF. Edited Persian `.ps1`/`.psm1` MUST stay UTF-8 with BOM + LF.
- **FR-023**: Interactive reinstall `wpSelectDir` behaviour when kept data exists MUST follow the locked answer to **Q1**. Until then this FR is **[NEEDS CLARIFICATION: Q1]**.
- **FR-024**: Reinstall after uninstall of a legacy split install MUST follow the locked answer to **Q2**. Until then this FR is **[NEEDS CLARIFICATION: Q2]**.
- **FR-025**: Fixed non-NTFS volumes MUST be rejected (`BQ-7`, AC-17). The Persian sentence MUST be the locked answer to **Q3**. Until then this FR is **[NEEDS CLARIFICATION: Q3]**.
- **FR-026**: Junction/reparse install paths MUST be rejected (`MI-24`). The Persian sentence MUST be the locked answer to **Q4**. Until then this FR is **[NEEDS CLARIFICATION: Q4]**.

### Key Entities

- **Install root `{app}`**: folder chosen on fresh install; parent of `Server`, `PostgreSQL`, `tools`, `docs`, `pgdata`, `config`, `backups`, `logs`.
- **Legacy layout**: binaries `C:\Program Files\Checkpoint\Server` + `C:\Program Files\Checkpoint\PostgreSQL`; data `C:\ProgramData\Checkpoint`.
- **Primary backup dir**: `{app}\backups` on the new layout; `C:\ProgramData\Checkpoint\backups` on a preserved legacy upgrade.
- **Layout detection**: distinguishes active installed upgrade, fresh install, same-path reinstall with kept pgdata, and new-path reinstall after uninstall.

---

## Verbatim Persian copy (UI/UX spec; zero invented sentences)

### Welcome (existing, unchanged)

- Fresh: `این برنامه سرور چک‌پوینت، پایگاه داده و پنجرهٔ پیشخوان را روی این رایانه نصب می‌کند. پس از پایان نصب، در اولین اجرای پنل روی همین رایانه، حساب‌های مدیر و اپراتور را می‌سازید.`
- Upgrade: `چک‌پوینت از نسخهٔ ⁨{old}⁩ به ⁨{new}⁩ ارتقا پیدا می‌کند. داده‌ها، حساب‌ها و تنظیم‌ها همان می‌مانند و پیش از ارتقا یک پشتیبان جدا گرفته می‌شود. سرور چند لحظه خاموش می‌شود و در این مدت پنل و کیوسک‌ها به سرور وصل نیستند.`

### `wpSelectDir`

| Key | Text |
| --- | --- |
| `WizardSelectDir` | محل نصب |
| `SelectDirDesc` | برنامه و همهٔ داده‌های چک‌پوینت در این پوشه نگهداری می‌شوند. |
| `SelectDirLabel3` | پوشه‌ای را انتخاب کنید که چک‌پوینت در آن نصب شود. برنامه، پایگاه داده، PostgreSQL، پشتیبان‌های روزانه و گزارش‌ها همه داخل همین پوشه قرار می‌گیرند. |
| `SelectDirBrowseLabel` | برای ادامه، روی «بعدی» کلیک کنید. برای انتخاب پوشهٔ دیگر، روی «انتخاب پوشه» کلیک کنید. |
| `ButtonWizardBrowse` | انتخاب پوشه... |
| `DiskSpaceMBLabel` | فضای خالی لازم: ⁨[mb]⁩ مگابایت |
| Disk space GB variant | اگر Inno گیگابایت نشان داد، «⁨[gb]⁩ گیگابایت» |

Stage 0 AC-1 named the current `Persian.isl` title «تعیین مسیر نصب برنامه». This feature overrides `WizardSelectDir` to «محل نصب» (UI/UX §2.2). Acceptance legs MUST look for «محل نصب».

### Reinstall note (UI/UX §2.5.2) — shown only if Q1 locks the read-only page

`داده‌های قبلی چک‌پوینت در این پوشه نگه داشته شده‌اند، پس محل نصب قابل تغییر نیست.`

### Upgrade `/DIR=` mismatch (UI/UX §2.5.3, `BQ-4`)

`در ارتقا نمی‌توان محل نصب را عوض کرد. چک‌پوینت در ⁨{مسیر نصب‌شده}⁩ نصب است.`

### Validation rows 1–13 (UI/UX §3)

| # | Text |
| --- | --- |
| 1 | محل نصب را وارد کنید. |
| 2 | مسیر کامل را با حرف درایو وارد کنید، مثل ⁨D:\Checkpoint⁩. |
| 3 | در مسیر نصب نمی‌توان از این نویسه‌ها استفاده کرد: ⁨< > " \| ? *⁩ |
| 4 | نمی‌توان خود درایو را محل نصب کرد. یک پوشه انتخاب کنید، مثل ⁨D:\Checkpoint⁩. |
| 5 | نصب روی پوشهٔ شبکه ممکن نیست. یک پوشه روی دیسک همین رایانه انتخاب کنید. |
| 6 | نصب روی فلش یا دیسک جداشدنی ممکن نیست. یک پوشه روی دیسک ثابت همین رایانه انتخاب کنید. |
| 7 | درایو ⁨X:⁩ روی این رایانه پیدا نشد. درایو دیگری انتخاب کنید. |
| 8 | مسیر نصب فقط می‌تواند حرف انگلیسی، رقم و نویسه‌های ساده مثل ⁨-⁩ و ⁨_⁩ داشته باشد. مسیری مثل ⁨D:\Checkpoint⁩ انتخاب کنید. |
| 9 | مسیر نصب خیلی طولانی است. مسیری کوتاه‌تر از ⁨۱۲۰⁩ نویسه انتخاب کنید. |
| 10 | نصاب نمی‌تواند در این پوشه بنویسد. پوشهٔ دیگری انتخاب کنید یا نصاب را با دسترسی مدیر اجرا کنید. |
| 11 | فضای دیسک ⁨X:⁩ کافی نیست. برای نصب ⁨{لازم}⁩ مگابایت لازم است، ولی فقط ⁨{موجود}⁩ مگابایت خالی است. پوشه‌ای روی دیسک دیگر انتخاب کنید. |
| 12 | این پوشه از قبل وجود دارد و خالی نیست: ⁨{مسیر}⁩ برای اینکه فایل‌های آن با فایل‌های چک‌پوینت قاطی نشوند، یک پوشهٔ خالی یا تازه انتخاب کنید، مثل ⁨D:\Checkpoint⁩. |
| 13 | پوشهٔ دادهٔ PostgreSQL از قبل وجود دارد و دست نخورده نگه داشته شد. مسیر: ⁨{pgdata}⁩ گزارش: ⁨{log}⁩ |

Row 13 is the existing exit-130 sentence with FSI/PDI around the paths. Live code today is `پوشهٔ دادهٔ PostgreSQL از قبل وجود دارد و دست نخورده نگه داشته شد.%nمسیر: %s%nگزارش: %s`.

### Ready page

Fresh:

```
محل نصب (برنامه و داده‌ها): ⁨{app}⁩
پوشهٔ پشتیبان روزانه: ⁨{app}\backups⁩
⁨WebView2⁩: نصب است
```

or last line `⁨WebView2⁩: همراه نصاب نصب می‌شود`.

Upgrade (new layout):

```
محل نصب (برنامه و داده‌ها): ⁨{ریشهٔ واقعی}⁩
پوشهٔ پشتیبان روزانه: ⁨{پوشهٔ واقعی پشتیبان روزانه}⁩
⁨WebView2⁩: نصب است
```

Legacy upgrade that keeps ProgramData (UI/UX §4.2), using existing labels with real paths:

```
محل برنامه: ⁨{app}⁩
محل داده‌ها: ⁨{محل واقعی داده‌ها}⁩
```

`WizardReady=آماده برای نصب` stays.

### Panel backup

- With path: `پشتیبان روزانه ساعت ۹ صبح در ⁨{primaryBackupDir}⁩ ساخته می‌شود. هیچ پشتیبانی خودکار پاک نمی‌شود.`
- Until GET returns: `پشتیبان روزانه ساعت ۹ صبح ساخته می‌شود. هیچ پشتیبانی خودکار پاک نمی‌شود.`
- Same-drive warning stays existing: `این پوشه روی همان دیسک پشتیبان اصلی است. اگر این دیسک خراب شود، هر دو از دست می‌روند.`

### Install guide replacement (UI/UX §5.3)

`محل نصب را هنگام نصب انتخاب می‌کنید (پیش‌فرض ⁨C:\Checkpoint\⁩). برنامه، پایگاه داده، پشتیبان‌ها و گزارش‌ها همه داخل همین پوشه قرار می‌گیرند. در ارتقا، محل نصب عوض نمی‌شود.`

---

## Success Criteria

- **SC-001**: Fresh default and custom installs place every BQ-2 folder under the chosen root (**AC-1**–**AC-3**, **AC-20**).
- **SC-002**: Services, daily task, restore, server, panel, and Shell use that root (**AC-4**–**AC-8**).
- **SC-003**: Upgrade cannot relocate; legacy upgrade keeps ProgramData (**AC-9**–**AC-11**).
- **SC-004**: Uninstall keeps data folders; same-path reinstall reuses pgdata; new-path reinstall leaves leftovers (**AC-12**, **AC-13**, **BQ-9**, **BQ-10**).
- **SC-005**: Non-admin ACL probes fail closed on a custom root (**AC-15**).
- **SC-006**: Quoted special-character paths install and run (**AC-16**).
- **SC-007**: Invalid and non-ASCII paths are refused (**AC-17**, **AC-18**).
- **SC-008**: Existing default-path acceptance legs stay green (**AC-19**).
- **SC-009**: Failed custom-path upgrade keeps F6 behaviour and prints a recovery log path under the chosen root (**AC-14**).

---

## Behavioural AC (`AC-1`..`AC-20`)

Stage 0 AC text is the behavioural contract. Copy overrides: Dir page title is «محل نصب», not «تعیین مسیر نصب برنامه». Default path is `C:\Checkpoint` (`BQ-1`), not Program Files. Uninstall keep-set includes `logs` (`BQ-10`). Non-ASCII is refuse (`BQ-5`).

| ID | Criterion |
| --- | --- |
| **AC-1** | Interactive fresh install shows «محل نصب» prefilled with `C:\Checkpoint`; accepting default yields services running, API on 5000, B057 clean semantics. |
| **AC-2** | Custom dir: binaries, PostgreSQL, `config\server.json`, pgdata, backups, logs under that dir; nothing new under Program Files\Checkpoint or ProgramData\Checkpoint except unrelated kiosk/guard. |
| **AC-3** | Silent `/VERYSILENT /DIR="<custom>"` matches AC-2 and exits 0. |
| **AC-4** | `sc qc CheckpointServer` and `CheckpointPostgres` (`-D`) point inside the chosen dir; both Running. |
| **AC-5** | Task `CheckpointDailyBackup` runs `<chosen>\tools\backup-daily.ps1`; dump and backup.log under chosen root; none in ProgramData. |
| **AC-6** | `restore.ps1` from `<chosen>\tools` restores, writes safety dump and restore.log under the chosen root. |
| **AC-7** | Server log under chosen logs; panel shows real primary path; secondary=primary rejected; last-backup status reads chosen backups; Shell reads API key/flags from chosen root. Legacy upgrade keeps ProgramData resolution. |
| **AC-8** | Upgrade default-PIN detection and open-session check work on a custom-path install. |
| **AC-9** | Custom-path upgrade keeps the same directory; binaries updated; data unchanged; pre-upgrade dump in chosen backups. |
| **AC-10** | Legacy split upgrade stays Program Files + ProgramData; data preserved; services running (`BQ-3`). |
| **AC-11** | Dir page not offered on upgrade; different `/DIR=` refused with the BQ-4 sentence; no second install. |
| **AC-12** | Uninstall removes services, task, firewall, binaries; keeps `config`, `pgdata`, `backups`, `logs`; does not delete `{app}` as a whole. |
| **AC-13** | Same-dir reinstall after uninstall reuses kept pgdata (`pre-reinstall-kept` dump; row counts unchanged). |
| **AC-14** | Failed custom-path upgrade keeps F6 left-stopped/restart rules; recovery command log path is under the chosen root. |
| **AC-15** | After install on a parent with `Authenticated Users:(OI)(CI)M`, non-admin cannot write binaries/tools/PostgreSQL/config/pgdata/backups or read secrets/pgdata/backups; services run. OS-built ACL test. |
| **AC-16** | Spaces, `&`, parentheses, `'`, `[]` install and run end-to-end. Custom-path CI should prefer `C:\Checkpoint Custom Path & Test (x86)` because `D:` may be absent on windows-2022. |
| **AC-17** | UNC, drive root, relative, network, removable, and non-NTFS (`BQ-7`) refused; nothing installed or deleted elsewhere. Non-NTFS Persian text is **Q3**. |
| **AC-18** | Non-ASCII path refused cleanly (`BQ-5`). |
| **AC-19** | Existing default-path legs remain green. |
| **AC-20** | Ready page shows the chosen install location, not hardcoded C: text. |

---

## Mutant intents (`MI-1`..`MI-25`)

Each mutant must be killed by a behavioural test in Stage 3. Source regex is not proof.

| ID | Mutant | Killer intent |
| --- | --- | --- |
| **MI-1** | PostgreSQL still installed to `{pf}\Checkpoint\PostgreSQL` | AC-2/AC-3 layout assert |
| **MI-2** | Data dirs still created in ProgramData on custom install | AC-2 |
| **MI-3** | `CheckpointServer` binPath from Program Files default | AC-4 `sc qc` |
| **MI-4** | `CheckpointPostgres` `-D` ProgramData pgdata | AC-4 |
| **MI-5** | Daily task defaults resolve ProgramData | AC-5 dump location |
| **MI-6** | Server reads ProgramData config | AC-7 service start + log path |
| **MI-7** | SetupCli default-PIN reads ProgramData | AC-8 |
| **MI-8** | BackupSettingsService falls back to ProgramData | AC-7 GET `primaryBackupDir` |
| **MI-9** | Same-drive warning compares with C: | AC-7 install on non-C or simulated primary drive |
| **MI-10** | Shell reads ProgramData | AC-7 Shell API key/flags |
| **MI-11** | `[UninstallDelete] {app}` deletes data | AC-12 |
| **MI-12** | ACL hardening skipped / inheritance left on | AC-15 non-admin write |
| **MI-13** | config/pgdata/backups readable by Users | AC-15 non-admin read |
| **MI-14** | icacls unquoted path | AC-16 spaced path + ACL still applied |
| **MI-15** | Task XML not escaped | AC-16 `&` path task registers and runs |
| **MI-16** | `-Path` wildcard with `[]` | AC-16 WebView2/backup lookup |
| **MI-17** | Upgrade relocates to `/DIR` or default | AC-11 |
| **MI-18** | Legacy upgrade looks under new root | AC-10 |
| **MI-19** | First-install/pgdata detect checks only one layout | AC-10 + AC-13 + R8f refuse |
| **MI-20** | `Get-CheckpointPgExecutable` falls back to PATH | custom pgRoot behavioural dump/restore |
| **MI-21** | Upgrade probes use `{pf}` | AC-8 |
| **MI-22** | Recovery/failure ini written to ProgramData | AC-14 |
| **MI-23** | Invalid silent `/DIR` accepted | AC-17 |
| **MI-24** | Junction/reparse install dir accepted | reject + no ACL bypass; message **Q4** |
| **MI-25** | Ready memo hardcoded C: | AC-20 |

---

## Stage 0 site inventory (105)

Stage 0 counted ~17 installer ISS + ~26 tools + 12 runtime + ~50 harness/test hits = **105**. Kiosk sites in Stage 0 §2.4 are **out of scope** (`BQ-6`) and are not in the 105.

### Installer ISS (`I-1`..`I-17`)

| ID | Site | Stage 3 duty |
| --- | --- | --- |
| I-1 | `CheckpointServer.iss:30` DefaultDirName | `C:\Checkpoint`; `AppendDefaultDirName=no` |
| I-2 | `CheckpointServer.iss:31` DisableDirPage | `no` on fresh; skip on upgrade |
| I-3 | `CheckpointServer.iss:61` PG DestDir | `{app}\PostgreSQL` |
| I-4 | `CheckpointServer.iss:69–73` [Dirs] ProgramData | create data dirs under `{app}`; ACL is more than `admins-full` |
| I-5 | `CheckpointServer.iss:95` UninstallDelete `{app}` | delete only binary folders (`BQ-10`) |
| I-6 | missing AllowUNC/Network/Root directives | keep Inno defaults; enforce silent `/DIR=` |
| I-7 | `ServerPostinstallRun.iss` no install-dir arg | pass `{app}` or derive from script root |
| I-8 | `ServerFinish.inc.iss` LAN IPv4 script | already `{app}`-relative; keep quoted |
| I-9 | `ServerWizard.inc.iss:105` first-install detect | detect both layouts |
| I-10 | `ServerWizard.inc.iss:161,177` pgdata refuse/kept | evaluate the layout’s pgdata |
| I-11 | failure ini, preupgrade marker, recovery log, backup flag | follow data root (`:216,:347,:373,:501`) |
| I-12 | `SameDriveAsProgramData` | compare with real primary backup drive |
| I-13 | `:727` default-PIN exe `{pf}` | use installed `{app}` / `Server` |
| I-14 | `:873` open-session script `{pf}` | same |
| I-15 | `:1173–1174` Ready memo | UI/UX §4 |
| I-16 | `ShouldSkipPage` no `wpSelectDir` | skip/lock on upgrade |
| I-17 | `[UninstallRun]` name-based | keep |

### Tools (`T-1`..`T-26`)

| ID | Site | Stage 3 duty |
| --- | --- | --- |
| T-1 | `server-postinstall.ps1:8` ServerExe default | resolve from install root |
| T-2 | `server-postinstall.ps1:19–26` central roots | one resolver |
| T-3 | `:47` recovery log ProgramData | real logs root |
| T-4 | `:99` create config/logs/backups | create under data root + ACL |
| T-5 | `:115,:156` test hook and secrets | ACL on custom root |
| T-6 | `:180–182,:210,:234` dumps / pg_dump | real backups + PgRoot |
| T-7 | `:203` daily task script | `{app}\tools` (already `$PSScriptRoot` if tools move) |
| T-8 | `:212` upgrade.log | real logs |
| T-9 | `:218` WebView2 `Get-ChildItem -Path` | `-LiteralPath` |
| T-10 | `:230,:248` Initialize Postgres | pass real PgRoot/PgData |
| T-11 | `:326` server.json ACL | keep; quote path |
| T-12 | `:338–341` service binPath; upgrade skips re-register | custom path on first install; upgrade keeps previous |
| T-13 | `:361–374` backup phase | real roots |
| T-14 | `Initialize-CheckpointPostgres.ps1:3–4,:14` | real defaults / passed args |
| T-15 | initdb / `pg_ctl register -D` | keep array args; ASCII paths only |
| T-16 | `CheckpointInstall.Common.psm1:309` unquoted icacls | quote |
| T-17 | Common.psm1 `:375,:391` failure/logs ProgramData | real logs |
| T-18 | `backup-daily.ps1:3,5,6` defaults | resolve real primary/logs/server.json when args omitted |
| T-19 | `Register-CheckpointDailyBackup.ps1:9,:35` XML | escape `& < >` |
| T-20 | `restore.ps1:4,:16,:24` | real roots |
| T-21 | `CheckpointDbConfig.ps1:49–54` PATH fallback | no silent PATH fallback |
| T-22 | `Read-ServerJsonConnection.ps1:3` | real server.json |
| T-23 | `Test-CheckpointPgDataCluster.ps1:3,:5` | real PgData/PgRoot |
| T-24 | `Get-InstallerOpenSessionCount.ps1:3` | real server.json |
| T-25 | `Get-ServerLanIPv4Addresses.ps1:3` | real server.json |
| T-26 | `Apply-DefaultPinReplacements.ps1:4` | real Server exe |

### Runtime (`C-1`..`C-12`)

| ID | Site | Stage 3 duty |
| --- | --- | --- |
| C-1 | `WindowsServiceHosting.cs:9,:14–15` config | find config for custom root |
| C-2 | same file logs | write logs under real logs root |
| C-3 | `:34` `AppContext.BaseDirectory` | usable anchor (`Server` lives under `{app}\Server` per BQ-2) |
| C-4 | `SetupCli.cs:97` | same resolver as the service |
| C-5 | `ServerStatusService.cs:12–15` | real backups |
| C-6 | `BackupSettingsService.cs:44–45` PrimaryBackupDir | real primary |
| C-7 | sidecar/flag via ProgramDataRoot | real config/logs |
| C-8 | `IsSameDriveAsProgramData` letter C | real primary drive (`BQ-8`) |
| C-9 | `IsPrimaryOrUnder` constant primary | real primary |
| C-10 | `app.js:7295` hardcoded body | dynamic `primaryBackupDir` |
| C-11 | `ShellPaths.cs:13` server.json | real config |
| C-12 | Shell log flags | real logs |

Docs site `docs/install/server-install.fa.md:5–8,46,51,54,71` is required by UI/UX §5.3 and is in Stage 3 even though Stage 0 listed it beside the 105.

### Harness / tests (~50 hits; existing default-path legs keep working; new legs resolve `InstallLocation`)

| ID | Site |
| --- | --- |
| H-1 | `Invoke-AcceptanceCommon.ps1` ~13 hits (L264, 290, 324, 332, 543, 616, 831, 1086, 1164, 1173, 1224, 1259, …) |
| H-2 | `Invoke-B1-CleanServerInstall.ps1` L13, 28, 75 |
| H-3 | `Invoke-B2-Upgrade.ps1` L19, 101, 104 |
| H-4 | `Invoke-B3-BackupFlags.ps1` L15, 26 |
| H-5 | `Invoke-B3-BackupNeverDeletes.ps1` L10, 14 |
| H-6 | `Invoke-B3-Restore.ps1` L10, 15, 39 |
| H-7 | `Invoke-B4-UninstallReinstall.ps1` L17, 31, 37 |
| H-8 | `Invoke-B057-SilentZeroUserSetup.ps1` L10 |
| H-9 | `Invoke-B13-DefaultPinUpgrade.ps1` L10, 53, 55 |
| H-10 | `Invoke-R8f-ExistingPgDataRefuse.ps1` L4, 11, 41, 46 |
| H-11 | `Invoke-R8f-PostinstallFail.ps1` L8 |
| H-12 | `Invoke-R8f-PostinstallPhaseMatrix.ps1` L52 |
| H-13 | `Reset-InstallerAcceptanceMachine.ps1` L4, 22–23, 45, 51, 57 |
| H-14 | `Invoke-Q5-InteractiveOpenSessionsProbe.ps1` L11 |
| H-15 | `scripts/windows/ci-installer-acceptance.ps1:156` |
| H-16 | `Write-InstallerAcceptanceStepDiagnostics.ps1:19,22,41` |
| H-17 | `Test-CiInstallerAcceptanceLedger.ps1` leg names + sha |
| H-18 | `installer/ci/accounts-silent.json:8` secondary fixture |
| H-19 | `installer/tests/BackupRestoreConfig.Tests.ps1` (27) |
| H-20 | `installer/tests/NoBackupDelete.Tests.ps1` (10) |
| H-21 | `RecoveryAndSkipSessionStatic.Tests.ps1:30` recovery log text |
| H-22 | `ServerWizardStatic.Tests.ps1` |
| H-23 | `Invoke-B057-InteractiveCleanInstall.ps1` L125–132 walk |

`scripts/windows/ci-shell.ps1:114` ProgramData config is in Shell scope (`BQ-6`) if the Shell CI job installs the server.

Kiosk harness (`Invoke-B5`, `Invoke-B7`, `KioskInstallStatic.Tests.ps1`) stays out of scope.

---

## Five critical traps (must be designed, tested, and mutant-covered)

1. **Uninstall data preservation (`BQ-10`, trap 1, `MI-11`, `AC-12`)** — never wipe `{app}`; remove only `Server`, `PostgreSQL`, `tools`, `docs`, `_thirdparty` plus services/task/firewall; always keep `pgdata`, `config`, `backups`, `logs`.
2. **ACL on non-system drives (trap 2, `MI-12`..`MI-14`, `AC-15`)** — `icacls /inheritance:r` (quoted), strict ACLs, recursive, idempotent; at least one OS-built passing-ACL behavioural test as non-admin.
3. **Upgrade vs reinstall detection (trap 3, `BQ-3`/`BQ-4`/`BQ-9`, `MI-17`..`MI-19`)** — active installed upgrade is not a fresh install; same-path reinstall with kept pgdata is not a first-time empty DB; new-path reinstall leaves leftovers. Interactive lock vs editable page is **Q1**. Legacy leftover reinstall is **Q2**.
4. **Path quoting (trap 4, `MI-14`..`MI-16`, `AC-16`)** — spaces, `&`, `[]` across Inno, PowerShell, services, task XML, PostgreSQL, .NET.
5. **Windows CI + `B057-InteractiveClean` (trap 5, `AC-1`, `AC-19`)** — Dir page step; new legs for custom path, upgrade lock, uninstall keep-data.

TDD + DDD for backend: failing Server/Shell/panel tests first; path and backup rules live in dedicated resolvers/services, not controllers. Installer proof is Windows behavioural acceptance, not `.iss` regex.

---

## Assumptions

- Inno Setup 6.7.1, `WizardStyle=modern`, `WizardSizePercent=120`, `RightToLeft=yes`.
- Required free space and new exit codes are develop decisions in `plan` after clarify lock (UI/UX §2.5.3, §3).
- Services remain LocalSystem.
- No EF migration is required unless a later locked answer stores layout in the database; prefer a filesystem layout marker or executable-relative discovery.
- GitHub windows-2022 may lack `D:`; custom-path legs use a non-default folder on `C:` with spaces, `&`, and parentheses.
- Stage 3 encoding: `.iss` UTF-8 without BOM + LF; Persian `.ps1` UTF-8 with BOM + LF.

---

## Out of scope

- Kiosk installer, Guard, and kiosk ProgramData paths (`BQ-6`).
- Moving a live database during upgrade (`BQ-3`).
- Changing `{app}` on upgrade (`BQ-4`).
- Supporting non-ASCII install paths (`BQ-5`).
- Implementation, PR, and `plan`/`tasks`/`analyze` until Q1–Q4 are locked.
