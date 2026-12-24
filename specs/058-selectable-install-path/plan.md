# Implementation Plan: Selectable install path (`058-selectable-install-path`)

**Branch**: `cursor/selectable-install-path` | **Date**: 2026-12-24 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/058-selectable-install-path/spec.md` (locked **BQ-1..BQ-10**, updated **BQ-10**, **Q1=B**, **Q2=B**, **Q3=A**, **Q4=A**, **T1..T6**; UI/UX **v1.2**; **0 open clarify questions**).

**Stage 3**: implement in progress after `APPROVED: implement specs/058-selectable-install-path`. Stage 2 **ADJ-1..ADJ-12** folded in: legacy-aware `[Files]` dest, main `7c3d1e37` legacy installer artifact, pgdata eval after dir choice, ADJ-4 resolver order, purge safety, ACL on children, silent validation, interactive uninstall default-Enter leg, row 12 kept-data, normalized upgrade `/DIR=`, non-admin ACL probe user.

**Base**: `main` `7c3d1e3742d0eeda2d8d2a8e7e75e0425e58b142`.

**UI/UX**: v1.2 sha256 `48fcbf806bc1ddd6367b42b2a1628ee8815a3273a1133725d9f961502b5ba385`.

**Stage 0**: sha256 `e9c459686ae91517a6021b1063217d56f515558c0dcfc20f6c4c1da7270cbee2`.

## Summary

On base `7c3d1e37`, the server installer hides `wpSelectDir` and splits binaries (`Program Files`) from data (`ProgramData`). Uninstall deletes `{app}` (`...\Checkpoint\Server`). Runtime, Shell, panel, tools, and the acceptance harness hardcode those roots.

Stage 3 (after explicit implement approval) will:

1. Write RED tests first (Server/Shell/panel HTTP and jsdom; Windows acceptance).
2. Enable `wpSelectDir` on fresh install, default `C:\Checkpoint`, `AppendDefaultDirName=no`.
3. Install the unified layout under `{app}`: `Server`, `PostgreSQL`, `tools`, `docs`, `_thirdparty`, `pgdata`, `config`, `backups`, `logs`.
4. Validate paths in UI/UX v1.2 table order, including 7ب and 9ب.
5. Keep legacy **upgrade** data in ProgramData. After uninstall, dir page stays editable. Fresh install never attaches leftover ProgramData.
6. Default uninstall removes only binary folders; optional purge follows §4ب / `/PURGEDATA`.
7. Harden ACLs, fix quoting, resolve runtime roots from the layout marker, return `primaryBackupDir`, and extend Windows CI.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# Server net10.0; Shell net10.0/net48; operator HTML/CSS/JS; Inno Setup `.iss`; Windows PowerShell `.ps1` |
| Primary types | new `CheckpointLayoutResolver` (Server + Shell); `BackupSettingsService`; thin `OperatorBackupSettingsController`; Inno wizard + uninstall code; PowerShell layout resolver in `CheckpointInstall.Common.psm1` |
| Storage | Filesystem layout. Marker `{dataRoot}\config\install-layout.json`. **No EF migration.** |
| Testing | xUnit via `scripts/agent/test.sh`; jsdom backup selftest; Windows `windows-2022 installer` acceptance; OS-built ACL probe as a non-admin user |
| Target | Ubuntu net10 CI proves Server/Shell unit tests. Windows installer job proves wizard, postinstall, ACL, uninstall, encoding |
| Constraints | Stage 1 = specs only; Stage 3 allow-list only; TDD; DDD; zero regex mutant killers; locked Persian only; no kiosk path changes |
| Scale | Installer layout + validation + uninstall purge; ~26 tools; 12 runtime sites; panel GET field; ~8 new acceptance legs; harness path resolver |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **BQ-1** | Default `C:\Checkpoint`; `AppendDefaultDirName=no` | `DefaultDirName=C:\Checkpoint` |
| **BQ-2** | Subfolders `Server`, `PostgreSQL`, `tools`, `docs`, `pgdata`, `config`, `backups`, `logs` | Server payload `DestDir={app}\Server`; tools `{app}\tools`; docs `{app}\docs`; `_thirdparty={app}\_thirdparty` |
| **BQ-3** | Legacy **upgrade** keeps ProgramData | Marker `layout=legacy`; no data move |
| **BQ-4** | Upgrade hides dir page; different `/DIR=` rejected | `ShouldSkipPage(wpSelectDir)` on upgrade; exit 146 |
| **BQ-5** | Reject non-Latin paths | Row 8 |
| **BQ-6** | Server + Server/Shell/panel backup only | Kiosk files forbidden |
| **BQ-7** | Validation in specified order, including non-NTFS | v1.2 table order with 7ب and 9ب |
| **BQ-8** | Same-drive vs real primary; GET returns `primaryBackupDir` | `BackupSettingsService` + OpenAPI + panel |
| **BQ-9** | New-path reinstall is fresh; old path untouched | Do not copy/move leftover data |
| **BQ-10** updated | Default keep data; optional purge | Remove `[UninstallDelete] {app}`; §4ب dialogs; `/PURGEDATA` |
| **Q1=B** | After uninstall, dir page editable | No read-only lock; no withdrawn note |
| **Q2=B** | Legacy uninstall then reinstall is fresh; ProgramData untouched | Kept-pgdata looks only at `{chosen}\pgdata` |
| **Q3=A** | Row 7б exact copy | Interactive `mbError`; silent short log |
| **Q4=A** | Row 9б exact copy | Reject reparse on path or existing parent |
| **T1** | Exit 145 invalid dir; 146 upgrade dir locked | Next free codes after 144; 150 stays kiosk |
| **T2** | 2048 MB required free space; 120 char root | Rule 11 `{لازم}` = ۲۰۴۸ |
| **T3** | Layout marker + exe-relative discovery | See Architecture §2 |
| **T4** | Inno dir directives | `DirExistsWarning=no` and UNC/root denials |
| **T5** | LTR `DirEdit` | `BiDiMode := bdLeftToRight` |
| **T6** | FSI/PDI | `#$2068` / `#$2069` |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Stage 1 = `specs/058-*/**` only | PASS |
| TDD RED→GREEN | PASS — tasks require RED first |
| DDD: layout and backup rules in resolvers/services, thin controllers | PASS |
| Zero regex/source-text mutant killers; locked Persian only | PASS |
| At most one EF migration, named after spec ID | PASS — **zero** migrations |
| Stage 1 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

