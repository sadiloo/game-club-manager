const
  CHECKPOINT_EXIT_INVALID_INSTALL_DIR = 145;
  CHECKPOINT_EXIT_UPGRADE_DIR_LOCKED = 146;
  CHECKPOINT_REQUIRED_FREE_MB = 2048;
  CHECKPOINT_MAX_ROOT_LEN = 120;

function GetDriveType(lpRootPathName: String): UINT;
  external 'GetDriveTypeW@kernel32 stdcall';
function GetFileAttributes(lpFileName: String): DWORD;
  external 'GetFileAttributesW@kernel32 stdcall';
function GetDiskFreeSpaceEx(lpDirectoryName: String; var lpFreeBytesAvailableToCaller, lpTotalNumberOfBytes, lpTotalNumberOfFreeBytes: Int64): BOOL;
  external 'GetDiskFreeSpaceExW@kernel32 stdcall';
function GetVolumeInformation(lpRootPathName: String; lpVolumeNameBuffer: String; nVolumeNameSize: DWORD; var lpVolumeSerialNumber: DWORD; var lpMaximumComponentLength: DWORD; var lpFileSystemFlags: DWORD; lpFileSystemNameBuffer: String; nFileSystemNameSize: DWORD): BOOL;
  external 'GetVolumeInformationW@kernel32 stdcall';

function CheckpointFsi: String;
begin
  Result := #$2068;
end;

function CheckpointPdi: String;
begin
  Result := #$2069;
end;

function WrapPath(const P: String): String;
begin
  Result := CheckpointFsi + P + CheckpointPdi;
end;

function GetPreviousInstallLocation: String;
var
  UninstallKey, UninstallKeyWow, Loc: String;
begin
  Result := '';
  UninstallKey := 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8E5E6B2E-6B6D-4F5B-9D9A-4F4E7F8F6B6D}_is1';
  UninstallKeyWow := 'SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{8E5E6B2E-6B6D-4F5B-9D9A-4F4E7F8F6B6D}_is1';
  if RegQueryStringValue(HKLM, UninstallKey, 'InstallLocation', Loc) then
    Result := Loc
  else if RegQueryStringValue(HKLM, UninstallKeyWow, 'InstallLocation', Loc) then
    Result := Loc;
  Result := RemoveBackslashUnlessRoot(Trim(Result));
end;

function IsLegacyInstallLayout: Boolean;
var Prev: String;
begin
  Result := False;
  Prev := GetPreviousInstallLocation;
  if Prev = '' then Exit;
  Result := FileExists(AddBackslash(Prev) + 'GameClub.Server.exe');
end;

function IsUnifiedInstallLayout: Boolean;
begin
  Result := not IsLegacyInstallLayout;
end;

