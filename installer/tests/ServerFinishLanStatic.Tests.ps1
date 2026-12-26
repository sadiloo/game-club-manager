$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$iss = Get-Content -LiteralPath (Join-Path $root "installer/server/CheckpointServer.iss") -Raw
$finish = Get-Content -LiteralPath (Join-Path $root "installer/server/ServerFinish.inc.iss") -Raw
$wizard = Get-Content -LiteralPath (Join-Path $root "installer/server/ServerWizard.inc.iss") -Raw
$tools = Join-Path $root "installer/tools/Get-ServerLanIPv4Addresses.ps1"

if (-not (Test-Path -LiteralPath $tools)) {
    throw "Get-ServerLanIPv4Addresses.ps1 missing"
}
if ($iss -notmatch 'inst_server_finish_ipLabel') {
    throw "CheckpointServer.iss missing CustomMessage inst_server_finish_ipLabel"
}
if ($iss -notmatch 'inst_server_finish_dhcpNote') {
    throw "CheckpointServer.iss missing CustomMessage inst_server_finish_dhcpNote"
}
if ($iss -match 'TODO_UIUX') {
    throw "CheckpointServer.iss must not contain TODO_UIUX"
}
if ($iss -notmatch [regex]::Escape('persian.inst_server_finish_ipLabel=آدرس سرور در شبکهٔ محلی (برای ورود از کیوسک‌ها و گوشی):')) {
    throw "ipLabel CustomMessage must use the approved Persian copy"
}
if ($iss -notmatch [regex]::Escape('persian.inst_server_finish_dhcpNote=اگر آدرس IP این رایانه به‌صورت خودکار (DHCP) تغییر کند، اتصال کیوسک‌ها قطع می‌شود؛ بهتر است در تنظیمات شبکه یا مودم برای سرور IP ثابت تنظیم کنید.')) {
    throw "dhcpNote CustomMessage must use the approved Persian copy"
}
if ($iss -notmatch 'Check: ShellExeExists') {
    throw "CheckpointServer.iss must keep Check: ShellExeExists"
}
if ($iss -notmatch 'باز کردن چک‌پوینت') {
    throw "CheckpointServer.iss missing finish-page launch option"
}
if ($finish -notmatch 'Get-ServerLanIPv4Addresses\.ps1') {
    throw "ServerFinish.inc.iss must call Get-ServerLanIPv4Addresses.ps1"
}
if ($finish -notmatch 'UpdateServerFinishPage') {
    throw "ServerFinish.inc.iss missing UpdateServerFinishPage"
}
if ($wizard -notmatch 'wpFinished' -or $wizard -notmatch 'UpdateServerFinishPage') {
    throw "ServerWizard.inc.iss must call UpdateServerFinishPage on wpFinished"
}

Write-Host "ServerFinishLanStatic: ok"
