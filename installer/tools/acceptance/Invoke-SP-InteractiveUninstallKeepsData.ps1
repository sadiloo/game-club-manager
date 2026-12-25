param([string] $ServerSetup, [string] $AccountsFile)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Ensure-AcceptanceCiLogDir | Out-Null

$root = "C:\Checkpoint"
$step1Needle = "آیا می‌خواهید همهٔ این داده‌ها را هم برای همیشه پاک کنید؟"
$step2Needle = "هشدار: این کار برگشت‌پذیر نیست."

function Get-UninstallProcessIds([int] $RootPid) {
    $ids = New-Object System.Collections.Generic.List[int]
    $ids.Add($RootPid)
    $pending = New-Object System.Collections.Generic.Queue[int]
    $pending.Enqueue($RootPid)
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
    foreach ($p in @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like "_iu*" -or $_.ProcessName -like "*unins*" })) {
        if (-not $ids.Contains([int]$p.Id)) { $ids.Add([int]$p.Id) }
    }
    return $ids
}

function Get-RunningUninstallerProcesses {
    return @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like "_iu*" -or $_.ProcessName -like "*unins*" })
}

function Get-UninstallWindow([int] $RootPid, [int] $TimeoutSec) {
    $deadline = [datetime]::UtcNow.AddSeconds($TimeoutSec)
    while ([datetime]::UtcNow -lt $deadline) {
        $desk = [System.Windows.Automation.AutomationElement]::RootElement
        foreach ($id in @(Get-UninstallProcessIds $RootPid)) {
            $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $id)
            $wins = $desk.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
            foreach ($win in $wins) {
                if ($win) { return $win }
            }
        }
        Start-Sleep -Milliseconds 250
    }
    throw "SP-InteractiveUninstallKeepsData: uninstall window not found"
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

function Test-DialogButtonMatch($el, [string] $Name) {
    if ($el.Current.ControlType.ProgrammaticName -ne "ControlType.Button") { return $false }
    $n = [string]$el.Current.Name
    $id = [string]$el.Current.AutomationId
    $aliases = @($Name)
    $autoId = ""
    switch ($Name) {
        "بله" { $aliases += "Yes"; $autoId = "6" }
        "خیر" { $aliases += "No"; $autoId = "7" }
        "تأیید" { $aliases += "OK"; $autoId = "1" }
        "OK" { $aliases += @("تأیید", "OK"); $autoId = "1" }
        "پایان" { $aliases += "Finish" }
        "Finish" { $aliases += "پایان" }
    }
    if ($autoId -and $id -eq $autoId) { return $true }
    foreach ($alias in $aliases) {
        if ($n -and $alias -and $n.Contains($alias)) { return $true }
    }
    return $false
}

function Get-NamedButton($win, [string] $Name) {
    $all = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($el in $all) {
        if (Test-DialogButtonMatch $el $Name) { return $el }
    }
    return $null
}

function Assert-DefaultNoAndPressEnter($win, [int] $RootPid) {
    $deadline = [datetime]::UtcNow.AddSeconds(20)
    while ([datetime]::UtcNow -lt $deadline) {
        $btn = Get-NamedButton $win "خیر"
        if ($btn) {
            if (-not $btn.Current.HasKeyboardFocus) {
                throw "SP-InteractiveUninstallKeepsData: default button is not خیر (MB_DEFBUTTON2 missing)"
            }
            $win.SetFocus()
            Add-Type -AssemblyName System.Windows.Forms
            [System.Windows.Forms.SendKeys]::SendWait("{ENTER}")
            return
        }
        Start-Sleep -Milliseconds 250
        try { $win = Get-UninstallWindow $RootPid 5 } catch { }
    }
    throw "SP-InteractiveUninstallKeepsData: default خیر button not found"
}

function Click-NamedButton($win, [string] $Name, [int] $TimeoutSec, [int] $RootPid) {
    $deadline = [datetime]::UtcNow.AddSeconds($TimeoutSec)
    while ([datetime]::UtcNow -lt $deadline) {
        $btn = Get-NamedButton $win $Name
        if ($btn) {
            $inv = $btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
            $inv.Invoke()
            return
        }
        Start-Sleep -Milliseconds 250
        try { $win = Get-UninstallWindow $RootPid 5 } catch { }
    }
    throw "SP-InteractiveUninstallKeepsData: button '$Name' not found"
}

function Wait-WindowText([int] $RootPid, [string] $Needle, [int] $TimeoutSec) {
    $deadline = [datetime]::UtcNow.AddSeconds($TimeoutSec)
    while ([datetime]::UtcNow -lt $deadline) {
        try {
            $win = Get-UninstallWindow $RootPid 5
            if ((Get-WindowText $win).Contains($Needle)) { return $win }
        } catch { }
        Start-Sleep -Milliseconds 250
    }
    throw "SP-InteractiveUninstallKeepsData: text not visible: $Needle"
}

