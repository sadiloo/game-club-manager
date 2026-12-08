# Requires $env:DRIFT_CAPTURE_PRODUCT_SCRIPT = path to BuildDriftCaptureRulesScript() output (UTF-8).

BeforeAll {
    if (-not $env:DRIFT_CAPTURE_PRODUCT_SCRIPT) {
        throw 'DRIFT_CAPTURE_PRODUCT_SCRIPT env must point at the product capture script file.'
    }
    $script:ProductCapture = Get-Content -Raw -LiteralPath $env:DRIFT_CAPTURE_PRODUCT_SCRIPT

    function script:Reset-DriftCaptureMocks {
        Remove-Item function:global:Get-NetFirewallRule -ErrorAction SilentlyContinue
        Remove-Item function:global:Get-NetFirewallAddressFilter -ErrorAction SilentlyContinue
        Remove-Item function:global:Get-NetFirewallPortFilter -ErrorAction SilentlyContinue
        Remove-Item function:global:Get-NetFirewallApplicationFilter -ErrorAction SilentlyContinue
        Remove-Item function:global:Get-NetFirewallProfile -ErrorAction SilentlyContinue
    }

    function script:Set-ProfileMocks {
        function global:Get-NetFirewallProfile {
            param([string]$Name)
            [pscustomobject]@{
                Enabled = $true
                DefaultOutboundAction = 'Block'
                AllowLocalFirewallRules = 'False'
            }
        }
    }

    function script:Set-OneRuleMock {
        function global:Get-NetFirewallRule {
            [pscustomobject]@{
                Name = 'rule-mock'
                DisplayName = 'Checkpoint Internet Off - Server'
                Direction = 'Outbound'
                Action = 'Allow'
                Enabled = $true
                Profile = 'Any'
                Group = 'Checkpoint Internet Off'
            }
        }
        function global:Get-NetFirewallPortFilter {
            [pscustomobject]@{ Protocol = 'TCP'; LocalPort = $null; RemotePort = '5225' }
        }
        function global:Get-NetFirewallApplicationFilter {
            [pscustomobject]@{ Program = $null }
        }
        function global:Get-NetFirewallAddressFilter {
            [pscustomobject]@{ RemoteAddress = '203.0.113.10' }
        }
    }

    function script:Invoke-ProductCaptureScript {
        param([string]$ScriptText = $script:ProductCapture)
        script:Reset-DriftCaptureMocks
        $block = [scriptblock]::Create($ScriptText)
        & $block
    }

    function script:New-ObjectNotFoundError {
        $ex = [System.Management.Automation.RuntimeException]::new('The group was not found.')
        $record = [System.Management.Automation.ErrorRecord]::new(
            $ex,
            'CmdletizationQuery_NotFound,Microsoft.PowerShell.Commands.GetNetFirewallRuleCommand',
            [System.Management.Automation.ErrorCategory]::ObjectNotFound,
            'Checkpoint Internet Off')
        return $record
    }
}

Describe 'Product capture script execution' {
    It 'fails closed when Get-NetFirewallRule throws non-ObjectNotFound' {
        script:Set-ProfileMocks
        function global:Get-NetFirewallRule {
            throw [System.UnauthorizedAccessException]::new('denied')
        }
        { script:Invoke-ProductCaptureScript } | Should -Throw
    }

    It 'allows ObjectNotFound on Get-NetFirewallRule as empty rules' {
        script:Set-ProfileMocks
        function global:Get-NetFirewallRule {
            throw (script:New-ObjectNotFoundError)
        }
        $out = script:Invoke-ProductCaptureScript
        $out | Should -Match '\{'
        ($out | ConvertFrom-Json).rules.Count | Should -Be 0
    }

    It 'fails closed when Get-NetFirewallAddressFilter throws' {
        script:Set-OneRuleMock
        script:Set-ProfileMocks
        function global:Get-NetFirewallAddressFilter {
            throw [System.UnauthorizedAccessException]::new('addr denied')
        }
        { script:Invoke-ProductCaptureScript } | Should -Throw
    }

    It 'fails closed when Get-NetFirewallPortFilter throws' {
        script:Set-OneRuleMock
        script:Set-ProfileMocks
        function global:Get-NetFirewallPortFilter {
            throw [System.UnauthorizedAccessException]::new('port denied')
        }
        { script:Invoke-ProductCaptureScript } | Should -Throw
    }

    It 'fails closed when Get-NetFirewallApplicationFilter throws' {
        script:Set-OneRuleMock
        script:Set-ProfileMocks
        function global:Get-NetFirewallApplicationFilter {
            throw [System.UnauthorizedAccessException]::new('app denied')
        }
        { script:Invoke-ProductCaptureScript } | Should -Throw
    }
}
