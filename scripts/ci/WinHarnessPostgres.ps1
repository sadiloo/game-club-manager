# Postgres 55432 harness policy (FR-R4, FR-R5, clarify B).
$ErrorActionPreference = "Stop"

function Get-CiHarnessPostgresTestPort {
    return 55432
}

function Assert-CiHarnessPostgresTestPort {
    $expected = 55432
    $port = Get-CiHarnessPostgresTestPort
    if ($port -ne $expected) {
        throw "CI_POSTGRES_PORT policy violation port=$port expected=$expected"
    }
    return $port
}

function Get-CiHarnessPostgresConfPortLine {
    param([int]$Port)
    if ($Port -le 0) { $Port = Get-CiHarnessPostgresTestPort }
    return "port = $Port"
}

function Get-CiHarnessPostgresPgCtlPortOption {
    param([int]$Port)
    if ($Port -le 0) { $Port = Get-CiHarnessPostgresTestPort }
    return "-p $Port"
}

function Test-CiHarnessPostgresDataRootAllowed {
    param([string]$DataRoot)
    if ([string]::IsNullOrWhiteSpace($DataRoot)) { return $false }
    if ($DataRoot -match '(?i)ProgramData\\Checkpoint') { return $false }
    return $true
}

function Get-CiHarnessPostgres55432DataRoot {
    # Windows CI: initdb cannot chmod under RUNNER_TEMP (e.g. D:\a\_temp\...); use a
    # chmod-able root under ProgramData but outside ProgramData\Checkpoint (S8c).
    $onWindows = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform(
        [System.Runtime.InteropServices.OSPlatform]::Windows)
    if ($onWindows) {
        $pd = $env:ProgramData
        if ([string]::IsNullOrWhiteSpace($pd)) { $pd = 'C:\ProgramData' }
        return Join-Path $pd 'gcm-ci-pg55432'
    }
    if (-not [string]::IsNullOrWhiteSpace($env:RUNNER_TEMP)) {
        return Join-Path $env:RUNNER_TEMP 'gcm-ci-pg55432'
    }
    if (-not [string]::IsNullOrWhiteSpace($env:TEMP)) {
        return Join-Path $env:TEMP 'gcm-ci-pg55432'
    }
    return Join-Path ([IO.Path]::GetTempPath()) 'gcm-ci-pg55432'
}

function Test-CiPostgresPortListening {
    param([int]$Port = 55432)
    try {
        $client = New-Object System.Net.Sockets.TcpClient
        $connect = $client.ConnectAsync('127.0.0.1', $Port)
        if (-not $connect.Wait(3000)) {
            $client.Close()
            return $false
        }
        $ok = $client.Connected
        $client.Close()
        return $ok
    } catch {
        return $false
    }
}

function Assert-CiPostgresHarnessPort {
    $port = Get-CiHarnessPostgresTestPort
    if (-not (Test-CiPostgresPortListening -Port $port)) {
        throw "CI_POSTGRES_PORT port=$port not listening; tests require dedicated listener (no 5432 fallback)"
    }
}

function Wait-CiHarnessPostgresPortReady {
    param(
        [int]$Port = 55432,
        [int]$TimeoutSec = 300,
        [int]$PollMs = 2000
    )
    if ($TimeoutSec -le 0) { return $false }
    if ($PollMs -le 0) { $PollMs = 2000 }
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    while ((Get-Date) -lt $deadline) {
        if (Test-CiPostgresPortListening -Port $Port) {
            return $true
        }
        Start-Sleep -Milliseconds $PollMs
    }
    return $false
}

function Test-CiGameClubTestDatabasePolicy {
    param([string]$ConnectionString)
    if ([string]::IsNullOrWhiteSpace($ConnectionString)) {
        return $false
    }
    if ($ConnectionString -match '(?i)Port\s*=\s*5432(\D|$)') {
        return $false
    }
    if ($ConnectionString -notmatch '(?i)Port\s*=\s*55432(\D|$)') {
        return $false
    }
    if ($ConnectionString -notmatch 'gameclub_test_') {
        return $false
    }
    return $true
}

function New-CiHarnessTestDatabaseConnectionString {
    $run = if ($env:GITHUB_RUN_ID) { "${env:GITHUB_RUN_ID}_${env:GITHUB_RUN_ATTEMPT}" } else { [guid]::NewGuid().ToString('N').Substring(0, 10) }
    $db = "gameclub_test_$run"
    return "Host=localhost;Port=55432;Database=$db;Username=gameclub;Password=gameclub;SSL Mode=Disable"
}

function Initialize-CiHarnessTestDatabaseEnv {
    if (-not $env:GAMECLUB_TEST_DATABASE -or -not (Test-CiGameClubTestDatabasePolicy -ConnectionString $env:GAMECLUB_TEST_DATABASE)) {
        $cs = New-CiHarnessTestDatabaseConnectionString
        $env:GAMECLUB_TEST_DATABASE = $cs
        $env:GAMECLUB_DATABASE = $cs
    }
    if (-not (Test-CiGameClubTestDatabasePolicy -ConnectionString $env:GAMECLUB_TEST_DATABASE)) {
        throw "CI_OOP_DB_POLICY violation GAMECLUB_TEST_DATABASE must use Port=55432 and unique gameclub_test_*"
    }
    Write-Host "CI_HARNESS_DB $($env:GAMECLUB_TEST_DATABASE)"
}

