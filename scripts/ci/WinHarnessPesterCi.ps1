# CI Pester entry child-process checks (isolated module search + recursion guard).
$ErrorActionPreference = "Stop"
if (-not (Get-Command -Name Stop-CiHarnessProcessTree -ErrorAction SilentlyContinue)) {
    . (Join-Path $PSScriptRoot 'WinHarnessProcessTree.ps1')
}

function Start-CiHarnessTestPwshProcess {
    param(
        [string[]]$ArgumentList,
        [hashtable]$Environment = @{},
        [int]$DeadlineMs = 120000
    )
    $pwsh = (Get-Command pwsh -ErrorAction Stop).Source
    $envTable = @{}
    foreach ($k in $Environment.Keys) { $envTable[$k] = $Environment[$k] }
    if (-not $envTable.ContainsKey('__CI_HARNESS_IN_CHILD')) {
        $envTable['__CI_HARNESS_IN_CHILD'] = '1'
    }
    $proc = Start-Process -FilePath $pwsh -ArgumentList $ArgumentList -PassThru -NoNewWindow -Environment $envTable
    $exited = $proc.WaitForExit($DeadlineMs)
    if (-not $exited) {
        Stop-CiHarnessProcessTree -RootProcessId $proc.Id
        return @{ ExitCode = 124; TimedOut = $true; Process = $proc }
    }
    return @{ ExitCode = $proc.ExitCode; TimedOut = $false; Process = $proc }
}

function Start-CiHarnessTestPwshProcessDetached {
    param(
        [string[]]$ArgumentList,
        [hashtable]$Environment = @{},
        [int]$DeadlineMs = 60000
    )
    $pwsh = (Get-Command pwsh -ErrorAction Stop).Source
    $envTable = @{}
    foreach ($k in $Environment.Keys) { $envTable[$k] = $Environment[$k] }
    if (-not $envTable.ContainsKey('__CI_HARNESS_IN_CHILD')) {
        $envTable['__CI_HARNESS_IN_CHILD'] = '1'
    }
    $proc = Start-Process -FilePath $pwsh -ArgumentList $ArgumentList -PassThru -NoNewWindow -Environment $envTable
    Add-Member -InputObject $proc -MemberType NoteProperty -Name Deadline -Value ((Get-Date).AddMilliseconds($DeadlineMs)) -Force
    return $proc
}

# Production Assert→Invoke child (R10-4): same Start-Process + deadline + tree-kill semantics as the test helper.
function Start-CiHarnessAssertInvokeProcess {
    param(
        [string[]]$ArgumentList,
        [hashtable]$Environment = @{},
        [int]$DeadlineMs = 600000
    )
    $pwsh = (Get-Command pwsh -ErrorAction Stop).Source
    $envTable = @{}
    foreach ($k in $Environment.Keys) { $envTable[$k] = $Environment[$k] }
    if (-not $envTable.ContainsKey('__CI_HARNESS_IN_CHILD')) {
        $envTable['__CI_HARNESS_IN_CHILD'] = '1'
    }
    $proc = Start-Process -FilePath $pwsh -ArgumentList $ArgumentList -PassThru -NoNewWindow -Environment $envTable
    $exited = $proc.WaitForExit($DeadlineMs)
    if (-not $exited) {
        Stop-CiHarnessProcessTree -RootProcessId $proc.Id
        return @{ ExitCode = 124; TimedOut = $true; Process = $proc }
    }
    return @{ ExitCode = $proc.ExitCode; TimedOut = $false; Process = $proc }
}

