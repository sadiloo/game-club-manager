param([string] $ServerSetup, [string] $LogsDir)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$custom = "C:\Checkpoint Custom Path & Test (x86)"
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
    $pending = New-Object System.Collections.Generic.Queue[int]
    $pending.Enqueue([int]$proc.Id)
    while ($pending.Count -gt 0) {
        $parent = $pending.Dequeue()
        foreach ($child in @(Get-CimInstance Win32_Process -Filter "ParentProcessId=$parent" -ErrorAction SilentlyContinue)) {
            $cid = [int]$child.ProcessId
            if (-not $ids.Contains($cid)) {
                $ids.Add($cid)
                $pending.Enqueue($cid)
            }
        }
    }
    return $ids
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
    throw "SP-InteractiveDirPage: setup window not found within ${TimeoutSec}s"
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

function Wait-WindowText([string] $Needle, [int] $TimeoutSec) {
    $deadline = [datetime]::UtcNow.AddSeconds($TimeoutSec)
    while ([datetime]::UtcNow -lt $deadline) {
        $win = Get-SetupWindow 5
        if ((Get-WindowText $win).Contains($Needle)) { return $win }
        Start-Sleep -Milliseconds 250
    }
    throw "SP-InteractiveDirPage: text not visible within ${TimeoutSec}s: $Needle"
}

function Click-NamedButton($win, [string] $Name, [int] $TimeoutSec) {
    $deadline = [datetime]::UtcNow.AddSeconds($TimeoutSec)
    while ([datetime]::UtcNow -lt $deadline) {
        $all = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
        foreach ($el in $all) {
            $n = [string]$el.Current.Name
            if ($n -and $n.Contains($Name) -and $el.Current.ControlType.ProgrammaticName -eq "ControlType.Button") {
                $inv = $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
                $inv.Invoke()
                return
            }
        }
        Start-Sleep -Milliseconds 250
        $win = Get-SetupWindow 5
    }
    throw "SP-InteractiveDirPage: button '$Name' not found within ${TimeoutSec}s"
}

function Set-DirEditValue($win, [string] $Value) {
    $all = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($el in $all) {
        if ($el.Current.ControlType.ProgrammaticName -ne "ControlType.Edit") { continue }
        $pattern = $null
        if ($el.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$pattern)) {
            $pattern.SetValue($Value)
            return
        }
    }
    throw "SP-InteractiveDirPage: directory edit not found"
}

function Assert-NoBidiIsolatesInText([string] $Text) {
    for ($cp = 0x2066; $cp -le 0x2069; $cp++) {
        if ($Text.Contains([string][char]$cp)) {
            throw "SP-InteractiveDirPage: bidi isolate U+$('{0:X4}' -f $cp) in UI text"
        }
    }
    for ($cp = 0x202A; $cp -le 0x202E; $cp++) {
        if ($Text.Contains([string][char]$cp)) {
            throw "SP-InteractiveDirPage: bidi embedding U+$('{0:X4}' -f $cp) in UI text"
        }
    }
}

function Assert-SelectDirDiskSpaceLabel($win) {
    $raw = Get-WindowText $win
    Assert-NoBidiIsolatesInText $raw
    $text = ($raw -replace "\r\n?", "`n") -replace [string][char]0x200E, ""
    $diskMatch = [regex]::Match($text, '(?m)^[^\n]*فضای خالی لازم:[^\n]*')
    if (-not $diskMatch.Success) {
        throw "SP-InteractiveDirPage: disk-space line missing; full:`n$text"
    }
    $diskLine = $diskMatch.Value
    if ($diskLine -match 'مگابایت') {
        throw "SP-InteractiveDirPage: disk line must not use megabytes; disk=[$diskLine] full:`n$text"
    }
    if ($diskLine -match '(4\.4|2\.01)') {
        throw "SP-InteractiveDirPage: unexpected disk amount on disk-space line; disk=[$diskLine] full:`n$text"
    }
    if ($diskLine -notmatch 'فضای خالی لازم:\s*2\.00\s*گیگابایت') {
        throw "SP-InteractiveDirPage: expected 2.00 GB disk label; disk=[$diskLine] full:`n$text"
    }
    Write-Host "SP-InteractiveDirPage: disk-space line ok: [$diskLine]"
}

function Test-SetupStillRunning {
    if ($proc -and -not $proc.HasExited) { return $true }
    foreach ($id in @(Get-SetupProcessIds)) {
        if ($proc -and $id -eq $proc.Id) { continue }
        if (Get-Process -Id $id -ErrorAction SilentlyContinue) { return $true }
    }
    return $false
}

try {
    if ([string]::IsNullOrWhiteSpace($LogsDir)) { $LogsDir = Ensure-AcceptanceCiLogDir }
    New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
    $legLog = Join-Path $LogsDir "acceptance-setup-sp-interactive-dir.log"
    $proc = Start-Process -FilePath $ServerSetup -ArgumentList @("/LOG=`"$legLog`"") -PassThru -WorkingDirectory (Get-CheckpointSetupWorkingDirectory)
    $win = Get-SetupWindow $stepTimeoutSec
    Click-NamedButton $win "بعدی" $stepTimeoutSec
    $win = Wait-WindowText $dirCaption $stepTimeoutSec
    Assert-SelectDirDiskSpaceLabel $win
    Set-DirEditValue $win $custom
    Click-NamedButton $win "بعدی" $stepTimeoutSec
    try {
        $win = Wait-WindowText $tasksCaption 8
        Click-NamedButton $win "بعدی" $stepTimeoutSec
    } catch {
        $win = Get-SetupWindow $stepTimeoutSec
    }
    $win = Wait-WindowText $readyCaption $stepTimeoutSec
    $readyText = Get-WindowText $win
    if ($readyText -notmatch [regex]::Escape($custom)) { throw "SP-InteractiveDirPage: Ready page missing chosen root" }
    Click-NamedButton $win "نصب" $stepTimeoutSec
    $deadline = [datetime]::UtcNow.AddSeconds($installTimeoutSec)
    while ((Test-SetupStillRunning) -and [datetime]::UtcNow -lt $deadline) {
        try {
            $win = Get-SetupWindow 5
            $text = Get-WindowText $win
            if ($text.Contains("پایان") -or $text.Contains("Finish")) {
                Click-NamedButton $win "پایان" 10
            }
        } catch {
            if (-not (Test-SetupStillRunning)) { break }
        }
        Start-Sleep -Milliseconds 500
    }
    if (Test-SetupStillRunning) { throw "SP-InteractiveDirPage: setup did not exit within ${installTimeoutSec}s" }
    if ($proc -and -not $proc.HasExited) { $proc.WaitForExit(15000) | Out-Null }
    if ($proc -and $proc.HasExited -and $proc.ExitCode -ne 0) { throw "SP-InteractiveDirPage: setup exit $($proc.ExitCode)" }
    if (-not (Test-Path -LiteralPath (Join-Path $custom "Server\GameClub.Server.exe"))) { throw "SP-InteractiveDirPage: custom root missing" }
    Write-Host "SP-InteractiveDirPage: ok"
}
finally {
    foreach ($id in @(Get-SetupProcessIds)) {
        Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
    }
}
