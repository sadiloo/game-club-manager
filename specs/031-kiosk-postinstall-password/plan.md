# Implementation Plan: Kiosk postinstall — `New-CheckpointRandomPassword` complexity defect

**Branch**: `cursor/kiosk-postinstall-password` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/031-kiosk-postinstall-password/spec.md` (AC-1..AC-9, M-01..M-12; **0 open business questions**). Locked criteria sha256 `78c69df01894cc40042442b575f9de286a61e8ab9addf323f1578f46379312ea`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/031-kiosk-postinstall-password`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `cc05470f1c92c45339d929208c46e0c29b24de53`.

**Clarify**: **0 open business questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

Fix the **real installer product defect** where `New-CheckpointRandomPassword` (`CheckpointInstall.Common.psm1:158-168`) draws each of N characters independently via `$chars[$b % $chars.Length]` with **no class guarantee**. On windows-2022 (complexity enabled) this yields intermittent `InvalidPasswordException` from `Set-LocalUser` / `New-LocalUser` in `kiosk-postinstall.ps1:44`/`:47`, aborting Setup with exit **150** (CI: PR #121 run `50758840792`, job `156632907988`, B-5 pending-prep). Stage 3 rewrites the shared generator to (1) place one guaranteed char from each of four safe class alphabets, (2) fill the remainder with unbiased rejection-sampled CSPRNG indices, (3) Fisher–Yates-shuffle positions with CSPRNG indices, (4) expose a fixed-byte-stream test seam for deterministic RED→GREEN, and (5) keep alphabet net.exe / connection-string safe, PS 5.1-compatible, BOM-preserving, and non-logging. Sibling `server-postinstall.ps1:149` is covered by the shared fix. **Full Product Mutant Gate** M-01..M-12 + exact-SHA 5/5 CI incl. B-5/B-7.

## Technical context

| Item | Value |
| --- | --- |
| Language | Windows PowerShell 5.1 (`.ps1` / `.psm1`) |
| Primary product file | `installer/tools/CheckpointInstall.Common.psm1` (`New-CheckpointRandomPassword` `:158-168`, export `:496`) |
| Optional product file | `installer/tools/kiosk-postinstall.ps1` (call site `:38` Length 32; `:44`/`:47` LocalAccounts; `:52`/`:54` net.exe; fingerprint `:140-143`; test hooks `:13-18`) |
| Sibling (verify, prefer 0 edit) | `installer/tools/server-postinstall.ps1:140` Password= parse; `:149` generator; `:300` connection string |
| Testing | New/extended `installer/tests/**` (box-side statistical + deterministic seam; Windows-only LocalAccounts ≥200); existing static/encoding/exit-code tests; optional `installer/tools/acceptance/**` for stream capture |
| Target | windows-2022 installer acceptance (B-5, B-7) + box-side installer tests |
| Constraints | No GetInt32 / ternary / `??`; no regenerate-until-success; no regex-as-behavioural-proof; no fake-green; no password logging; UTF-8 BOM on non-ASCII touched scripts |
| Gate profile | Full Product Mutant Gate (0 survivors M-01..M-12) + deterministic + statistical RED→GREEN + Windows ≥200 + 5/5 PR CI |
| Scale | 1 function rewrite + test seam + new Pester coverage; optional tiny kiosk-postinstall pin |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / PO | **0 open** | Implement AC text as locked |
| Classification | REAL INSTALLER PRODUCT DEFECT | Stage 3 edits product generator in Common; not harness-only |
| Min Length | **14** (documented); default 24; kiosk/server 32 | Throw below 14; do not change call-site lengths |
| Alphabet | Measured Length **60** on base; Stage 3 uses explicit class alphabets + safe symbol set | Keep `!@#` (already safe) unless extending within AC-5 exclusions |
| RNG seam | Required for deterministic proof | Injectable GetBytes / byte provider; default = live CSPRNG |
| Lane 2 | Overlap 0 | Never touch repo-root `tests/**` / `src/**` / `.github/**` |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence installer allow-list + specs | PASS |
| TDD / fail-capable; RED before GREEN planned | PASS |
| Product defect → installer product fix | PASS |
| No fake-green / no regenerate-until-success / no regex-as-proof | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/031-kiosk-postinstall-password/
├── spec.md       # Feature spec + clarify (0 business Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
installer/tools/
├── CheckpointInstall.Common.psm1   # EDIT New-CheckpointRandomPassword + RNG seam (+ export if new helpers)
└── kiosk-postinstall.ps1           # OPTIONAL EDIT only if call-site/leakage/length pin required

installer/tests/
├── <new> CheckpointRandomPassword.Tests.ps1   # PREFERRED: deterministic seam, ≥10k class/bias, length, alphabet
├── <new or extend> WindowsLocalUserPassword.Tests.ps1  # Windows-only ≥200 New/Set-LocalUser (skip non-Windows)
├── PowerShell51InstallerStatic.Tests.ps1      # VERIFY still green (no new ??/ternary/GetInt32)
├── NoPwshInstaller.Tests.ps1                  # VERIFY
├── StagedPayloadEncoding.Tests.ps1            # VERIFY / keep BOM on touched files
├── PostinstallPhaseExitCodes.Tests.ps1        # VERIFY exit 150 unchanged
└── KioskInstallStatic.Tests.ps1               # VERIFY; optional leakage/fingerprint pins

installer/tools/acceptance/                    # ONLY IF NEEDED for stream-capture harness around kiosk-postinstall
└── (optional small helper — prefer existing CHECKPOINT_INTERNAL_TEST_HOOKS region)

installer/ci/
├── checkpoint-setup-exit-codes.ps1            # VERIFY only — do not change 150
└── Test-StagedPayloadEncoding.ps1             # VERIFY only
```

**Forbidden**: `src/**`, repo-root `tests/**`, `.github/**`, `scripts/**` (unless justified+approved), other `specs/**` dirs, `New-CheckpointRandomSecret` behaviour change, hard-coded passwords, plain-registry DefaultPassword.

**Structure decision**: Put the entire behavioural fix inside `New-CheckpointRandomPassword` in `CheckpointInstall.Common.psm1` so both kiosk and server consumers inherit it. Prefer a new focused test file under `installer/tests/` for AC-1..AC-3/AC-5 proofs. Keep `kiosk-postinstall.ps1` unchanged unless a leakage harness or Length pin truly requires a one-line edit. Do **not** edit `server-postinstall.ps1` for the fix itself.

---

## Detailed design

### 1. AC-1 / AC-2 — Guaranteed complexity + length

**Today** (`CheckpointInstall.Common.psm1:158-168`):

```powershell
function New-CheckpointRandomPassword {
    param([int] $Length = 24)
    $chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#"
    $bytes = New-Object byte[] $Length
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $sb = New-Object System.Text.StringBuilder
    foreach ($b in $bytes) {
        [void]$sb.Append($chars[$b % $chars.Length])
    }
    return $sb.ToString()
}
```

**Target algorithm** (normative behaviour; Stage 3 may factor helpers):

1. If `$Length -lt 14` → throw (documented minimum).
2. Define four class alphabets (printable ASCII; symbols ⊆ safe set; baseline symbols `!@#`):
   - Upper: same ambiguity-reduced set as today (`A–Z` minus `I,O`)
   - Lower: same as today (`a–z` minus `l`)
   - Digit: `23456789` (keep excluding `0,1` for ambiguity — consistent with base)
   - Symbol: `!@#` (safe; may extend only within AC-5 exclusions)
3. Combined fill alphabet = concatenation of the four (order fixed/documented).
4. Allocate `[char[]]` of size `$Length`.
5. Place one uniformly chosen char from each class into four slots (indices chosen after shuffle — see §2).
6. Fill remaining slots from the combined alphabet via **rejection sampling** (see §2).
7. Fisher–Yates shuffle the full array using CSPRNG indices (see §2).
8. Return `-join` / StringBuilder of the array — length must equal `$Length`.

**M-01..M-04**: Dropping any guaranteed class char → AC-1 red.  
**M-09**: Length±1 / ignore Length → AC-2 red.  
**M-12**: Kiosk call site Length &lt; minimum or reverting call to a non-guaranteed path → red.

### 2. AC-3 — CSPRNG + rejection sampling + Fisher–Yates + test seam

**Rejection sampling** (no `GetInt32` — PS 5.1 / .NET Framework constraint):

- Draw bytes from CSPRNG (or injected seam).
- For alphabet size `N`, accept byte `b` only if `b -lt ([math]::Floor(256 / N) * N)`; else redraw. Index = `b % N` on accepted bytes only.
- Same pattern for Fisher–Yates swap index over remaining range `j ∈ [i, Length)`.

**Test seam** (required):

- Prefer an optional script/module-scoped injectable, e.g. a scriptblock or object with `GetBytes([byte[]])` used instead of `RandomNumberGenerator.Create()` when set by tests; **default unset → live CSPRNG**.
- Seam must be usable from `installer/tests/**` without shipping a “test mode” that weakens production passwords when unset.
- Deterministic RED on **preserved old algorithm** (test helper copy of base `% Length` path OR temporary mutation under mutant protocol) with a fixed stream that yields no digit/symbol.
- Deterministic GREEN: same stream through fixed generator still yields all four classes (because guarantees + shuffle dominate).

**Bias proof**: frequency / chi-square over large sample; old path shows ~5/4 enrichment of first `256 % N` chars; fixed path must not.

**M-05**: skip shuffle → fixed positions detectable.  
**M-06**: biased shuffle (swap with random over full range / off-by-one `j`) → position/bias tests red.  
**M-07**: modulo instead of rejection → bias returns.  
**M-08**: `Get-Random` / `System.Random` → AC-3 red.

**PS 5.1**: no `RandomNumberGenerator.GetInt32`, no ternary, no `??` / `?.`. Dispose RNG via `using`-equivalent `try/finally` if Create() is used — optional hygiene.

### 3. AC-4 — Real Windows acceptance

1. **Windows-only** test under `installer/tests/` (skip/exit 0 on non-Windows, matching `KioskTrustFileAcl.Tests.ps1` pattern):
   - Ensure complexity policy is in force (or document that windows-2022 runners already enable it — do **not** disable policy).
   - Create throwaway local user; loop ≥200 times: generate password → `Set-LocalUser` (or recreate) → assert no `InvalidPasswordException`.
   - Cleanup user in `finally`.
2. RED proof on Windows: apply a known weak password from the old algorithm / fixed stream → expect `InvalidPasswordException`.
3. CI: B-5 (first + second install / `Set-LocalUser` path + pending-prep) and B-7 green on exact SHA — no workflow edits (`.github/**` forbidden).

### 4. AC-5 — Alphabet safety

- Assert every generated char ∈ allowed sets; assert none of `; ' " =` space `\ ^ % & | < >` `` ` ``.
- Server round-trip: fixture that builds `Password=$pwd` connection-string fragment and parses with the same split used at `server-postinstall.ps1:140` (`-split "Password="` then `.Split(';')[0]`) recovers `$pwd` exactly.
- **M-10**: adding `;` or `"` to alphabet → AC-5 red.

### 5. AC-6 — No leakage

- Capture stdout/stderr (and any transcript path the harness already uses) around a kiosk-postinstall invocation under `CHECKPOINT_INTERNAL_TEST_HOOKS` **or** a focused unit that runs the user-setup fragment with a known password from the seam.
- Assert the plaintext password string is **absent** from all captured streams; fingerprint line (`:143`) may remain and must **not** equal the plaintext.
- Do not add new `Write-Host`/`Write-Error` of the password.
- **M-11**: log/Write-Host password → AC-6 red.
- Prefer **0** edit to `kiosk-postinstall.ps1` if existing fingerprint-only logging already satisfies AC-6 and tests can inject/observe without product changes.

### 6. AC-7 / AC-8 / AC-9 — Compat, encoding, regression

- Run `PowerShell51InstallerStatic.Tests.ps1` + `NoPwshInstaller.Tests.ps1` after edits.
- Preserve UTF-8 **with BOM** on `CheckpointInstall.Common.psm1` (and `kiosk-postinstall.ps1` if touched). Re-run `StagedPayloadEncoding.Tests.ps1` / `Test-StagedPayloadEncoding.ps1` against staged tools after staging in CI (Stage 3 uses existing ci-installer path — no `.github/**` edit).
- Do not change `checkpoint-setup-exit-codes.ps1:19` (= 150). Existing installer tests remain green.
- **M-12**: kiosk Length lowered below minimum / old generator restored at call site → red.

### 7. Required RED→GREEN proof (criteria §5)

| Proof | How |
| --- | --- |
| Deterministic class-miss RED | Fixed byte stream + old `% N` algorithm → password fails four-class check; on Windows → `InvalidPasswordException` |
| Statistical RED | ≥10,000 old-algorithm samples → nonzero class-miss rate (~19% missing ≥1 class) + modulo bias detectable |
| Deterministic GREEN | Same seam/tests against fixed generator → all classes; Windows apply succeeds |
| Statistical GREEN | ≥10,000 fixed-generator samples → 0 class misses; bias of old magnitude gone; positions not pinned |
| CI GREEN | Exact SHA: 5/5 PR checks; windows-2022 installer B-5 + B-7 |

Evidence (commands, run/job ids, outputs) recorded in Stage 3 verification artifact / bot store as parent requires — not in Stage 1.

### 8. Mutants (Stage 3 empirical — product code)

| Mutant | Intent | Kill via |
| --- | --- | --- |
| M-01 | Drop guaranteed upper | AC-1 ≥10k / class assert |
| M-02 | Drop guaranteed lower | AC-1 |
| M-03 | Drop guaranteed digit | AC-1 |
| M-04 | Drop guaranteed symbol | AC-1 |
| M-05 | Skip shuffle (fixed positions) | Position histogram / not-pinned assert |
| M-06 | Biased shuffle (full-range / off-by-one j) | Position/bias tests |
| M-07 | Modulo instead of rejection | Frequency ~5/4 bias detect |
| M-08 | Get-Random / System.Random | AC-3 CSPRNG assert / behavioural hook |
| M-09 | Length±1 / ignore Length | AC-2 |
| M-10 | Unsafe symbol (`;` / `"`) in alphabet | AC-5 |
| M-11 | Log/Write-Host password in kiosk-postinstall | AC-6 stream capture |
| M-12 | Kiosk Length below min / revert to old generator | AC-2 / AC-1 call-site pin |

Zero surviving **product** mutants required.

### 9. Forbidden fixes (must not appear in Stage 3)

- Retry `Set-LocalUser`/`New-LocalUser` or regenerate until success; generate-then-validate loop as substitute for guaranteed classes.
- Regex/source-text tests as sole proof of behaviour.
- Fake-green: exit-code rewrite, skip B-5/B-7, catch `InvalidPasswordException`, disable password policy.
- Sleeps/timeout bumps; hard-coded/reused passwords; plain-registry `DefaultPassword`; logging the password.

---

## Risks / mitigations

| Risk | Mitigation |
| --- | --- |
| Seam accidentally weakens production RNG | Default path = live CSPRNG; tests set seam explicitly; mutant M-08 watches for Get-Random |
| Shuffle/rejection implemented with PS7 APIs | AC-7 static tests; write under 5.1 dialect from the start |
| BOM stripped on save | Keep UTF-8 BOM; AC-8 / StagedPayloadEncoding |
| Over-editing kiosk-postinstall | Prefer Common-only fix; touch kiosk only for M-11/M-12 pins if needed |
| Lane 2 collision | Distinct specs dir; installer-only fence |
| Statistical flake on bias test | Use large N (≥10k) and threshold that catches 5/4 magnitude, not tiny noise |

## Stage 3 / Stage 1 boundary

| Stage 1 (this commit) | Stage 3 (after implement GO) |
| --- | --- |
| `specs/031-kiosk-postinstall-password/{spec,plan,tasks,analyze}.md` only | `installer/tools/CheckpointInstall.Common.psm1` (+ optional kiosk-postinstall) + `installer/tests/**` (+ optional acceptance) + specs updates |
| Push branch; **NO PR** | Implement PR after parent GO; full mutant gate + CI |

## Implementation order (preview — details in tasks.md)

1. Gate: implement approval + fence confirm.
2. RED: deterministic seam + statistical class/bias tests against old algorithm; Windows weak-password RED; length/alphabet skeletons.
3. GREEN: rewrite `New-CheckpointRandomPassword` + seam; make class/length/bias GREEN.
4. Windows ≥200 LocalAccounts GREEN; leakage capture; static/encoding/exit-150 verify.
5. Mutants M-01..M-12 empirical kills; B-5/B-7 + 5/5 CI on exact SHA.
)
