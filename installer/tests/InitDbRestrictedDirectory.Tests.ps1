# Exercise the packaged PostgreSQL binary, without registering a service.
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Import-Module "$PSScriptRoot/../tools/CheckpointInstall.Common.psm1" -Force
$initdb = Join-Path $root 'artifacts/installer/stage-pg-trimmed/bin/initdb.exe'
if (!(Test-Path $initdb)) { throw "Missing staged initdb" }
$source = Get-Content "$PSScriptRoot/../tools/Initialize-CheckpointPostgres.ps1" -Raw
$ast = [scriptblock]::Create($source).Ast
foreach ($node in $ast.FindAll({param($n) $n -is [Management.Automation.Language.FunctionDefinitionAst]}, $false)) {
    if ($node.Name -in 'Set-InitDirectoryAccess','Invoke-InitDbCluster','Write-InitLog') {
        . ([scriptblock]::Create($node.Extent.Text))
    }
}
$work = Join-Path 'D:\' ('Checkpoint ACL ' + [guid]::NewGuid().ToString('N'))
$PgData = Join-Path $work 'pgdata'
$initLog = Join-Path $work 'postgres-init.log'
$SuperPassword = [guid]::NewGuid().ToString('N')
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    & icacls.exe $work /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' '*S-1-5-32-545:(OI)(CI)RX'
    if ($LASTEXITCODE) { throw 'Fixture ACL failed' }
    $code = Invoke-InitDbCluster
    if ($code -ne 0) { throw "initdb failed: $code" }
    foreach ($path in $PgData,(Join-Path $PgData 'PG_VERSION'),(Join-Path $PgData 'base')) {
        $rules = (Get-Acl -LiteralPath $path).GetAccessRules($true,$true,[Security.Principal.SecurityIdentifier])
        $ids = @($rules | ForEach-Object { $_.IdentityReference.Value } | Sort-Object -Unique)
        if (($ids -join ',') -ne 'S-1-5-18,S-1-5-32-544') { throw "Unexpected final ACL on $path : $ids" }
    }
    Write-Host 'Restricted D drive initdb and ACL cleanup passed'
} catch {
    if (Test-Path $initLog) { Get-Content $initLog }
    throw
} finally {
    if (Test-Path $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}
