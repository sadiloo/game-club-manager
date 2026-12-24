param([string] $ServerSetup, [string] $AccountsFile)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Ensure-AcceptanceCiLogDir | Out-Null
$parent = "C:\CheckpointAclParent"
$custom = Join-Path $parent "Checkpoint"
$user = "ckptaclprobe"
$pass = "AclProbe-058!"
New-Item -ItemType Directory -Force -Path $parent | Out-Null
& icacls.exe "$parent" /grant "Authenticated Users:(OI)(CI)M" | Out-Null
if ($LASTEXITCODE -ne 0) { throw "SP-CustomDir-ACL: parent icacls failed" }
try {
    $log = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-acl.log"
    $r = Start-CheckpointServerSetup -LegLabel "sp-acl" -Exe $ServerSetup -ArgumentList @(
        "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/DIR=`"$custom`"", "/ACCOUNTS=$AccountsFile", "/LOG=`"$log`""
    ) -LogPath $log
    if ($r.ExitCode -ne 0) { throw "SP-CustomDir-ACL: install exit $($r.ExitCode)" }
    $acl = Get-Acl -LiteralPath (Join-Path $custom "Server")
    if ($acl.AreAccessRulesProtected -ne $true) { throw "SP-CustomDir-ACL: inheritance still enabled" }
    $secure = ConvertTo-SecureString $pass -AsPlainText -Force
    if (Get-LocalUser -Name $user -ErrorAction SilentlyContinue) { Remove-LocalUser -Name $user }
    New-LocalUser -Name $user -Password $secure -PasswordNeverExpires | Out-Null
    $cred = New-Object System.Management.Automation.PSCredential($user, $secure)
    $probe = @"
`$ErrorActionPreference = 'Stop'
`$fail = 0
try { Set-Content -LiteralPath '$custom\Server\GameClub.Server.exe' -Value 'x' -ErrorAction Stop; `$fail++ } catch {}
try { Get-Content -LiteralPath '$custom\config\server.json' -ErrorAction Stop | Out-Null; `$fail++ } catch {}
try { Get-ChildItem -LiteralPath '$custom\pgdata' -ErrorAction Stop | Out-Null; `$fail++ } catch {}
if (`$fail -ne 0) { exit 2 }
exit 0
"@
    $probePath = Join-Path $env:TEMP "ckpt-acl-probe.ps1"
    Set-Content -LiteralPath $probePath -Value $probe -Encoding UTF8
    $p = Start-Process -FilePath "powershell.exe" -Credential $cred -ArgumentList @("-NoProfile", "-File", $probePath) -Wait -PassThru -LoadUserProfile
    if ($p.ExitCode -ne 0) { throw "SP-CustomDir-ACL: non-admin probe exit $($p.ExitCode)" }
    Assert-InstallerServerServicesRunning
    Write-Host "SP-CustomDir-ACL: ok"
} finally {
    if (Get-LocalUser -Name $user -ErrorAction SilentlyContinue) { Remove-LocalUser -Name $user }
}
