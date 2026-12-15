# Single named merge-base for PR diff checks (R8).
$ErrorActionPreference = "Stop"
$script:CI_HARNESS_PR_MERGE_BASE = '0af6267abfe993dccb9369e08ddf2e0fd16df162'

function Get-CiHarnessPrMergeBaseCommit {
    return $script:CI_HARNESS_PR_MERGE_BASE
}