The repository constitution file is an unfilled template. This plan follows the Stage 1 brief, locked clarify answers, UI/UX v1.2, and `AGENTS.md` except where the brief overrides PR handling.

---

## Project structure

### Documentation (this feature)

```text
specs/058-selectable-install-path/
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
installer/server/CheckpointServer.iss
installer/server/ServerWizard.inc.iss
installer/server/ServerPostinstallRun.iss
installer/server/ServerFinish.inc.iss
installer/tools/CheckpointInstall.Common.psm1
installer/tools/server-postinstall.ps1
installer/tools/Initialize-CheckpointPostgres.ps1
installer/tools/backup-daily.ps1
installer/tools/Register-CheckpointDailyBackup.ps1
installer/tools/restore.ps1
installer/tools/CheckpointDbConfig.ps1
installer/tools/Read-ServerJsonConnection.ps1
installer/tools/Test-CheckpointPgDataCluster.ps1
installer/tools/Get-InstallerOpenSessionCount.ps1
installer/tools/Get-ServerLanIPv4Addresses.ps1
installer/tools/Apply-DefaultPinReplacements.ps1
installer/tools/acceptance/Invoke-AcceptanceCommon.ps1
installer/tools/acceptance/Invoke-B1-CleanServerInstall.ps1
installer/tools/acceptance/Invoke-B2-Upgrade.ps1
installer/tools/acceptance/Invoke-B3-BackupFlags.ps1
installer/tools/acceptance/Invoke-B3-BackupNeverDeletes.ps1
installer/tools/acceptance/Invoke-B3-Restore.ps1
installer/tools/acceptance/Invoke-B4-UninstallReinstall.ps1
installer/tools/acceptance/Invoke-B057-InteractiveCleanInstall.ps1
installer/tools/acceptance/Invoke-B057-SilentZeroUserSetup.ps1
installer/tools/acceptance/Invoke-B13-DefaultPinUpgrade.ps1
installer/tools/acceptance/Invoke-Q5-InteractiveOpenSessionsProbe.ps1
installer/tools/acceptance/Invoke-R8f-ExistingPgDataRefuse.ps1
installer/tools/acceptance/Invoke-R8f-PostinstallFail.ps1
installer/tools/acceptance/Invoke-R8f-PostinstallPhaseMatrix.ps1
installer/tools/acceptance/Reset-InstallerAcceptanceMachine.ps1
installer/tools/acceptance/Invoke-SP-SilentCustomDir.ps1                 (NEW)
installer/tools/acceptance/Invoke-SP-SilentCustomDirUpgrade.ps1          (NEW)
installer/tools/acceptance/Invoke-SP-InteractiveDirPage.ps1              (NEW)
installer/tools/acceptance/Invoke-SP-CustomDirBackupRestore.ps1          (NEW)
installer/tools/acceptance/Invoke-SP-CustomDirUninstallKeepsData.ps1     (NEW)
installer/tools/acceptance/Invoke-SP-CustomDirUninstallPurgeData.ps1     (NEW)
installer/tools/acceptance/Invoke-SP-CustomDirAcl.ps1                    (NEW)
installer/tools/acceptance/Invoke-SP-RejectInvalidDir.ps1                (NEW)
installer/tools/acceptance/Invoke-SP-LegacyUpgradeKeepsProgramData.ps1   (NEW)
installer/tools/acceptance/Invoke-SP-LegacyUninstallFreshDefault.ps1     (NEW)
installer/ci/accounts-silent.json
installer/ci/checkpoint-setup-exit-codes.ps1
installer/tests/BackupRestoreConfig.Tests.ps1
installer/tests/NoBackupDelete.Tests.ps1
installer/tests/RecoveryAndSkipSessionStatic.Tests.ps1
installer/tests/ServerWizardStatic.Tests.ps1
installer/tests/PostinstallPhaseExitCodes.Tests.ps1
scripts/windows/ci-installer-acceptance.ps1
scripts/windows/Write-InstallerAcceptanceStepDiagnostics.ps1
scripts/windows/Test-CiInstallerAcceptanceLedger.ps1
scripts/windows/ci-shell.ps1
src/GameClub.Server/Hosting/CheckpointLayoutResolver.cs                  (NEW)
src/GameClub.Server/Hosting/WindowsServiceHosting.cs
src/GameClub.Server/Setup/SetupCli.cs
src/GameClub.Server/Operator/ServerStatusService.cs
src/GameClub.Server/Services/BackupSettingsService.cs
src/GameClub.Server/Controllers/OperatorBackupSettingsController.cs
src/GameClub.Server/openapi.json
src/GameClub.Server/wwwroot/operator/app.js
src/GameClub.Shell/Shell/CheckpointLayoutResolver.cs                     (NEW)
src/GameClub.Shell/Shell/ShellPaths.cs
tests/GameClub.Server.Tests/CheckpointLayoutResolverTests.cs             (NEW)
tests/GameClub.Server.Tests/BackupSettingsTests.cs
tests/GameClub.Server.Tests/BackupSettingsJsTests.cs
tests/GameClub.Server.Tests/Scripts/backup-settings-selftest.mjs
tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs
tests/GameClub.Shell.Tests/CheckpointLayoutResolverTests.cs              (NEW)
specs/058-selectable-install-path/**
```

