param(
    [string] $ServerSetup,
    [string] $LogsDir
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$forbidden = @(
    "حساب مدیر اول",
    "حساب مدیر دوم",
    "حساب اپراتور",
    "پوشهٔ دوم پشتیبان"
)
$q1 = "این برنامه سرور چک‌پوینت، پایگاه داده و پنجرهٔ پیشخوان را روی این رایانه نصب می‌کند. پس از پایان نصب، در اولین اجرای پنل روی همین رایانه، حساب‌های مدیر و اپراتور را می‌سازید."
$stepTimeoutSec = 90
$installTimeoutSec = 1200
$proc = $null

function Get-SetupWindow([int] $TimeoutSec) {
    $deadline = [datetime]::UtcNow.AddSeconds($TimeoutSec)
    while ([datetime]::UtcNow -lt $deadline) {
        $root = [System.Windows.Automation.AutomationElement]::RootElement
        $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)
        $win = $root.FindFirst([System.Windows.Automation.TreeScope]::Children, $cond)
        if ($win) { return $win }
        Start-Sleep -Milliseconds 250
    }
    throw "B057-interactive: setup window not found within ${TimeoutSec}s"
}

function Get-WindowText($win) {
    $texts = New-Object System.Collections.Generic.List[string]
    $all = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($el in $all) {
        $name = [string]$el.Current.Name
        if ($name) { $texts.Add($name) }
    }
    return ($texts -join "`n")
}

function Assert-NoForbidden($win) {
    $text = Get-WindowText $win
    foreach ($cap in $forbidden) {
        if ($text.Contains($cap)) { throw "B057-interactive: forbidden caption visible: $cap" }
    }
    if ($text -match "Runtime error|Runtime Error") { throw "B057-interactive: runtime error dialog" }
}

function Click-NamedButton($win, [string] $Name, [int] $TimeoutSec) {
    $deadline = [datetime]::UtcNow.AddSeconds($TimeoutSec)
    while ([datetime]::UtcNow -lt $deadline) {
        Assert-NoForbidden $win
        $btn = $null
        $all = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
        foreach ($el in $all) {
            $n = [string]$el.Current.Name
            if ($n -and $n.Contains($Name) -and $el.Current.ControlType.ProgrammaticName -eq "ControlType.Button") { $btn = $el; break }
        }
        if ($btn) {
            $inv = $btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
            $inv.Invoke()
            return
        }
        Start-Sleep -Milliseconds 250
        $win = Get-SetupWindow 5
    }
    throw "B057-interactive: button '$Name' not found within ${TimeoutSec}s"
}

try {
    $legLog = Join-Path $LogsDir "acceptance-setup-b057-interactive.log"
    $proc = Start-Process -FilePath $ServerSetup -ArgumentList @("/LOG=`"$legLog`"") -PassThru
    $win = Get-SetupWindow $stepTimeoutSec
    $welcome = Get-WindowText $win
    if (-not $welcome.Contains($q1)) { throw "B057-interactive: Q1 welcome text missing" }
    Assert-NoForbidden $win
    Click-NamedButton $win "بعدی" $stepTimeoutSec
    Start-Sleep -Seconds 1
    $win = Get-SetupWindow $stepTimeoutSec
    Assert-NoForbidden $win
    Click-NamedButton $win "نصب" $stepTimeoutSec
    $deadline = [datetime]::UtcNow.AddSeconds($installTimeoutSec)
    while (-not $proc.HasExited -and [datetime]::UtcNow -lt $deadline) {
        $win = $null
        try {
            $win = Get-SetupWindow 5
        } catch {
            if ($proc.HasExited) { break }
            Start-Sleep -Milliseconds 500
            continue
        }
        Assert-NoForbidden $win
        $text = Get-WindowText $win
        if ($text.Contains("پایان") -or $text.Contains("Finish")) {
            Click-NamedButton $win "پایان" 10
        }
        Start-Sleep -Milliseconds 500
    }
    if (-not $proc.HasExited) { throw "B057-interactive: setup did not exit within ${installTimeoutSec}s" }
    if ($proc.ExitCode -ne 0) { throw "B057-interactive: setup exit $($proc.ExitCode)" }
    Assert-InstallerServerServicesRunning
    Wait-InstallerServerApiPort
    $psql = Get-InstallerPsqlExecutable
    $json = Get-InstallerServerJson
    $cs = [string]$json.ConnectionStrings.Default
    $m = [regex]::Match($cs, "Password=([^;]+)")
    $env:PGPASSWORD = $m.Groups[1].Value
    $count = & $psql -h 127.0.0.1 -p 5433 -U postgres -d checkpoint -tAc "SELECT count(*) FROM operator_users"
    if ($LASTEXITCODE -ne 0) { throw "B057-interactive: psql count failed" }
    if ([int]$count.Trim() -ne 0) { throw "B057-interactive: operator_users count $($count.Trim())" }
    Write-Host "B057-interactive: ok"
}
finally {
    if ($proc -and -not $proc.HasExited) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    }
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}