function Get-CiHarnessDatabaseNameFromConnectionEnv {
    foreach ($key in @('GAMECLUB_TEST_DATABASE', 'GAMECLUB_DATABASE')) {
        $val = [Environment]::GetEnvironmentVariable($key)
        if (-not [string]::IsNullOrWhiteSpace($val) -and $val -match 'Database=([^;]+)') {
            return $Matches[1].Trim()
        }
    }
    return $null
}

function Test-CiHarness55432CreateDatabaseOutputAcceptable {
    param(
        [string]$Output,
        [int]$ExitCode
    )
    if ($ExitCode -eq 0) { return $true }
    $out = [string]$Output
    return $out -match 'already exists'
}

function Test-CiHarness55432DatabaseExistsQueryResult {
    param(
        [string]$QueryOutput,
        [int]$ExitCode
    )
    if ($ExitCode -ne 0) { return $false }
    return ($QueryOutput.Trim() -eq '1')
}

function Invoke-CiHarness55432DatabaseCreateCli {
    param(
        [string]$DatabaseName,
        [string]$PsqlExecutable,
        [int]$Port = 55432,
        [string]$DbHost = "127.0.0.1",
        [string]$User = "gameclub"
    )
    $prev = $env:PGPASSWORD
    $env:PGPASSWORD = "gameclub"
    try {
        $createOut = & $PsqlExecutable -h $DbHost -p $Port -U $User -d postgres -c "CREATE DATABASE `"$DatabaseName`";" 2>&1
        $outText = ($createOut | Out-String).Trim()
        return @{ ExitCode = $LASTEXITCODE; Output = $outText }
    }
    finally {
        if ($null -ne $prev) { $env:PGPASSWORD = $prev } else { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }
    }
}

function Invoke-CiHarness55432DatabaseExistsCli {
    param(
        [string]$DatabaseName,
        [string]$PsqlExecutable,
        [int]$Port = 55432,
        [string]$DbHost = "127.0.0.1",
        [string]$User = "gameclub"
    )
    $safeName = $DatabaseName -replace "'", "''"
    $prev = $env:PGPASSWORD
    $env:PGPASSWORD = "gameclub"
    try {
        $existsOut = & $PsqlExecutable -h $DbHost -p $Port -U $User -d postgres -c "SELECT 1 FROM pg_database WHERE datname='$safeName'" -tA 2>&1
        $outText = ($existsOut | Out-String).Trim()
        return (Test-CiHarness55432DatabaseExistsQueryResult -QueryOutput $outText -ExitCode $LASTEXITCODE)
    }
    finally {
        if ($null -ne $prev) { $env:PGPASSWORD = $prev } else { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }
    }
}

function Assert-CiHarness55432DatabaseProvisioned {
    param(
        [string]$DatabaseName,
        [string]$PsqlExecutable,
        [int]$Port = 55432
    )
    if ([string]::IsNullOrWhiteSpace($DatabaseName)) { return }
    if ([string]::IsNullOrWhiteSpace($PsqlExecutable)) {
        throw "CI_POSTGRES_55432 psql executable path required"
    }
    $create = Invoke-CiHarness55432DatabaseCreateCli -DatabaseName $DatabaseName -PsqlExecutable $PsqlExecutable -Port $Port
    if (-not (Test-CiHarness55432CreateDatabaseOutputAcceptable -Output $create.Output -ExitCode $create.ExitCode)) {
        throw "CI_POSTGRES_55432 CREATE DATABASE failed exit=$($create.ExitCode) db=$DatabaseName output=$($create.Output)"
    }
    if (-not (Invoke-CiHarness55432DatabaseExistsCli -DatabaseName $DatabaseName -PsqlExecutable $PsqlExecutable -Port $Port)) {
        throw "CI_POSTGRES_55432 database missing after provision db=$DatabaseName"
    }
    Write-Host "CI_POSTGRES_55432 database ready db=$DatabaseName"
}

function Get-CiHarnessCommandAstFromAssignRhs {
    param([System.Management.Automation.Language.StatementAst]$Rhs)
    if ($Rhs -is [System.Management.Automation.Language.CommandAst]) { return $Rhs }
    if ($Rhs -is [System.Management.Automation.Language.PipelineAst]) {
        $el = $Rhs.PipelineElements | Select-Object -First 1
        if ($el -is [System.Management.Automation.Language.CommandAst]) { return $el }
    }
    return $null
}

function Get-CiHarnessCommandAstFromCondition {
    param($ConditionAst)
    if ($null -eq $ConditionAst) { return $null }
    if ($ConditionAst -is [System.Management.Automation.Language.CommandAst]) { return $ConditionAst }
    if ($ConditionAst -is [System.Management.Automation.Language.CommandExpressionAst]) {
        $inner = $ConditionAst.Expression
        if ($inner -is [System.Management.Automation.Language.CommandAst]) { return $inner }
    }
    if ($ConditionAst -is [System.Management.Automation.Language.UnaryExpressionAst]) {
        return (Get-CiHarnessCommandAstFromCondition -ConditionAst $ConditionAst.Child)
    }
    if ($ConditionAst -is [System.Management.Automation.Language.ParenExpressionAst]) {
        return (Get-CiHarnessCommandAstFromCondition -ConditionAst $ConditionAst.Pipeline)
    }
    if ($ConditionAst -is [System.Management.Automation.Language.PipelineAst]) {
        if ($ConditionAst.PipelineElements.Count -ne 1) { return $null }
        $el = $ConditionAst.PipelineElements[0]
        if ($el -is [System.Management.Automation.Language.CommandAst]) { return $el }
        if ($el -is [System.Management.Automation.Language.CommandExpressionAst]) {
            $inner = $el.Expression
            if ($inner -is [System.Management.Automation.Language.CommandAst]) { return $inner }
        }
    }
    return $null
}

function Test-CiEnsurePostgres55432ScriptDataRootGuardAst {
    param([System.Management.Automation.Language.Ast]$Ast)
    $ifs = $Ast.FindAll({ $args[0] -is [System.Management.Automation.Language.IfStatementAst] }, $true)
    foreach ($ifAst in $ifs) {
        $head = ($ifAst.Extent.Text -split '\{', 2)[0]
        if ($head -notmatch '-not\s*\(\s*Test-CiHarnessPostgresDataRootAllowed') { continue }
        $throws = $ifAst.FindAll({ $args[0] -is [System.Management.Automation.Language.ThrowStatementAst] }, $true)
        if ($throws.Count -gt 0) { return $true }
    }
    return $false
}

function Test-CiEnsurePostgres55432ScriptListeningBranchHasNoExitReturn {
    param([System.Management.Automation.Language.Ast]$Ast)
    $ifs = $Ast.FindAll({ $args[0] -is [System.Management.Automation.Language.IfStatementAst] }, $true)
    foreach ($ifAst in $ifs) {
        $head = ($ifAst.Extent.Text -split '\{', 2)[0]
        if ($head -notmatch 'Test-CiPostgresPortListening') { continue }
        $parts = $ifAst.Extent.Text -split '\{', 2
        if ($parts.Count -lt 2) { continue }
        $thenPart = ($parts[1] -split '\}', 2)[0]
        if ($thenPart -match '(?m)\b(exit|return)\b') { return $false }
        return $true
    }
    return $false
}

function Test-CiEnsurePostgres55432ScriptProvisionPresent {
    param([System.Management.Automation.Language.Ast]$Ast)
    $calls = $Ast.FindAll({
        $args[0] -is [System.Management.Automation.Language.CommandAst] -and
        $args[0].GetCommandName() -eq 'Assert-CiHarness55432DatabaseProvisioned'
    }, $true)
    return ($calls.Count -gt 0)
}

function Test-CiEnsurePostgres55432ScriptWiring {
    param([string]$EnsureScriptPath)
    if (-not (Test-Path -LiteralPath $EnsureScriptPath)) { return $false }
    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($EnsureScriptPath, [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors.Count -gt 0) { return $false }
    $assigns = $ast.FindAll({
        $args[0] -is [System.Management.Automation.Language.AssignmentStatementAst]
    }, $true)
    $portAssigns = @($assigns | Where-Object { $_.Left.Extent.Text.Trim() -eq '$port' })
    $dataAssigns = @($assigns | Where-Object { $_.Left.Extent.Text.Trim() -eq '$data' })
    if ($portAssigns.Count -ne 1 -or $dataAssigns.Count -ne 1) { return $false }
    $portCmd = Get-CiHarnessCommandAstFromAssignRhs -Rhs $portAssigns[0].Right
    $dataCmd = Get-CiHarnessCommandAstFromAssignRhs -Rhs $dataAssigns[0].Right
    if ($null -eq $portCmd -or $portCmd.GetCommandName() -ne 'Assert-CiHarnessPostgresTestPort') { return $false }
    if ($null -eq $dataCmd -or $dataCmd.GetCommandName() -ne 'Get-CiHarnessPostgres55432DataRoot') { return $false }
    if (-not (Test-CiEnsurePostgres55432ScriptDataRootGuardAst -Ast $ast)) { return $false }
    if (-not (Test-CiEnsurePostgres55432ScriptListeningBranchHasNoExitReturn -Ast $ast)) { return $false }
    return (Test-CiEnsurePostgres55432ScriptProvisionPresent -Ast $ast)
}

function Test-CiEnsurePostgres55432ScriptHasNoForbiddenLiterals {
    param([string]$EnsureScriptPath)
    $text = Get-Content -LiteralPath $EnsureScriptPath -Raw
    if ($text -match '(?m)\b5432\b') { return $false }
    if ($text -match '(?m)\b55432\b') { return $false }
    if ($text -match 'Checkpoint\\pg55432') { return $false }
    if ($text -match 'ProgramData\\Checkpoint') { return $false }
    return $true
}