If a listed test project for Shell does not exist on `main`, put the Shell resolver tests in the existing Shell test project used by CI. Do not create a new product project unless the existing test layout already has one.

`installer/lang/Persian.isl` stays unchanged; server-only message overrides live in `CheckpointServer.iss` `[Messages]`.

### Strictly forbidden in Stage 3

- Kiosk installer, `src/GameClub.Kiosk*/**`, Guard paths, `installer/kiosk/**`
- `src/GameClub.Billing/**`
- Any EF migration
- Invented Persian copy
- Source-regex mutant killers
- Opening a PR in Stage 1
- Implementation in Stage 1
- Silent `/PURGEDATA` as the default uninstall
- Deleting the secondary backup folder on another disk/USB

---

## Architecture

### 1. Unified layout (`BQ-2`)

Fresh install `{app}` (default `C:\Checkpoint`):

```text
{app}\Server\                 GameClub.Server.exe, GameClub.Shell.exe, ...
{app}\PostgreSQL\
{app}\tools\
{app}\docs\
{app}\_thirdparty\
{app}\pgdata\
{app}\config\                 server.json, backup-settings.json, .install-secrets.json, install-layout.json
{app}\backups\
{app}\logs\
```

`CheckpointServer.iss` `[Files]` today copies the server payload to `{app}` because `{app}` **was** the Server folder. Stage 3 changes that dest to `{app}\Server`. Icons, `[Run]`, finish-page scripts, and postinstall `-File` paths follow `{app}\Server` / `{app}\tools` / `{app}\docs`.

