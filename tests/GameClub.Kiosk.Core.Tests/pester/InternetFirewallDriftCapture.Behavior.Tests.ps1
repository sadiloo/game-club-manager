# Drift capture fail-closed behavior (runs on Windows CI / box pwsh)
$ErrorActionPreference = 'Stop'

Describe 'InternetFirewallDriftCapture fail-closed' {
    It 'rethrows non-ObjectNotFound from group query' {
        $script = @'
$ErrorActionPreference = 'Stop'
$group = 'Checkpoint Internet Off'
try {
  $rules = @(Get-NetFirewallRule -Group $group -ErrorAction Stop)
} catch {
  if ($_.CategoryInfo.Category -eq 'ObjectNotFound' -or $_.FullyQualifiedErrorId -like 'CmdletizationQuery_NotFound*') {
    $rules = @()
  } else {
    throw
  }
}
'@.Replace("'Checkpoint Internet Off'", "'MockGroup'")
        InModuleScope NetSecurity {
            Mock Get-NetFirewallRule { throw [System.UnauthorizedAccessException]::new('denied') }
        }
        { Invoke-Expression $script } | Should -Throw
    }
}