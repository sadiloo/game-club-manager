; Checkpoint server installer (B) — full payload staged by ci-installer.ps1
#ifndef AppVersion
  #error AppVersion must be passed via /DAppVersion
#endif
#ifndef StagingServerDir
  #define StagingServerDir "..\..\artifacts\installer\stage-server"
#endif
#ifndef StagingShellDir
  #define StagingShellDir "..\..\artifacts\installer\stage-shell"
#endif
#ifndef StagingPgDir
  #define StagingPgDir "..\..\artifacts\installer\stage-pg-trimmed"
#endif
#ifndef StagingWebView2
  #define StagingWebView2 "..\..\artifacts\installer\stage-webview2\MicrosoftEdgeWebView2RuntimeInstallerX64.exe"
#endif
#ifndef CheckpointInternalTestHooks
  #define CheckpointInternalTestHooks "0"
#endif
#ifndef CheckpointExtraDiskSpaceBytes
  #error CheckpointExtraDiskSpaceBytes must be passed via /DCheckpointExtraDiskSpaceBytes
#endif

#define AppName "Checkpoint"
#if CheckpointInternalTestHooks == "1"
  #define SetupBase "CheckpointServerSetupHooks-" + AppVersion
#else
  #define SetupBase "CheckpointServerSetup-" + AppVersion
#endif

