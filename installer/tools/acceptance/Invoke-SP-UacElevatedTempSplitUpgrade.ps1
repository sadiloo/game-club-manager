param([string] $LowSetup, [string] $HighSetup, [string] $AccountsFile, [string] $LogsDir)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Ensure-AcceptanceCiLogDir | Out-Null
$custom = "C:\CheckpointUacTempSplit"
$user = "ckpttmpprobe"
$pass = "TmpProbe-062!"
if ([string]::IsNullOrWhiteSpace($LogsDir)) { $LogsDir = Ensure-AcceptanceCiLogDir }
$logLow = Join-Path $LogsDir "acceptance-sp-uac-tmp-split-low.log"
$r1 = Start-CheckpointServerSetup -LegLabel "sp-uac-tmp-low" -Exe $LowSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/DIR=`"$custom`"", "/ACCOUNTS=$AccountsFile", "/LOG=`"$logLow`""
) -LogPath $logLow
if ($r1.ExitCode -ne 0) { throw "SP-UacElevatedTempSplitUpgrade: low exit $($r1.ExitCode)" }
$logHigh = Join-Path $LogsDir "acceptance-sp-uac-tmp-split-high.log"
$r2 = Start-CheckpointServerSetup -LegLabel "sp-uac-tmp-high" -Exe $HighSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/DIR=`"$custom\`"", "/ACCOUNTS=$AccountsFile", "/SKIPSESSIONCHECK=1", "/LOG=`"$logHigh`""
) -LogPath $logHigh
if ($r2.ExitCode -ne 0) { throw "SP-UacElevatedTempSplitUpgrade: high exit $($r2.ExitCode)" }
if (-not (Select-String -LiteralPath $logHigh -Pattern "CHECKPOINT_SCHTASKS op=Create")) {
    throw "SP-UacElevatedTempSplitUpgrade: high Setup log missing CHECKPOINT_SCHTASKS op=Create"
}
$tmpDir = Join-Path $custom "tools\tmp"
if (-not (Test-Path -LiteralPath $tmpDir)) { throw "SP-UacElevatedTempSplitUpgrade: tools\tmp missing after upgrade" }
$secure = ConvertTo-SecureString $pass -AsPlainText -Force
if (Get-LocalUser -Name $user -ErrorAction SilentlyContinue) { Remove-LocalUser -Name $user }
New-LocalUser -Name $user -Password $secure -PasswordNeverExpires | Out-Null
$cred = New-Object System.Management.Automation.PSCredential($user, $secure)
$probe = @"
`$ErrorActionPreference = 'Stop'
`$fail = 0
try { Set-Content -LiteralPath '$tmpDir\probe-std.txt' -Value 'x' -ErrorAction Stop; `$fail++ } catch {}
if (Test-Path -LiteralPath '$tmpDir\checkpoint-daily-backup-task.xml') {
  try { Set-Content -LiteralPath '$tmpDir\checkpoint-daily-backup-task.xml' -Value 'x' -ErrorAction Stop; `$fail++ } catch {}
}
if (`$fail -ne 0) { exit 2 }
exit 0
"@
$probePath = Join-Path $custom "ckpt-tmp-acl-probe.ps1"
Set-Content -LiteralPath $probePath -Value $probe -Encoding UTF8
& icacls.exe "$probePath" /grant "Users:(R)" | Out-Null
if ($LASTEXITCODE -ne 0) { throw "SP-UacElevatedTempSplitUpgrade: probe icacls failed" }
try {
    $p = Start-Process -FilePath "powershell.exe" -Credential $cred -ArgumentList @("-NoProfile", "-File", "`"$probePath`"") -Wait -PassThru -WorkingDirectory $custom
    if ($p.ExitCode -ne 0) { throw "SP-UacElevatedTempSplitUpgrade: standard-user tools\tmp probe exit $($p.ExitCode)" }
    Assert-InstallerServerServicesRunning
    Write-Host "SP-UacElevatedTempSplitUpgrade: ok"
} finally {
    if (Get-LocalUser -Name $user -ErrorAction SilentlyContinue) { Remove-LocalUser -Name $user }
}