function Find-CiHarnessChildPwshLaunchViolations {
    param(
        [string[]]$ScriptPaths,
        [string[]]$AllowedFileFunctions = @()
    )
    $allowSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    foreach ($entry in $AllowedFileFunctions) { [void]$allowSet.Add($entry) }

    $violations = [System.Collections.Generic.List[string]]::new()
    foreach ($path in $ScriptPaths) {
        $fileName = [System.IO.Path]::GetFileName($path)
        $tokens = $null
        $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$tokens, [ref]$parseErrors)
        if ($null -ne $parseErrors -and $parseErrors.Count -gt 0) {
            $violations.Add("${fileName}:parse_error")
            continue
        }

        $hits = [System.Collections.Generic.List[object]]::new()

        $cmds = $ast.FindAll({ $args[0] -is [System.Management.Automation.Language.CommandAst] }, $true)
        foreach ($cmd in $cmds) {
            $cmdName = $cmd.GetCommandName()
            $isHit = $false
            $reason = ''
            if ($cmdName -in @('Start-Job', 'Start-ThreadJob', 'Invoke-Expression')) {
                $isHit = $true
                $reason = $cmdName
            }
            elseif ($cmdName -eq 'Start-Process') {
                $filePathVal = $null
                $elems = $cmd.CommandElements
                for ($i = 1; $i -lt $elems.Count; $i++) {
                    if ($elems[$i] -is [System.Management.Automation.Language.CommandParameterAst] -and $elems[$i].ParameterName -like 'FilePath*') {
                        if ($null -ne $elems[$i].Argument) { $filePathVal = $elems[$i].Argument }
                        elseif (($i + 1) -lt $elems.Count) { $filePathVal = $elems[$i + 1] }
                        break
                    }
                }
                if ($null -eq $filePathVal -and $elems.Count -gt 1 -and $elems[1] -isnot [System.Management.Automation.Language.CommandParameterAst]) {
                    $filePathVal = $elems[1]
                }
                if ($filePathVal -is [System.Management.Automation.Language.StringConstantExpressionAst]) {
                    if ($filePathVal.Value -match '(?i)(^|[\\/])(pwsh|powershell)(\.exe)?$') {
                        $isHit = $true
                        $reason = 'Start-Process(pwsh)'
                    }
                }
                else {
                    $isHit = $true
                    $reason = 'Start-Process(dynamic)'
                }
            }
            elseif ($cmdName -eq 'ForEach-Object') {
                foreach ($el in $cmd.CommandElements) {
                    if ($el -is [System.Management.Automation.Language.CommandParameterAst] -and $el.ParameterName -like 'Parallel*') {
                        $isHit = $true
                        $reason = 'ForEach-Object -Parallel'
                        break
                    }
                }
            }
            elseif ($cmdName -eq 'New-Object') {
                if ($cmd.Extent.Text -match '(?i)System\.Diagnostics\.Process|ProcessStartInfo') {
                    $isHit = $true
                    $reason = 'New-Object Process/ProcessStartInfo'
                }
            }
            elseif ($cmd.InvocationOperator -in @(
                    [System.Management.Automation.Language.TokenKind]::Ampersand,
                    [System.Management.Automation.Language.TokenKind]::Dot
                )) {
                $targetText = $cmd.CommandElements[0].Extent.Text
                if ($targetText -match '(?i)(^|[\\/"''$:])(pwsh|powershell)(\.exe)?([\\/"'']|$)|CiPwshExe|Get-CiWindowsPwshExe|\(Get-Command\s+pwsh') {
                    $isHit = $true
                    $reason = "call($targetText)"
                }
            }

            if ($isHit) {
                $hits.Add([pscustomobject]@{ Ast = $cmd; Reason = $reason })
            }
        }

        $invokes = $ast.FindAll({ $args[0] -is [System.Management.Automation.Language.InvokeMemberExpressionAst] }, $true)
        foreach ($inv in $invokes) {
            if ($inv.Member.Extent.Text -eq 'Start' -and $inv.Expression.Extent.Text -match '(?i)Diagnostics\.Process') {
                $hits.Add([pscustomobject]@{ Ast = $inv; Reason = 'Process::Start' })
            }
        }

        foreach ($hit in $hits) {
            $parentFn = $hit.Ast.Parent
            while ($null -ne $parentFn -and $parentFn -isnot [System.Management.Automation.Language.FunctionDefinitionAst]) {
                $parentFn = $parentFn.Parent
            }
            $fnName = if ($null -ne $parentFn) { $parentFn.Name } else { '<top-level>' }
            $key = "${fileName}::${fnName}"
            if (-not $allowSet.Contains($key)) {
                $violations.Add("${key}:$($hit.Ast.Extent.StartLineNumber) [$($hit.Reason)]")
            }
        }
    }
    return @($violations)
}

function Invoke-CiHarnessPesterChildProcess {
    param(
        [ValidateSet('Invoke', 'Assert')]
        [string]$Mode = 'Invoke',
        [Parameter(Mandatory)]
        [int]$ExpectedTotal,
        [int]$DeadlineMs = 120000
    )
    $probe = Join-Path $PSScriptRoot 'WinHarnessPesterChildProbe.ps1'
    $argList = @('-NoProfile', '-File', $probe, '-Mode', $Mode, '-ExpectedTotal', "$ExpectedTotal")
    $run = Start-CiHarnessTestPwshProcess -ArgumentList $argList -DeadlineMs $DeadlineMs
    return $run.ExitCode
}
