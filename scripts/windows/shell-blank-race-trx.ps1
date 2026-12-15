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

function Get-ShellBlankRaceTrxFirstUnitTestDetail {
    param(
        [Parameter(Mandatory = $true)]
        [string] $TrxPath
    )

    if (-not (Test-Path $TrxPath)) {
        return $null
    }

    try {
        [xml]$doc = Get-Content -Path $TrxPath -Raw
        $result = $doc.SelectSingleNode("//*[local-name()='UnitTestResult']")
        if ($null -eq $result) {
            return $null
        }

        $errorNode = $result.SelectSingleNode(".//*[local-name()='ErrorInfo']//*[local-name()='Message']")
        $errorMessage = if ($null -eq $errorNode) { "" } else { [string]$errorNode.InnerText }

        $outputParts = New-Object System.Collections.Generic.List[string]
        foreach ($node in $result.SelectNodes(".//*[local-name()='Output']//*")) {
            if (-not [string]::IsNullOrWhiteSpace($node.InnerText)) {
                $outputParts.Add($node.InnerText) | Out-Null
            }
        }

        $summaryOut = $doc.SelectSingleNode("//*[local-name()='ResultSummary']//*[local-name()='Output']//*[local-name()='StdOut']")
        if ($null -ne $summaryOut -and -not [string]::IsNullOrWhiteSpace($summaryOut.InnerText)) {
            $outputParts.Add($summaryOut.InnerText) | Out-Null
        }

        $trxRaw = [System.IO.File]::ReadAllText($TrxPath)

        return [ordered]@{
            outcome       = [string]$result.GetAttribute("outcome")
            errorMessage  = $errorMessage
            combinedText  = (($outputParts -join "`n") + "`n" + $trxRaw)
        }
    } catch {
        return $null
    }
}
