#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessSchedule.ps1")
    $script:CiYaml = Get-Content -Raw -LiteralPath (Join-Path $repoRoot ".github/workflows/ci.yml")
    $main = Get-CiHarnessStepSchedule -StepKey 'main'
    $fw = Get-CiHarnessStepSchedule -StepKey 'firewall'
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