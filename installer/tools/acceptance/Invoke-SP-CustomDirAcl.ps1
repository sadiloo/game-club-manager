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
    foreach ($rel in @("", "Server", "PostgreSQL", "tools", "docs", "_thirdparty", "config", "pgdata", "backups", "logs")) {
        $path = if ($rel) { Join-Path $custom $rel } else { $custom }
        if (-not (Test-Path -LiteralPath $path)) { continue }
        $acl = Get-Acl -LiteralPath $path
        if ($acl.AreAccessRulesProtected -ne $true) { throw "SP-CustomDir-ACL: inheritance still enabled on $path" }
    }
    $secretsPath = Join-Path $custom "config\.install-secrets.json"
    $backupSettingsPath = Join-Path $custom "config\backup-settings.json"
    if (-not (Test-Path -LiteralPath $secretsPath)) {
        Set-Content -LiteralPath $secretsPath -Value "{}" -Encoding UTF8
        & icacls.exe "$secretsPath" /inheritance:r /grant:r "Administrators:(F)" "SYSTEM:(F)" | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "SP-CustomDir-ACL: secrets icacls failed" }
    }
    if (-not (Test-Path -LiteralPath $secretsPath)) { throw "SP-CustomDir-ACL: .install-secrets.json missing before probe" }
    if (-not (Test-Path -LiteralPath $backupSettingsPath)) { throw "SP-CustomDir-ACL: backup-settings.json missing before probe" }
    $secure = ConvertTo-SecureString $pass -AsPlainText -Force
    if (Get-LocalUser -Name $user -ErrorAction SilentlyContinue) { Remove-LocalUser -Name $user }
    New-LocalUser -Name $user -Password $secure -PasswordNeverExpires | Out-Null
    $cred = New-Object System.Management.Automation.PSCredential($user, $secure)
    $probe = @"
`$ErrorActionPreference = 'Stop'
`$fail = 0
function Deny-Write([string] `$Path) {
    try { Set-Content -LiteralPath `$Path -Value 'x' -ErrorAction Stop; `$script:fail++ } catch {}
}
function Deny-Read([string] `$Path) {
    try { Get-Content -LiteralPath `$Path -ErrorAction Stop | Out-Null; `$script:fail++ } catch {}
}
function Deny-List([string] `$Path) {
    try { Get-ChildItem -LiteralPath `$Path -ErrorAction Stop | Out-Null; `$script:fail++ } catch {}
}
Deny-Write '$custom\Server\GameClub.Server.exe'
Deny-Write '$custom\tools\backup-daily.ps1'
Deny-Write '$custom\PostgreSQL\bin\postgres.exe'
Deny-Read '$custom\config\server.json'
Deny-Read '$custom\config\backup-settings.json'
Deny-Read '$custom\config\.install-secrets.json'
Deny-List '$custom\pgdata'
Deny-List '$custom\backups'
try { New-Item -ItemType File -Path '$custom\tools\probe-create.txt' -ErrorAction Stop | Out-Null; `$fail++ } catch {}
try { Remove-Item -LiteralPath '$custom\Server\GameClub.Server.exe' -Force -ErrorAction Stop; `$fail++ } catch {}
if (`$fail -ne 0) { exit 2 }
exit 0
"@
    $probePath = Join-Path $parent "ckpt-acl-probe.ps1"
    Set-Content -LiteralPath $probePath -Value $probe -Encoding UTF8
    & icacls.exe "$probePath" /grant "Users:(R)" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "SP-CustomDir-ACL: probe icacls failed" }
    $p = Start-Process -FilePath "powershell.exe" -Credential $cred -ArgumentList @("-NoProfile", "-File", "`"$probePath`"") -Wait -PassThru -WorkingDirectory $parent
    if ($p.ExitCode -ne 0) { throw "SP-CustomDir-ACL: non-admin probe exit $($p.ExitCode)" }
    Assert-InstallerServerServicesRunning
    Write-Host "SP-CustomDir-ACL: ok"
} finally {
    if (Get-LocalUser -Name $user -ErrorAction SilentlyContinue) { Remove-LocalUser -Name $user }
}
