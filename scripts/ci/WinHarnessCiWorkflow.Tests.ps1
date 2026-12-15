#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessSchedule.ps1")
    $script:CiYaml = Get-Content -Raw -LiteralPath (Join-Path $repoRoot ".github/workflows/ci.yml")
    $main = Get-CiHarnessStepSchedule -StepKey 'main'
    $fw = Get-CiHarnessStepSchedule -StepKey 'firewall'
    $script:ShellSched = Get-CiHarnessStepSchedule -StepKey 'shell'
    if ($script:CiYaml -match '(?ms)  windows-shell:.*') {
        $script:ShellYamlBlock = $Matches[0]
    } else {
        $script:ShellYamlBlock = ""
    }
}

Describe "ci.yml kiosk job vs plan schedule" {
    It "windows kiosk integration step timeout matches plan main step minutes" {
        if ($script:CiYaml -notmatch '(?ms)- name: windows kiosk integration\s+timeout-minutes:\s*(\d+)') {
            throw 'ci.yml: windows kiosk integration step not found'
        }
        [int]$Matches[1] | Should -Be $main.StepTimeoutMinutes
    }
    It "kiosk job timeout-minutes matches plan 161" {
        if ($script:CiYaml -notmatch '(?ms)windows-kiosk-integration:\s+.*?timeout-minutes:\s*(\d+)') {
            throw 'ci.yml: windows-kiosk-integration job not found'
        }
        [int]$Matches[1] | Should -Be ($main.StepTimeoutMinutes + $fw.StepTimeoutMinutes + 20 + 2)
    }
    It "kiosk job GAMECLUB_TEST_DATABASE uses Port=55432 not shared 5432 CI DB" {
        $block = if ($script:CiYaml -match '(?ms)windows-kiosk-integration:.*?windows-shell:') { $Matches[0] } else { $script:CiYaml }
        $block | Should -Match 'Port=55432'
        $block | Should -Not -Match 'Port=5432;Database=gameclub_test_ci'
    }
}

Describe "ci.yml shell job vs plan schedule" {
    It "windows shell job timeout-minutes matches plan 91" {
        if ($script:ShellYamlBlock -notmatch 'timeout-minutes:\s*(\d+)') {
            throw 'ci.yml: windows-shell job timeout not found'
        }
        [int]$Matches[1] | Should -Be $script:ShellSched.JobTimeoutMinutes
    }
    It "windows shell integration step timeout matches plan 79" {
        if ($script:ShellYamlBlock -notmatch '(?ms)- name: windows shell integration\s+timeout-minutes:\s*(\d+)') {
            throw 'ci.yml: windows shell integration step not found'
        }
        [int]$Matches[1] | Should -Be $script:ShellSched.StepTimeoutMinutes
    }
    It "shell job env uses Port=55432 not 5432 gameclub_test_ci" {
        $script:ShellYamlBlock | Should -Match 'Port=55432'
        $script:ShellYamlBlock | Should -Not -Match 'Port=5432;Database=gameclub_test_ci'
    }
}