PostgreSQL `DestDir` becomes `{app}\PostgreSQL`. `[Dirs]` creates the data folders under `{app}`, not `{commonappdata}`.

Legacy **upgrade** keeps:

```text
C:\Program Files\Checkpoint\Server
C:\Program Files\Checkpoint\PostgreSQL
C:\ProgramData\Checkpoint\{config,pgdata,backups,logs}
```

`UsePreviousAppDir=yes` keeps the previous Inno `{app}` (`...\Checkpoint\Server`). Runtime marker `layout=legacy` keeps data on ProgramData.

### 2. Layout discovery (`T3`)

`CheckpointLayoutResolver` (Server) and the matching Shell helper:

1. Honour existing test/dev overrides: `CHECKPOINT_SERVER_CONFIG`, `CHECKPOINT_SERVER_LOGS_DIR`, `CHECKPOINT_PROGRAMDATA_LOGS`, `Checkpoint:ProgramDataRoot`, `Checkpoint:BackupSettingsPath`.
2. Else if `AppContext.BaseDirectory` ends with `\Server` and `{parent}\config\install-layout.json` exists, use that marker (`layout=unified`, roots from the file).
3. Else if `{parent}` is the legacy Server dir **and** `C:\ProgramData\Checkpoint\config\server.json` exists, use legacy ProgramData roots.
4. Else fall back to ProgramData so existing Linux/dev tests keep working.

SetupCli uses the same resolver. It must honour `CHECKPOINT_SERVER_CONFIG` (today it ignores that env).

PowerShell: `Get-CheckpointInstallLayout` in `CheckpointInstall.Common.psm1` derives roots from `$PSScriptRoot` (`{app}\tools` on unified; `...\Server\tools` on legacy) and the marker. Scripts stop defaulting to hardcoded Program Files / ProgramData when the marker or `$PSScriptRoot` can resolve the live install.

Postinstall writes the marker during the accounts/config phase. Upgrade of a legacy install writes/keeps `layout=legacy`. Fresh install writes `layout=unified`.

**Q2=B:** leftover ProgramData after uninstall is ignored by fresh-install detection. `EvaluatePgDataForFreshInstall` inspects `{wizarddir}\pgdata` (chosen root) only.

### 3. Wizard and validation

