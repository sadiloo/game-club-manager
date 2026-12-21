# AC-1..AC-3 / AC-5 / AC-7 — New-CheckpointRandomPassword behavioural proofs (ADJ-3, ADJ-4, ADJ-6).
# Throw-style (no Pester). Runs under Windows PowerShell 5.1 in windows-2022 installer CI.
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Import-Module (Join-Path $root "installer/tools/CheckpointInstall.Common.psm1") -Force

$script:Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ"
$script:Lower = "abcdefghijkmnopqrstuvwxyz"
$script:Digits = "23456789"
$script:Symbols = "!@#"
$script:Combined = $script:Upper + $script:Lower + $script:Digits + $script:Symbols
$script:Forbidden = [char[]]@(';', "'", '"', '=', ' ', '\', '^', '%', '&', '|', '<', '>', '`')
$script:SampleCount = 10000
$script:SampleLength = 32

function Test-PasswordClasses {
    param([string] $Password)
    $hasU = $false; $hasL = $false; $hasD = $false; $hasS = $false
    foreach ($ch in $Password.ToCharArray()) {
        if ($script:Upper.IndexOf($ch) -ge 0) { $hasU = $true }
        elseif ($script:Lower.IndexOf($ch) -ge 0) { $hasL = $true }
        elseif ($script:Digits.IndexOf($ch) -ge 0) { $hasD = $true }
        elseif ($script:Symbols.IndexOf($ch) -ge 0) { $hasS = $true }
        else { throw "CheckpointRandomPassword: unexpected char '$ch' (code $([int][char]$ch))" }
    }
    return [pscustomobject]@{ HasUpper = $hasU; HasLower = $hasL; HasDigit = $hasD; HasSymbol = $hasS }
}

function New-ZeroBytes {
    param([int] $Count)
    return New-Object byte[] $Count
}

function Get-PasswordByteBudget {
    param([int] $Length = 32)
    return (4 + ($Length - 4) + ($Length - 1))
}

# --- AC-2 length ---
foreach ($n in @(14, 24, 32)) {
    Clear-CheckpointRandomPasswordByteStream
    $p = New-CheckpointRandomPassword -Length $n
    if ($p.Length -ne $n) { throw "CheckpointRandomPassword: Length $n returned len=$($p.Length)" }
}
$threw = $false
try { Clear-CheckpointRandomPasswordByteStream; New-CheckpointRandomPassword -Length 13 | Out-Null } catch { $threw = $true }
if (-not $threw) { throw "CheckpointRandomPassword: Length 13 must throw (AC-2 / M-09c)" }
$threw = $false
try { Clear-CheckpointRandomPasswordByteStream; New-CheckpointRandomPassword -Length 0 | Out-Null } catch { $threw = $true }
if (-not $threw) { throw "CheckpointRandomPassword: Length 0 must throw" }

# --- ADJ-3 seam: unset → two calls differ; exhaustion throws ---
Clear-CheckpointRandomPasswordByteStream
$a = New-CheckpointRandomPassword -Length 32
$b = New-CheckpointRandomPassword -Length 32
if ($a -eq $b) { throw "CheckpointRandomPassword: two CSPRNG calls produced identical passwords (seam unset)" }
Set-CheckpointRandomPasswordByteStream -Bytes (New-ZeroBytes -Count 3)
$threw = $false
try { New-CheckpointRandomPassword -Length 32 | Out-Null } catch {
    $threw = $true
    if ($_.Exception.Message -notmatch 'exhausted') {
        throw "CheckpointRandomPassword: short seam must throw exhausted, got: $($_.Exception.Message)"
    }
}
if (-not $threw) { throw "CheckpointRandomPassword: short seam must throw (no silent weak RNG fallback)" }
Clear-CheckpointRandomPasswordByteStream

# --- Deterministic seam: identical passwords for identical streams (M-08 killer) ---
$budget = Get-PasswordByteBudget -Length 32
$zeros = New-ZeroBytes -Count $budget
Set-CheckpointRandomPasswordByteStream -Bytes $zeros
$expected = New-CheckpointRandomPassword -Length 32
Clear-CheckpointRandomPasswordByteStream
Set-CheckpointRandomPasswordByteStream -Bytes $zeros
$again = New-CheckpointRandomPassword -Length 32
Clear-CheckpointRandomPasswordByteStream
if ($expected -ne $again) { throw "CheckpointRandomPassword: identical seams must yield identical passwords" }
if ($expected.Length -ne 32) { throw "CheckpointRandomPassword: deterministic password length" }
$cls = Test-PasswordClasses -Password $expected
if (-not ($cls.HasUpper -and $cls.HasLower -and $cls.HasDigit -and $cls.HasSymbol)) {
    throw "CheckpointRandomPassword: deterministic zero-stream password missing a class"
}

# --- Fixed stream with no upper in combined draws (kills M-01 when guarantee dropped) ---
# Feed index 24 (first lower) for every unbiased draw by using byte=24 (accepted for all moduli used).
function New-ConstantByteStream {
    param([byte] $Value, [int] $Count)
    $buf = New-Object byte[] $Count
    for ($i = 0; $i -lt $Count; $i++) { $buf[$i] = $Value }
    return $buf
}
# Oversized stream so rejection mutants still have bytes.
$noUpperStream = New-ConstantByteStream -Value 24 -Count 400
Set-CheckpointRandomPasswordByteStream -Bytes $noUpperStream
$noUpperPwd = New-CheckpointRandomPassword -Length 32
Clear-CheckpointRandomPasswordByteStream
$cNoU = Test-PasswordClasses -Password $noUpperPwd
if (-not $cNoU.HasUpper) { throw "CheckpointRandomPassword: guaranteed upper missing on fixed non-upper-fill stream (M-01)" }
if (-not $cNoU.HasLower) { throw "CheckpointRandomPassword: expected lower on byte=24 stream" }

# Digit-only-ish stream for M-03: byte=0 always → digit class slot gets '2'; still has digit.
# Symbol miss stream: use byte=0; symbol alphabet[0]='!'. For M-04 kill we need a stream that
# yields no symbol when guarantee is dropped. Use combined index that is never symbol: byte=0 → 'A'.
$setNoSymbol = New-ConstantByteStream -Value 0 -Count 400
Set-CheckpointRandomPasswordByteStream -Bytes $setNoSymbol
$pwdZ = New-CheckpointRandomPassword -Length 32
Clear-CheckpointRandomPasswordByteStream
$cZ = Test-PasswordClasses -Password $pwdZ
if (-not $cZ.HasSymbol) { throw "CheckpointRandomPassword: guaranteed symbol missing on zero stream (M-04)" }
if (-not $cZ.HasDigit) { throw "CheckpointRandomPassword: guaranteed digit missing on zero stream (M-03)" }
if (-not $cZ.HasLower) { throw "CheckpointRandomPassword: guaranteed lower missing on zero stream (M-02)" }

# --- AC-1 / ADJ-4: >=10k Length 32, all four classes; bias; position ---
Clear-CheckpointRandomPasswordByteStream
$N = $script:Combined.Length
$biasFirst = 256 % $N
if ($biasFirst -le 0) { throw "CheckpointRandomPassword: unexpected biasFirst=$biasFirst for N=$N" }
$freq = New-Object int[] $N
$posIsDigit = New-Object int[] $script:SampleLength
$posIsSymbol = New-Object int[] $script:SampleLength
# For each class, count hits per index (is char of that class)
$posUpper = New-Object int[] $script:SampleLength
$posLower = New-Object int[] $script:SampleLength
$posDigit = New-Object int[] $script:SampleLength
$posSymbol = New-Object int[] $script:SampleLength
$miss = 0
for ($s = 0; $s -lt $script:SampleCount; $s++) {
    $pwd = New-CheckpointRandomPassword -Length $script:SampleLength
    if ($pwd.Length -ne $script:SampleLength) {
        throw "CheckpointRandomPassword: sample len $($pwd.Length) != $($script:SampleLength)"
    }
    $c = Test-PasswordClasses -Password $pwd
    if (-not ($c.HasUpper -and $c.HasLower -and $c.HasDigit -and $c.HasSymbol)) {
        $miss++
        throw ("CheckpointRandomPassword: AC-1 class miss at sample {0}: U={1} L={2} D={3} S={4} pwd-fingerprint-len={5}" -f `
            $s, $c.HasUpper, $c.HasLower, $c.HasDigit, $c.HasSymbol, $pwd.Length)
    }
    $chars = $pwd.ToCharArray()
    for ($i = 0; $i -lt $chars.Length; $i++) {
        $ch = $chars[$i]
        $idx = $script:Combined.IndexOf($ch)
        if ($idx -lt 0) { throw "CheckpointRandomPassword: char not in combined alphabet" }
        $freq[$idx]++
        foreach ($bad in $script:Forbidden) {
            if ($ch -eq $bad) { throw "CheckpointRandomPassword: forbidden char '$bad' in sample (AC-5 / M-10)" }
        }
        if ($script:Upper.IndexOf($ch) -ge 0) { $posUpper[$i]++ }
        if ($script:Lower.IndexOf($ch) -ge 0) { $posLower[$i]++ }
        if ($script:Digits.IndexOf($ch) -ge 0) { $posDigit[$i]++; $posIsDigit[$i]++ }
        if ($script:Symbols.IndexOf($ch) -ge 0) { $posSymbol[$i]++; $posIsSymbol[$i]++ }
    }
}
if ($miss -ne 0) { throw "CheckpointRandomPassword: class misses=$miss" }

