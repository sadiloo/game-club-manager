param([string] $ServerSetup, [string] $LogsDir)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
# Reuse B057 walker pieces by invoking the same Next flow after typing a custom dir.
$custom = "C:\Checkpoint Custom Path & Test (x86)"
$legLog = Join-Path $LogsDir "acceptance-setup-sp-interactive-dir.log"
$proc = Start-Process -FilePath $ServerSetup -ArgumentList @("/LOG=`"$legLog`"") -PassThru
# Minimal wait loop: Welcome -> Dir -> type path -> Ready
Start-Sleep -Seconds 3
$wshell = New-Object -ComObject WScript.Shell
$wshell.AppActivate($proc.Id) | Out-Null
Start-Sleep -Milliseconds 500
$wshell.SendKeys("{ENTER}")
Start-Sleep -Seconds 1
$wshell.SendKeys("^a")
$wshell.SendKeys($custom)
Start-Sleep -Milliseconds 400
$wshell.SendKeys("{ENTER}")
Start-Sleep -Seconds 1
$wshell.SendKeys("{ENTER}")
$deadline = [datetime]::UtcNow.AddMinutes(20)
while ((-not $proc.HasExited) -and ([datetime]::UtcNow -lt $deadline)) { Start-Sleep -Seconds 2 }
if (-not $proc.HasExited) { throw "SP-InteractiveDirPage: setup still running" }
if ($proc.ExitCode -ne 0) { throw "SP-InteractiveDirPage: exit $($proc.ExitCode)" }
if (-not (Test-Path -LiteralPath (Join-Path $custom "Server\GameClub.Server.exe"))) { throw "SP-InteractiveDirPage: custom root missing" }
Write-Host "SP-InteractiveDirPage: ok"