function NormalizeInstallDir(const Raw: String): String;
var S: String; I: Integer; C: Char;
begin
  S := Trim(Raw);
  S := S;
  for I := 1 to Length(S) do
  begin
    C := S[I];
    if C = '/' then S[I] := '\';
    if (C >= #$06F0) and (C <= #$06F9) then
      S[I] := Chr(Ord('0') + Ord(C) - $06F0);
    if (C >= #$0660) and (C <= #$0669) then
      S[I] := Chr(Ord('0') + Ord(C) - $0660);
  end;
  if (Length(S) > 3) and (S[Length(S)] = '\') then
    S := Copy(S, 1, Length(S) - 1);
  Result := S;
end;

function ResolveEarlyTargetDir: String;
var Dir, Prev: String;
begin
  Dir := NormalizeInstallDir(ExpandConstant('{param:DIR|}'));
  if Dir <> '' then
  begin
    Result := Dir;
    Exit;
  end;
  Prev := NormalizeInstallDir(GetPreviousInstallLocation);
  if Prev <> '' then
  begin
    Result := Prev;
    Exit;
  end;
  Result := 'C:\Checkpoint';
end;

procedure RememberChosenInstallRoot(const Dir: String);
begin
  GChosenInstallRoot := NormalizeInstallDir(Dir);
end;

function CurrentInstallRoot: String;
begin
  if GChosenInstallRoot <> '' then
    Result := GChosenInstallRoot
  else
    Result := ResolveEarlyTargetDir;
end;

function ResolveFreshInstallRoot: String;
begin
  if GChosenInstallRoot <> '' then
    Result := GChosenInstallRoot
  else if WizardSilent or (not IsFirstInstall) then
    Result := ResolveEarlyTargetDir
  else
    Result := NormalizeInstallDir(WizardForm.DirEdit.Text);
end;

function GetInstallDataRoot: String;
begin
  if IsLegacyInstallLayout then
    Result := ExpandConstant('{commonappdata}\Checkpoint')
  else
    Result := CurrentInstallRoot;
end;

function GetInstalledServerDir: String;
begin
  if IsLegacyInstallLayout then
    Result := CurrentInstallRoot
  else
    Result := CurrentInstallRoot + '\Server';
end;

function ToPersianDigits(const S: String): String;
var I: Integer; C: Char;
begin
  Result := '';
  for I := 1 to Length(S) do
  begin
    C := S[I];
    if (C >= '0') and (C <= '9') then
      Result := Result + Chr($06F0 + Ord(C) - Ord('0'))
    else
      Result := Result + C;
  end;
end;

function PathHasIllegalChars(const S: String): Boolean;
var I: Integer; C: Char;
begin
  Result := False;
  for I := 1 to Length(S) do
  begin
    C := S[I];
    if (C = '<') or (C = '>') or (C = '"') or (C = '|') or (C = '?') or (C = '*') then
    begin
      Result := True;
      Exit;
    end;
    if (C = ':') and (I <> 2) then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function PathHasNonAscii(const S: String): Boolean;
var I: Integer;
begin
  Result := False;
  for I := 1 to Length(S) do
    if (Ord(S[I]) < 32) or (Ord(S[I]) > 126) then
    begin
      Result := True;
      Exit;
    end;
end;

function DriveRootOf(const S: String): String;
begin
  Result := '';
  if (Length(S) >= 2) and (S[2] = ':') then
    Result := UpperCase(Copy(S, 1, 1)) + ':\';
end;

function IsReparsePath(const S: String): Boolean;
var Attr: DWORD; Walk, Parent: String;
begin
  Result := False;
  Walk := S;
  while Walk <> '' do
  begin
    if DirExists(Walk) or FileExists(Walk) then
    begin
      Attr := GetFileAttributes(Walk);
      if (Attr <> $FFFFFFFF) and ((Attr and $400) <> 0) then
      begin
        Result := True;
        Exit;
      end;
    end;
    Parent := RemoveBackslashUnlessRoot(ExtractFileDir(Walk));
    if (Parent = '') or (CompareText(Parent, Walk) = 0) then Break;
    Walk := Parent;
  end;
end;

function FolderHasCheckpointData(const Root: String): Boolean;
begin
  Result := DirExists(AddBackslash(Root) + 'pgdata')
    or DirExists(AddBackslash(Root) + 'config')
    or DirExists(AddBackslash(Root) + 'backups')
    or DirExists(AddBackslash(Root) + 'logs');
end;

function FolderIsNonEmpty(const Root: String): Boolean;
var F: TFindRec;
begin
  Result := False;
  if not DirExists(Root) then Exit;
  if FindFirst(AddBackslash(Root) + '*', F) then
  try
    repeat
      if (F.Name <> '.') and (F.Name <> '..') then
      begin
        Result := True;
        Exit;
      end;
    until not FindNext(F);
  finally
    FindClose(F);
  end;
end;

function CanWriteProbe(const Root: String): Boolean;
var Probe, Parent: String;
begin
  Result := False;
  Parent := Root;
  while (Parent <> '') and (not DirExists(Parent)) do
    Parent := RemoveBackslashUnlessRoot(ExtractFileDir(Parent));
  if Parent = '' then Exit;
  Probe := AddBackslash(Parent) + 'checkpoint-write-probe.tmp';
  if SaveStringToFile(Probe, 'ok', False) then
  begin
    DeleteFile(Probe);
    Result := True;
  end;
end;

function VolumeIsNtfs(const DriveRoot: String): Boolean;
var Serial, MaxComp, Flags: DWORD; FsName: String;
begin
  Result := False;
  FsName := StringOfChar(' ', 64);
  if GetVolumeInformation(DriveRoot, '', 0, Serial, MaxComp, Flags, FsName, 64) then
    Result := CompareText(Trim(FsName), 'NTFS') = 0;
end;

function FreeMegabytes(const DriveRoot: String): Integer;
var FreeBytes, Total, TotalFree: Int64;
begin
  Result := 0;
  if GetDiskFreeSpaceEx(DriveRoot, FreeBytes, Total, TotalFree) then
    Result := Integer(FreeBytes div (1024 * 1024));
end;

procedure FailInstallDir(const InteractiveMsg, SilentLog: String);
begin
  Log('CHECKPOINT_INVALID_INSTALL_DIR ' + SilentLog);
  if WizardSilent then
    ExitProcess(CHECKPOINT_EXIT_INVALID_INSTALL_DIR)
  else
  begin
    MsgBox(InteractiveMsg, mbError, MB_OK);
    WizardForm.ActiveControl := WizardForm.DirEdit;
    WizardForm.DirEdit.SelStart := 0;
    WizardForm.DirEdit.SelLength := Length(WizardForm.DirEdit.Text);
  end;
end;

function ValidateInstallDirValue(const Raw: String): Boolean;
var
  Dir, Drive, FsMsg: String;
  DriveType: UINT;
  NeedMb, FreeMb: Integer;
begin
  Result := False;
  Dir := NormalizeInstallDir(Raw);
  if Dir = '' then
  begin
    FailInstallDir('محل نصب را وارد کنید.', 'empty install dir');
    Exit;
  end;
  if Copy(Dir, 1, 2) = '\\' then
  begin
    FailInstallDir('نصب روی پوشهٔ شبکه ممکن نیست. یک پوشه روی دیسک همین رایانه انتخاب کنید.', 'unc or network');
    Exit;
  end;
  if (Length(Dir) < 3) or (Dir[2] <> ':') or (Dir[3] <> '\') then
  begin
    FailInstallDir('مسیر کامل را با حرف درایو وارد کنید، مثل ' + WrapPath('D:\Checkpoint') + '.', 'relative install dir');
    Exit;
  end;
  if PathHasIllegalChars(Dir) then
  begin
    FailInstallDir('در مسیر نصب نمی‌توان از این نویسه‌ها استفاده کرد: ' + WrapPath('< > " | ? *'), 'illegal chars');
    Exit;
  end;
  if (Length(Dir) = 3) and (Dir[2] = ':') then
  begin
    FailInstallDir('نمی‌توان خود درایو را محل نصب کرد. یک پوشه انتخاب کنید، مثل ' + WrapPath('D:\Checkpoint') + '.', 'drive root');
    Exit;
  end;
  Drive := DriveRootOf(Dir);
  DriveType := GetDriveType(Drive);
  if (Copy(Dir, 1, 2) = '\\') or (DriveType = 4) then
  begin
    FailInstallDir('نصب روی پوشهٔ شبکه ممکن نیست. یک پوشه روی دیسک همین رایانه انتخاب کنید.', 'unc or network');
    Exit;
  end;
  if (DriveType = 1) or (not DirExists(Drive)) then
  begin
    FailInstallDir('درایو ' + WrapPath(Copy(Drive, 1, 2)) + ' روی این رایانه پیدا نشد. درایو دیگری انتخاب کنید.', 'missing drive');
    Exit;
  end;
  if DriveType <> 3 then
  begin
    FailInstallDir('نصب روی فلش یا دیسک جداشدنی ممکن نیست. یک پوشه روی دیسک ثابت همین رایانه انتخاب کنید.', 'not fixed drive');
    Exit;
  end;
  if not DirExists(Drive) then
  begin
    FailInstallDir('درایو ' + WrapPath(Copy(Drive, 1, 2)) + ' روی این رایانه پیدا نشد. درایو دیگری انتخاب کنید.', 'missing drive');
    Exit;
  end;
  if not VolumeIsNtfs(Drive) then
  begin
    FsMsg := 'درایو ' + WrapPath(Copy(Drive, 1, 2)) + ' با فرمت ' + WrapPath('NTFS') + ' نیست و برای ذخیرهٔ پایگاه دادهٔ چک‌پوینت مناسب نیست. یک پوشه روی درایو ' + WrapPath('NTFS') + ' انتخاب کنید (مثل درایو ' + WrapPath('C:') + ').';
    FailInstallDir(FsMsg, 'non-NTFS drive ' + Copy(Drive, 1, 2));
    Exit;
  end;
  if PathHasNonAscii(Dir) then
  begin
    FailInstallDir('مسیر نصب فقط می‌تواند حرف انگلیسی، رقم و نویسه‌های ساده مثل ' + WrapPath('-') + ' و ' + WrapPath('_') + ' داشته باشد. مسیری مثل ' + WrapPath('D:\Checkpoint') + ' انتخاب کنید.', 'non-ascii');
    Exit;
  end;
  if Length(Dir) > CHECKPOINT_MAX_ROOT_LEN then
  begin
    FailInstallDir('مسیر نصب خیلی طولانی است. مسیری کوتاه‌تر از ' + WrapPath(ToPersianDigits('120')) + ' نویسه انتخاب کنید.', 'path too long');
    Exit;
  end;
  if IsReparsePath(Dir) then
  begin
    FailInstallDir('این مسیر به‌جای پوشهٔ واقعی، به پوشهٔ دیگری وصل شده است و برای نصب پذیرفته نمی‌شود. یک پوشهٔ معمولی روی دیسک همین رایانه انتخاب کنید، مثل ' + WrapPath('D:\Checkpoint') + '.', 'reparse point rejected');
    Exit;
  end;
  if not CanWriteProbe(Dir) then
  begin
    FailInstallDir('نصاب نمی‌تواند در این پوشه بنویسد. پوشهٔ دیگری انتخاب کنید یا نصاب را با دسترسی مدیر اجرا کنید.', 'not writable');
    Exit;
  end;
  NeedMb := CHECKPOINT_REQUIRED_FREE_MB;
  FreeMb := FreeMegabytes(Drive);
  if FreeMb < NeedMb then
  begin
    FailInstallDir('فضای دیسک ' + WrapPath(Copy(Drive, 1, 2)) + ' کافی نیست. برای نصب ' + WrapPath(ToPersianDigits(IntToStr(NeedMb))) + ' مگابایت لازم است، ولی فقط ' + WrapPath(ToPersianDigits(IntToStr(FreeMb))) + ' مگابایت خالی است. پوشه‌ای روی دیسک دیگر انتخاب کنید.', 'low disk');
    Exit;
  end;
  if DirExists(Dir) and FolderIsNonEmpty(Dir) and (not FolderHasCheckpointData(Dir)) then
  begin
    FailInstallDir('این پوشه از قبل وجود دارد و خالی نیست: ' + WrapPath(Dir) + ' برای اینکه فایل‌های آن با فایل‌های چک‌پوینت قاطی نشوند، یک پوشهٔ خالی یا تازه انتخاب کنید، مثل ' + WrapPath('D:\Checkpoint') + '.', 'non-empty foreign folder');
    Exit;
  end;
  Result := True;
end;

procedure EnforceSilentInstallDir;
var Dir: String;
begin
  Dir := ResolveEarlyTargetDir;
  RememberChosenInstallRoot(Dir);
  if not ValidateInstallDirValue(Dir) then
    ExitProcess(CHECKPOINT_EXIT_INVALID_INSTALL_DIR);
end;

procedure EnforceUpgradeDirLock;
var Wanted, Installed: String;
begin
  if IsFirstInstall then Exit;
  Wanted := NormalizeInstallDir(ExpandConstant('{param:DIR|}'));
  if Wanted = '' then Exit;
  Installed := NormalizeInstallDir(GetPreviousInstallLocation);
  if Installed = '' then Installed := ResolveEarlyTargetDir;
  if CompareText(Wanted, Installed) <> 0 then
  begin
    Log('CHECKPOINT_UPGRADE_DIR_LOCKED installed=' + Installed + ' wanted=' + Wanted);
    if not WizardSilent then
      MsgBox('در ارتقا نمی‌توان محل نصب را عوض کرد. چک‌پوینت در ' + WrapPath(Installed) + ' نصب است.', mbError, MB_OK);
    ExitProcess(CHECKPOINT_EXIT_UPGRADE_DIR_LOCKED);
  end;
end;

function CmdLineHasSwitch(const Name: String): Boolean;
var I: Integer; P, Prefix: String;
begin
  Result := False;
  Prefix := '/' + Name;
  for I := 1 to ParamCount do
  begin
    P := ParamStr(I);
    if (CompareText(P, Prefix) = 0) or (CompareText(Copy(P, 1, Length(Prefix) + 1), Prefix + '=') = 0) then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function PurgeDataRequested: Boolean;
var V: String;
begin
  if not CmdLineHasSwitch('PURGEDATA') then
  begin
    Result := False;
    Exit;
  end;
  V := ExpandConstant('{param:PURGEDATA|}');
  if (CompareText(V, '0') = 0) or (CompareText(V, 'false') = 0) or (CompareText(V, 'no') = 0) then
  begin
    Result := False;
    Exit;
  end;
  Result := True;
end;

function DataFoldersExist(const Root: String): Boolean;
begin
  Result := DirExists(AddBackslash(Root) + 'pgdata')
    or DirExists(AddBackslash(Root) + 'config')
    or DirExists(AddBackslash(Root) + 'backups')
    or DirExists(AddBackslash(Root) + 'logs');
end;

function IsReparseDir(const Path: String): Boolean;
var Attr: DWORD;
begin
  Result := False;
  Attr := GetFileAttributes(Path);
  Result := (Attr <> $FFFFFFFF) and ((Attr and $400) <> 0);
end;

function DeleteTreeNoFollow(const Path: String): Boolean;
var
  F: TFindRec;
  Child: String;
begin
  Result := True;
  if IsReparseDir(Path) then
  begin
    if DirExists(Path) then
      Result := RemoveDir(Path)
    else
      Result := DeleteFile(Path);
    Exit;
  end;
  if DirExists(Path) then
  begin
    if FindFirst(AddBackslash(Path) + '*', F) then
    try
      repeat
        if (F.Name <> '.') and (F.Name <> '..') then
        begin
          Child := AddBackslash(Path) + F.Name;
          if not DeleteTreeNoFollow(Child) then
            Result := False;
        end;
      until not FindNext(F);
    finally
      FindClose(F);
    end;
    if Result and (not RemoveDir(Path)) then
      Result := False;
  end
  else if FileExists(Path) then
  begin
    if not DeleteFile(Path) then
      Result := False;
  end;
end;

procedure DeleteDataFolderSafe(const Path: String; var Failed: Boolean);
begin
  if (not DirExists(Path)) and (not FileExists(Path)) then Exit;
  if not DeleteTreeNoFollow(Path) then
    Failed := True;
end;

var
  GUninstallLayoutCaptured: Boolean;
  GUninstallUnified: Boolean;

function InitializeUninstall: Boolean;
begin
  GUninstallUnified := not IsLegacyInstallLayout;
  GUninstallLayoutCaptured := True;
  Log('CHECKPOINT_UNINSTALL_LAYOUT unified=' + IntToStr(Ord(GUninstallUnified)));
  Result := True;
end;

function UninstallUsesUnifiedLayout: Boolean;
begin
  if GUninstallLayoutCaptured then
    Result := GUninstallUnified
  else
    Result := not IsLegacyInstallLayout;
end;

function WaitForCheckpointServicesGone: Boolean;
var I: Integer;
begin
  for I := 1 to 40 do
  begin
    if (not WindowsServiceExists('CheckpointServer')) and (not WindowsServiceExists('CheckpointPostgres')) then
    begin
      Result := True;
      Exit;
    end;
    Sleep(500);
  end;
  Result := (not WindowsServiceExists('CheckpointServer')) and (not WindowsServiceExists('CheckpointPostgres'));
end;

procedure DeleteDataFolderWithRetry(const Path: String; var Failed: Boolean);
var Attempt: Integer; ThisFailed: Boolean;
begin
  for Attempt := 1 to 8 do
  begin
    ThisFailed := False;
    DeleteDataFolderSafe(Path, ThisFailed);
    if not ThisFailed then
    begin
      Log('CHECKPOINT_UNINSTALL_PURGE deleted=' + Path);
      Exit;
    end;
    Log('CHECKPOINT_UNINSTALL_PURGE retry=' + IntToStr(Attempt) + ' path=' + Path);
    Sleep(500);
  end;
  Failed := True;
  Log('CHECKPOINT_UNINSTALL_PURGE failed=' + Path);
end;

procedure MaybePurgeUninstallData;
var
  Root, Secondary: String;
  Step1, Step2: Integer;
  Failed: Boolean;
  Lines: TArrayOfString;
begin
  Root := ExpandConstant('{app}');
  if not UninstallUsesUnifiedLayout then
  begin
    Log('CHECKPOINT_UNINSTALL_PURGE skip=legacy');
    Exit;
  end;
  if not DataFoldersExist(Root) then
  begin
    Log('CHECKPOINT_UNINSTALL_PURGE skip=no_data_folders');
    Exit;
  end;
  if not WaitForCheckpointServicesGone then
  begin
    Log('CHECKPOINT_UNINSTALL_PURGE skip=services_still_present');
    Exit;
  end;

  if UninstallSilent then
  begin
    if not PurgeDataRequested then
    begin
      Log('CHECKPOINT_UNINSTALL_KEEP_DATA');
      Exit;
    end;
    Log('CHECKPOINT_UNINSTALL_PURGEDATA');
  end
  else
  begin
    Step1 := SuppressibleMsgBox(
      'برنامهٔ چک‌پوینت حذف شد، اما داده‌ها (پایگاه داده، حساب مشتریان، پشتیبان‌ها و گزارش‌ها) در ' + WrapPath(Root) + ' نگه داشته شدند.' + #13#10 + #13#10 +
      'آیا می‌خواهید همهٔ این داده‌ها را هم برای همیشه پاک کنید؟',
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO);
    if Step1 <> IDYES then Exit;
    Step2 := SuppressibleMsgBox(
      'هشدار: این کار برگشت‌پذیر نیست.' + #13#10 + #13#10 +
      'با زدن «بله»، پایگاه داده، حساب‌ها و موجودی مشتریان، تاریخچهٔ نشست‌ها، تنظیمات و تمام پشتیبان‌های داخل ' + WrapPath(Root) + ' برای همیشه پاک می‌شوند. پشتیبان‌های ذخیره‌شده روی دیسک یا فلش دیگر دست‌نخورده می‌مانند.' + #13#10 + #13#10 +
      'مطمئن هستید که می‌خواهید همهٔ داده‌ها پاک شوند؟',
      mbCriticalError, MB_YESNO or MB_DEFBUTTON2, IDNO);
    if Step2 <> IDYES then Exit;
  end;

  Secondary := '';
  if FileExists(AddBackslash(Root) + 'config\backup-settings.json') then
  begin
    if LoadStringsFromFile(AddBackslash(Root) + 'config\backup-settings.json', Lines) then
      Secondary := '';
  end;

  Failed := False;
  DeleteDataFolderWithRetry(AddBackslash(Root) + 'pgdata', Failed);
  DeleteDataFolderWithRetry(AddBackslash(Root) + 'config', Failed);
  DeleteDataFolderWithRetry(AddBackslash(Root) + 'backups', Failed);
  DeleteDataFolderWithRetry(AddBackslash(Root) + 'logs', Failed);
  if (not Failed) and DirExists(Root) and (not FolderIsNonEmpty(Root)) then
  begin
    if not RemoveDir(Root) then
      Log('CHECKPOINT_UNINSTALL_PURGE root_remove_failed=' + Root)
    else
      Log('CHECKPOINT_UNINSTALL_PURGE root_removed=' + Root);
  end;
  if not Failed then
    Log('CHECKPOINT_UNINSTALL_PURGE done');
  if Failed and (not UninstallSilent) then
    MsgBox('برخی فایل‌های پوشهٔ ' + WrapPath(Root) + ' در حال استفاده بودند و پاک نشدند. پس از بستن برنامه‌های باز، می‌توانید این پوشه را دستی پاک کنید.', mbInformation, MB_OK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    MaybePurgeUninstallData;
end;
