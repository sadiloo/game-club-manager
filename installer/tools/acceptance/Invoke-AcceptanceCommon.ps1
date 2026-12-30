$ErrorActionPreference = "Stop"

. (Join-Path $PSScriptRoot "Get-CheckpointSetupUiText.ps1")
. (Join-Path $PSScriptRoot "..\..\ci\checkpoint-setup-exit-codes.ps1")

function Ensure-AcceptanceCiLogDir {
    $dir = Join-Path $env:TEMP "checkpoint-ci-logs"
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    return $dir
}

# Setup must not inherit the repo checkout as cwd. Install-time checks that
# resolve ..\..\artifacts\installer\stage-* relative to the working directory
# would otherwise pass on CI and skip the payload on a customer PC.
function Get-CheckpointSetupWorkingDirectory {
    $dir = Join-Path $env:TEMP "checkpoint-setup-cwd"
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    return $dir
}

function Get-AcceptanceInstallLayout {
    $loc = $null
    foreach ($keyPath in @(
            "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8E5E6B2E-6B6D-4F5B-9D9A-4F4E7F8F6B6D}_is1",
            "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{8E5E6B2E-6B6D-4F5B-9D9A-4F4E7F8F6B6D}_is1"
        )) {
        if (Test-Path -LiteralPath $keyPath) {
            $loc = [string](Get-ItemProperty -LiteralPath $keyPath -ErrorAction SilentlyContinue).InstallLocation
            if ($loc) { break }
        }
    }
    if ([string]::IsNullOrWhiteSpace($loc)) { $loc = "C:\Checkpoint" }
    $loc = $loc.TrimEnd('\')
    if (Test-Path -LiteralPath (Join-Path $loc "GameClub.Server.exe")) {
        $shellDir = Join-Path $loc "Shell"
        return [pscustomobject]@{
            Layout = "legacy"; InstallRoot = $loc; ServerDir = $loc
            ShellDir = $shellDir
            ShellExe = Join-Path $shellDir "GameClub.Shell.exe"
            PgRoot = "C:\Program Files\Checkpoint\PostgreSQL"
            DataRoot = "C:\ProgramData\Checkpoint"
            ToolsDir = Join-Path $loc "tools"
        }
    }
    $unifiedShellDir = Join-Path $loc "Shell"
    return [pscustomobject]@{
        Layout = "unified"; InstallRoot = $loc; ServerDir = Join-Path $loc "Server"
        ShellDir = $unifiedShellDir
        ShellExe = Join-Path $unifiedShellDir "GameClub.Shell.exe"
        PgRoot = Join-Path $loc "PostgreSQL"
        DataRoot = $loc
        ToolsDir = Join-Path $loc "tools"
    }
}

function Write-AcceptanceHarnessTrace {
    param(
        [string] $Label,
        [scriptblock] $Action
    )
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    Write-Host "acceptance-harness: $([DateTime]::UtcNow.ToString('o')) BEGIN $Label"
    [Console]::Out.Flush()
    try {
        return & $Action
    } finally {
        Write-Host "acceptance-harness: $([DateTime]::UtcNow.ToString('o')) END $Label elapsedMs=$($sw.ElapsedMilliseconds)"
        [Console]::Out.Flush()
    }
}

function Format-SetupCommandLine {
    param([string] $Exe, [string[]] $ArgumentList)
    $quoted = @($ArgumentList | ForEach-Object {
            if ($_ -match '\s') { '"' + ($_ -replace '"', '\"') + '"' } else { $_ }
        })
    return "`"$Exe`" $($quoted -join ' ')"
}

function Convert-SetupLegProcessCreationTime {
    param($Value)
    if ($Value -is [datetime]) {
        return [datetime]$Value
    }
    if ($null -eq $Value) {
        return [datetime]::MinValue
    }
    $s = [string]$Value
    if ([string]::IsNullOrWhiteSpace($s)) {
        return [datetime]::MinValue
    }
    try {
        return [System.Management.ManagementDateTimeConverter]::ToDateTime($s)
    } catch {
        try {
            return [datetime]::Parse($s, [System.Globalization.CultureInfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::RoundtripKind)
        } catch {
            return [datetime]::MinValue
        }
    }
}

function Test-SetupLegSessionSystemProcessName {
    param([string] $Name)
    if ([string]::IsNullOrWhiteSpace($Name)) { return $false }
    $file = $Name
    $slash = $file.LastIndexOfAny(@('\', '/'))
    if ($slash -ge 0) { $file = $file.Substring($slash + 1) }
    $base = $file
    $dot = $base.LastIndexOf('.')
    if ($dot -gt 0) { $base = $base.Substring(0, $dot) }
    switch -Regex ($base) {
        '^(?i)(csrss|winlogon|dwm|fontdrvhost|smss|services|wininit|lsass)$' { return $true }
        default { return $false }
    }
}

function Select-SetupLegDescendantPids {
    param(
        [Parameter(Mandatory)][int] $RootPid,
        $Processes
    )
    $byId = @{}
    $children = @{}
    foreach ($p in @($Processes)) {
        if ($null -eq $p) { continue }
        $id = [int]$p.ProcessId
        $byId[$id] = $p
        $pp = [int]$p.ParentProcessId
        if (-not $children.ContainsKey($pp)) {
            $children[$pp] = New-Object System.Collections.ArrayList
        }
        [void]$children[$pp].Add($p)
    }
    $seen = [System.Collections.Generic.HashSet[int]]::new()
    $queue = [System.Collections.Generic.Queue[int]]::new()
    $queue.Enqueue($RootPid)
    while ($queue.Count -gt 0) {
        $id = $queue.Dequeue()
        if (-not $seen.Add($id)) { continue }
        if (-not $children.ContainsKey($id)) { continue }
        $parentCreated = $null
        if ($byId.ContainsKey($id)) {
            $parentCreated = Convert-SetupLegProcessCreationTime $byId[$id].CreationDate
        }
        foreach ($c in $children[$id]) {
            $cid = [int]$c.ProcessId
            if (Test-SetupLegSessionSystemProcessName -Name ([string]$c.Name)) { continue }
            if ($null -ne $parentCreated) {
                $childCreated = Convert-SetupLegProcessCreationTime $c.CreationDate
                if ($childCreated -lt $parentCreated) { continue }
            }
            $queue.Enqueue($cid)
        }
    }
    return @($seen)
}

function Get-InstallerAcceptanceEffectiveTimeoutSeconds {
    param(
        [Parameter(Mandatory)][int] $RequestedSeconds,
        [datetime] $NowUtc = [datetime]::UtcNow,
        $DeadlineUtc = $global:InstallerAcceptanceDeadlineUtc
    )
    if ($null -eq $DeadlineUtc) { return $RequestedSeconds }
    $remain = [int][Math]::Floor(([datetime]$DeadlineUtc - $NowUtc).TotalSeconds)
    if ($remain -lt 0) { $remain = 0 }
    if ($remain -lt $RequestedSeconds) { return $remain }
    return $RequestedSeconds
}

function Write-SetupLegProgressIfDue {
    param(
        [datetime] $LastLogUtc,
        [datetime] $DeadlineUtc,
        [string] $LegLabel,
        [int] $LeaderId,
        [bool] $LeaderDone,
        $AliveLeg
    )
    if ((([DateTime]::UtcNow - $LastLogUtc).TotalSeconds) -lt 120) {
        return $LastLogUtc
    }
    $remain = [Math]::Max(0, [int]($DeadlineUtc - [DateTime]::UtcNow).TotalSeconds)
    $alive = @($AliveLeg | Where-Object { $null -ne $_ })
    $names = if ($alive.Count -gt 0) {
        ($alive | ForEach-Object { "$($_.ProcessName):$($_.Id)" }) -join ", "
    } else {
        "(none)"
    }
    Write-Host "Start-CheckpointServerSetup: leg=$LegLabel leader=$LeaderId leaderDone=$LeaderDone remain=${remain}s aliveLeg=$names"
    [Console]::Out.Flush()
    return [DateTime]::UtcNow
}

function Get-SetupLegDescendantPids {
    param([int] $RootPid)
    $job = Start-Job -ScriptBlock {
        Get-CimInstance Win32_Process -ErrorAction SilentlyContinue |
            Select-Object ProcessId, ParentProcessId, CreationDate, Name
    }
    $done = Wait-Job -Job $job -Timeout 30
    if (-not $done) {
        Stop-Job -Job $job -Force -ErrorAction SilentlyContinue
        Remove-Job -Job $job -Force -ErrorAction SilentlyContinue
        throw "Get-SetupLegDescendantPids: WMI timed out after 30s (root=$RootPid)"
    }
    $procs = @(Receive-Job -Job $job)
    Remove-Job -Job $job -Force -ErrorAction SilentlyContinue
    return @(Select-SetupLegDescendantPids -RootPid $RootPid -Processes $procs)
}

function Get-CheckpointServerSetupProcesses {
    @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like "CheckpointServerSetup*" })
}

function Write-SetupProcessFailureUiText {
    param(
        [string] $Reason,
        [int[]] $ProcessIds = @()
    )
    Write-Host "setup-leg-failure: $Reason"
    if ($ProcessIds.Count -eq 0) {
        $ProcessIds = @(Get-CheckpointServerSetupProcesses | ForEach-Object { $_.Id })
    }
    foreach ($line in Get-CheckpointSetupUiText -ProcessIds $ProcessIds) {
        Write-Host "setup-leg-ui: $line"
    }
    $artifactDir = Join-Path $PSScriptRoot "..\..\..\artifacts\installer\acceptance-logs"
    New-Item -ItemType Directory -Force -Path $artifactDir | Out-Null
    $report = Join-Path $artifactDir "setup-leg-ui-$(Get-Date -Format 'yyyyMMddHHmmss').utf8.txt"
    $lines = @($Reason) + (Get-CheckpointSetupUiText -ProcessIds $ProcessIds)
    [System.IO.File]::WriteAllLines($report, $lines, [System.Text.UTF8Encoding]::new($false))
    Write-Host "setup-leg-failure: wrote $report"
    [Console]::Out.Flush()
}

function Assert-NoCheckpointSetupProcesses {
    param([string] $Context)
    $procs = Get-CheckpointServerSetupProcesses
    if ($procs.Count -eq 0) { return }
    Write-SetupProcessFailureUiText -Reason "leftover CheckpointServerSetup* before $Context" -ProcessIds @($procs | ForEach-Object { $_.Id })
    throw "setup leg pin: $($procs.Count) leftover CheckpointServerSetup* process(es) at $Context"
}

function Get-InnoLogPostinstallAbort {
    # DEF-21: the phase/exit Setup itself logged when a postinstall phase failed (ExitProcess skips "Log closed.").
    param([string] $LogPath)
    if (-not $LogPath -or -not (Test-Path -LiteralPath $LogPath)) { return "" }
    $hit = @(Get-Content -LiteralPath $LogPath -Encoding UTF8 -ErrorAction SilentlyContinue |
            ForEach-Object { if ($_ -match 'CHECKPOINT_POSTINSTALL_ABORT phase=\S+ exit=\d+') { $Matches[0] } })
    if ($hit.Count -eq 0) { return "" }
    return $hit[-1]
}

function Assert-InnoLogClosedForLeg {
    param(
        [string] $LogPath,
        [DateTime] $LegStartUtc
    )
    if (-not (Test-Path -LiteralPath $LogPath)) {
        throw "Inno log missing for leg: $LogPath"
    }
    $tail = @(Write-AcceptanceHarnessTrace "Inno log tail Log closed $LogPath" {
            Get-Content -LiteralPath $LogPath -Tail 40 -Encoding UTF8 -ErrorAction Stop
        })
    if (-not ($tail | Where-Object { $_ -match 'Log closed\.' })) {
        throw "Inno log missing 'Log closed.' for leg: $LogPath"
    }
    $written = (Get-Item -LiteralPath $LogPath).LastWriteTimeUtc
    if ($written -lt $LegStartUtc.AddSeconds(-5)) {
        throw "Inno log not updated for this leg (mtime=$written start=$LegStartUtc): $LogPath"
    }
}

function Stop-SetupLegLeftoversAfterEvidence {
    foreach ($p in Get-CheckpointServerSetupProcesses) {
        Write-Host "Stop-SetupLegLeftoversAfterEvidence: pid=$($p.Id) name=$($p.ProcessName)"
        Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
    }
}

function Write-InnoSetupHangDiagnostics {
    param([string] $LogPath)
    Write-Host "installer hang diagnostics: === processes (setup/server/pg) ==="
    $patterns = @("CheckpointServerSetup*", "GameClub.Server", "postgres", "CheckpointPostgres", "is*", "powershell")
    foreach ($pat in $patterns) {
        Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like $pat } |
            ForEach-Object {
                Write-Host "installer hang diagnostics: proc pid=$($_.Id) name=$($_.ProcessName) start=$($_.StartTime)"
            }
    }
    foreach ($svc in @("CheckpointServer", "CheckpointPostgres")) {
        & sc.exe query $svc 2>&1 | ForEach-Object { Write-Host "installer hang diagnostics: sc $svc $_" } # native-exit: ignored diagnostics only (the service may not exist)
    }
    if ($LogPath -and (Test-Path -LiteralPath $LogPath)) {
        Write-Host "installer hang diagnostics: === tail $LogPath ==="
        Get-Content -LiteralPath $LogPath -Tail 120 -ErrorAction SilentlyContinue |
            ForEach-Object { Write-Host "installer hang diagnostics: $_" }
    } else {
        Write-Host "installer hang diagnostics: Inno log missing: $LogPath"
    }
}

function Stop-CheckpointInnoSetupProcesses {
    foreach ($p in @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like "CheckpointServerSetup*" })) {
        Write-Host "Stop-CheckpointInnoSetupProcesses: pid=$($p.Id) name=$($p.ProcessName)"
        Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
    }
}

function Get-InstallerServerAppFingerprint {
    param(
        [string] $ServerExe = (Join-Path (Get-AcceptanceInstallLayout).ServerDir "GameClub.Server.exe")
    )
    if (-not (Test-Path -LiteralPath $ServerExe)) { throw "server exe missing: $ServerExe" }
    return (Get-FileHash -LiteralPath $ServerExe -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Assert-DowngradeBlockedLog {
    param([string] $LogPath)
    if (-not (Test-Path -LiteralPath $LogPath)) {
        throw "downgrade blocked: Inno log missing: $LogPath"
    }
    $hit = @(Select-String -LiteralPath $LogPath -Pattern "CHECKPOINT_DOWNGRADE_BLOCKED" -SimpleMatch)
    if ($hit.Count -lt 1) {
        throw "downgrade blocked: log missing CHECKPOINT_DOWNGRADE_BLOCKED line"
    }
}

function Invoke-CheckpointDowngradeBlockedProbe {
    param(
        [string] $LegLabel,
        [string] $OlderSetupExe,
        [string] $PgBinFingerprintBefore,
        [string] $AppFingerprintBefore
    )
    Assert-NoCheckpointSetupProcesses -Context "downgrade probe preflight"

    $logPath = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-$LegLabel.log"
    if (Test-Path -LiteralPath $logPath) { Remove-Item -LiteralPath $logPath -Force }
    $setupArgs = @("/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/LOG=`"$logPath`"")
    $cmdLine = Format-SetupCommandLine -Exe $OlderSetupExe -ArgumentList $setupArgs
    Write-Host "Invoke-CheckpointDowngradeBlockedProbe: leg=$LegLabel cmd=$cmdLine"
    [Console]::Out.Flush()

    $result = Write-AcceptanceHarnessTrace "downgrade blocked setup leg=$LegLabel" {
        Start-CheckpointServerSetup -LegLabel $LegLabel -Exe $OlderSetupExe -ArgumentList $setupArgs `
            -TimeoutSeconds 300 -LogPath $logPath -ExpectExitCode $script:CheckpointSetupExitDowngradeBlocked
    }
    if ($result.ExitCode -ne $script:CheckpointSetupExitDowngradeBlocked) {
        throw "downgrade blocked: expected exit $($script:CheckpointSetupExitDowngradeBlocked); got $($result.ExitCode)"
    }
    Write-AcceptanceHarnessTrace "Assert-DowngradeBlockedLog" { Assert-DowngradeBlockedLog -LogPath $logPath } | Out-Null

    $ui = Get-CheckpointSetupUiText
    if ($ui.Count -gt 0) {
        Write-SetupProcessFailureUiText -Reason "downgrade blocked left visible setup UI" -ProcessIds @()
        throw "downgrade blocked: setup window text present: $($ui -join ' | ')"
    }
    Assert-NoCheckpointSetupProcesses -Context "after downgrade probe"

    Write-AcceptanceHarnessTrace "Assert-InstallerServerServicesRunning" { Assert-InstallerServerServicesRunning } | Out-Null
    Write-AcceptanceHarnessTrace "Assert-InstallerServerHealthOk" { Assert-InstallerServerHealthOk } | Out-Null

    $pgAfter = Get-InstallerPostgreSqlBinFingerprint
    $appAfter = Get-InstallerServerAppFingerprint
    if ($pgAfter -ne $PgBinFingerprintBefore) { throw "downgrade blocked: PostgreSQL\bin fingerprint changed" }
    if ($appAfter -ne $AppFingerprintBefore) { throw "downgrade blocked: server app fingerprint changed" }
}

function Set-AcceptancePostinstallFailPhase {
    param([string] $Phase)
    $configDir = (Join-Path (Get-AcceptanceInstallLayout).DataRoot "config")
    New-Item -ItemType Directory -Force -Path $configDir | Out-Null
    $path = Join-Path $configDir ".internal-test-fail-phase"
    $enc = New-Object System.Text.UTF8Encoding $false
    [System.IO.File]::WriteAllText($path, $Phase, $enc)
}

function Clear-AcceptancePostinstallFailPhase {
    $path = (Join-Path (Get-AcceptanceInstallLayout).DataRoot "config\.internal-test-fail-phase")
    if (Test-Path -LiteralPath $path) {
        Remove-Item -LiteralPath $path -Force
    }
}

function Get-SetupProcessEnvironmentBlock {
    param([hashtable] $Overrides = @{})
    $block = @{}
    Get-ChildItem Env: | ForEach-Object { $block[$_.Name] = [string]$_.Value }
    foreach ($key in $Overrides.Keys) {
        $block[$key] = [string]$Overrides[$key]
    }
    return $block
}

function Test-InnoLogShowsPostinstallFailForPhase {
    param(
        [string] $LogPath,
        [string] $InstallPhase
    )
    if (-not (Test-Path -LiteralPath $LogPath)) { return $false }
    $lines = @(Get-Content -LiteralPath $LogPath -Encoding UTF8 -ErrorAction Stop)
    $pending = $false
    foreach ($line in $lines) {
        if ($line -match "InstallPhase $([regex]::Escape($InstallPhase))") {
            $pending = $true
            continue
        }
        if ($pending -and $line -match '-- Run entry --') {
            $pending = $false
            continue
        }
        if ($pending -and $line -match 'Process exit code: ([1-9]\d*)') {
            return $true
        }
    }
    return $false
}

function Invoke-AcceptanceDotnetTest {
    # R10e leg audit: a dotnet test filter that matches nothing exits 0. Require the VSTest summary with >= 1 passed test.
    param(
        [Parameter(Mandatory)][string] $Label,
        [Parameter(Mandatory)][string[]] $DotnetArgs
    )
    $lines = @(& dotnet @DotnetArgs | ForEach-Object { $l = "$_"; Write-Host $l; $l })
    $code = $LASTEXITCODE
    if ($code -ne 0) { throw "${Label}: dotnet test failed exit $code" }
    $summary = @($lines | Where-Object { $_ -match 'Passed!\s+-\s+Failed:\s+0,\s+Passed:\s+[1-9]\d*,' })
    if ($summary.Count -eq 0) { throw "${Label}: no 'Passed! - Failed: 0, Passed: N' summary with N >= 1 (filter matched no tests?)" }
    Write-Host "${Label}: $($summary[-1].Trim())"
}

function Start-CheckpointServerSetup {
    param(
        [string] $LegLabel,
        [string] $Exe,
        [string[]] $ArgumentList,
        [int] $TimeoutSeconds = 2700,
        [string] $LogPath = $null,
        [int] $ExpectExitCode = 0,
        [hashtable] $SetupEnvironment = $null,
        [string] $IntendedPostinstallFailPhase = $null,
        # Only Install-ServerSetup sets this (it prints Inno hang diagnostics before throwing on a non-zero exit).
        [switch] $CallerChecksExit
    )
    $cmdLine = Format-SetupCommandLine -Exe $Exe -ArgumentList $ArgumentList
    Write-Host "Start-CheckpointServerSetup: leg=$LegLabel cmd=$cmdLine"
    [Console]::Out.Flush()

    $effectiveTimeout = Get-InstallerAcceptanceEffectiveTimeoutSeconds -RequestedSeconds $TimeoutSeconds
    if ($effectiveTimeout -le 0) {
        throw "Checkpoint server Inno setup has no remaining acceptance step budget (leg=$LegLabel requested=${TimeoutSeconds}s)"
    }

    Assert-NoCheckpointSetupProcesses -Context "start leg $LegLabel"

    $legStartUtc = [DateTime]::UtcNow
  $proc = Write-AcceptanceHarnessTrace "Start-Process leg=$LegLabel" {
        if ($null -ne $SetupEnvironment -and $SetupEnvironment.Count -gt 0) {
            $envBlock = Get-SetupProcessEnvironmentBlock -Overrides $SetupEnvironment
            Start-Process -FilePath $Exe -ArgumentList $ArgumentList -PassThru -Environment $envBlock -WorkingDirectory (Get-CheckpointSetupWorkingDirectory)
        } else {
            Start-Process -FilePath $Exe -ArgumentList $ArgumentList -PassThru -WorkingDirectory (Get-CheckpointSetupWorkingDirectory)
        }
    }
    $leaderId = $proc.Id
    Write-Host "Start-CheckpointServerSetup: leg=$LegLabel leader=$leaderId timeout=${effectiveTimeout}s requested=${TimeoutSeconds}s"
    [Console]::Out.Flush()

    $deadline = [DateTime]::UtcNow.AddSeconds($effectiveTimeout)
    $lastLog = [DateTime]::MinValue
    while ([DateTime]::UtcNow -lt $deadline) {
        $legPids = @(Write-AcceptanceHarnessTrace "Get-SetupLegDescendantPids root=$leaderId" {
                Get-SetupLegDescendantPids -RootPid $leaderId
            })
        $aliveLeg = @($legPids | ForEach-Object {
                Get-Process -Id $_ -ErrorAction SilentlyContinue
            } | Where-Object { $null -ne $_ })

        $foreign = @(Get-CheckpointServerSetupProcesses | Where-Object { $legPids -notcontains $_.Id })
        if ($foreign.Count -gt 0) {
            $bootstrapTmpOnly = (
                ($foreign | Where-Object { $_.ProcessName -like 'CheckpointServerSetup*.tmp' }).Count -eq $foreign.Count
            )
            if ($bootstrapTmpOnly -and -not $leaderDone) {
                foreach ($tmp in $foreign) {
                    if ($legPids -notcontains $tmp.Id) { $legPids += $tmp.Id }
                }
                $foreign = @()
            }
        }
        if ($foreign.Count -gt 0) {
            Write-SetupProcessFailureUiText -Reason "foreign CheckpointServerSetup* during leg $LegLabel" -ProcessIds @($foreign | ForEach-Object { $_.Id })
            throw "setup leg pin: foreign setup PID(s) during $LegLabel : $(($foreign | ForEach-Object { $_.ProcessName + ':' + $_.Id }) -join ', ')"
        }

        $leaderDone = $false
        try {
            $leaderDone = [bool](Write-AcceptanceHarnessTrace "WaitForExit leader pid=$leaderId" {
                    $proc.WaitForExit(1000)
                })
        } catch {
            $leaderDone = $true
        }

        if ($leaderDone -and $aliveLeg.Count -gt 0) {
            $lastLog = Write-SetupLegProgressIfDue -LastLogUtc $lastLog -DeadlineUtc $deadline `
                -LegLabel $LegLabel -LeaderId $leaderId -LeaderDone $leaderDone -AliveLeg $aliveLeg
            $null = Write-AcceptanceHarnessTrace "Start-Sleep 4 (descendants alive after leader exit)" { Start-Sleep -Seconds 4 }
            continue
        }

        if ($leaderDone) {
            $leftoverSetup = @(Get-CheckpointServerSetupProcesses)
            if ($leftoverSetup.Count -gt 0) {
                $null = Write-AcceptanceHarnessTrace "Start-Sleep 4 (setup exe still running after leader exit)" { Start-Sleep -Seconds 4 }
                continue
            }
        }

        if ($leaderDone -and $aliveLeg.Count -eq 0) {
            $exitCode = Write-AcceptanceHarnessTrace "read leader ExitCode pid=$leaderId" {
                    $proc.ExitCode
                }
            if ($ExpectExitCode -ne 0) {
                if ($exitCode -ne $ExpectExitCode) {
                    if ($IntendedPostinstallFailPhase -and $LogPath -and `
                            (Test-InnoLogShowsPostinstallFailForPhase -LogPath $LogPath -InstallPhase $IntendedPostinstallFailPhase)) {
                        Write-SetupProcessFailureUiText -Reason "exit $exitCode expected $ExpectExitCode leg $LegLabel (Inno logged phase $IntendedPostinstallFailPhase)"
                        throw "setup leg pin: exit $exitCode expected $ExpectExitCode (leg=$LegLabel phase=$IntendedPostinstallFailPhase)"
                    }
                    Write-SetupProcessFailureUiText -Reason "unexpected exit $exitCode expected $ExpectExitCode leg $LegLabel"
                    throw "setup leg pin: exit $exitCode expected $ExpectExitCode (leg=$LegLabel)"
                }
                Assert-NoCheckpointSetupProcesses -Context "expected-exit leg $LegLabel"
                return [PSCustomObject]@{ Process = $proc; ExitCode = $exitCode; LegLabel = $LegLabel }
            }
            if ($exitCode -ne 0) {
                # DEF-21: report Setup's REAL exit code (and the phase Inno logged); a Setup that ended through
                # ExitProcess has no "Log closed." line, so that check must not hide the exit code.
                $abort = Get-InnoLogPostinstallAbort -LogPath $LogPath
                Write-Host "Start-CheckpointServerSetup: leg=$LegLabel setup exit=$exitCode $abort"
                if (-not $CallerChecksExit) {
                    # R10e: an ExpectExitCode 0 leg (e.g. an upgrade seed install) must really exit 0.
                    Write-SetupProcessFailureUiText -Reason "unexpected exit $exitCode expected 0 leg $LegLabel"
                    throw "setup leg pin: exit $exitCode expected 0 (leg=$LegLabel) $abort"
                }
                Assert-NoCheckpointSetupProcesses -Context "failed leg $LegLabel"
                return [PSCustomObject]@{ Process = $proc; ExitCode = $exitCode; LegLabel = $LegLabel; Abort = $abort }
            }
            Write-AcceptanceHarnessTrace "Assert-InnoLogClosedForLeg $LogPath" {
                Assert-InnoLogClosedForLeg -LogPath $LogPath -LegStartUtc $legStartUtc
            } | Out-Null
            Assert-NoCheckpointSetupProcesses -Context "complete leg $LegLabel"
            return [PSCustomObject]@{ Process = $proc; ExitCode = $exitCode; LegLabel = $LegLabel }
        }

        if ($leaderDone -and $aliveLeg.Count -gt 0) {
            $ui = Get-CheckpointSetupUiText -ProcessIds @($aliveLeg | ForEach-Object { $_.Id })
            if ($ui.Count -gt 0) {
                Write-SetupProcessFailureUiText -Reason "visible UI on leg $LegLabel descendants after leader exit" -ProcessIds @($aliveLeg | ForEach-Object { $_.Id })
                throw "setup leg pin: visible setup UI after leader exit ($LegLabel)"
            }
        }

        $lastLog = Write-SetupLegProgressIfDue -LastLogUtc $lastLog -DeadlineUtc $deadline `
            -LegLabel $LegLabel -LeaderId $leaderId -LeaderDone $leaderDone -AliveLeg $aliveLeg
        $null = Write-AcceptanceHarnessTrace "Start-Sleep 4" { Start-Sleep -Seconds 4 }
    }
    Write-InnoSetupHangDiagnostics -LogPath $LogPath
    Write-InstallerAcceptanceFailureDiagnostics
    Write-SetupProcessFailureUiText -Reason "timeout leg $LegLabel" -ProcessIds @($legPids)
    Stop-SetupLegLeftoversAfterEvidence
    if (-not $proc.HasExited) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    }
    throw "Checkpoint server Inno setup did not finish within ${effectiveTimeout}s (leg=$LegLabel exe=$Exe requested=${TimeoutSeconds}s)"
}

function Install-ServerSetup {
    param(
        [string] $LegLabel,
        [string] $Exe,
        [string] $Accounts,
        [string] $FromVer,
        [string] $DefaultPinsFile = (Join-Path $PSScriptRoot "..\..\ci\default-pins-silent-empty.json")
    )
    if ($FromVer) { $env:CHECKPOINT_UPGRADE_FROM = $FromVer } else { Remove-Item Env:CHECKPOINT_UPGRADE_FROM -ErrorAction SilentlyContinue }

    $logDir = Ensure-AcceptanceCiLogDir
    $logPath = Join-Path $logDir "acceptance-setup-$LegLabel.log"
    if (Test-Path -LiteralPath $logPath) { Remove-Item -LiteralPath $logPath -Force }

    $setupArgs = @(
        "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/ACCOUNTS=$Accounts", "/SKIPSESSIONCHECK=1",
        "/LOG=`"$logPath`""
    )
    if ($FromVer) {
        if (-not (Test-Path -LiteralPath $DefaultPinsFile)) { throw "DefaultPinsFile missing: $DefaultPinsFile" }
        $setupArgs += "/DEFAULTPINS=$DefaultPinsFile"
    }

    $result = Write-AcceptanceHarnessTrace "Start-CheckpointServerSetup leg=$LegLabel" {
        Start-CheckpointServerSetup -LegLabel $LegLabel -Exe $Exe -ArgumentList $setupArgs -TimeoutSeconds 2700 -LogPath $logPath -CallerChecksExit
    }
    if ($result.ExitCode -ne 0) {
        Write-InnoSetupHangDiagnostics -LogPath $logPath
        Write-SetupProcessFailureUiText -Reason "nonzero exit $($result.ExitCode) leg $LegLabel"
        $artifactDir = Join-Path $PSScriptRoot "..\..\..\artifacts\installer\acceptance-logs"
        New-Item -ItemType Directory -Force -Path $artifactDir | Out-Null
        Copy-Item -LiteralPath $logPath -Destination (Join-Path $artifactDir (Split-Path $logPath -Leaf)) -Force
        throw "setup exit $($result.ExitCode) leg=$LegLabel exe=$Exe $(Get-InnoLogPostinstallAbort -LogPath $logPath)"
    }
    Write-AcceptanceHarnessTrace "Assert-InnoSetupLogNoFailedRuns $logPath" {
        Assert-InnoSetupLogNoFailedRuns -LogPath $logPath
    } | Out-Null
    Write-AcceptanceHarnessTrace "Assert-InstallerServerServicesRunning" {
        Assert-InstallerServerServicesRunning
    } | Out-Null
    Write-AcceptanceHarnessTrace "Wait-InstallerServerApiPort" {
        Wait-InstallerServerApiPort
    } | Out-Null
}

function Assert-InnoSetupLogNoFailedRuns {
    param([string] $LogPath)
    if (-not (Test-Path -LiteralPath $LogPath)) { return }
    $lines = @(Get-Content -LiteralPath $LogPath -Tail 500 -Encoding UTF8 -ErrorAction Stop)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -notmatch 'Process exit code: ([1-9]\d*)') { continue }
        $phase = ($lines[[Math]::Max(0, $i - 6)..$i] | Where-Object { $_ -match 'InstallPhase' } | Select-Object -Last 1)
        if (-not $phase) { $phase = "(unknown phase)" }
        Write-InstallerAcceptanceFailureDiagnostics
        throw "Inno [Run] failed: $phase :: $($lines[$i])"
    }
}

function Assert-KioskPostinstallCompleted {
    param([string] $InnoLogPath)
    $kioskUser = "CheckpointKiosk"
    $common = Join-Path $PSScriptRoot "..\CheckpointInstall.Common.psm1"
    Import-Module $common -Force
    $localUser = Get-LocalUser -Name $kioskUser -ErrorAction SilentlyContinue
    $userOk = $null -ne $localUser
    $passwordLocked = Test-CheckpointKioskPasswordLocked -AccountName $kioskUser
    $envUser = [Environment]::GetEnvironmentVariable("CHECKPOINT_KIOSK_USER", "Machine")
    $envOk = [string]::Equals($envUser, $kioskUser, [StringComparison]::OrdinalIgnoreCase)
    $guardOk = $null -ne (Get-Service CheckpointGuard -ErrorAction SilentlyContinue)
    $logRun = $false
    if (Test-Path -LiteralPath $InnoLogPath) {
        $raw = Get-Content -LiteralPath $InnoLogPath -Raw -Encoding UTF8 -ErrorAction Stop
        if ($raw -match 'CHECKPOINT_KIOSK_POSTINSTALL_EXEC' -or $raw -match '(?m)Parameters:\s+.*kiosk-postinstall\.ps1') {
            $logRun = $true
        }
    }
    if (-not $logRun -or -not $userOk -or -not $passwordLocked -or -not $envOk -or -not $guardOk) {
        throw "B-5: kiosk-postinstall did not complete (innoRun=$logRun user=$userOk passwordLocked=$passwordLocked kioskUserEnv=$envOk guardSvc=$guardOk)"
    }
}

function Get-InstallerServerJson {
    $path = (Join-Path (Get-AcceptanceInstallLayout).DataRoot "config\server.json")
    if (-not (Test-Path -LiteralPath $path)) { throw "server.json missing" }
    return Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
}

function Get-InstallerLiveServerBaseUrl {
    $json = Get-InstallerServerJson
    $urls = [string]$json.Urls
    if ([string]::IsNullOrWhiteSpace($urls)) {
        return "http://127.0.0.1:5000"
    }
    foreach ($part in ($urls.Split(';', [StringSplitOptions]::RemoveEmptyEntries))) {
        $token = $part.Trim()
        if (-not ($token -match '^https?://')) { continue }
        $uri = [Uri]$token
        $hostName = $uri.Host
        if ($hostName -eq '0.0.0.0' -or $hostName -eq '+' -or $hostName -eq '*') {
            $hostName = '127.0.0.1'
        }
        $port = if ($uri.Port -gt 0) { $uri.Port } else { 5000 }
        return "$($uri.Scheme)://${hostName}:$port"
    }
    return "http://127.0.0.1:5000"
}

function Set-InstallerKioskWpfLiveProcessEnvironment {
    param([string] $AccountsFile)
    $json = Get-InstallerServerJson
    $cs = [string]$json.ConnectionStrings.Default
    if ([string]::IsNullOrWhiteSpace($cs)) { throw "server.json ConnectionStrings.Default missing" }
    $env:CHECKPOINT_SERVER_URL = Get-InstallerLiveServerBaseUrl
    $env:GAMECLUB_DATABASE = $cs
    $env:GAMECLUB_TEST_DATABASE = $cs
    $env:GAMECLUB_API_KEY = [string]$json.GAMECLUB_API_KEY
    if ($json.OperatorSessionSecret) {
        $env:OperatorSessionSecret = [string]$json.OperatorSessionSecret
    }
    if ($AccountsFile -and (Test-Path -LiteralPath $AccountsFile)) {
        $acc = Get-Content -LiteralPath $AccountsFile -Raw | ConvertFrom-Json
        $env:CHECKPOINT_OPERATOR_USERNAME = [string]$acc.manager1User
        $env:CHECKPOINT_OPERATOR_PIN = [string]$acc.manager1Pin
    }
}

function New-InstallerB6PrefixedTestDatabase {
    $json = Get-InstallerServerJson
    $cs = [string]$json.ConnectionStrings.Default
    $m = [regex]::Match($cs, 'Password=([^;]+)')
    if (-not $m.Success) { throw "server.json connection string missing Password=" }
    $pw = $m.Groups[1].Value
    $dbName = "gameclub_test_b6" + ([guid]::NewGuid().ToString("N").Substring(0, 12))
    if ($dbName -notmatch '^gameclub_test_') { throw "B-6 test db name guard" }
    $psql = Get-InstallerPsqlExecutable
    $env:PGPASSWORD = $pw
    $oldEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $out = & $psql -h 127.0.0.1 -p 5433 -U postgres -d postgres -v ON_ERROR_STOP=1 -c "CREATE DATABASE `"$dbName`";" 2>&1
    } finally {
        $ErrorActionPreference = $oldEap
    }
    if ($LASTEXITCODE -ne 0) { throw "B-6: create test database failed: $out" }
    return [PSCustomObject]@{
        Name             = $dbName
        ConnectionString = "Host=127.0.0.1;Port=5433;Database=$dbName;Username=postgres;Password=$pw;SSL Mode=Disable"
    }
}

function Remove-InstallerB6PrefixedTestDatabase {
    param([string] $DatabaseName)
    if ([string]::IsNullOrWhiteSpace($DatabaseName)) { return }
    $json = Get-InstallerServerJson
    $cs = [string]$json.ConnectionStrings.Default
    $m = [regex]::Match($cs, 'Password=([^;]+)')
    if (-not $m.Success) { return }
    $pw = $m.Groups[1].Value
    $psql = Get-InstallerPsqlExecutable
    $env:PGPASSWORD = $pw
    $out = & $psql -h 127.0.0.1 -p 5433 -U postgres -d postgres -c "DROP DATABASE IF EXISTS `"$DatabaseName`" WITH (FORCE);" 2>&1
    # R10g: cleanup of the acceptance-only test DB is best effort, but a failure is visible and does not leave a stale exit.
    if ($LASTEXITCODE -ne 0) {
        Write-Host "installer acceptance: drop of test database $DatabaseName failed (exit $LASTEXITCODE, best effort): $out"
        $global:LASTEXITCODE = 0
    }
}

function Invoke-WithInstallerKioskServerVerifyTestEnvironment {
    param([scriptblock] $ScriptBlock)
    $keys = @("GAMECLUB_TEST_DATABASE", "GAMECLUB_DATABASE")
    $saved = @{}
    foreach ($key in $keys) {
        $item = Get-Item -Path "Env:$key" -ErrorAction SilentlyContinue
        $saved[$key] = if ($item) { @{ Present = $true; Value = $item.Value } } else { @{ Present = $false } }
    }
    $testDb = $null
    try {
        Write-AcceptanceHarnessTrace "Invoke-WithInstallerKioskServerVerifyTestEnvironment" {
            $testDb = New-InstallerB6PrefixedTestDatabase
            $env:GAMECLUB_TEST_DATABASE = $testDb.ConnectionString
            Remove-Item Env:GAMECLUB_DATABASE -ErrorAction SilentlyContinue
        } | Out-Null
        & $ScriptBlock
    } finally {
        if ($testDb) {
            Remove-InstallerB6PrefixedTestDatabase -DatabaseName $testDb.Name
        }
        foreach ($key in $keys) {
            if ($saved[$key].Present) {
                Set-Item -Path "Env:$key" -Value $saved[$key].Value
            } else {
                Remove-Item -Path "Env:$key" -ErrorAction SilentlyContinue
            }
        }
    }
}

function Invoke-WithInstallerKioskWpfLiveEnvironment {
    param(
        [string] $AccountsFile,
        [scriptblock] $ScriptBlock
    )
    $keys = @(
        "CHECKPOINT_SERVER_URL", "GAMECLUB_DATABASE", "GAMECLUB_TEST_DATABASE",
        "GAMECLUB_API_KEY", "OperatorSessionSecret",
        "CHECKPOINT_OPERATOR_USERNAME", "CHECKPOINT_OPERATOR_PIN"
    )
    $saved = @{}
    foreach ($key in $keys) {
        $item = Get-Item -Path "Env:$key" -ErrorAction SilentlyContinue
        $saved[$key] = if ($item) { @{ Present = $true; Value = $item.Value } } else { @{ Present = $false } }
    }
    try {
        Assert-InstallerServerServicesRunning
        Write-AcceptanceHarnessTrace "Invoke-WithInstallerKioskWpfLiveEnvironment" {
            Set-InstallerKioskWpfLiveProcessEnvironment -AccountsFile $AccountsFile
        } | Out-Null
        & $ScriptBlock
        if ($LASTEXITCODE -ne 0) { throw "installer live env script exit $LASTEXITCODE" }
    } finally {
        foreach ($key in $keys) {
            if ($saved[$key].Present) {
                Set-Item -Path "Env:$key" -Value $saved[$key].Value
            } else {
                Remove-Item -Path "Env:$key" -ErrorAction SilentlyContinue
            }
        }
    }
}

# R10m DEF-28: Start-Process -ArgumentList joins its items with spaces and adds no quotes (Windows PowerShell 5.1 and
# PowerShell 7 alike), so an unquoted (Join-Path (Get-AcceptanceInstallLayout).ToolsDir "Get-InstallerOpenSessionCount.ps1") reached
# powershell.exe as "-File C:\Program" + "Files\..." and the probe exited -196608 (0xFFFD0000, CI run 45906290138).
# The -File path is passed as ONE quoted argument. Returns the probe's exit code; stdout goes to $OutFile.
function Invoke-InstallerOpenSessionProbe {
    param(
        [Parameter(Mandatory = $true)] [string] $ScriptPath,
        [Parameter(Mandatory = $true)] [string] $OutFile,
        [string] $PowerShellExe = "powershell.exe"
    )
    $startArgs = @{
        FilePath               = $PowerShellExe
        ArgumentList           = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", ('"{0}"' -f $ScriptPath))
        RedirectStandardOutput = $OutFile
        Wait                   = $true
        PassThru               = $true
    }
    if ($PSVersionTable.PSEdition -eq "Desktop" -or $IsWindows) { $startArgs.WindowStyle = "Hidden" }
    $proc = Start-Process @startArgs
    return $proc.ExitCode
}

function Get-InstallerApiHeaders {
    $json = Get-InstallerServerJson
    $key = [string]$json.GAMECLUB_API_KEY
    return @{ "X-Api-Key" = $key }
}

function Write-InstallerAcceptanceFailureDiagnostics {
    foreach ($svcName in @("CheckpointPostgres", "CheckpointServer")) {
        Write-Host "installer acceptance diagnostics: === $svcName ==="
        $s = Get-Service $svcName -ErrorAction SilentlyContinue
        if ($s) {
            Write-Host "installer acceptance diagnostics: Status=$($s.Status) StartType=$($s.StartType)"
            & sc.exe query $svcName 2>&1 | ForEach-Object { Write-Host "installer acceptance diagnostics: $_" } # native-exit: ignored diagnostics only
        } else {
            Write-Host "installer acceptance diagnostics: service not registered"
        }
        try {
            Get-WinEvent -FilterHashtable @{
                LogName   = 'System'
                ProviderName = 'Service Control Manager'
                StartTime = (Get-Date).AddHours(-4)
            } -MaxEvents 100 -ErrorAction Stop |
                Where-Object { $_.Message -match [regex]::Escape($svcName) } |
                Select-Object -First 15 |
                ForEach-Object { Write-Host "installer acceptance diagnostics: $($_.TimeCreated) $($_.Message)" }
        } catch {
            Write-Host "installer acceptance diagnostics: event log read failed: $_"
        }
        if ($svcName -eq "CheckpointServer") {
            try {
                Get-WinEvent -FilterHashtable @{
                    LogName   = 'Application'
                    StartTime = (Get-Date).AddHours(-4)
                } -MaxEvents 80 -ErrorAction Stop |
                    Where-Object {
                        $_.Message -match 'GameClub\.Server|Checkpoint|\.NET Runtime|Microsoft\.AspNetCore'
                    } |
                    Select-Object -First 15 |
                    ForEach-Object { Write-Host "installer acceptance diagnostics: $($_.TimeCreated) $($_.Message)" }
            } catch {
                Write-Host "installer acceptance diagnostics: application event log read failed: $_"
            }
        }
    }
    $logDir = (Join-Path (Get-AcceptanceInstallLayout).DataRoot "logs")
    $pgInitLog = Join-Path $logDir "postgres-init.log"
    if (Test-Path -LiteralPath $pgInitLog) {
        Write-Host "installer acceptance diagnostics: === tail $pgInitLog ==="
        Get-Content -LiteralPath $pgInitLog -Tail 40 -ErrorAction SilentlyContinue |
            ForEach-Object { Write-Host "installer acceptance diagnostics: $_" }
    }
    if (Test-Path -LiteralPath $logDir) {
        Get-ChildItem -LiteralPath $logDir -File -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending |
            Select-Object -First 5 |
            ForEach-Object {
                Write-Host "installer acceptance diagnostics: === tail $($_.FullName) ==="
                Get-Content -LiteralPath $_.FullName -Tail 80 -ErrorAction SilentlyContinue |
                    ForEach-Object { Write-Host "installer acceptance diagnostics: $_" }
            }
    } else {
        Write-Host "installer acceptance diagnostics: log dir missing: $logDir"
    }
    $repoRoot = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent)
    $artifactLogRoot = Join-Path $repoRoot "artifacts/installer/acceptance-logs"
    New-Item -ItemType Directory -Force -Path $artifactLogRoot | Out-Null
    foreach ($b5Name in @(
            "b5-kiosk-install.log",
            "b5-kiosk-install-second.log",
            "b5-kiosk-install-pending.log",
            "b5-kiosk-install-pending-second.log"
        )) {
        foreach ($b5Path in @(
                (Join-Path $artifactLogRoot $b5Name),
                (Join-Path $logDir $b5Name)
            )) {
            if (-not (Test-Path -LiteralPath $b5Path)) { continue }
            Write-Host "installer acceptance diagnostics: === tail b5 $b5Path ==="
            Get-Content -LiteralPath $b5Path -Tail 120 -ErrorAction SilentlyContinue |
                ForEach-Object { Write-Host "installer acceptance diagnostics: $_" }
            Copy-Item -LiteralPath $b5Path -Destination (Join-Path $artifactLogRoot $b5Name) -Force -ErrorAction SilentlyContinue
            break
        }
    }
}

function Assert-InstallerServerServicesRunning {
    foreach ($svc in @("CheckpointPostgres", "CheckpointServer")) {
        $s = Get-Service $svc -ErrorAction SilentlyContinue
        if (-not $s) {
            Write-InstallerAcceptanceFailureDiagnostics
            throw "installer acceptance: $svc not registered"
        }
        if ($s.Status -ne "Running") {
            Write-InstallerAcceptanceFailureDiagnostics
            throw "installer acceptance: $svc not Running (Status=$($s.Status))"
        }
    }
}

function Wait-InstallerServerApiPort {
    param([int] $TimeoutSeconds = 120)
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        $client = $null
        try {
            $client = New-Object System.Net.Sockets.TcpClient
            $connect = $client.BeginConnect("127.0.0.1", 5000, $null, $null)
            if ($connect.AsyncWaitHandle.WaitOne(1000) -and $client.Connected) {
                $client.EndConnect($connect)
                return
            }
        } catch {
            # wait until deadline
        } finally {
            if ($null -ne $client) { $client.Dispose() }
        }
    }
    Write-InstallerAcceptanceFailureDiagnostics
    throw "installer acceptance: TCP 127.0.0.1:5000 not accepting connections within ${TimeoutSeconds}s"
}

function Start-InstallerCheckpointGuard {
    param([int] $MaxAttempts = 15)
    if (-not (Get-Service CheckpointGuard -ErrorAction SilentlyContinue)) {
        throw "CheckpointGuard service not registered"
    }
    for ($attempt = 1; $attempt -le $MaxAttempts; $attempt++) {
        try {
            $svc = Get-Service CheckpointGuard -ErrorAction Stop
            if ($svc.Status -ne "Stopped") {
                Stop-Service CheckpointGuard -Force -ErrorAction SilentlyContinue
                $null = & sc.exe stop CheckpointGuard 2>&1
                # R10g: Stop-Service above already asked; the loop below waits for Stopped either way.
                if ($LASTEXITCODE -ne 0) { Write-Host "CheckpointGuard restart: sc stop exit $LASTEXITCODE (waiting for Stopped)" }
                $stopBy = (Get-Date).AddSeconds(120)
                while ((Get-Date) -lt $stopBy -and (Get-Service CheckpointGuard).Status -ne "Stopped") {
                    Start-Sleep -Seconds 1
                }
            }
            $null = & sc.exe start CheckpointGuard 2>&1
            if ($LASTEXITCODE -ne 0) {
                Start-Service CheckpointGuard -ErrorAction Stop
            }
            $deadline = (Get-Date).AddSeconds(45)
            while ((Get-Date) -lt $deadline) {
                if ((Get-Service CheckpointGuard).Status -eq "Running") {
                    # R10f item 7: a non-zero `sc stop` / `sc start` above was handled (Start-Service fallback, Running
                    # now); consume it so the leg ledger does not see a stale native exit code.
                    $global:LASTEXITCODE = 0
                    return
                }
                Start-Sleep -Seconds 1
            }
            throw "CheckpointGuard not Running after start attempt $attempt"
        } catch {
            if ($attempt -ge $MaxAttempts) { throw }
            Start-Sleep -Seconds 3
        }
    }
}

function Clear-InstallerDotNetTestProcessEnvironment {
    foreach ($key in @(
            "CHECKPOINT_SERVER_URL", "GAMECLUB_DATABASE", "GAMECLUB_TEST_DATABASE",
            "GAMECLUB_API_KEY", "OperatorSessionSecret",
            "CHECKPOINT_OPERATOR_USERNAME", "CHECKPOINT_OPERATOR_PIN"
        )) {
        Remove-Item -Path "Env:$key" -ErrorAction SilentlyContinue
    }
}

function Ensure-InstallerLiveOperatorUsersFromServerJson {
    $json = Get-InstallerServerJson
    $entries = @($json.InitialUsers)
    if ($entries.Count -lt 1) { throw "server.json InitialUsers missing (cannot repair live operators)" }

    $cs = [string]$json.ConnectionStrings.Default
    $m = [regex]::Match($cs, 'Password=([^;]+)')
    if (-not $m.Success) { throw "server.json connection string missing Password=" }
    $env:PGPASSWORD = $m.Groups[1].Value
    $psql = Get-InstallerPsqlExecutable

    $existing = @(Get-InstallerOperatorUsernames)
    $expected = @($entries | ForEach-Object { [string]$_.username })
    $missing = @($expected | Where-Object { $existing -notcontains $_ })
    if ($missing.Count -eq 0) { return }

    Write-Host "installer acceptance: repairing live operator_users (missing: $($missing -join ', '))"
    $sql = "DELETE FROM operator_users;"
    foreach ($entry in $entries) {
        $user = [string]$entry.username
        $role = [string]$entry.role
        if ($role -eq "Manager") { $roleNum = 1 } elseif ($role -eq "Operator") { $roleNum = 2 } else { $roleNum = 2 }
        $hash = [string]$entry.pinHash
        $id = [guid]::NewGuid().ToString()
        $hashEsc = $hash.Replace("'", "''")
        $userEsc = $user.Replace("'", "''")
        $sql += "INSERT INTO operator_users (""Id"", ""Username"", ""PinHash"", ""Role"", ""IsActive"") VALUES ('$id', '$userEsc', '$hashEsc', $roleNum, true);"
    }
    $oldEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $out = & $psql -h 127.0.0.1 -p 5433 -U postgres -d checkpoint -v ON_ERROR_STOP=1 -c $sql 2>&1
    } finally {
        $ErrorActionPreference = $oldEap
    }
    if ($LASTEXITCODE -ne 0) { throw "repair operator_users failed: $out" }
}

function Get-InstallerOperatorUsernames {
    $json = Get-InstallerServerJson
    $cs = [string]$json.ConnectionStrings.Default
    $m = [regex]::Match($cs, 'Password=([^;]+)')
    if (-not $m.Success) { return @() }
    $env:PGPASSWORD = $m.Groups[1].Value
    $psql = Get-InstallerPsqlExecutable
    $oldEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $out = & $psql -h 127.0.0.1 -p 5433 -U postgres -d checkpoint -At -c 'SELECT "Username" FROM operator_users ORDER BY "Username";' 2>&1
    } finally {
        $ErrorActionPreference = $oldEap
    }
    if ($LASTEXITCODE -ne 0) { return @($out) }
    return @($out -split "`n" | Where-Object { $_ })
}

function New-InstallerOperatorClient {
    param([string] $Username, [string] $Pin)
    $Username = [string]$Username
    $Pin = [string]$Pin
    $base = (Get-InstallerLiveServerBaseUrl).TrimEnd('/')
    $session = New-Object Microsoft.PowerShell.Commands.WebRequestSession
    $body = (@{ Username = $Username; Pin = $Pin } | ConvertTo-Json -Compress)
    $lastErr = $null
    for ($attempt = 1; $attempt -le 4; $attempt++) {
        try {
            $null = Invoke-RestMethod -Method Post -Uri "$base/api/operator/auth/login" `
                -Body $body -ContentType "application/json; charset=utf-8" -WebSession $session
            return $session
        } catch {
            $lastErr = $_
            if ($attempt -lt 4) {
                Start-Sleep -Seconds 2
            }
        }
    }
    $names = Get-InstallerOperatorUsernames
    throw "operator login failed for user '$Username' on $base (db users: $($names -join ', ')): $lastErr"
}

function Invoke-InstallerApiJson {
    param(
        [string] $Method,
        [string] $Uri,
        [object] $Body = $null,
        [Microsoft.PowerShell.Commands.WebRequestSession] $Session = $null
    )
    $headers = Get-InstallerApiHeaders
    $params = @{
        Method      = $Method
        Uri         = $Uri
        Headers     = $headers
        UseBasicParsing = $true
    }
    if ($Session) { $params.WebSession = $Session }
    if ($null -ne $Body) {
        $params.Body = ($Body | ConvertTo-Json -Depth 8)
        $params.ContentType = "application/json"
    }
    return Invoke-WebRequest @params
}

function Invoke-InstallerApiJsonAllowCodes {
    param(
        [string] $Method,
        [string] $Uri,
        [object] $Body = $null,
        [Microsoft.PowerShell.Commands.WebRequestSession] $Session = $null,
        [string[]] $AllowErrorCodes = @()
    )
    try {
        return Invoke-InstallerApiJson -Method $Method -Uri $Uri -Body $Body -Session $Session
    }
    catch {
        $detail = [string]$_.ErrorDetails.Message
        if ($detail -and $AllowErrorCodes.Count -gt 0) {
            foreach ($code in $AllowErrorCodes) {
                if ($detail -match [regex]::Escape($code)) {
                    return $null
                }
            }
        }
        throw
    }
}

function Get-InstallerPsqlExecutable {
    $psql = (Join-Path (Get-AcceptanceInstallLayout).PgRoot "bin\psql.exe")
    if (-not (Test-Path -LiteralPath $psql)) { throw "psql missing at $psql" }
    return $psql
}

function Get-InstallerBillingFingerprint {
    $json = Get-InstallerServerJson
    $cs = [string]$json.ConnectionStrings.Default
    $m = [regex]::Match($cs, 'Password=([^;]+)')
    $pw = $m.Groups[1].Value
    $env:PGPASSWORD = $pw
    $q = @"
SELECT
 coalesce((SELECT sum("RealDeltaToman") FROM wallet_ledger), 0),
 coalesce((SELECT sum("GiftDeltaToman") FROM wallet_ledger), 0),
 (SELECT count(*) FROM kiosk_lease_signing_keys),
 coalesce((SELECT left("LeaseVerifyPublicKeyPem", 32) FROM kiosk_devices LIMIT 1), '');
"@
    $psql = Get-InstallerPsqlExecutable
    $oldEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $out = & $psql -h 127.0.0.1 -p 5433 -U postgres -d checkpoint -At -F '|' -c $q 2>&1
    } finally {
        $ErrorActionPreference = $oldEap
    }
    if ($LASTEXITCODE -ne 0) { throw "psql billing fingerprint failed: $out" }
    # R10g BL-rr5-1: wallet_ledger has no "AmountToman"; real and gift money are separate columns, summed and compared
    # separately (a shift between real and gift money must still fail B-2).
    $parts = ([string]($out | Out-String)).Trim() -split '\|'
    if ($parts.Count -ne 4) { throw "psql billing fingerprint: expected 4 fields, got $($parts.Count): $out" }
    return [PSCustomObject]@{
        WalletLedgerRealSumToman = [int64]$parts[0]
        WalletLedgerGiftSumToman = [int64]$parts[1]
        LeaseKeyCount            = [int]$parts[2]
        DeviceLeaseKeyPrefix     = [string]$parts[3]
    }
}

function Get-InstallerMigrationHistoryFingerprint {
    $json = Get-InstallerServerJson
    $cs = [string]$json.ConnectionStrings.Default
    $m = [regex]::Match($cs, 'Password=([^;]+)')
    $env:PGPASSWORD = $m.Groups[1].Value
    $q = 'SELECT count(*) || '':'' || coalesce(string_agg("MigrationId", '','' ORDER BY "MigrationId"), '''') FROM "__EFMigrationsHistory";'
    $psql = Get-InstallerPsqlExecutable
    $oldEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $out = & $psql -h 127.0.0.1 -p 5433 -U postgres -d checkpoint -At -c $q 2>&1
    } finally {
        $ErrorActionPreference = $oldEap
    }
    if ($LASTEXITCODE -ne 0) { throw "psql migration history failed: $out" }
    return ([string]($out | Out-String)).Trim()
}

# F6: after an upgrade fails before this run's pre-upgrade dump exists, CheckpointServer must stay Stopped
# (the upgraded binary would migrate the database without a backup) and Setup must say so.
function Assert-InstallerUpgradeLeftStoppedNoDump {
    param(
        [Parameter(Mandatory)][string] $LegLabel,
        [Parameter(Mandatory)][string] $InnoLogPath,
        [Parameter(Mandatory)][string] $MigrationsBefore,
        [Parameter(Mandatory)][datetime] $LegStart
    )
    $svc = Get-Service CheckpointServer -ErrorAction SilentlyContinue
    if (-not $svc) { throw "${LegLabel}: CheckpointServer service missing after failed upgrade" }
    if ($svc.Status -ne "Stopped") {
        throw "${LegLabel}: CheckpointServer must stay Stopped when no pre-upgrade backup exists; status=$($svc.Status)"
    }
    if (-not (Select-String -LiteralPath $InnoLogPath -Pattern "CHECKPOINT_POSTINSTALL_UPGRADE_LEFT_STOPPED reason=no_preupgrade_backup" -SimpleMatch)) {
        throw "${LegLabel}: Inno log missing CHECKPOINT_POSTINSTALL_UPGRADE_LEFT_STOPPED reason=no_preupgrade_backup"
    }
    if (Select-String -LiteralPath $InnoLogPath -Pattern "CHECKPOINT_POSTINSTALL_UPGRADE_RESTORE start" -SimpleMatch) {
        throw "${LegLabel}: Inno log shows an upgrade restore start without a pre-upgrade backup"
    }
    # PO-F: the exact recovery command (Inno + PowerShell lines).
    $recoveryLog = Join-Path (Get-AcceptanceInstallLayout).DataRoot "logs\setup-recovery.log"
    $recoveryPattern = 'CHECKPOINT_POSTINSTALL_UPGRADE_LEFT_STOPPED recovery_command="[^"]+\.exe" /SKIPSESSIONCHECK=1 /LOG="' + [regex]::Escape($recoveryLog) + '"'
    $recoveryHits = @(Select-String -LiteralPath $InnoLogPath -Pattern $recoveryPattern)
    if ($recoveryHits.Count -lt 2) {
        throw "${LegLabel}: Inno log must carry the recovery_command line from Setup and from PowerShell; found $($recoveryHits.Count)"
    }
    # Item 12: every caller of this helper passes /SKIPSESSIONCHECK=1, and Setup must log that use.
    if (-not (Select-String -LiteralPath $InnoLogPath -Pattern "CHECKPOINT_SKIPSESSIONCHECK used=1 value=1 context=silent-upgrade" -SimpleMatch)) {
        throw "${LegLabel}: Inno log missing CHECKPOINT_SKIPSESSIONCHECK used=1 (the leg passed /SKIPSESSIONCHECK=1)"
    }
    $newDumps = @(Get-ChildItem -LiteralPath (Join-Path (Get-AcceptanceInstallLayout).DataRoot "backups") -Filter "pre-upgrade-*.dump" -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -ge $LegStart })
    if ($newDumps.Count -ne 0) { throw "${LegLabel}: unexpected pre-upgrade dump written: $($newDumps[0].FullName)" }
    $after = Get-InstallerMigrationHistoryFingerprint
    if ($after -ne $MigrationsBefore) {
        throw "${LegLabel}: database migration history changed without a backup (before=$MigrationsBefore after=$after)"
    }
}

function Get-InstallerDbCounts {
    $json = Get-InstallerServerJson
    $cs = [string]$json.ConnectionStrings.Default
    $m = [regex]::Match($cs, 'Password=([^;]+)')
    $pw = $m.Groups[1].Value
    $env:PGPASSWORD = $pw
    $q = @"
SELECT
 (SELECT count(*) FROM customers),
 (SELECT count(*) FROM sessions),
 (SELECT count(*) FROM invoices),
 (SELECT count(*) FROM wallet_ledger);
"@
    $psql = Get-InstallerPsqlExecutable
    $oldEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $out = & $psql -h 127.0.0.1 -p 5433 -U postgres -d checkpoint -At -F '|' -c $q 2>&1
    } finally {
        $ErrorActionPreference = $oldEap
    }
    if ($LASTEXITCODE -ne 0) { throw "psql count failed: $out" }
    $parts = $out.Trim() -split '\|'
    return [PSCustomObject]@{
        Customers    = [int]$parts[0]
        Sessions     = [int]$parts[1]
        Invoices     = [int]$parts[2]
        WalletLedger = [int]$parts[3]
    }
}

function Get-ServerSecretsFingerprint {
    $json = Get-InstallerServerJson
    return [PSCustomObject]@{
        OperatorSessionSecret = [string]$json.OperatorSessionSecret
        ApiKey                = [string]$json.GAMECLUB_API_KEY
        InitialUsersJson      = ($json.InitialUsers | ConvertTo-Json -Compress)
    }
}

function Get-InstallerPostgreSqlBinFingerprint {
    param(
        [string] $BinRoot = (Join-Path (Get-AcceptanceInstallLayout).PgRoot "bin")
    )
    if (-not (Test-Path -LiteralPath $BinRoot)) { throw "PostgreSQL bin missing: $BinRoot" }
    $lines = New-Object System.Collections.Generic.List[string]
    Get-ChildItem -LiteralPath $BinRoot -File | Sort-Object FullName | ForEach-Object {
        $rel = $_.FullName.Substring($BinRoot.Length).TrimStart('\')
        $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        $lines.Add("$rel=$hash")
    }
    $bytes = [System.Text.Encoding]::UTF8.GetBytes(($lines -join "`n"))
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        return [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace("-", "").ToLowerInvariant()
    } finally {
        $sha.Dispose()
    }
}

# Stable listing hash for pgdata on upgrade: relative paths only (sorted), excluding live
# WAL/postmaster/log churn documented for B-2 upgrade pins:
#   postmaster.pid, postmaster.opts, pg_wal\**, log\**, **\*.log, current_logfiles, base\**
# (heap files under base\ are covered by Get-InstallerDbCounts row-count pins.)
function Test-InstallerPgDataPathExcluded {
    param([string] $RelativePath)
    $r = $RelativePath.Replace('/', '\')
    if ($r -eq 'postmaster.pid' -or $r -eq 'postmaster.opts' -or $r -eq 'current_logfiles') { return $true }
    if ($r.StartsWith('pg_wal\', [StringComparison]::OrdinalIgnoreCase)) { return $true }
    if ($r.StartsWith('log\', [StringComparison]::OrdinalIgnoreCase)) { return $true }
    if ($r.StartsWith('base\', [StringComparison]::OrdinalIgnoreCase)) { return $true }
    if ($r.EndsWith('.log', [StringComparison]::OrdinalIgnoreCase)) { return $true }
    return $false
}

function Get-InstallerPgDataStableListingHash {
    param(
        [string] $PgData = (Join-Path (Get-AcceptanceInstallLayout).DataRoot "pgdata")
    )
    if (-not (Test-Path -LiteralPath $PgData)) { throw "pgdata missing: $PgData" }
    $paths = New-Object System.Collections.Generic.List[string]
    Get-ChildItem -LiteralPath $PgData -File -Recurse | Sort-Object FullName | ForEach-Object {
        $rel = $_.FullName.Substring($PgData.Length).TrimStart('\')
        if (-not (Test-InstallerPgDataPathExcluded -RelativePath $rel)) {
            $paths.Add($rel.Replace('\', '/'))
        }
    }
    $bytes = [System.Text.Encoding]::UTF8.GetBytes(($paths -join "`n"))
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        return [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace("-", "").ToLowerInvariant()
    } finally {
        $sha.Dispose()
    }
}

function Assert-InstallerServerHealthOk {
    param([int] $TimeoutSeconds = 60)
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        try {
            $resp = Invoke-RestMethod -Uri "http://127.0.0.1:5000/api/kiosk/setup/hello" -Method Get -TimeoutSec 5
            if ($resp.product -eq 'Checkpoint') { return }
        } catch {
            Start-Sleep -Seconds 2
        }
    }
    Write-InstallerAcceptanceFailureDiagnostics
    throw "installer acceptance: server health GET /api/kiosk/setup/hello failed within ${TimeoutSeconds}s"
}

function Get-CheckpointUninstallProperty {
    param(
        [Parameter(Mandatory = $true)][string] $AppId,
        [Parameter(Mandatory = $true)][string] $Name
    )
    foreach ($keyPath in @(
            "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\${AppId}_is1",
            "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\${AppId}_is1"
        )) {
        if (-not (Test-Path -LiteralPath $keyPath)) { continue }
        $value = [string](Get-ItemProperty -LiteralPath $keyPath -ErrorAction SilentlyContinue).$Name
        if (-not [string]::IsNullOrWhiteSpace($value)) { return $value }
    }
    return $null
}

function Assert-CheckpointDisplayIcon {
    param(
        [Parameter(Mandatory = $true)][string] $AppId,
        [Parameter(Mandatory = $true)][string] $ExpectedPath,
        [Parameter(Mandatory = $true)][string] $Label
    )
    $raw = Get-CheckpointUninstallProperty -AppId $AppId -Name "DisplayIcon"
    if ([string]::IsNullOrWhiteSpace($raw)) { throw "${Label}: uninstall DisplayIcon missing" }
    $path = ($raw -split ",")[0].Trim().Trim('"')
    $want = [IO.Path]::GetFullPath($ExpectedPath)
    $got = [IO.Path]::GetFullPath($path)
    if ($got -ne $want) { throw "${Label}: DisplayIcon '$got' want '$want'" }
    if (-not (Test-Path -LiteralPath $got)) { throw "${Label}: DisplayIcon target missing $got" }
    Add-Type -AssemblyName System.Drawing
    $icon = [System.Drawing.Icon]::ExtractAssociatedIcon($got)
    if ($null -eq $icon) { throw "${Label}: DisplayIcon target has no icon $got" }
    $icon.Dispose()
}

function Assert-NoLeftoverCheckpointAppIco {
    param(
        [Parameter(Mandatory = $true)][string] $InstallRoot,
        [Parameter(Mandatory = $true)][string] $Label
    )
    if (-not (Test-Path -LiteralPath $InstallRoot)) { return }
    $hits = @(Get-ChildItem -LiteralPath $InstallRoot -Recurse -Filter "checkpoint-app.ico" -ErrorAction SilentlyContinue)
    if ($hits.Count -gt 0) {
        throw "${Label}: leftover checkpoint-app.ico after default uninstall: $($hits.FullName -join ', ')"
    }
}
