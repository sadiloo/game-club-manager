param([string] $ServerSetup, [string] $LogsDir)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Ensure-AcceptanceCiLogDir | Out-Null
function Invoke-Reject([string] $Dir, [string] $Label) {
    $log = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-reject-$Label.log"
    $r = Start-CheckpointServerSetup -LegLabel "sp-reject-$Label" -Exe $ServerSetup -ArgumentList @(
        "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/DIR=`"$Dir`"", "/LOG=`"$log`""
    ) -LogPath $log -ExpectExitCode 145
    if ($r.ExitCode -ne 145) { throw "SP-RejectInvalidDir: $Label exit $($r.ExitCode)" }
    if (Get-Service CheckpointServer -ErrorAction SilentlyContinue) { throw "SP-RejectInvalidDir: $Label installed service" }
}
Invoke-Reject "\\server\share\Checkpoint" "unc"
Invoke-Reject "C:\" "root"
Invoke-Reject "Checkpoint" "relative"
Invoke-Reject "C:\چک‌پوینت" "nonascii"
$foreign = "C:\CheckpointForeignNonEmpty"
New-Item -ItemType Directory -Force -Path $foreign | Out-Null
Set-Content -LiteralPath (Join-Path $foreign "readme.txt") -Value "foreign"
Invoke-Reject $foreign "row12"
Remove-Item -LiteralPath $foreign -Recurse -Force
$junction = "C:\CheckpointJunction"
$target = "C:\CheckpointJunctionTarget"
New-Item -ItemType Directory -Force -Path $target | Out-Null
if (Test-Path -LiteralPath $junction) { cmd.exe /c "rmdir `"$junction`"" | Out-Null }
cmd.exe /c "mklink /J `"$junction`" `"$target`"" | Out-Null
Invoke-Reject $junction "junction"
cmd.exe /c "rmdir `"$junction`"" | Out-Null
Remove-Item -LiteralPath $target -Recurse -Force
Write-Host "SP-RejectInvalidDir: ok"
