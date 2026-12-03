#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessWallDeadmanMessage.ps1")
}

Describe "CI wall deadman marker" {
    It "formats behavioural marker with phase context" {
        $msg = New-CiWallDeadmanMarkerMessage -LastPhase "dotnet-test-net10-server" -WhenUtc ([datetime]::Parse("2026-01-01T00:00:00Z"))
        Test-CiWallDeadmanMarkerMessage -Message $msg | Should -Be $true
        $msg | Should -Match 'dotnet-test-net10-server'
    }
    It "rejects non-CI_WALL_DEADMAN markers (M-1 behavioural gate)" {
        Test-CiWallDeadmanMarkerMessage -Message "DEADMAN fired lastPhase=x" | Should -Be $false
    }
}
