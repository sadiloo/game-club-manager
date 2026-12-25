# Feature Specification: Selectable install path (`058-selectable-install-path`)

**Feature Branch**: `cursor/selectable-install-path` (git); SpecKit dir `specs/058-selectable-install-path`

**Created**: 2026-12-24

**Status**: Stage 1 Spec Kit — **`specify` + `clarify` + `plan` + `tasks` + `analyze`**. Clarify **Q1=B**, **Q2=B**, **Q3=A**, **Q4=A**. Updated **BQ-10** (`t2256s8177`). UI/UX **v1.2**. **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO product / test / installer / docs / script code this push**.

**Input**: Stage 1 brief for feature `058-selectable-install-path` — make the Checkpoint server install location selectable; the chosen folder is the root for the application, PostgreSQL, data, backups, logs, and tools.

**Base commit (branch root)**: `7c3d1e3742d0eeda2d8d2a8e7e75e0425e58b142` (`main`, Merge PR #149).

**Stage 0 criteria**: `/cursor/stores/bot/058-selectable-install-path/stage0/REPORT.md` sha256 `e9c459686ae91517a6021b1063217d56f515558c0dcfc20f6c4c1da7270cbee2`.

**UI/UX spec**: `/cursor/stores/bot/058-selectable-install-path/spec-mvp-installer-select-dir.md` **v1.2** sha256 `48fcbf806bc1ddd6367b42b2a1628ee8815a3273a1133725d9f961502b5ba385`.

**Classification (planned Stage 3, after implement approval)**: server installer + postinstall/tools + Server/Shell runtime + operator panel backup settings + Windows acceptance harness. TDD RED→GREEN. DDD for backend path/backup rules. Zero invented Persian copy. Kiosk installer out of scope (`BQ-6`).

**Scope fence**:

### Stage 1 (this push) — ONLY

- `specs/058-selectable-install-path/**`

### Strictly forbidden in Stage 1

- Any edit under `src/**`, `tests/**`, `installer/**`, `docs/**`, or `scripts/**`
- Opening / closing / merging a PR
- Implementation

---

## Goal

On live `main` (`7c3d1e37`), the server installer hides the directory page (`DisableDirPage=yes`) and uses a split layout: binaries in `C:\Program Files\Checkpoint\Server`, PostgreSQL in `C:\Program Files\Checkpoint\PostgreSQL`, and data in `C:\ProgramData\Checkpoint\{config,pgdata,backups,logs}`. Uninstall deletes `{app}` (`...\Checkpoint\Server`) and leaves PostgreSQL binaries and ProgramData. Runtime, Shell, panel backup copy, daily backup, restore, and the Windows acceptance harness all hardcode those roots.

After this feature (Stage 3, after implement approval):

1. A fresh interactive install shows `wpSelectDir`. Default is `C:\Checkpoint` with `AppendDefaultDirName=no`. The chosen `{app}` is the root for `Server`, `PostgreSQL`, `tools`, `docs`, `pgdata`, `config`, `backups`, and `logs`.
2. Path validation applies UI/UX v1.2 §3 in table order, including rows **7ب** (non-NTFS) and **9ب** (junction/reparse). Non-Latin/Persian paths are rejected. Upgrade hides/locks the directory page and rejects a different `/DIR=`.
3. Fresh installs place binaries and data under `{app}`. Legacy split **upgrades** keep ProgramData and do not move the database (`BQ-3`). After uninstall, interactive `wpSelectDir` stays editable (`Q1=B`). Reinstall after a legacy uninstall is a fresh install at the chosen/default path and leaves ProgramData untouched (`Q2=B`).
4. Uninstall never deletes `{app}` as a whole by default. It removes binaries/services/scheduled task (`Server`, `PostgreSQL`, `tools`, `docs`, `_thirdparty`) and preserves `pgdata`, `config`, `backups`, `logs`. Optional full data purge uses the v1.2 §4ب two-step dialogs (interactive) or `/PURGEDATA` (silent). Secondary backup on another disk/USB is never deleted.
5. ACL hardening disables inheritance on the chosen root, including non-system drives. Same-drive backup warning uses the real primary backup drive. `GET /api/operator/settings/backup` returns `primaryBackupDir`.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `7c3d1e3742d0eeda2d8d2a8e7e75e0425e58b142` |
| Stage 0 sha256 | **PASS** — `e9c459686ae91517a6021b1063217d56f515558c0dcfc20f6c4c1da7270cbee2` |
| UI/UX sha256 | **PASS** — v1.2 `48fcbf806bc1ddd6367b42b2a1628ee8815a3273a1133725d9f961502b5ba385` |
| Feature dir | **PASS** — `specs/058-selectable-install-path` |
| Git branch | **PASS** — `cursor/selectable-install-path` |
| Spec Kit | **PASS** — `.specify/` present; constitution is an unfilled template |
| `docs/CONTEXT.md` | Unfilled. README Domain through Still open has no installer-path rule |
| Goal already met on base? | **NO** — `DisableDirPage=yes`; split Program Files / ProgramData layout; `[UninstallDelete] {app}` |
| Clarify | **PASS** — **0 open**; Q1=B, Q2=B, Q3=A, Q4=A; BQ-10 updated |
| Stage 1 fence | **PASS** — specs only |

### Observed `main` (`7c3d1e37`) ground truth (read-only)

| Claim | Confirmed on `7c3d1e37` |
| --- | --- |
| Dir page hidden | `installer/server/CheckpointServer.iss:31` `DisableDirPage=yes` |
| Default dir | `CheckpointServer.iss:30` `DefaultDirName={pf}\Checkpoint\Server` |
| Server payload dest | `CheckpointServer.iss:60` `DestDir: "{app}"` (today `{app}` **is** the Server folder) |
| PostgreSQL payload | `CheckpointServer.iss:61` `DestDir: "{pf}\Checkpoint\PostgreSQL"` |
| Data dirs | `CheckpointServer.iss:69–73` `[Dirs] {commonappdata}\Checkpoint{,\config,\pgdata,\backups,\logs}` |
| Uninstall wipe | `CheckpointServer.iss:95` `[UninstallDelete] filesandordirs {app}` |
| First-install detect | `ServerWizard.inc.iss:105` `{commonappdata}\Checkpoint\config\server.json` |
| Kept/refuse pgdata | `ServerWizard.inc.iss:157–197` `{commonappdata}\Checkpoint\pgdata`; exit 130 |
| Exit codes in use | `128`–`144` server; kiosk `150`. `145`–`149` unused |
| Same-drive wizard | `ServerWizard.inc.iss:682–687` compares with `C:\ProgramData` |
| Upgrade PIN / session probes | `ServerWizard.inc.iss:727` and `:873` `{pf}\Checkpoint\Server\...` |
| Ready memo | `ServerWizard.inc.iss:1173–1174` hardcoded Program Files / ProgramData |
| Welcome copy | `ServerWizard.inc.iss:1100` and `:1110–1111` match UI/UX §1 |
| Postinstall roots | `server-postinstall.ps1:8,19–23` Program Files / ProgramData defaults |
| icacls unquoted | `CheckpointInstall.Common.psm1:309` |
| Task XML unescaped | `Register-CheckpointDailyBackup.ps1:9,35` |
| PG PATH fallback | `CheckpointDbConfig.ps1:49–54` |
| Server config/logs | `WindowsServiceHosting.cs:9–15` ProgramData defaults |
| SetupCli | `SetupCli.cs:97` ProgramData `server.json` |
| Backup primary | `BackupSettingsService.cs:44–45`; same-drive is letter `C` (`:265–270`) |
| Backup GET | `OperatorBackupSettingsController.cs:16` returns only `secondaryBackupDir` and `warning` |
| Panel copy | `app.js:7295` hardcoded `C:\ProgramData\Checkpoint\backups` |
| Shell paths | `ShellPaths.cs:13–16` ProgramData |
| B057 interactive walk | `Invoke-B057-InteractiveCleanInstall.ps1:125–132` Welcome → «انتخاب کار» → «آماده برای نصب» |
| Leg pin | `ci-installer-acceptance.ps1:91` `df33ca162841dd545422d97e56350aa4a0482d58207b2bba22e84d09e6347b3c` |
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
10. **BQ-10 (original Stage 1 text):** Uninstall must NEVER delete `{app}` as a whole; remove ONLY binaries/services/scheduled task (`Server`, `PostgreSQL`, `tools`, `docs`, `_thirdparty`) and ALWAYS preserve `pgdata`, `config`, `backups`, `logs`.

### Updated `BQ-10` (صادق `t2256s8177`, UI/UX v1.2 §4ب and criteria 19..21) — supersedes the “ALWAYS preserve / never optional purge” reading

«در Uninstall به‌صورت پیش‌فرض داده‌ها حفظ شوند، اما گزینهٔ اختیاری با هشدار واضح برای پاک‌سازی کامل وجود داشته باشد.»

Follow UI/UX v1.2 §4ب and criteria `19..21` verbatim:

- In `usPostUninstall` (**ONLY** after binaries/services/task are fully removed, and **ONLY** if data folders exist inside `{app}`): 2-step confirmation with `SuppressibleMsgBox(..., MB_YESNO or MB_DEFBUTTON2, IDNO)` defaulting safely to No (`IDNO`):
  - Step 1: `mbConfirmation` (exact v1.2 Persian copy)
  - Step 2 (only if Step 1 == Yes): `mbCriticalError` (exact v1.2 Persian copy)
  - Locked-file failure notice: `mbInformation` (exact v1.2 Persian copy)
- The secondary backup folder on another disk/USB is **NEVER** deleted.
- In `/SILENT` / `/VERYSILENT`: data is **ALWAYS preserved** (`IDNO`, no dialog) and purged **ONLY** when the explicit `/PURGEDATA` switch is passed.

Default uninstall still never deletes `{app}` as a whole and still removes only `Server`, `PostgreSQL`, `tools`, `docs`, `_thirdparty` plus services/task/firewall. Data folders stay unless the optional purge path runs.

### Locked clarify answers (verbatim) — 2026-12-24 via بن / صادق / `@Ui/Ux`

- **Q1 → B:** چون بعد از Uninstall محصول نصب نیست، `wpSelectDir` در نصب مجدد تعاملی قابل ویرایش بماند (اگر کاربر همان مسیر قبلی با `pgdata` سالم را نگه دارد، از دادهٔ موجود استفادهٔ مجدد شود طبق `AC-13`؛ و اگر مسیر جدید خالی انتخاب کند، نصب تازه طبق `BQ-9` انجام شود و دیتای پوشهٔ قبلی دست‌نخورده بماند). اسپک Ui/Ux `v1.2` (بند ۲.۵ و معیار ۱۱) با همین تصمیم همگام شده است.
- **Q2 → B:** در نصب مجدد بعد از Uninstallِ یک نصب قدیمی split (`Program Files` + `ProgramData`)، نصب تازه در مسیر انتخابی/پیش‌فرض `C:\Checkpoint` انجام شود و `C:\ProgramData\Checkpoint` دست‌نخورده بماند (هرجا اپلکیشن تازه نصب می‌شود، منبع همان‌جاست و هیچ نصب تازه‌ای مخفیانه به `ProgramData` وصل نمی‌شود).
- **Q3 → A (UI/UX `v1.2` ردیف ۷ب):**
  - `mbError`: `درایو ⁨X:⁩ با فرمت ⁨NTFS⁩ نیست و برای ذخیرهٔ پایگاه دادهٔ چک‌پوینت مناسب نیست. یک پوشه روی درایو ⁨NTFS⁩ انتخاب کنید (مثل درایو ⁨C:⁩).`
  - لاگ silent: `درایو X: با فرمت NTFS نیست.` (یا `non-NTFS drive X:`)
- **Q4 → A (UI/UX `v1.2` ردیف ۹ب، `MI-24`):**
  - `mbError`: `این مسیر به‌جای پوشهٔ واقعی، به پوشهٔ دیگری وصل شده است و برای نصب پذیرفته نمی‌شود. یک پوشهٔ معمولی روی دیسک همین رایانه انتخاب کنید، مثل ⁨D:\Checkpoint⁩.`
  - لاگ silent: `مسیر انتخابی پیوند سیستمی (junction/symlink) است.` (یا `reparse point rejected`)

### UI spec items closed by the locked decisions or by the UI spec itself

| UI spec item | Ruling |
| --- | --- |
| §2.3 default path `C:\Checkpoint` | **BQ-1** |
| §0.3 subfolder names | **BQ-2** (`backups` confirmed). `_thirdparty` stays a payload folder and is removed on uninstall (**BQ-10**) |
| §2.5.4 legacy **upgrade** data | **BQ-3** keep ProgramData |
| §2.5.1 / §2.5.3 upgrade dir lock | **BQ-4** |
| §2.5.2 reinstall after uninstall | **Q1=B** + UI/UX v1.2 §2.5.2 (page editable) |
| Legacy uninstall then reinstall | **Q2=B** fresh install; ProgramData untouched |
| §3 row 8 non-Latin | **BQ-5** |
| §3 row 7ب non-NTFS | **Q3=A** |
| §3 row 9ب junction | **Q4=A** |
| Kiosk | **BQ-6** out of scope |
| §3 validation order | **BQ-7** plus v1.2 rows 7ب and 9ب in table order |
| §5.1 same-drive + `primaryBackupDir` | **BQ-8** |
| §4ب uninstall purge | updated **BQ-10** |
| Welcome §1 | unchanged existing copy |
| `(متن تازه)` strings in UI/UX v1.2 | Required verbatim; zero invented Persian |

---

## User Scenarios & Testing

### User Story 1 — Fresh install chooses the root (Priority: P1)

A cafe owner runs the server installer on a clean machine, sees «محل نصب», accepts `C:\Checkpoint` or types another valid folder such as `D:\Checkpoint`, and Finish leaves binaries and data under that root.

**Why this priority**: Owner requirement (t2252u).

**Independent Test**: Interactive or silent fresh install to default and to a custom path; assert layout, services, and Ready copy.

**Acceptance Scenarios**:

1. **Given** a clean machine, **When** interactive fresh install accepts the default, **Then** `wpSelectDir` appears after Welcome, the field is `C:\Checkpoint`, and the install succeeds with B057 clean semantics (**AC-1**, **AC-20**, UI/UX criteria 1–5, 12, 15).
2. **Given** a clean machine, **When** the user types a custom dir, **Then** `Server`, `PostgreSQL`, `config\server.json`, `pgdata`, `backups`, and `logs` exist under that dir and nothing new is created under `C:\Program Files\Checkpoint` or `C:\ProgramData\Checkpoint` except unrelated kiosk/guard paths (**AC-2**, criterion 14).
3. **Given** `/VERYSILENT /DIR="<custom>"`, **When** setup runs, **Then** placement matches AC-2 and exit is 0 (**AC-3**).

---

### User Story 2 — Invalid paths are refused in table order (Priority: P1)

On Next, the installer normalizes the path and applies UI/UX v1.2 §3 from top to bottom, including 7ب and 9ب, showing the first matching Persian `mbError`. Silent invalid `/DIR=` fails with a log reason and exit **145**.

**Why this priority**: Wrong roots cause data loss or an unsecurable install.

**Independent Test**: Drive each table row; silent UNC/root/relative/non-NTFS/junction.

**Acceptance Scenarios**:

1. **Given** each invalid row in UI/UX v1.2 §3, **When** the user clicks Next, **Then** the exact row text is shown, the page does not change, and focus returns to the path field with SelectAll (**AC-17**, criteria 6–9).
2. **Given** a non-empty folder with no Checkpoint data **at the chosen root**, **When** Next is clicked, **Then** install is blocked with row 12; no “continue?” prompt; a missing folder is not asked about (`DirExistsWarning=no`) (criterion 8).
3. **Given** silent `/DIR=` that fails a rule, **When** setup runs, **Then** it exits **145**, writes the reason to the log, and installs/deletes nothing elsewhere (**AC-17**, criterion 18).

---

### User Story 3 — Upgrade keeps the installed root (Priority: P1)

An installed server upgrades in place. The directory page is hidden. A different `/DIR=` is rejected with exit **146**. Legacy split installs keep ProgramData.

**Independent Test**: Silent and interactive upgrade of a custom-path install; silent upgrade of a legacy split install; `/DIR=` mismatch.

**Acceptance Scenarios**:

1. **Given** an installed custom-path server, **When** upgrade runs, **Then** `wpSelectDir` is not offered, `{app}` stays, binaries update, pgdata listing hash is stable except runtime files, and the pre-upgrade dump is in the chosen backups (**AC-9**, **AC-11**, criterion 10).
2. **Given** upgrade with `/DIR=` pointing elsewhere, **When** setup starts, **Then** it stops with `در ارتقا نمی‌توان محل نصب را عوض کرد. چک‌پوینت در ⁨{مسیر نصب‌شده}⁩ نصب است.` exit **146**, and does not create a second install (**AC-11**).
3. **Given** a still-installed legacy Program Files + ProgramData server, **When** upgrade runs, **Then** data stays in ProgramData, the database is not moved, and services keep running (**AC-10**, **BQ-3**, criterion 13).

---

### User Story 4 — Uninstall keeps data by default; optional purge; reinstall rules (Priority: P1)

Uninstall removes services, the daily task, the firewall rule, and binary folders only. Data folders remain unless the operator completes both purge confirmations or silent uninstall is given `/PURGEDATA`. After uninstall, interactive `wpSelectDir` is editable (`Q1=B`). Same path + valid kept pgdata reuses the cluster (`AC-13`). A new empty path is a fresh install and leaves the old path untouched (`BQ-9`). After a **legacy** uninstall, a fresh install at `C:\Checkpoint` (or another chosen path) does **not** attach leftover ProgramData (`Q2=B`).

**Independent Test**: Uninstall keep-data; interactive No/No; interactive Yes+Yes purge; silent without `/PURGEDATA`; silent `/PURGEDATA`; same-path reinstall; new-path reinstall; legacy leftover reinstall.

**Acceptance Scenarios**:

1. **Given** a custom-path install, **When** interactive uninstall finishes and the operator leaves both dialogs on No (the default), **Then** services/task/firewall/binaries are gone and `pgdata`, `config`, `backups`, `logs` remain; `{app}` itself is not deleted (**AC-12**, criteria 19–20).
2. **Given** `/VERYSILENT` uninstall without `/PURGEDATA`, **When** uninstall completes, **Then** data folders remain and no purge dialog appears (criterion 21).
3. **Given** `/VERYSILENT /PURGEDATA`, **When** uninstall completes, **Then** data folders inside `{app}` are removed and the secondary backup folder on another disk/USB is untouched.
4. **Given** uninstall that kept a valid cluster at the same custom dir, **When** the user reinstalls on that same dir, **Then** kept pgdata is reused (`AC-13`).
5. **Given** leftover data at the old path, **When** the user chooses a new empty path, **Then** the new path is a fresh install and the old path is untouched (`BQ-9`, `Q1=B`, criterion 11).
6. **Given** leftover `C:\ProgramData\Checkpoint` after a legacy uninstall, **When** setup installs to `C:\Checkpoint`, **Then** a new database is created under `C:\Checkpoint\pgdata` and ProgramData is untouched (`Q2=B`).

---

### User Story 5 — Runtime, backup, Shell, and ACL follow the chosen root (Priority: P1)

After install, the server, daily task, restore, panel backup settings, and Shell read the chosen root. Non-admin users cannot write binaries or read secrets. Paths with spaces, `&`, and `[]` work.

**Independent Test**: Custom-path install; non-admin ACL probes on an OS-built weak parent ACL; daily backup; restore; panel GET; Shell API-key/flag read.

**Acceptance Scenarios**:

1. **Given** a custom-path install, **When** services start, **Then** `sc qc` binPath / `-D` point inside the chosen dir (**AC-4**); daily task runs `<chosen>\tools\backup-daily.ps1` and writes dumps/logs under the chosen root (**AC-5**); `restore.ps1` uses the chosen root (**AC-6**).
2. **Given** the panel Settings backup section, **When** GET `/api/operator/settings/backup` returns, **Then** `primaryBackupDir` is the real primary backups folder, the body uses that path, and the same-drive warning compares that drive (**AC-7**, **BQ-8**, criterion 16).
3. **Given** a parent folder pre-created with `Authenticated Users:(OI)(CI)M`, **When** install finishes, **Then** a non-admin cannot modify binaries/tools/PostgreSQL/config/pgdata/backups and cannot read secrets/pgdata/backups; services still run (**AC-15**). Proof is an OS-built ACL behavioural test, not crafted SDDL bytes.

---

### User Story 6 — Existing default-path CI stays green; new legs cover traps (Priority: P2)

Existing B1–B4, B13, B057, R8f, and Q5 legs keep working on the new default `C:\Checkpoint`. `B057-InteractiveClean` gains a Dir-page step. New legs cover custom path, upgrade lock, uninstall keep-data / purge, ACL, quoting, and invalid `/DIR=`.

**Acceptance Scenarios**:

1. **Given** current default-path legs, **When** CI runs, **Then** they stay green on `C:\Checkpoint` (**AC-19**).
2. **Given** `B057-InteractiveClean`, **When** the Dir page is enabled, **Then** the leg accepts the default on «محل نصب» and does not time out waiting for «انتخاب کار» immediately after Welcome.
3. **Given** new SP-* legs, **When** CI runs, **Then** custom path, upgrade lock, uninstall keep-data, ACL, quoting, and invalid-dir refusals pass.

---

### Edge Cases

- Trailing backslash `/DIR="D:\Checkpoint\"` is normalized; `D:\` is rejected (rule 4).
- Relative `/DIR=foo` is rejected (rule 2).
- Persian/Arabic digits in the path are normalized to Latin before checks.
- Choosing `C:` needs no extra installer warning; the same-drive warning lives in panel backup settings.
- Invalid existing `pgdata` **inside the chosen root** still exits 130; paths use FSI/PDI (rule 13). Leftover ProgramData after uninstall does **not** trigger rule 13 for a new-layout install (`Q2=B`).
- Failed upgrade recovery command log path follows the real logs root (**AC-14**).
- Non-ASCII path is refused (**AC-18**, **BQ-5**).
- Fixed non-NTFS uses row 7ب (`Q3=A`). Junction/reparse uses row 9ب (`Q4=A`).
- Interactive purge Step 1 No, or Step 2 No, deletes no data. Locked leftover files show the v1.2 `mbInformation` notice.
- Repair is not a separate product mode; re-running setup on an installed product is upgrade (`BQ-4`).

---

## Requirements

### Functional Requirements

- **FR-001**: Fresh interactive server install MUST show `wpSelectDir` (`DisableDirPage=no`) after Welcome. Upgrade MUST hide/lock it (`UsePreviousAppDir=yes`) (`BQ-4`). After uninstall, interactive reinstall MUST leave `wpSelectDir` editable (`Q1=B`).
- **FR-002**: Default fresh path MUST be `C:\Checkpoint` with `AppendDefaultDirName=no` (`BQ-1`).
- **FR-003**: Fresh installs MUST place `Server`, `PostgreSQL`, `tools`, `docs`, `pgdata`, `config`, `backups`, `logs` under `{app}` (`BQ-2`). `_thirdparty` MUST live at `{app}\_thirdparty` and MUST be removed on uninstall (`BQ-10`). Server binaries MUST install to `{app}\Server`, not to `{app}` itself.
- **FR-004**: Path validation MUST apply UI/UX v1.2 §3 rows in this exact order after normalization: 1, 2, 3, 4, 5, 6, 7, **7ب**, 8, 9, **9ب**, 10, 11, 12, 13. First failure wins. Interactive errors use `mbError`. After dismiss, focus returns to the path field and the text stays selected.
- **FR-005**: Non-Latin/Persian paths MUST be rejected with UI/UX rule 8 (`BQ-5`).
- **FR-006**: Upgrade `/DIR=` that differs from the installed path MUST abort with `در ارتقا نمی‌توان محل نصب را عوض کرد. چک‌پوینت در ⁨{مسیر نصب‌شده}⁩ نصب است.` and exit **146** (`BQ-4`).
- **FR-007**: Legacy split **upgrade** of a still-installed product MUST keep ProgramData and MUST NOT move the database (`BQ-3`). Runtime MUST resolve legacy versus unified layout so upgrade is not classified as first install (`MI-18`, `MI-19`).
- **FR-008**: Default uninstall MUST NOT delete `{app}` as a whole. It MUST remove services, `CheckpointDailyBackup`, the firewall rule, and only `Server`, `PostgreSQL`, `tools`, `docs`, `_thirdparty`. It MUST preserve `pgdata`, `config`, `backups`, `logs` unless the optional purge path in FR-027 runs.
- **FR-009**: Reinstall after uninstall at a new empty path MUST be a fresh install at that path and MUST leave leftover data at the old path untouched (`BQ-9`, `Q1=B`). Same-path reinstall with valid kept pgdata **under that chosen root** MUST reuse that cluster (`AC-13`).
- **FR-010**: After choosing `{app}`, the installer MUST disable inheritance and apply strict ACLs. icacls paths MUST be quoted (`MI-12`–`MI-14`).
- **FR-011**: Server, SetupCli, Shell, postinstall, backup-daily, restore, and PostgreSQL helpers MUST resolve the real install/data roots (`MI-1`–`MI-10`, `MI-20`–`MI-22`).
- **FR-012**: `GET /api/operator/settings/backup` MUST include `primaryBackupDir`. Same-drive warning MUST compare the secondary folder with the drive of the real primary backup folder (`BQ-8`). Check and PUT responses MUST also include `primaryBackupDir` so the panel never has to invent the path.
- **FR-013**: User-visible Persian MUST be verbatim from UI/UX v1.2 or from existing locked installer/panel copy. Paths in Persian sentences MUST use FSI/PDI. The Inno path field MUST be LTR.
- **FR-014**: Ready memo MUST show the real install root and real daily backup folder (UI/UX §4) (`AC-20`, `MI-25`).
- **FR-015**: Welcome copy MUST stay exactly as UI/UX §1.
- **FR-016**: Panel backup body MUST use the UI/UX dynamic sentence with `primaryBackupDir`. Until GET returns, the panel MUST show the UI/UX sentence without a path.
- **FR-017**: `docs/install/server-install.fa.md` MUST replace «مسیرها ثابت‌اند» with the UI/UX §5.3 sentence. Recovery commands MUST name the real root or `<محل نصب>`. The exit-code table MUST add 145 and 146.
- **FR-018**: Quoting MUST survive spaces, `&`, parentheses, `'`, and `[]` (`AC-16`, `MI-14`–`MI-16`).
- **FR-019**: Silent invalid `/DIR=` MUST apply the same rules, write the reason to the log, and exit **145**.
- **FR-020**: Windows acceptance MUST update `B057-InteractiveClean` for the Dir page and MUST add legs for non-default path, upgrade path lock, uninstall data preservation, optional purge, ACL, and quoting. Existing default-path legs stay green on `C:\Checkpoint` (`AC-19`). Harness reset MUST find the uninstaller from uninstall registry `InstallLocation`.
- **FR-021**: Kiosk installer and kiosk runtime paths MUST stay unchanged (`BQ-6`).
- **FR-022**: `.iss` files MUST stay UTF-8 without BOM + LF. Edited Persian `.ps1`/`.psm1` MUST stay UTF-8 with BOM + LF.
- **FR-023**: After uninstall, `wpSelectDir` stays editable (`Q1=B`). The withdrawn v1.0 read-only note MUST NOT appear.
- **FR-024**: After uninstall of a legacy split install, setup MUST perform a fresh install at the chosen/default path and MUST leave `C:\ProgramData\Checkpoint` untouched (`Q2=B`).
- **FR-025**: Fixed non-NTFS volumes MUST be rejected with the Q3=A `mbError` text. Silent log MUST be `درایو X: با فرمت NTFS نیست.` or `non-NTFS drive X:`.
- **FR-026**: If the chosen path or any existing parent is a reparse point, setup MUST reject with the Q4=A `mbError` text. Silent log MUST be `مسیر انتخابی پیوند سیستمی (junction/symlink) است.` or `reparse point rejected`.
- **FR-027**: Optional data purge MUST follow UI/UX v1.2 §4ب: `usPostUninstall` only after binaries/services/task removal and only if data folders exist inside `{app}`; two `SuppressibleMsgBox` steps with `MB_YESNO or MB_DEFBUTTON2` and silent default `IDNO`; silent uninstall preserves data unless `/PURGEDATA`; secondary backup on another disk/USB is never deleted.
- **FR-028**: Fresh-install kept-pgdata detection MUST look at `{chosen}\pgdata` only. It MUST NOT treat leftover ProgramData as kept data for a new-layout install (`Q2=B`, `MI-19`).
- **FR-029**: `DirExistsWarning=no`. `AllowUNCPath=no`. `AllowNetworkDrive=no`. `AllowRootDirectory=no`.
- **FR-030**: Required free space for rule 11 MUST be **2048** megabytes. Root length limit stays **120**.

### Key Entities

- **Install root `{app}`**: folder chosen on fresh install; parent of `Server`, `PostgreSQL`, `tools`, `docs`, `_thirdparty`, `pgdata`, `config`, `backups`, `logs`.
- **Legacy layout**: binaries `C:\Program Files\Checkpoint\Server` + `C:\Program Files\Checkpoint\PostgreSQL`; data `C:\ProgramData\Checkpoint`. Used only while that install remains installed (`BQ-3`).
- **Primary backup dir**: `{app}\backups` on unified layout; `C:\ProgramData\Checkpoint\backups` on a preserved legacy upgrade.
- **Layout marker**: `{dataRoot}\config\install-layout.json` written at install so Server/Shell/SetupCli can resolve roots without new service environment variables.
- **Layout detection**: distinguishes active installed upgrade, fresh install, same-path reinstall with kept pgdata under the chosen root, and new-path reinstall after uninstall.

---

## Verbatim Persian copy (UI/UX v1.2; zero invented sentences)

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

Acceptance legs MUST look for «محل نصب», not the old `Persian.isl` title «تعیین مسیر نصب برنامه».

The v1.0 read-only reinstall note is **withdrawn** by Q1=B and UI/UX v1.2 §2.5.2. It MUST NOT be shown.

### Upgrade `/DIR=` mismatch (UI/UX §2.5.3, `BQ-4`)

`در ارتقا نمی‌توان محل نصب را عوض کرد. چک‌پوینت در ⁨{مسیر نصب‌شده}⁩ نصب است.`

### Validation (UI/UX v1.2 §3, table order)

| # | Text |
| --- | --- |
| 1 | محل نصب را وارد کنید. |
| 2 | مسیر کامل را با حرف درایو وارد کنید، مثل ⁨D:\Checkpoint⁩. |
| 3 | در مسیر نصب نمی‌توان از این نویسه‌ها استفاده کرد: ⁨< > " \| ? *⁩ |
| 4 | نمی‌توان خود درایو را محل نصب کرد. یک پوشه انتخاب کنید، مثل ⁨D:\Checkpoint⁩. |
| 5 | نصب روی پوشهٔ شبکه ممکن نیست. یک پوشه روی دیسک همین رایانه انتخاب کنید. |
| 6 | نصب روی فلش یا دیسک جداشدنی ممکن نیست. یک پوشه روی دیسک ثابت همین رایانه انتخاب کنید. |
| 7 | درایو ⁨X:⁩ روی این رایانه پیدا نشد. درایو دیگری انتخاب کنید. |
| 7ب | درایو ⁨X:⁩ با فرمت ⁨NTFS⁩ نیست و برای ذخیرهٔ پایگاه دادهٔ چک‌پوینت مناسب نیست. یک پوشه روی درایو ⁨NTFS⁩ انتخاب کنید (مثل درایو ⁨C:⁩). |
| 8 | مسیر نصب فقط می‌تواند حرف انگلیسی، رقم و نویسه‌های ساده مثل ⁨-⁩ و ⁨_⁩ داشته باشد. مسیری مثل ⁨D:\Checkpoint⁩ انتخاب کنید. |
| 9 | مسیر نصب خیلی طولانی است. مسیری کوتاه‌تر از ⁨۱۲۰⁩ نویسه انتخاب کنید. |
| 9ب | این مسیر به‌جای پوشهٔ واقعی، به پوشهٔ دیگری وصل شده است و برای نصب پذیرفته نمی‌شود. یک پوشهٔ معمولی روی دیسک همین رایانه انتخاب کنید، مثل ⁨D:\Checkpoint⁩. |
| 10 | نصاب نمی‌تواند در این پوشه بنویسد. پوشهٔ دیگری انتخاب کنید یا نصاب را با دسترسی مدیر اجرا کنید. |
| 11 | فضای دیسک ⁨X:⁩ کافی نیست. برای نصب ⁨{لازم}⁩ مگابایت لازم است، ولی فقط ⁨{موجود}⁩ مگابایت خالی است. پوشه‌ای روی دیسک دیگر انتخاب کنید. |
| 12 | این پوشه از قبل وجود دارد و خالی نیست: ⁨{مسیر}⁩ برای اینکه فایل‌های آن با فایل‌های چک‌پوینت قاطی نشوند، یک پوشهٔ خالی یا تازه انتخاب کنید، مثل ⁨D:\Checkpoint⁩. |
| 13 | پوشهٔ دادهٔ PostgreSQL از قبل وجود دارد و دست نخورده نگه داشته شد. مسیر: ⁨{pgdata}⁩ گزارش: ⁨{log}⁩ |

Silent short logs: Q3 `درایو X: با فرمت NTFS نیست.` (or `non-NTFS drive X:`); Q4 `مسیر انتخابی پیوند سیستمی (junction/symlink) است.` (or `reparse point rejected`).

### Ready page

Fresh / new-layout upgrade: UI/UX §4.1 / §4.2 labels with real `{app}` and `{app}\backups`. Legacy upgrade that keeps ProgramData uses «محل برنامه:» and «محل داده‌ها:» with real paths. `WizardReady=آماده برای نصب` stays.

### Uninstall §4ب

Step 1 (`mbConfirmation`):

```
برنامهٔ چک‌پوینت حذف شد، اما داده‌ها (پایگاه داده، حساب مشتریان، پشتیبان‌ها و گزارش‌ها) در ⁨{app}⁩ نگه داشته شدند.

آیا می‌خواهید همهٔ این داده‌ها را هم برای همیشه پاک کنید؟
```

Step 2 (`mbCriticalError`):

```
هشدار: این کار برگشت‌پذیر نیست.

با زدن «بله»، پایگاه داده، حساب‌ها و موجودی مشتریان، تاریخچهٔ نشست‌ها، تنظیمات و تمام پشتیبان‌های داخل ⁨{app}⁩ برای همیشه پاک می‌شوند. پشتیبان‌های ذخیره‌شده روی دیسک یا فلش دیگر دست‌نخورده می‌مانند.

مطمئن هستید که می‌خواهید همهٔ داده‌ها پاک شوند؟
```

Locked-file (`mbInformation`):

```
برخی فایل‌های پوشهٔ ⁨{app}⁩ در حال استفاده بودند و پاک نشدند. پس از بستن برنامه‌های باز، می‌توانید این پوشه را دستی پاک کنید.
```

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
- **SC-004**: Default uninstall keeps data folders; optional purge follows §4ب; same-path reinstall reuses pgdata; new-path reinstall leaves leftovers; legacy leftover ProgramData is not attached (**AC-12**, **AC-13**, **BQ-9**, **Q1=B**, **Q2=B**, updated **BQ-10**).
- **SC-005**: Non-admin ACL probes fail closed on a custom root (**AC-15**).
- **SC-006**: Quoted special-character paths install and run (**AC-16**).
- **SC-007**: Invalid, non-NTFS, junction, and non-ASCII paths are refused (**AC-17**, **AC-18**).
- **SC-008**: Existing default-path acceptance legs stay green on `C:\Checkpoint` (**AC-19**).
- **SC-009**: Failed custom-path upgrade keeps F6 behaviour and prints a recovery log path under the chosen root (**AC-14**).

---

## Behavioural AC (`AC-1`..`AC-20`)

| ID | Criterion |
| --- | --- |
| **AC-1** | Interactive fresh install shows «محل نصب» prefilled with `C:\Checkpoint`; accepting default yields services running, API on 5000, B057 clean semantics. |
| **AC-2** | Custom dir: binaries under `{app}\Server`, PostgreSQL, `config\server.json`, pgdata, backups, logs under that dir; nothing new under Program Files\Checkpoint or ProgramData\Checkpoint except unrelated kiosk/guard. |
| **AC-3** | Silent `/VERYSILENT /DIR="<custom>"` matches AC-2 and exits 0. |
| **AC-4** | `sc qc CheckpointServer` binPath is `{app}\Server\GameClub.Server.exe`; `CheckpointPostgres` `-D` is `{app}\pgdata`; both Running. |
| **AC-5** | Task `CheckpointDailyBackup` runs `{app}\tools\backup-daily.ps1`; dump and backup.log under chosen root; none in ProgramData. |
| **AC-6** | `restore.ps1` from `{app}\tools` restores, writes safety dump and restore.log under the chosen root. |
| **AC-7** | Server log under chosen logs; panel shows real primary path; secondary=primary rejected; last-backup status reads chosen backups; Shell reads API key/flags from chosen root. Legacy **upgrade** keeps ProgramData resolution. |
| **AC-8** | Upgrade default-PIN detection and open-session check work on a custom-path install. |
| **AC-9** | Custom-path upgrade keeps the same directory; binaries updated; data unchanged; pre-upgrade dump in chosen backups. |
| **AC-10** | Still-installed legacy split upgrade stays Program Files + ProgramData; data preserved; services running (`BQ-3`). |
| **AC-11** | Dir page not offered on upgrade; different `/DIR=` refused with the BQ-4 sentence and exit 146; no second install. |
| **AC-12** | Default uninstall removes services, task, firewall, binaries; keeps `config`, `pgdata`, `backups`, `logs`; does not delete `{app}` as a whole. Optional purge follows §4ب / `/PURGEDATA`. |
| **AC-13** | Same-dir reinstall after uninstall reuses kept pgdata under that root (`pre-reinstall-kept` dump; row counts unchanged). |
| **AC-14** | Failed custom-path upgrade keeps F6 left-stopped/restart rules; recovery command log path is under the chosen root. |
| **AC-15** | After install on a parent with `Authenticated Users:(OI)(CI)M`, non-admin cannot write binaries/tools/PostgreSQL/config/pgdata/backups or read secrets/pgdata/backups; services run. OS-built ACL test. |
| **AC-16** | Spaces, `&`, parentheses, `'`, `[]` install and run end-to-end. Custom-path CI prefers `C:\Checkpoint Custom Path & Test (x86)` because `D:` may be absent. |
| **AC-17** | UNC, drive root, relative, network, removable, non-NTFS, and junction refused; nothing installed or deleted elsewhere. Exit 145 when silent. |
| **AC-18** | Non-ASCII path refused cleanly (`BQ-5`). |
| **AC-19** | Existing default-path legs remain green after the default moves to `C:\Checkpoint`. |
| **AC-20** | Ready page shows the chosen install location, not hardcoded C: Program Files / ProgramData text. |

---

## UI/UX v1.2 QA criteria (`1`..`21`)

| # | Criterion | Spec |
| --- | --- | --- |
| 1 | Fresh install shows «محل نصب»; `DisableDirPage=no` | FR-001 AC-1 |
| 2 | Title/subtitle copy; no clip at 1280px | FR-013 |
| 3 | Body copy names program, DB, PostgreSQL, backups, logs | FR-013 |
| 4 | Default `C:\Checkpoint`; browse does not append app name | FR-002 BQ-1 |
| 5 | Path field LTR | FR-013 |
| 6 | FSI/PDI around paths | FR-013 |
| 7 | Validation rows in order; focus/SelectAll after error | FR-004 |
| 8 | Non-empty foreign folder blocked; no create-dir prompt | FR-004 FR-029 |
| 9 | Persian digits in messages; Latin paths | FR-013 |
| 10 | Upgrade hides dir page; previous path kept | FR-001 BQ-4 |
| 11 | Reinstall after uninstall: dir page **not** locked; same path reuses pgdata; new empty path is fresh | Q1=B FR-023 FR-009 |
| 12 | Fresh Ready shows chosen root and `{app}\backups` | FR-014 |
| 13 | Upgrade Ready shows real program and data locations | FR-014 BQ-3 |
| 14 | `D:\Checkpoint` puts PG/pgdata/config/backups/logs under that root | AC-2 |
| 15 | Welcome copy unchanged | FR-015 |
| 16 | Panel shows real primary path; same-drive uses that drive | FR-012 BQ-8 |
| 17 | Install guide no longer says paths are fixed | FR-017 |
| 18 | Silent invalid `/DIR=` fails with log reason, no window | FR-019 |
| 19 | Interactive uninstall both dialogs default No; no Yes+Yes means no data delete | FR-027 |
| 20 | Step 2 warns permanent loss inside `{app}`; secondary backup on another disk untouched | FR-027 |
| 21 | Silent uninstall always keeps data unless `/PURGEDATA` | FR-027 |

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
| **MI-9** | Same-drive warning compares with C: | AC-7 |
| **MI-10** | Shell reads ProgramData | AC-7 Shell API key/flags |
| **MI-11** | `[UninstallDelete] {app}` deletes data | AC-12 default uninstall |
| **MI-12** | ACL hardening skipped / inheritance left on | AC-15 non-admin write |
| **MI-13** | config/pgdata/backups readable by Users | AC-15 non-admin read |
| **MI-14** | icacls unquoted path | AC-16 spaced path + ACL still applied |
| **MI-15** | Task XML not escaped | AC-16 `&` path task registers and runs |
| **MI-16** | `-Path` wildcard with `[]` | AC-16 WebView2/backup lookup |
| **MI-17** | Upgrade relocates to `/DIR` or default | AC-11 |
| **MI-18** | Legacy upgrade looks under new root | AC-10 |
| **MI-19** | First-install/pgdata detect checks only one layout, or attaches leftover ProgramData on a fresh `C:\Checkpoint` install | AC-10 + AC-13 + Q2=B + R8f refuse |
| **MI-20** | `Get-CheckpointPgExecutable` falls back to PATH | custom pgRoot dump/restore |
| **MI-21** | Upgrade probes use `{pf}` | AC-8 |
| **MI-22** | Recovery/failure ini written to ProgramData | AC-14 |
| **MI-23** | Invalid silent `/DIR` accepted | AC-17 |
| **MI-24** | Junction/reparse install dir accepted | Q4=A reject |
| **MI-25** | Ready memo hardcoded C: | AC-20 |

---

## Stage 0 site inventory (105)

Stage 0 counted ~17 installer ISS + ~26 tools + 12 runtime + ~50 harness/test hits = **105**. Kiosk sites in Stage 0 §2.4 are **out of scope** (`BQ-6`).

Installer `I-1`..`I-17`, tools `T-1`..`T-26`, runtime `C-1`..`C-12`, and harness `H-1`..`H-23` remain the inventory. Stage 3 duties are unchanged except:

- **I-5 / BQ-10**: default uninstall deletes only binary folders; optional purge is §4ب, not `[UninstallDelete] {app}`.
- **I-9 / I-10 / MI-19**: kept-pgdata for a new-layout install looks at `{chosen}\pgdata` only (`Q2=B`).
- **H-23**: `B057-InteractiveClean` must walk Welcome → «محل نصب» → «انتخاب کار» → «آماده برای نصب».
- Docs `docs/install/server-install.fa.md` stay in Stage 3 even though Stage 0 listed them beside the 105.
- `scripts/windows/ci-shell.ps1:114` is in Shell scope if that job installs the server.

---

## Five critical traps

1. **Uninstall data preservation (updated `BQ-10`, `MI-11`, `AC-12`, criteria 19–21)** — default never wipe `{app}`; remove only binary folders plus services/task/firewall; keep data unless interactive Yes+Yes or silent `/PURGEDATA`; never delete the secondary backup on another disk/USB.
2. **ACL on non-system drives (`MI-12`..`MI-14`, `AC-15`)** — quoted `icacls /inheritance:r`, strict ACLs, recursive, idempotent; at least one OS-built passing-ACL behavioural test as non-admin.
3. **Upgrade vs reinstall detection (`BQ-3`/`BQ-4`/`BQ-9`, `Q1=B`, `Q2=B`, `MI-17`..`MI-19`)** — installed upgrade is not a fresh install; same-path reinstall with kept pgdata under the chosen root reuses the cluster; new-path reinstall leaves leftovers; legacy leftover ProgramData is not attached to a fresh `C:\Checkpoint` install.
4. **Path quoting (`MI-14`..`MI-16`, `AC-16`)** — spaces, `&`, `[]` across Inno, PowerShell, services, task XML, PostgreSQL, .NET.
5. **Windows CI + `B057-InteractiveClean` (`AC-1`, `AC-19`)** — Dir page step; new legs for custom path, upgrade lock, uninstall keep-data and purge.

TDD + DDD: failing Server/Shell/panel tests first; path and backup rules live in dedicated resolvers/services. Installer proof is Windows behavioural acceptance, not `.iss` regex.

---

## Assumptions

- Inno Setup 6.7.1, `WizardStyle=modern`, `WizardSizePercent=120`, `RightToLeft=yes`.
- Develop-owned choices are locked in `plan.md` (exit 145/146, 2048 MB, layout marker, `DirExistsWarning=no`, LTR, FSI/PDI).
- Services remain LocalSystem.
- No EF migration: layout is a filesystem marker plus executable-relative discovery.
- GitHub windows-2022 may lack `D:`; custom-path legs use a non-default folder on `C:` with spaces, `&`, and parentheses.
- Stage 3 encoding: `.iss` UTF-8 without BOM + LF; Persian `.ps1` UTF-8 with BOM + LF.

---

## Out of scope

- Kiosk installer, Guard, and kiosk ProgramData paths (`BQ-6`).
- Moving a live database during upgrade (`BQ-3`).
- Changing `{app}` on upgrade (`BQ-4`).
- Supporting non-ASCII install paths (`BQ-5`).
- Implementation and PR. Stage 1 stops before implement.
