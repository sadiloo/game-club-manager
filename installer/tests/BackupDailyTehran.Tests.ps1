# B-3: 09:00 Asia/Tehran maps to explicit UTC StartBoundary; task XML uses StartWhenAvailable; TZ set after register.
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$tools = Join-Path $root "installer/tools"
Import-Module (Join-Path $tools "CheckpointInstall.Common.psm1") -Force

$utc = Get-CheckpointDailyBackupStartBoundaryUtc
$tehran = Get-CheckpointIranTimeZone
$localNine = [DateTime]::SpecifyKind([DateTime]::Today.AddHours(9), [DateTimeKind]::Unspecified)
$expect = [System.TimeZoneInfo]::ConvertTimeToUtc($localNine, $tehran).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")
if ($utc -ne $expect) {
    throw "BackupDailyTehran: Tehran 09:00 StartBoundary expected $expect got $utc"
}
$tzId = $tehran.Id
if ($tzId -ne "Iran Standard Time" -and $tzId -ne "Asia/Tehran") {
    throw "BackupDailyTehran: Get-CheckpointIranTimeZone must resolve Iran Standard Time or Asia/Tehran got $tzId"
}

function New-CheckpointDailyBackupTaskXmlForTest {
    param(
        [Parameter(Mandatory)][string] $StartBoundary,
        [string] $StartWhenAvailable = "true"
    )
    $argList = "-NoProfile -ExecutionPolicy Bypass -File `"C:\stub\backup-daily.ps1`""
    return @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.4" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo><URI>\CheckpointDailyBackup</URI></RegistrationInfo>
  <Triggers>
    <CalendarTrigger>
      <StartBoundary>$StartBoundary</StartBoundary>
      <ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay>
    </CalendarTrigger>
  </Triggers>
  <Principals><Principal id="Author"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <StartWhenAvailable>$StartWhenAvailable</StartWhenAvailable>
    <Enabled>true</Enabled>
  </Settings>
  <Actions>
    <Exec>
      <Command>powershell.exe</Command>
      <Arguments>$argList</Arguments>
    </Exec>
  </Actions>
</Task>
"@
}

function Assert-BackupDailyTehranTaskXml {
    param([Parameter(Mandatory)][string] $Xml)
    if ($Xml -notmatch '<StartWhenAvailable>true</StartWhenAvailable>') {
        throw "BackupDailyTehran: task XML must contain StartWhenAvailable true"
    }
    if ($Xml -notmatch [regex]::Escape("<StartBoundary>$utc</StartBoundary>")) {
        throw "BackupDailyTehran: task XML StartBoundary must match Get-CheckpointDailyBackupStartBoundaryUtc ($utc)"
    }
}

$sampleXml = New-CheckpointDailyBackupTaskXmlForTest -StartBoundary $utc
Assert-BackupDailyTehranTaskXml -Xml $sampleXml

try {
    Assert-BackupDailyTehranTaskXml -Xml (New-CheckpointDailyBackupTaskXmlForTest -StartBoundary $utc -StartWhenAvailable "false")
    throw "BackupDailyTehran: mutant check failed: StartWhenAvailable=false must be rejected"
} catch {
    if ($_.Exception.Message -ne "BackupDailyTehran: task XML must contain StartWhenAvailable true") { throw }
}

try {
    Assert-BackupDailyTehranTaskXml -Xml (New-CheckpointDailyBackupTaskXmlForTest -StartBoundary "1970-01-01T00:00:00Z")
    throw "BackupDailyTehran: mutant check failed: wrong StartBoundary must be rejected"
} catch {
    if ($_.Exception.Message -notlike "BackupDailyTehran: task XML StartBoundary must match Get-CheckpointDailyBackupStartBoundaryUtc*") { throw }
}

$moduleRaw = Get-Content (Join-Path $tools "CheckpointInstall.Common.psm1") -Raw
$regFnMatch = [regex]::Match($moduleRaw, '(?ms)function Invoke-CheckpointRegisterDailyBackup \{.*?(?=^function Get-CheckpointInstallLayout)')
if (-not $regFnMatch.Success) {
    throw "BackupDailyTehran: Invoke-CheckpointRegisterDailyBackup not found in CheckpointInstall.Common.psm1"
}
$regFnBody = $regFnMatch.Value
if ($regFnBody -notmatch '<StartWhenAvailable>true</StartWhenAvailable>') {
    throw "BackupDailyTehran: Invoke-CheckpointRegisterDailyBackup must write StartWhenAvailable true in staged task XML"
}
if ($regFnBody -notmatch 'Get-CheckpointDailyBackupStartBoundaryUtc') {
    throw "BackupDailyTehran: Invoke-CheckpointRegisterDailyBackup must call Get-CheckpointDailyBackupStartBoundaryUtc for StartBoundary"
}
if ($regFnBody -notmatch '/Change /TN \$taskName /TZ "Iran Standard Time"') {
    throw "BackupDailyTehran: Invoke-CheckpointRegisterDailyBackup must run schtasks /Change with Iran Standard Time after successful create"
}

$registerScript = Get-Content (Join-Path $tools "Register-CheckpointDailyBackup.ps1") -Raw
if ($registerScript -notmatch 'Invoke-CheckpointRegisterDailyBackup') {
    throw "BackupDailyTehran: Register-CheckpointDailyBackup.ps1 must delegate to Invoke-CheckpointRegisterDailyBackup"
}

$postinstall = Get-Content (Join-Path $tools "server-postinstall.ps1") -Raw
if ($postinstall -notmatch 'Register-CheckpointDailyBackup\.ps1') {
    throw "BackupDailyTehran: server-postinstall must invoke Register-CheckpointDailyBackup.ps1"
}
if ($postinstall -notmatch 'FailureMode\s*=\s*"WarnUpgrade"') {
    throw "BackupDailyTehran: upgrade-start path must call register with FailureMode WarnUpgrade"
}
if ($postinstall -notmatch 'Register-CheckpointDailyBackup\.ps1.*-FailureMode\s+Stop') {
    throw "BackupDailyTehran: backup phase must call register with FailureMode Stop"
}

Write-Host "BackupDailyTehran: ok boundary=$utc"
