# Shared VSTest summary parse for shell-close-abort-stability-loop (net10 one-liner + net48 multi-line).
# Dot-source this file; do not execute it directly.

function Get-CloseAbortStabilitySummaryCounts {
    param(
        [Parameter(Mandatory = $true)]
        [string] $Text
    )

    if ($Text -match 'Passed!\s+- Failed:\s+(\d+),\s+Passed:\s+(\d+)' -or
        $Text -match 'Failed!\s+- Failed:\s+(\d+),\s+Passed:\s+(\d+)') {
        return [pscustomobject]@{
            Passed = [int]$Matches[2]
            Failed = [int]$Matches[1]
            Kind   = "oneliner"
        }
    }

    if ($Text -match '(?ms)Total tests:\s*\d+\s*.*?Passed:\s*(\d+)\s*.*?Failed:\s*(\d+)') {
        return [pscustomobject]@{
            Passed = [int]$Matches[1]
            Failed = [int]$Matches[2]
            Kind   = "multiline-PF"
        }
    }

    if ($Text -match '(?ms)Total tests:\s*\d+\s*.*?Failed:\s*(\d+)\s*.*?Passed:\s*(\d+)') {
        return [pscustomobject]@{
            Passed = [int]$Matches[2]
            Failed = [int]$Matches[1]
            Kind   = "multiline-FP"
        }
    }

    # net48 all-pass often omits the Failed: line. Accept Failed=0 only when Total == Passed.
    if ($Text -match '(?ms)Total tests:\s*(\d+)\s*.*?Passed:\s*(\d+)' -and
        $Text -notmatch '(?ms)Failed:\s*\d+') {
        $total = [int]$Matches[1]
        $passed = [int]$Matches[2]
        if ($total -eq $passed) {
            return [pscustomobject]@{
                Passed = $passed
                Failed = 0
                Kind   = "multiline-allpass-no-failed"
            }
        }

        throw ("STABILITY_PARSE_FAIL Total=$total Passed=$passed with no Failed: line (Total must equal Passed)")
    }

    throw "STABILITY_PARSE_FAIL could not parse summary"
}
