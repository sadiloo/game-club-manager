# Postgres 55432 harness policy (FR-R4, FR-R5, clarify B).
$ErrorActionPreference = "Stop"

function Get-CiHarnessPostgresTestPort {
    return 55432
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

function Test-CiGameClubTestDatabasePolicy {
    param([string]$ConnectionString)
    if ([string]::IsNullOrWhiteSpace($ConnectionString)) {
        return $false
    }
    if ($ConnectionString -match '(?i)Port\s*=\s*5432' -and $ConnectionString -match 'gameclub_test_ci') {
        return $false
    }
    if ($ConnectionString -notmatch '(?i)Port\s*=\s*55432') {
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