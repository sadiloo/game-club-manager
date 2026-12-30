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
$dirCaption = "محل نصب"
$tasksCaption = "انتخاب کار"
$readyCaption = "آماده برای نصب"
$stepTimeoutSec = 90
$installTimeoutSec = 1200
$proc = $null

function Get-SetupProcessIds {
    $ids = New-Object System.Collections.Generic.List[int]
    if (-not $proc) { return $ids }
    $ids.Add([int]$proc.Id)
    $children = @(Get-CimInstance Win32_Process -Filter "ParentProcessId=$($proc.Id)" -ErrorAction SilentlyContinue)
    foreach ($child in $children) {
        $ids.Add([int]$child.ProcessId)
    }
    return $ids
}

function Test-SetupStillRunning {
    if ($proc -and -not $proc.HasExited) { return $true }
    foreach ($id in @(Get-SetupProcessIds)) {
        if ($proc -and $id -eq $proc.Id) { continue }
        if (Get-Process -Id $id -ErrorAction SilentlyContinue) { return $true }
    }
    return $false
}

function Stop-SetupProcesses {
    foreach ($id in @(Get-SetupProcessIds)) {
        Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
    }
}

function Get-SetupWindow([int] $TimeoutSec) {
    $deadline = [datetime]::UtcNow.AddSeconds($TimeoutSec)
    while ([datetime]::UtcNow -lt $deadline) {
        $root = [System.Windows.Automation.AutomationElement]::RootElement
        foreach ($id in @(Get-SetupProcessIds)) {
            $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $id)
            $wins = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
            foreach ($win in $wins) {
                if (-not $win) { continue }
                $className = [string]$win.Current.ClassName
                $name = [string]$win.Current.Name
                if ($className -eq "TWizardForm" -or $name) { return $win }
            }
        }
        Start-Sleep -Milliseconds 250
    }
    throw "B057-interactive: setup window not found within ${TimeoutSec}s"
}

function Get-WindowText($win) {
    $texts = New-Object System.Collections.Generic.List[string]
    $all = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($el in $all) {
        try {
            $name = [string]$el.Current.Name
            if ($name) { $texts.Add($name) }
        } catch { }
        try {
            $tp = $null
            if ($el.TryGetCurrentPattern([System.Windows.Automation.TextPattern]::Pattern, [ref]$tp) -and $tp) {
                $doc = [string]$tp.DocumentRange.GetText(-1)
                if ($doc) { $texts.Add($doc) }
            }
        } catch { }
        try {
            $vp = $null
            if ($el.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$vp) -and $vp) {
                $val = [string]$vp.Current.Value
                if ($val) { $texts.Add($val) }
            }
        } catch { }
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

function Wait-WindowText([string] $Needle, [int] $TimeoutSec) {
    $deadline = [datetime]::UtcNow.AddSeconds($TimeoutSec)
    while ([datetime]::UtcNow -lt $deadline) {
        $win = Get-SetupWindow 5
        Assert-NoForbidden $win
        $text = Get-WindowText $win
        if ($text.Contains($Needle)) { return $win }
        Start-Sleep -Milliseconds 250
    }
    throw "B057-interactive: text not visible within ${TimeoutSec}s: $Needle"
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
    $proc = Start-Process -FilePath $ServerSetup -ArgumentList @("/LOG=`"$legLog`"") -PassThru -WorkingDirectory (Get-CheckpointSetupWorkingDirectory)
    $win = Get-SetupWindow $stepTimeoutSec
    $welcome = Get-WindowText $win
    if (-not $welcome.Contains($q1)) { throw "B057-interactive: Q1 welcome text missing" }
    Assert-NoForbidden $win
    Click-NamedButton $win "بعدی" $stepTimeoutSec
    $win = Wait-WindowText $dirCaption $stepTimeoutSec
    Click-NamedButton $win "بعدی" $stepTimeoutSec
    try {
        $win = Wait-WindowText $tasksCaption 8
        Click-NamedButton $win "بعدی" $stepTimeoutSec
    } catch {
        $win = Get-SetupWindow $stepTimeoutSec
    }
    $win = Wait-WindowText $readyCaption $stepTimeoutSec
    $readyText = Get-WindowText $win
    if ($readyText -notmatch [regex]::Escape("C:\Checkpoint")) { throw "B057-interactive: Ready page missing chosen root" }
    if ($readyText -match "C:\\Program Files\\Checkpoint") { throw "B057-interactive: Ready page still shows Program Files" }
    Click-NamedButton $win "نصب" $stepTimeoutSec
    $deadline = [datetime]::UtcNow.AddSeconds($installTimeoutSec)
    while ((Test-SetupStillRunning) -and [datetime]::UtcNow -lt $deadline) {
        $win = $null
        try {
            $win = Get-SetupWindow 5
        } catch {
            if (-not (Test-SetupStillRunning)) { break }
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
    if (Test-SetupStillRunning) { throw "B057-interactive: setup did not exit within ${installTimeoutSec}s" }
    if ($proc -and -not $proc.HasExited) { $proc.WaitForExit(15000) | Out-Null }
    if ($proc -and $proc.HasExited -and $proc.ExitCode -ne 0) { throw "B057-interactive: setup exit $($proc.ExitCode)" }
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
    Stop-SetupProcesses
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}