[Setup]
AppId={{8E5E6B2E-6B6D-4F5B-9D9A-4F4E7F8F6B6D}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
DefaultDirName=C:\Checkpoint
DisableDirPage=no
AppendDefaultDirName=no
UsePreviousAppDir=yes
DirExistsWarning=no
AllowUNCPath=no
AllowNetworkDrive=no
AllowRootDirectory=no
DisableProgramGroupPage=yes
DefaultGroupName={#AppName}
UsePreviousGroup=no
PrivilegesRequired=admin
DisableWelcomePage=no
WizardStyle=modern
WizardSizePercent=120
ShowLanguageDialog=no
LanguageDetectionMethod=none
OutputBaseFilename={#SetupBase}
OutputDir=Output
UninstallDisplayName={#AppName}
SetupIconFile=..\assets\checkpoint-app.ico
WizardImageFile=..\assets\wizard-banner-server.png
WizardSmallImageFile=..\assets\wizard-small-icon.png
UninstallDisplayIcon={app}\tools\checkpoint-app.ico
SetupLogging=yes
CloseApplications=no
RestartApplications=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
ExtraDiskSpaceRequired={#CheckpointExtraDiskSpaceBytes}
ChangesAssociations=no
#ifdef CheckpointTestUncompressedHeader
InternalCompressLevel=none
Compression=none
#endif

[Languages]
Name: "persian"; MessagesFile: "..\lang\Persian.isl"

[CustomMessages]
persian.inst_server_finish_ipLabel=آدرس سرور در شبکهٔ محلی (برای ورود از کیوسک‌ها و گوشی):
persian.inst_server_finish_dhcpNote=اگر آدرس IP این رایانه به‌صورت خودکار (DHCP) تغییر کند، اتصال کیوسک‌ها قطع می‌شود؛ بهتر است در تنظیمات شبکه یا مودم برای سرور IP ثابت تنظیم کنید.

[LangOptions]
RightToLeft=yes

[Messages]
WizardSelectDir=محل نصب
SelectDirDesc=برنامه و همهٔ داده‌های چک‌پوینت در این پوشه نگهداری می‌شوند.
SelectDirLabel3=پوشه‌ای را انتخاب کنید که چک‌پوینت در آن نصب شود. برنامه، پایگاه داده، PostgreSQL، پشتیبان‌های روزانه و گزارش‌ها همه داخل همین پوشه قرار می‌گیرند.
SelectDirBrowseLabel=برای ادامه، روی «بعدی» کلیک کنید. برای انتخاب پوشهٔ دیگر، روی «انتخاب پوشه» کلیک کنید.
DiskSpaceMBLabel=فضای خالی لازم: [mb] مگابایت
DiskSpaceGBLabel=فضای خالی لازم: [gb] گیگابایت

[Files]
Source: "{#StagingServerDir}\*"; DestDir: "{code:GetServerPayloadDest}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#StagingShellDir}\*"; DestDir: "{code:GetShellPayloadDest}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#StagingPgDir}\*"; DestDir: "{code:GetPgPayloadDest}"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: InstallPostgreSqlPayload
Source: "{#StagingWebView2}"; DestDir: "{code:GetThirdPartyDest}"; Flags: ignoreversion
Source: "{#StagingServerDir}\tools\*.ps1"; DestDir: "{app}\tools"; Flags: ignoreversion
Source: "{#StagingServerDir}\tools\CheckpointInstall.Common.psm1"; DestDir: "{app}\tools"; Flags: ignoreversion
Source: "{#StagingServerDir}\tools\checkpoint-setup-exit-codes.ps1"; DestDir: "{app}\tools"; Flags: ignoreversion
Source: "..\..\docs\install\server-install.fa.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\assets\checkpoint-app.ico"; DestDir: "{app}\tools"; Flags: ignoreversion

[InstallDelete]
Type: files; Name: "{code:GetServerPayloadDest}\GameClub.Shell.exe"
Type: files; Name: "{code:GetServerPayloadDest}\GameClub.Shell.exe.config"
Type: files; Name: "{code:GetServerPayloadDest}\Microsoft.Web.WebView2.*.dll"
Type: files; Name: "{code:GetServerPayloadDest}\WebView2Loader.dll"
Type: files; Name: "{code:GetServerPayloadDest}\runtimes\win-x64\native\WebView2Loader.dll"
Type: files; Name: "{userdesktop}\چک‌پوینت — پیشخوان.lnk"
Type: files; Name: "{autodesktop}\چک‌پوینت — پیشخوان.lnk"
Type: files; Name: "{group}\چک‌پوینت — پیشخوان.lnk"
Type: files; Name: "{autoprograms}\چک‌پوینت سرور\چک‌پوینت — پیشخوان.lnk"
Type: files; Name: "{commonprograms}\چک‌پوینت سرور\چک‌پوینت — پیشخوان.lnk"
Type: files; Name: "{userprograms}\چک‌پوینت سرور\چک‌پوینت — پیشخوان.lnk"
Type: files; Name: "{commonprograms}\(Default)\چک‌پوینت — پیشخوان.lnk"
Type: files; Name: "{autoprograms}\چک‌پوینت سرور\راهنمای نصب.lnk"
Type: files; Name: "{commonprograms}\چک‌پوینت سرور\راهنمای نصب.lnk"
Type: files; Name: "{userprograms}\چک‌پوینت سرور\راهنمای نصب.lnk"
Type: files; Name: "{commonprograms}\(Default)\راهنمای نصب.lnk"
Type: files; Name: "{userprograms}\(Default)\راهنمای نصب.lnk"
Type: dirifempty; Name: "{autoprograms}\چک‌پوینت سرور"
Type: dirifempty; Name: "{commonprograms}\چک‌پوینت سرور"
Type: dirifempty; Name: "{commonprograms}\(Default)"
Type: dirifempty; Name: "{userprograms}\چک‌پوینت سرور"
Type: dirifempty; Name: "{userprograms}\(Default)"

[Dirs]
Name: "{code:GetDataRoot}"; Check: IsUnifiedInstallLayout; Flags: uninsneveruninstall
Name: "{code:GetDataRoot}\config"; Check: IsUnifiedInstallLayout; Flags: uninsneveruninstall
Name: "{code:GetDataRoot}\pgdata"; Check: IsUnifiedInstallLayout; Flags: uninsneveruninstall
Name: "{code:GetDataRoot}\backups"; Check: IsUnifiedInstallLayout; Flags: uninsneveruninstall
Name: "{code:GetDataRoot}\logs"; Check: IsUnifiedInstallLayout; Flags: uninsneveruninstall
Name: "{commonappdata}\Checkpoint"; Check: IsLegacyInstallLayout
Name: "{commonappdata}\Checkpoint\config"; Check: IsLegacyInstallLayout
Name: "{commonappdata}\Checkpoint\pgdata"; Check: IsLegacyInstallLayout
Name: "{commonappdata}\Checkpoint\backups"; Check: IsLegacyInstallLayout
Name: "{commonappdata}\Checkpoint\logs"; Check: IsLegacyInstallLayout

[Icons]
Name: "{autodesktop}\Checkpoint"; Filename: "{code:GetShellExePath}"; Tasks: desktopicon; Check: ShellExeExists
Name: "{group}\Checkpoint"; Filename: "{code:GetShellExePath}"; Check: ShellExeExists
Name: "{group}\راهنمای نصب"; Filename: "{app}\docs\server-install.fa.md"

[Tasks]
Name: "desktopicon"; Description: "میان‌بر روی میزکار"

[Run]
Filename: "{code:GetShellExePath}"; Description: "باز کردن چک‌پوینت"; Flags: nowait postinstall skipifsilent runasoriginaluser; Check: ShellExeExists
Filename: "{app}\docs\server-install.fa.md"; Description: "مشاهدهٔ راهنمای نصب"; Flags: postinstall shellexec skipifsilent unchecked; Check: FileExists(ExpandConstant('{app}\docs\server-install.fa.md'))

[UninstallRun]
Filename: "sc.exe"; Parameters: "stop CheckpointServer"; Flags: runhidden
Filename: "sc.exe"; Parameters: "delete CheckpointServer"; Flags: runhidden
Filename: "sc.exe"; Parameters: "stop CheckpointPostgres"; Flags: runhidden
Filename: "sc.exe"; Parameters: "delete CheckpointPostgres"; Flags: runhidden
Filename: "schtasks.exe"; Parameters: "/Delete /TN CheckpointDailyBackup /F"; Flags: runhidden
Filename: "netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Checkpoint Server API"""; Flags: runhidden

[UninstallDelete]
Type: filesandordirs; Name: "{code:GetServerPayloadDest}"
Type: filesandordirs; Name: "{code:GetShellPayloadDest}"
Type: filesandordirs; Name: "{code:GetPgPayloadDest}"; Check: IsUnifiedInstallLayout
Type: filesandordirs; Name: "{app}\tools"
Type: filesandordirs; Name: "{app}\docs"
Type: filesandordirs; Name: "{code:GetThirdPartyDest}"

[Code]
#include "ServerFinish.inc.iss"
#include "ServerWizard.inc.iss"

function GetServerPayloadDest(Param: String): String;
begin
  if IsLegacyInstallLayout then
    Result := ExpandConstant('{app}')
  else
    Result := ExpandConstant('{app}\Server');
end;

function GetPgPayloadDest(Param: String): String;
begin
  if IsLegacyInstallLayout then
    Result := ExpandConstant('{pf}\Checkpoint\PostgreSQL')
  else
    Result := ExpandConstant('{app}\PostgreSQL');
end;

function GetThirdPartyDest(Param: String): String;
begin
  if IsLegacyInstallLayout then
    Result := ExpandConstant('{app}\_thirdparty')
  else
    Result := ExpandConstant('{app}\_thirdparty');
end;

function GetDataRoot(Param: String): String;
begin
  if IsLegacyInstallLayout then
    Result := ExpandConstant('{commonappdata}\Checkpoint')
  else
    Result := ExpandConstant('{app}');
end;

function GetShellPayloadDest(Param: String): String;
begin
  Result := ExpandConstant('{app}\Shell');
end;

function GetShellExePath(Param: String): String;
begin
  Result := GetShellPayloadDest('') + '\GameClub.Shell.exe';
end;

function ShellExeExists: Boolean;
begin
  Result := FileExists(GetShellExePath(''));
end;


procedure AbortDowngradeBlocked(const Installed, Attempted: String);
begin
  Log('CHECKPOINT_DOWNGRADE_BLOCKED installed=' + Installed + ' attempted=' + Attempted);
  if not WizardSilent then
    MsgBox(Format('نسخهٔ نصب‌شده (%s) از این نصاب (%s) تازه‌تر است. برای برگشت به نسخهٔ قبلی، اول آن را حذف کنید.', [Installed, Attempted]), mbError, MB_OK);
  ExitProcess(CHECKPOINT_EXIT_DOWNGRADE_BLOCKED);
end;

function InitializeSetup: Boolean;
var Installed, NewVer: String; Cmp: Integer;
begin
  CaptureFirstInstallState;
  ClearSetupFailureIni;
  ClearPreUpgradeDumpMarker;
#if CheckpointInternalTestHooks == "1"
  ApplyInternalTestHooks;
#endif
  Installed := GetInstalledDisplayVersion;
  NewVer := '{#AppVersion}';
  if Installed <> '' then
  begin
    Cmp := CompareVersionParts(Installed, NewVer);
    if Cmp > 0 then
    begin
      AbortDowngradeBlocked(Installed, NewVer);
    end;
  end;
  if WizardSilent or (not IsFirstInstall) then
    RememberChosenInstallRoot(ResolveEarlyTargetDir);
  EnforceUpgradeDirLock;
  if WizardSilent and IsFirstInstall then
    EnforceSilentInstallDir;
  if WizardSilent then
    EvaluatePgDataForFreshInstall;
  EnforceSilentUpgradeOpenSessionPolicy;
  Result := True;
end;
