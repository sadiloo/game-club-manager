; Checkpoint kiosk installer (B) — zero input pages; reboot via exit 3010 when needed (never forced).
#ifndef AppVersion
  #error AppVersion must be passed via /DAppVersion
#endif
#ifndef StagingKioskDir
  #define StagingKioskDir "..\..\artifacts\installer\stage-kiosk"
#endif
#ifndef StagingGuardDir
  #define StagingGuardDir "..\..\artifacts\installer\stage-guard"
#endif
#ifndef CheckpointInternalTestHooks
  #define CheckpointInternalTestHooks "0"
#endif

#define AppName "چک‌پوینت کیوسک"
#if CheckpointInternalTestHooks == "1"
  #define SetupBase "CheckpointKioskSetupHooks-" + AppVersion
#else
  #define SetupBase "CheckpointKioskSetup-" + AppVersion
#endif

[Setup]
AppId={{1B3B2A4E-5A6D-4E5C-8F9A-2E1D3C4B5A6F}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
DefaultDirName={pf}\Checkpoint\Kiosk
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=yes
DisableReadyPage=yes
PrivilegesRequired=admin
WizardStyle=modern
ShowLanguageDialog=no
SetupLogging=yes
OutputBaseFilename={#SetupBase}
OutputDir=Output
UninstallDisplayName={#AppName}
SetupIconFile=..\assets\checkpoint-app.ico
WizardSmallImageFile=..\assets\wizard-small-icon.png
UninstallDisplayIcon={app}\checkpoint-app.ico
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#ifdef CheckpointTestUncompressedHeader
InternalCompressLevel=none
Compression=none
#endif

[Languages]
Name: "persian"; MessagesFile: "..\lang\Persian.isl"

[LangOptions]
RightToLeft=yes

[Files]
Source: "{#StagingKioskDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#StagingGuardDir}\*"; DestDir: "{pf}\Checkpoint\Guard"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#StagingGuardDir}\tools\kiosk-postinstall.ps1"; DestDir: "{pf}\Checkpoint\Guard\tools"; Flags: ignoreversion
Source: "{#StagingGuardDir}\tools\CheckpointInstall.Common.psm1"; DestDir: "{pf}\Checkpoint\Guard\tools"; Flags: ignoreversion
Source: "{#StagingGuardDir}\tools\checkpoint-setup-exit-codes.ps1"; DestDir: "{pf}\Checkpoint\Guard\tools"; Flags: ignoreversion
; ADJ-5: uninstall wait script is sourced from repo tools (also listed for ISCC even when staging sync is narrow).
Source: "..\tools\kiosk-uninstall-guard.ps1"; DestDir: "{pf}\Checkpoint\Guard\tools"; Flags: ignoreversion
Source: "..\..\docs\install\kiosk-install.fa.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\assets\checkpoint-app.ico"; DestDir: "{app}"; Flags: ignoreversion

[Dirs]
Name: "{commonappdata}\Checkpoint\kiosk"; Permissions: admins-full

[UninstallRun]
; CheckpointGuard stop/delete/wait runs from CurUninstallStepChanged (ADJ-1): [UninstallRun] exit codes are ignored by Inno.
Filename: "net.exe"; Parameters: "user CheckpointKiosk /delete"; Flags: runhidden

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
Type: filesandordirs; Name: "{pf}\Checkpoint\Guard"

[Code]
#include "KioskWizard.inc.iss"

function InitializeSetup: Boolean;
begin
#if CheckpointInternalTestHooks == "1"
  ApplyKioskInternalTestHooks;
#endif
  Result := True;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  { Must stay False: NeedsRestart True can skip deferred [Run] at Finish (Inno 6.7.x). Mandatory kiosk config runs from ssPostInstall via Exec. }
  NeedsRestart := False;
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  KioskCurStepChanged(CurStep);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  { ADJ-1: run before [UninstallDelete] removes Guard\tools. }
  KioskCurUninstallStepChanged(CurUninstallStep);
end;