`CheckpointServer.iss` (UTF-8 no BOM + LF):

- `DefaultDirName=C:\Checkpoint`
- `DisableDirPage=no`
- `AppendDefaultDirName=no`
- `UsePreviousAppDir=yes`
- `DirExistsWarning=no`
- `AllowUNCPath=no`
- `AllowNetworkDrive=no`
- `AllowRootDirectory=no`
- `ExtraDiskSpaceRequired=2048` (MB) **or** equivalent free-space check in Pascal if Inno’s directive unit differs; rule 11 message uses ۲۰۴۸
- `[Messages]` overrides from spec copy table
- `WizardForm.DirEdit.BiDiMode := bdLeftToRight`

`NextButtonClick(wpSelectDir)` on fresh install (including reinstall after uninstall):

1. Normalize: trim, `/`→`\`, strip trailing `\`, Persian/Arabic digits → Latin.
2. Apply rows 1, 2, 3, 4, 5, 6, 7, 7б, 8, 9, 9б, 10, 11, 12, 13. First failure: `MsgBox(..., mbError, MB_OK)`, stay on page, focus `DirEdit`, `SelectAll`.
3. Row 7б: `GetVolumeInformation` / filesystem name ≠ `NTFS` on a fixed drive.
4. Row 9б: chosen path or any existing parent has `FILE_ATTRIBUTE_REPARSE_POINT`.
5. Row 12: folder exists, is non-empty, and does **not** contain Checkpoint data **at this root** (`pgdata`/`config`/`backups`/`logs` leftovers from this product). Empty or missing folder continues with no prompt.
6. Row 13: `{chosen}\pgdata` exists but is not a valid cluster → existing exit 130 with FSI/PDI paths.

Upgrade: `ShouldSkipPage` skips `wpSelectDir`. `InitializeSetup` compares `{param:DIR}` (if present) with the installed path; mismatch → BQ-4 message and `ExitProcess(146)`.

Silent invalid `/DIR=`: same rules, log the reason (Q3/Q4 short logs when those rows fire), `ExitProcess(145)`.

`InitializeWizard` / `CurPageChanged`: set DirEdit LTR when the page is shown.

### 4. ACL hardening (trap 2)

After files are copied and data dirs exist, postinstall applies quoted `icacls`:

- `{app}`: `/inheritance:r`; owner Administrators; `SYSTEM:(OI)(CI)F`; `Administrators:(OI)(CI)F`; `Users:(OI)(CI)RX`
- `{app}\Server`, `PostgreSQL`, `tools`, `docs`, `_thirdparty`: Users RX, no Users write
- `{app}\config`, `pgdata`, `backups`: `SYSTEM:(OI)(CI)F` `Administrators:(OI)(CI)F` only; no Users ACE
- `{app}\logs`: SYSTEM + Administrators full; Users no write
- Recurse; idempotent on upgrade/repair
- Quote every path (`MI-14`)

Windows acceptance `SP-CustomDir-ACL`:

1. Pre-create the parent with `icacls ... /grant "Authenticated Users:(OI)(CI)M"` (OS-built ACE, not a hand-crafted SDDL blob as the proof).
2. Install to a child of that parent.
3. Read the resulting ACL with `Get-Acl` / `icacls` (OS APIs).
4. As a real non-admin local user, attempt create/modify/delete on binaries/tools/PostgreSQL/config/pgdata/backups and read of `server.json`, `.install-secrets.json`, `backup-settings.json`, pgdata, backups. All must fail. Services stay Running.

A test that only greps the postinstall script for `inheritance:r` does **not** kill MI-12/MI-13.

### 5. Uninstall (trap 1, updated BQ-10)

- Delete `[UninstallDelete] filesandordirs {app}`.
- `[UninstallDelete]` only `{app}\Server`, `{app}\PostgreSQL`, `{app}\tools`, `{app}\docs`, `{app}\_thirdparty` on unified uninstall. Legacy uninstall keeps today’s Program Files Server delete behaviour and still leaves ProgramData.
- `[UninstallRun]` stays name-based (services, task, firewall).
- `CurUninstallStepChanged(usPostUninstall)`:
  - Run only after binaries/services/task removal.
  - Run the dialogs only if `pgdata`/`config`/`backups`/`logs` still exist inside `{app}`.
  - Interactive: Step 1 `SuppressibleMsgBox(..., mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO)`. No → stop, keep data.
  - Step 1 Yes → Step 2 `mbCriticalError`, same buttons, default IDNO. No → keep data.
  - Step 2 Yes → delete those four data folders; if `{app}` is then empty, remove `{app}`. Never touch the secondary backup path from `backup-settings.json` when it is outside `{app}`.
  - If some files stay locked, show the v1.2 `mbInformation` notice.
  - `/SILENT` or `/VERYSILENT`: `SuppressibleMsgBox` default `IDNO` keeps data. Purge only when `{param:PURGEDATA}` is set; log the purge. Secondary backup still untouched.

Inno command-line: document `/PURGEDATA` as an uninstall switch (`unins000.exe /VERYSILENT /PURGEDATA`).

### 6. Runtime, panel, Shell (DDD)

`BackupSettingsService`:

- Resolve primary backups from `CheckpointLayoutResolver`, not the constant `C:\ProgramData\Checkpoint\backups`.
- `IsSameDriveAsPrimary` compares the secondary path with the **primary backup folder’s** drive letter (`BQ-8`).
- `IsPrimaryOrUnder` uses the resolved primary.
- Sidecar and missing-flag paths follow the resolved config/logs roots.
- DTO gains `PrimaryBackupDir`. GET/check/PUT JSON include `primaryBackupDir`.

Controller stays thin: call the service, return `{ secondaryBackupDir, warning, primaryBackupDir }`.

Panel `BACKUP_COPY.body` uses the v1.2 template with FSI/PDI around `primaryBackupDir`. Until GET returns, show the no-path sentence. Do not hardcode ProgramData.

Shell `ShellPaths` reads config and logs through the Shell layout resolver.

OpenAPI: add `primaryBackupDir` to the backup settings response schema. Drift tests stay green. No new routes.

Linux/dev tests override roots; they must not require `C:\Checkpoint`.

### 7. Quoting (trap 4)

- Service binPath remains quoted: `"{app}\Server\GameClub.Server.exe"`.
- `pg_ctl register -D` keeps array args.
- `Register-CheckpointDailyBackup.ps1` XML-escapes `&`, `<`, `>` in `<Arguments>`.
- All `Get-ChildItem` / `Copy-Item` on install paths use `-LiteralPath`.
- `icacls` arguments quote the path.
- JSON writes escape backslashes.
- Acceptance custom path: `C:\Checkpoint Custom Path & Test (x86)` (and a `[` `]` case if the runner allows). `D:` only if present.

`Get-CheckpointPgExecutable` looks under the resolved PgRoot and **throws** if missing. It must not fall back to bare `pg_dump` on PATH (`MI-20`).

### 8. Encoding (mandatory)

- Every edited or new `.iss` file: **UTF-8 without BOM + LF**.
- Every edited or new `.ps1` / `.psm1` that contains Persian: **UTF-8 with BOM + LF**. Preserve BOM on `server-postinstall.ps1`, `backup-daily.ps1`, and other shipped tools.
- Spec markdown: UTF-8 without BOM + LF + trailing newline.

### 9. Windows CI (`windows-2022 installer`) — trap 5

Job: `.github/workflows/ci.yml` `windows-2022 installer` → acceptance driver.

**B057-InteractiveClean** walk becomes: Welcome → «محل نصب» (accept default `C:\Checkpoint`) → «انتخاب کار» if shown → «آماده برای نصب» → Install. Assert Ready text contains the chosen root and `{app}\backups`. Existing B057 clean semantics stay (0 users, services, API 5000).

Harness common helper resolves `InstallLocation` from the uninstall registry key for `AppId={{8E5E6B2E-6B6D-4F5B-9D9A-4F4E7F8F6B6D}` and derives Server/PostgreSQL/data/logs/backups from the layout marker. Default-path legs keep passing because the new default is `C:\Checkpoint`. Reset finds `unins000.exe` from `InstallLocation`, not a fixed Program Files path, and removes leftover `C:\Checkpoint*` test roots created by SP legs. Reset must **not** delete kiosk/guard trees except as today.

New legs (each after its own reset when it needs a clean machine):

| Leg | Proof |
| --- | --- |
| `SP-SilentCustomDir` | `/VERYSILENT /DIR="C:\Checkpoint Custom Path & Test (x86)"`; AC-2/3/4/5/16 |
| `SP-SilentCustomDir-Upgrade` | Upgrade keeps custom dir; `/DIR=` other path exits 146; AC-9/11 |
| `SP-InteractiveDirPage` | UI Automation types the custom dir; AC-2/20 |
| `SP-CustomDir-BackupRestore` | Daily task + `restore.ps1` under custom root; AC-5/6 |
| `SP-CustomDir-UninstallKeepsData` | Silent uninstall without `/PURGEDATA` keeps data; AC-12 |
| `SP-CustomDir-UninstallPurgeData` | `/VERYSILENT /PURGEDATA` deletes data inside `{app}`; secondary folder outside `{app}` remains |
| `SP-CustomDir-ACL` | OS-built ACL + non-admin probe; AC-15 |
| `SP-RejectInvalidDir` | Silent UNC / drive root / relative / non-NTFS if a non-NTFS volume can be created, else skip non-NTFS with a logged justification; junction reject; exit 145; AC-17 |
| `SP-LegacyUpgradeKeepsProgramData` | If CI can install the previous split-layout build, upgrade keeps ProgramData; AC-10. If the previous artifact is already the 057 split installer (`$serverLow`), use that |
| `SP-LegacyUninstallFreshDefault` | Uninstall legacy, leave ProgramData, silent install default `C:\Checkpoint`, assert new pgdata under `C:\Checkpoint` and ProgramData listing unchanged; Q2=B |

Keep existing B1–B4, B13, B057, R8f, Q5. After editing the leg table, recompute `$script:AcceptanceLegNamesSha256`. Update ledger `$markers`. Every new `Invoke-*.ps1` must appear in the table.

Interactive purge Yes+Yes is proven by `SP-CustomDir-UninstallPurgeData` via `/PURGEDATA` (silent cannot click dialogs). Default-No keep-data is proven by uninstall without the switch. Dialog default `MB_DEFBUTTON2` is asserted by the interactive uninstall helper if UI Automation can open Apps uninstall; otherwise the silent default-IDNO path plus a Windows Pester that invokes the uninstall code path is required. Prefer a UI Automation uninstall leg when the runner can drive it: `SP-InteractiveUninstallKeepsData`.

R8f-ExistingPgDataRefuse must plant invalid pgdata under the **chosen/default root**, not ProgramData, for a fresh default install.

B4 same-dir reinstall uses `C:\Checkpoint` after default uninstall keep-data.

### 10. Mutant killers (behavioural only)

| Mutant | Killer |
| --- | --- |
| MI-1 | Custom install: `postgres.exe` under `{app}\PostgreSQL`, absent under Program Files |
| MI-2 | Custom install: `server.json` / pgdata under `{app}`, ProgramData Checkpoint data absent |
| MI-3 | `sc qc CheckpointServer` binPath under `{app}\Server` |
| MI-4 | Postgres service `-D` is `{app}\pgdata` |
| MI-5 | Run daily task; new dump under `{app}\backups`, none in ProgramData |
| MI-6 | Service starts; `server-*.log` under `{app}\logs` |
| MI-7 | `--check-default-pins` on custom install finds users |
| MI-8 | GET backup settings `primaryBackupDir` equals `{app}\backups` |
| MI-9 | Custom install on a non-C primary (or resolver unit test with primary `D:\...`): same-drive warning follows that drive |
| MI-10 | Shell reads API key / flags from custom root |
| MI-11 | Default uninstall leaves pgdata/config/backups/logs |
| MI-12 | Non-admin write to binaries fails after weak parent ACL |
| MI-13 | Non-admin read of server.json / pgdata / backups fails |
| MI-14 | Spaced path install: `Get-Acl` shows inheritance disabled |
| MI-15 | `&` in path: task exists and backup-daily runs |
| MI-16 | `[]` in path: WebView2/tools lookup still finds files |
| MI-17 | Upgrade `/DIR=` other path exits 146; InstallLocation unchanged |
| MI-18 | Legacy upgrade still uses ProgramData pgdata; row counts stable |
| MI-19 | Fresh `C:\Checkpoint` after legacy uninstall does not reuse ProgramData; same-root kept pgdata is reused |
| MI-20 | Hide/rename custom pgRoot: backup/restore fails loudly, does not run a PATH `pg_dump` against another cluster |
| MI-21 | Custom-path upgrade still prompts default-PIN users / counts open sessions |
| MI-22 | Failed custom upgrade recovery log path under chosen logs |
| MI-23 | Silent `/DIR=\\server\share` or `/DIR=C:\` exits 145; nothing installed |
| MI-24 | Junction install dir exits 145 / shows Q4 sentence; target folder ACL unchanged |
| MI-25 | Interactive Ready page shows chosen root, not Program Files text |

Temporary local mutant injection in Stage 3 is allowed only to prove RED, then fully reverted before commit.

### 11. Five traps — plan mapping

| Trap | Design | Test |
| --- | --- | --- |
| 1 Uninstall data | §5; no `{app}` wipe; optional purge | AC-12; SP uninstall keep + purge; MI-11 |
| 2 ACL | §4 | SP-CustomDir-ACL OS-built; MI-12..14 |
| 3 Upgrade vs reinstall | §2–3; Q1=B; Q2=B; BQ-3/4/9 | AC-9..13; SP upgrade lock; SP legacy fresh default; MI-17..19 |
| 4 Quoting | §7 | AC-16 custom path with spaces/`&`/`[]`; MI-14..16 |
| 5 CI / B057 | §9 | B057 Dir-page walk; new SP legs; AC-19 |

---

## Implementation order

1. RED tests (layout resolver, backup `primaryBackupDir`, same-drive, jsdom panel copy, Shell resolver).
2. Server/Shell resolvers + BackupSettingsService + OpenAPI + panel copy.
3. PowerShell layout helper, quoting, ACL, tools defaults.
4. Inno layout, dir page, validation, upgrade lock, Ready memo, uninstall keep/purge.
5. Docs/install guide + exit codes 145/146.
6. Harness resolver, B057 walk, SP legs, pin, ledger.
7. Targeted tests, then one full `scripts/agent/test.sh all`. Windows installer CI on the implementation SHA.

## Complexity tracking

| Item | Why needed | Simpler alternative rejected because |
| --- | --- | --- |
| Layout marker file | Services have no install-dir env by default; legacy and unified must coexist during upgrade | Hardcoding ProgramData breaks custom roots; moving data on upgrade violates BQ-3 |
| Server payload dest `{app}\Server` | BQ-2 names `Server` as a child of the chosen root | Leaving binaries in `{app}` would mix exe files with `pgdata` |
| Two uninstall purge dialogs | Updated BQ-10 / v1.2 §4ب | A single checkbox is easier to click by accident |
| OS-built ACL probe | Stage 0 review bar | Grep of `icacls` is not proof |
| Extra acceptance legs | Trap 5; default path change | Existing legs alone cannot prove custom dir, ACL, or `/PURGEDATA` |
