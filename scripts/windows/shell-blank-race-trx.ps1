function Get-ShellBlankRaceTrxCounters {
    param(
        [Parameter(Mandatory = $true)]
        [string] $TrxPath,
        [switch] $UseLegacyXPath
    )

    if (-not (Test-Path $TrxPath)) {
        return $null
    }

    try {
        [xml]$doc = Get-Content -Path $TrxPath -Raw
        $xpath = if ($UseLegacyXPath) { "//Counters" } else { "//*[local-name()='Counters']" }
        $node = $doc.SelectSingleNode($xpath)
        if ($null -eq $node) {
            return $null
        }

        return [ordered]@{
            executed = [int]$node.GetAttribute("executed")
            total    = [int]$node.GetAttribute("total")
            passed   = [int]$node.GetAttribute("passed")
            failed   = [int]$node.GetAttribute("failed")
        }
    } catch {
        return $null
    }
}

function Get-ShellBlankRaceTrxExecutedCount {
    param(
        [Parameter(Mandatory = $true)]
        [string] $TrxPath
    )

    $counters = Get-ShellBlankRaceTrxCounters -TrxPath $TrxPath
    if ($null -eq $counters) {
        return 0
    }

    return [int]$counters.executed
}