function Install-Default {
    $log = Join-Path (Ensure-AcceptanceCiLogDir) ("acceptance-setup-sp-un-ui-" + [guid]::NewGuid().ToString("N").Substring(0, 8) + ".log")
    $r = Start-CheckpointServerSetup -LegLabel "sp-un-ui" -Exe $ServerSetup -ArgumentList @(
        "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/ACCOUNTS=$AccountsFile", "/LOG=`"$log`""
    ) -LogPath $log
    if ($r.ExitCode -ne 0) { throw "SP-InteractiveUninstallKeepsData: install exit $($r.ExitCode)" }
}

function Invoke-InteractiveUninstall([string] $Step1, [string] $Step2) {
    $unins = Get-ChildItem (Join-Path $root "unins*.exe") | Select-Object -First 1
    if (-not $unins) { throw "SP-InteractiveUninstallKeepsData: uninstaller missing" }
    $proc = Start-Process -FilePath $unins.FullName -PassThru
    $win = Get-UninstallWindow $proc.Id 60
    $confirm = Wait-WindowText $proc.Id "آیا مطمئنید که می‌خواهید" 60
    Click-NamedButton $confirm "بله" 20 $proc.Id
    $win = Wait-WindowText $proc.Id $step1Needle 180
    if ($Step1 -eq "خیر") {
        Assert-DefaultNoAndPressEnter $win $proc.Id
    } else {
        Click-NamedButton $win $Step1 20 $proc.Id
    }
    if ($Step1 -eq "بله") {
        $win = Wait-WindowText $proc.Id $step2Needle 30
        if ($Step2 -eq "خیر") {
            Assert-DefaultNoAndPressEnter $win $proc.Id
        } else {
            Click-NamedButton $win $Step2 20 $proc.Id
        }
    }
    $deadline = [datetime]::UtcNow.AddSeconds(120)
    while ((@(Get-RunningUninstallerProcesses).Count -gt 0 -or -not $proc.HasExited) -and ([datetime]::UtcNow -lt $deadline)) {
        try {
            $win = Get-UninstallWindow $proc.Id 3
            $text = Get-WindowText $win
            if ($text.Contains("با موفقیت حذف شد") -or $text.Contains("پایان") -or $text.Contains("Finish") -or $text.Contains("تأیید") -or $text.Contains("OK")) {
                try { Click-NamedButton $win "تأیید" 3 $proc.Id } catch {
                    try { Click-NamedButton $win "OK" 3 $proc.Id } catch {
                        try { Click-NamedButton $win "پایان" 3 $proc.Id } catch { }
                    }
                }
            }
        } catch { }
        Start-Sleep -Milliseconds 400
    }
    if (@(Get-RunningUninstallerProcesses).Count -gt 0 -or -not $proc.HasExited) {
        throw "SP-InteractiveUninstallKeepsData: uninstaller still running"
    }
    if ($proc.ExitCode -ne 0) { throw "SP-InteractiveUninstallKeepsData: uninstall exit $($proc.ExitCode)" }
    if (Get-Service CheckpointServer -ErrorAction SilentlyContinue) { throw "SP-InteractiveUninstallKeepsData: CheckpointServer still registered" }
    if (Test-Path -LiteralPath (Join-Path $root "Server\GameClub.Server.exe")) { throw "SP-InteractiveUninstallKeepsData: binaries remain" }
}

function Assert-DataKept {
    foreach ($p in @("pgdata", "config", "backups", "logs")) {
        if (-not (Test-Path -LiteralPath (Join-Path $root $p))) { throw "SP-InteractiveUninstallKeepsData: $p removed" }
    }
}

function Assert-DataPurged {
    foreach ($p in @("pgdata", "config", "backups", "logs")) {
        if (Test-Path -LiteralPath (Join-Path $root $p)) { throw "SP-InteractiveUninstallKeepsData: $p remains after Yes+Yes" }
    }
}

# Path A: default No on step 1 keeps data.
Install-Default
Invoke-InteractiveUninstall -Step1 "خیر" -Step2 "خیر"
Assert-DataKept

# Path B: Yes then No keeps data.
Install-Default
Invoke-InteractiveUninstall -Step1 "بله" -Step2 "خیر"
Assert-DataKept

# Path C: Yes then Yes purges data.
Install-Default
Invoke-InteractiveUninstall -Step1 "بله" -Step2 "بله"
Assert-DataPurged

Write-Host "SP-InteractiveUninstallKeepsData: ok"