# Bias ratio: mean freq of first (256%N) alphabet chars vs rest; fail if > 1.10 (old ~1.25)
$sumFirst = 0
for ($i = 0; $i -lt $biasFirst; $i++) { $sumFirst += $freq[$i] }
$sumRest = 0
for ($i = $biasFirst; $i -lt $N; $i++) { $sumRest += $freq[$i] }
$meanFirst = $sumFirst / [double]$biasFirst
$meanRest = $sumRest / [double]($N - $biasFirst)
$ratio = $meanFirst / $meanRest
Write-Host ("CheckpointRandomPassword: bias ratio first {0} vs rest = {1:N6} (fail > 1.10)" -f $biasFirst, $ratio)
if ($ratio -gt 1.10) {
    throw ("CheckpointRandomPassword: bias ratio {0:N6} > 1.10 (M-07a / modulo bias)" -f $ratio)
}

# Position pin: any class at a fixed index in > 50% of samples → fail (M-05)
$pinLimit = [int](0.5 * $script:SampleCount)
function Assert-NotPinned {
    param([string] $Label, [int[]] $Arr)
    for ($i = 0; $i -lt $Arr.Length; $i++) {
        if ($Arr[$i] -gt $pinLimit) {
            throw ("CheckpointRandomPassword: class {0} pinned at index {1} in {2}/{3} samples (>50%) (M-05/M-06)" -f `
                $Label, $i, $Arr[$i], $script:SampleCount)
        }
    }
}
Assert-NotPinned -Label "upper" -Arr $posUpper
Assert-NotPinned -Label "lower" -Arr $posLower
Assert-NotPinned -Label "digit" -Arr $posDigit
Assert-NotPinned -Label "symbol" -Arr $posSymbol

# Per-position chi-square for digits and symbols (uniform across positions).
function Assert-PositionChiSquare {
    param([string] $Label, [int[]] $Counts, [double] $Critical)
    $total = 0
    foreach ($v in $Counts) { $total += $v }
    if ($total -le 0) { throw "CheckpointRandomPassword: chi-square $Label total=0" }
    $expected = $total / [double]$Counts.Length
    $chi = 0.0
    foreach ($v in $Counts) {
        $diff = $v - $expected
        $chi += ($diff * $diff) / $expected
    }
    Write-Host ("CheckpointRandomPassword: chi-square {0} = {1:N3} (df={2}, critical={3})" -f $Label, $chi, ($Counts.Length - 1), $Critical)
    # df=31; chi-square critical for p=1e-6 is ~74.7 (approx). Use 80 as conservative bound.
    if ($chi -gt $Critical) {
        throw ("CheckpointRandomPassword: chi-square {0}={1:N3} exceeds critical {2} (M-06)" -f $Label, $chi, $Critical)
    }
}
# Critical value chi2(df=31, p=1e-6) ≈ 74.74; document FP < 1e-6. Use 80 margin.
Assert-PositionChiSquare -Label "digit" -Counts $posIsDigit -Critical 80
Assert-PositionChiSquare -Label "symbol" -Counts $posIsSymbol -Critical 80

# --- AC-5 Password= round-trip (server-postinstall.ps1:140 shape) ---
Clear-CheckpointRandomPasswordByteStream
$dbPwd = New-CheckpointRandomPassword -Length 32
$conn = "Host=127.0.0.1;Port=5433;Database=checkpoint;Username=postgres;Password=$dbPwd"
$parsed = ($conn -split "Password=")[1].Split(';')[0]
if ($parsed -ne $dbPwd) {
    throw "CheckpointRandomPassword: Password= round-trip failed (AC-5); parsed='$parsed'"
}

# --- M-07b deterministic rejection boundary ---
# For modulus 60, limit=240. Correct rejects b=240 and consumes next; mutant accepting 240 differs.
function New-PasswordWithStream {
    param([byte[]] $Bytes, [int] $Length = 32)
    Clear-CheckpointRandomPasswordByteStream
    Set-CheckpointRandomPasswordByteStream -Bytes $Bytes
    try {
        return New-CheckpointRandomPassword -Length $Length
    } finally {
        Clear-CheckpointRandomPasswordByteStream
    }
}
$limit60 = [int]([Math]::Floor(256.0 / 60) * 60)  # 240
if ($limit60 -ne 240) { throw "CheckpointRandomPassword: expected limit60=240 got $limit60" }
# Stream: enough zeros for first draws, then inject 240 before a fill/FY draw is hard to place.
# Instead compare password from stream that includes a lone 240 early in fill section vs one without:
# Build stream A: all zeros (accepted).
# Build stream B: zeros but with 240 inserted at offset 4 (first fill byte) followed by 0.
# Correct B: rejects 240, uses following 0 → same as A for that index → may still differ later offsets.
# Better assertion: stream that starts with 240 for first class draw (upper mod 24).
# limit24 = floor(256/24)*24 = 240. Byte 240 rejected for upper; next byte 5 → upper[5].
# Mutant with -le limit accepts 240 → 240%24=0 → upper[0]. Different char.
$streamReject = New-Object byte[] 400
for ($i = 0; $i -lt 400; $i++) { $streamReject[$i] = 0 }
$streamReject[0] = 240
$streamReject[1] = 5
$pwdReject = New-PasswordWithStream -Bytes $streamReject -Length 32
$streamAcceptMut = New-Object byte[] 400
for ($i = 0; $i -lt 400; $i++) { $streamAcceptMut[$i] = 0 }
$streamAcceptMut[0] = 5  # what correct uses after rejecting 240
$pwdAfter = New-PasswordWithStream -Bytes $streamAcceptMut -Length 32
# Correct path with [240,5,...] should match [5,...] for the first upper pick then same subsequent zeros
# → passwords equal. If mutant used b -le limit and accepted 240, first upper differs → passwords differ from $pwdAfter.
if ($pwdReject -ne $pwdAfter) {
    throw "CheckpointRandomPassword: rejection of byte=limit failed (M-07b); reject-path and skip-path passwords differ"
}

Write-Host "CheckpointRandomPassword: ok samples=$($script:SampleCount) biasRatio=$([string]::Format('{0:N4}', $ratio))"
)
