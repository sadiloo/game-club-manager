# Feature Specification: Kiosk postinstall — `New-CheckpointRandomPassword` complexity defect

**Feature Branch**: `cursor/kiosk-postinstall-password` (git); SpecKit dir `specs/031-kiosk-postinstall-password`

**Created**: 2026-12-21

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Specs committed + pushed; **NO PR**.

**Input**: Locked Criteria (`/cursor/stores/bot/kiosk-postinstall-password/criteria.md`, sha256 `78c69df01894cc40042442b575f9de286a61e8ab9addf323f1578f46379312ea`) — classification, root-cause proof, file fence, **AC-1..AC-9**, **M-01..M-12** verbatim. Lane 1 Stage 1 Spec Kit ONLY. CI evidence: PR #121 run `50758840792`, job `156632907988` (windows-2022 installer), B-5 kiosk setup exit 150 (pending-prep) — `InvalidPasswordException` on `Set-LocalUser`.

**Base commit (Stage 1 branch root)**: `cc05470f1c92c45339d929208c46e0c29b24de53` (`main`, merge of PR #120).

**Scope fence (Stage 3 — REAL INSTALLER PRODUCT DEFECT)**:
- **Allow**:
  - Product: `installer/tools/CheckpointInstall.Common.psm1` (required — `New-CheckpointRandomPassword`); optionally `installer/tools/kiosk-postinstall.ps1` only if a call-site / leakage / length pin needs it
  - Tests: `installer/tests/**`; `installer/tools/acceptance/**` only if needed for stream-capture / B-5 wiring
  - Specs: `specs/031-kiosk-postinstall-password/**`
- **Forbidden**:
  - **0** `src/**`, **0** `tests/**` (repo-root tests, incl. `tests/GameClub.Kiosk.Core.Tests/**`), **0** `.github/**`, **0** `scripts/**` unless plan-justified and approved
  - **0** overlap with Lane 2 (different specs dir; Lane 2 does not touch `installer/**`)
  - No regenerate-until-`Set-LocalUser`-succeeds / generate-then-validate loops as a substitute for guaranteed classes
  - No regex/source-text tests as behavioural proof of complexity / unbiased draw / shuffle
  - No fake-green: harness exit rewrite, skipping B-5/B-7, catching `InvalidPasswordException`, disabling password policy on the runner
  - No sleeps/timeout bumps; no hard-coded/reused passwords; no plain-registry `DefaultPassword` or logging the password value
  - No PS7-only APIs/syntax (`RandomNumberGenerator.GetInt32`, ternary `?:`, `??`, `?.`, `ForEach-Object -Parallel`, `pwsh`)

**Product / UX**: No operator-facing wizard or UI change. The kiosk account password is machine-generated, never shown to a human, and stored for autologon in LSA (existing `Set-CheckpointWinlogonAutoLogonPassword`). Failure today aborts kiosk postinstall → Setup exit **150**. Classification = **REAL INSTALLER PRODUCT DEFECT** (shared password generator fails Windows complexity with non-zero probability).

**Stage 3 Gate Profile**:
- **Full Product Mutant Gate**: 0 surviving product mutants `M-01..M-12`
- Deterministic fixed-byte-stream RED→GREEN + statistical ≥10,000-sample RED→GREEN
- Real Windows `New-LocalUser`/`Set-LocalUser` ≥200 generated passwords with complexity enforced, 0 `InvalidPasswordException`
- PS 5.1 compatibility (`PowerShell51InstallerStatic` + `NoPwshInstaller` green); UTF-8 BOM + `Test-StagedPayloadEncoding` on staged payload
- Exact-SHA **5/5 green** `pull_request` CI including `windows-2022 installer` (**B-5** and **B-7**)

---

## Goal

Make every output of `New-CheckpointRandomPassword` meet Windows local-account password complexity (≥1 upper, ≥1 lower, ≥1 digit, ≥1 safe symbol) with CSPRNG draws, rejection sampling (no modulo bias), and an unbiased shuffle of guaranteed-class positions — so kiosk postinstall `Set-LocalUser` / `New-LocalUser` (and the `net.exe` fallback) never fail with `InvalidPasswordException` / complexity rejection, while keeping alphabet connection-string- and `net.exe`-safe, never leaking the password to logs, remaining PowerShell 5.1-compatible, and preserving exit-150 / B-5 fingerprint contracts.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `cc05470f1c92c45339d929208c46e0c29b24de53` |
| Criteria hash | **PASS** — sha256 `78c69df01894cc40042442b575f9de286a61e8ab9addf323f1578f46379312ea` |
| Feature dir | **PASS** — `specs/031-kiosk-postinstall-password` |
| Git branch | **PASS** — `cursor/kiosk-postinstall-password` |
| Goal already met on base? | **NO** — `New-CheckpointRandomPassword` still independent `$b % $chars.Length` draws with **no** class guarantee (`CheckpointInstall.Common.psm1:158-168`) |
| Lane 2 overlap | **PASS** — Stage 3 allow-list is `installer/**` + this specs dir only; **0** `tests/GameClub.Kiosk.Core.Tests/**` |
| PO / business decisions | **PASS** — criteria: **none**; password never shown to a human |

### Observed `main` (`cc05470f`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Classification | **REAL INSTALLER PRODUCT DEFECT** — CI B-5 `InvalidPasswordException` on `Set-LocalUser`; generator has no class guarantee |
| Generator body | `CheckpointInstall.Common.psm1:158-168` — `New-CheckpointRandomPassword`; default `-Length 24`; alphabet string then `RandomNumberGenerator.Create().GetBytes` + `$chars[$b % $chars.Length]` |
| Alphabet (measured) | Literal length **60** = 24 upper (`A–Z` minus `I,O`) + 25 lower (`a–z` minus `l`) + 8 digits (`23456789`) + 3 symbols (`!@#`). Criteria commentary said “59 / 24 L”; **repo Length is 60** — defect mechanism unchanged (no class guarantee + modulo bias). Bias: `256 % 60 = 16` → first 16 alphabet chars drawn ~5/4 as often as the rest |
| CSPRNG | Source is `System.Security.Cryptography.RandomNumberGenerator` (`:162`); object not disposed (minor). No injectable byte-stream seam on base |
| Kiosk consumer | `kiosk-postinstall.ps1:38` — `New-CheckpointRandomPassword -Length 32`; `:44` `Set-LocalUser` (existing user); `:47` `New-LocalUser` (new user); `:52`/`:54` `net.exe user … $password` fallback |
| CI line drift | Criteria log cited staged `:38` `Set-LocalUser`; on `cc05470f` that call is `:44` (same exposure) |
| Server consumer | `server-postinstall.ps1:149` — same generator `-Length 32` for Postgres DB password; `:140` parses `Password=`…`;` from connection string; `:300` builds `Password=$dbPassword` |
| Out of scope | `New-CheckpointRandomSecret` (`:68-73`) — base64, not a Windows password; `KioskTrustFileAcl.Tests.ps1:14` fixed `"P@ssw0rd!"+8 hex` — not a product defect |
| Exit 150 | `installer/ci/checkpoint-setup-exit-codes.ps1:19` — `$script:CheckpointSetupExitFailKioskPostinstall = 150`; kiosk-postinstall aborts via that constant (`:16`, `:101`, `:136`) |
| Leakage surface today | `:73` logs exception message only (not the password); `:140-143` logs **SHA256 fingerprint** + length (B-5 compare); comment `:144` “Never log password” |
| Test hooks | `:13-18` `CHECKPOINT_INTERNAL_TEST_HOOKS` / `CHECKPOINT_KIOSK_POSTINSTALL_FAIL` early-exit region |
| Encoding | `CheckpointInstall.Common.psm1`, `kiosk-postinstall.ps1`, `server-postinstall.ps1` are **UTF-8 with BOM** (`file`); `Test-StagedPayloadEncoding.ps1` enforces BOM-or-ASCII + PS 5.1 parse on staged tools |
| PS 5.1 static | `PowerShell51InstallerStatic.Tests.ps1` bans `??`, `?.`, ternary AST, `ForEach-Object -Parallel`, `utf8NoBOM`; `NoPwshInstaller.Tests.ps1` bans `\bpwsh\b` under `installer/` |
| Export | `Export-ModuleMember` includes `"New-CheckpointRandomPassword"` (`:496`) |
| B-5 / B-7 | `Invoke-B5-KioskInstall.ps1` asserts fingerprint line + length ≥ 24 + second-install fingerprint differs; `Invoke-B7-KioskUpgrade.ps1` upgrade path — both must stay green |

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open business / product / UI questions.**

Rationale: Locked `criteria.md` states **PO / business decision needed: none** (password is machine-generated, never shown to a human; autologon stores it in LSA). AC-1..AC-9 and M-01..M-12 fully specify guaranteed classes, length rules, CSPRNG + rejection sampling + Fisher–Yates, Windows acceptance, alphabet safety, no leakage, PS 5.1, encoding, regression/exit-150, RED→GREEN proof, and forbidden fixes. No operator-facing copy, UX, pricing, or policy choice is introduced.

Technical locks taken from criteria (not PO questions):
- Documented minimum `Length` = **14** (throws below); default remains **24**; kiosk + server call sites stay **32**.
- Safe symbol set remains printable ASCII excluding `; ' " =` space `\ ^ % & | < >` and backtick; current `!@#` is already compliant and is the baseline set (Stage 3 may keep or carefully extend within the exclusion list).
- Alphabet length discrepancy (criteria “59” vs measured **60**) is a criteria-commentary arithmetic slip; Stage 3 uses measured `$chars.Length` and unbiased rejection sampling against the fixed alphabet — not a product ambiguity.

No `clarify-questions.md` produced. No `[NEEDS CLARIFICATION]` markers remain. Proceed to `/speckit.plan`.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-CLASS** | Independent draws; no class guaranteed → Windows complexity fail (~0.15% no digit+symbol; ~20% missing ≥1 of 4 classes at len 60) | **AC-1** / **M-01..M-04** — guarantee ≥1 of each of 4 classes every output |
| **G-BIAS** | `$b % Length` modulo bias (~5/4 on first `256%N` chars) | **AC-3** / **M-07** — rejection sampling (or equivalent); no modulo bias of old magnitude |
| **G-POS** | Guaranteed chars must not sit at fixed indices | **AC-3** / **M-05** / **M-06** — unbiased Fisher–Yates using CSPRNG indices |
| **G-LEN** | Call sites must keep length; short Length must throw | **AC-2** / **M-09** / **M-12** — exact Length; min 14; kiosk stays 32 |
| **G-RNG** | Must stay CSPRNG; no Get-Random / System.Random / GUID | **AC-3** / **M-08** |
| **G-SAFE** | Alphabet must stay net.exe / connection-string / quoting safe | **AC-5** / **M-10** |
| **G-LEAK** | Password must never appear in streams/logs | **AC-6** / **M-11** |
| **G-PS51** | Must run on Windows PowerShell 5.1 | **AC-7** |
| **G-BOM** | Touched `.ps1`/`.psm1` with non-ASCII → UTF-8 BOM; staged encoding check | **AC-8** |
| **G-REG** | Existing installer tests + exit 150 unchanged | **AC-9** |
| **G-WIN** | Real Windows acceptance + B-5/B-7 | **AC-4** |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Generator always meets Windows complexity (Priority: P1)

As the kiosk installer, every password produced by `New-CheckpointRandomPassword` MUST contain ≥1 upper, ≥1 lower, ≥1 digit, and ≥1 symbol from the fixed safe ASCII symbol set, with output length exactly equal to the requested `Length`. Short `Length` (< 14) MUST throw. Default remains 24; kiosk call site remains 32.

**Why this priority**: Direct product fix for CI/`InvalidPasswordException` (**AC-1**, **AC-2**).

**Independent Test**: Under PS 5.1 semantics, generate ≥10,000 passwords and assert all four classes in each (behavioural, not source regex). Length boundary tests: exact Length; Length &lt; 14 throws. Mutants M-01..M-04, M-09.

**Acceptance Scenarios**:

1. **Given** the fixed generator, **When** ≥10,000 passwords are generated at Length 32, **Then** every sample has ≥1 upper, ≥1 lower, ≥1 digit, ≥1 safe symbol (**AC-1**).
2. **Given** `-Length N` with N ≥ 14, **When** a password is generated, **Then** the string length equals N exactly (**AC-2**).
3. **Given** `-Length` &lt; 14, **When** called, **Then** the function throws (**AC-2**).
4. **Given** mutants that drop a guaranteed class char, **When** AC-1 coverage runs, **Then** the test fails (**M-01..M-04**).

---

### User Story 2 — CSPRNG, unbiased draws, shuffled positions (Priority: P1)

As a security-minded maintainer, all randomness MUST come from `System.Security.Cryptography.RandomNumberGenerator` (no `Get-Random` / `System.Random` / GUID). Index selection MUST use rejection sampling (or equivalent) with no modulo bias of the old ~5/4 magnitude. Positions of the four guaranteed-class characters MUST be randomized by an unbiased Fisher–Yates shuffle drawing CSPRNG indices (not pinned to fixed positions).

**Why this priority**: Criteria secondary defect + anti-pattern mutants (**AC-3**, **M-05..M-08**).

**Independent Test**: Deterministic fixed-byte-stream seam proves class-miss on **old** algorithm and class-pass on **fixed**; chi-square/frequency over a large sample shows no old-magnitude bias; position histogram of guaranteed chars is not concentrated on fixed indices.

**Acceptance Scenarios**:

1. **Given** a fixed byte stream that makes the old `% Length` path emit a password with no digit/symbol, **When** class checks run, **Then** RED on base / GREEN on fixed generator (**AC-1**, **AC-3**, RED→GREEN §1).
2. **Given** ≥10,000 samples of the old generator, **When** class-miss and bias stats are computed, **Then** class misses and ~5/4 bias are observed (**RED statistical**).
3. **Given** the fixed generator, **When** the same stats run, **Then** zero class misses and no old-magnitude bias; guaranteed chars are not position-pinned (**GREEN**, **M-05..M-07**).
4. **Given** a mutant replacing CSPRNG with `Get-Random`/`System.Random`, **When** AC-3 coverage runs, **Then** it fails (**M-08**).

---

### User Story 3 — Real Windows local-user acceptance (Priority: P1)

As CI on windows-2022 with password complexity enabled, kiosk-postinstall MUST create/update `CheckpointKiosk` via `New-LocalUser`/`Set-LocalUser` without `InvalidPasswordException`. A dedicated Windows test MUST call `New-LocalUser`/`Set-LocalUser` with ≥200 freshly generated passwords (throwaway user, cleaned up) with 0 complexity failures. B-5 (including second install / `Set-LocalUser` path) and B-7 MUST be green on the exact Stage 3 SHA.

**Why this priority**: Proves the product fix under real Windows policy (**AC-4**).

**Independent Test**: Windows-only Pester/acceptance using generated passwords against LocalAccounts; full installer acceptance B-5 + B-7.

**Acceptance Scenarios**:

1. **Given** complexity policy enabled, **When** ≥200 passwords from the fixed generator are applied via `New-LocalUser`/`Set-LocalUser`, **Then** 0 `InvalidPasswordException` (**AC-4**).
2. **Given** the fixed byte-stream weak password (old algorithm), **When** `Set-LocalUser`/`New-LocalUser` runs under complexity, **Then** `InvalidPasswordException` (RED proof still holds) (**§5 RED**).
3. **Given** Stage 3 SHA, **When** `windows-2022 installer` CI runs, **Then** B-5 and B-7 are green (**AC-4**, **AC-9**).

---

### User Story 4 — Alphabet safety + no leakage + PS 5.1 + encoding (Priority: P1)

As server and kiosk install paths, generated passwords MUST use only printable ASCII from a safe alphabet (exclude `; ' " =` space `\ ^ % & | < >` and backtick) so server DB passwords still round-trip through `server-postinstall.ps1` `Password=` parsing (`:140`) and `net.exe` args remain intact (**AC-5**, **AC-6**). The password MUST never appear in stdout/stderr/Inno log/transcript/exception messages/watchdog logs. Generator and call sites MUST remain Windows PowerShell 5.1 compatible (**AC-7**). Any touched `.ps1`/`.psm1` with non-ASCII MUST be UTF-8 with BOM; `Test-StagedPayloadEncoding` MUST pass (**AC-8**). Existing `installer/tests/*.Tests.ps1` stay green; exit-150 contract unchanged (**AC-9**).

**Why this priority**: Sibling consumers + security/compat invariants.

**Independent Test**: Alphabet membership asserts; connection-string round-trip fixture; stream-capture of kiosk-postinstall via test-hook harness asserting generated value absent; `PowerShell51InstallerStatic` + `NoPwshInstaller`; staged encoding checker; PostinstallPhaseExitCodes / KioskInstallStatic exit-150 pins.

**Acceptance Scenarios**:

1. **Given** generated passwords, **When** alphabet membership is checked, **Then** no unsafe symbol appears (**AC-5**, **M-10**).
2. **Given** a kiosk-postinstall run under the test-hook harness with stream capture, **When** logs are scanned, **Then** the generated plaintext password is absent (**AC-6**, **M-11**).
3. **Given** touched installer tools, **When** PS 5.1 static + NoPwsh tests run, **Then** green (**AC-7**).
4. **Given** staged tools payload, **When** `Test-StagedPayloadEncoding` runs, **Then** BOM/ASCII + parse OK; `kiosk-postinstall.ps1` keeps BOM (**AC-8**).
5. **Given** a mutant that logs/`Write-Host`s the password, or lowers kiosk Length below minimum / reverts to old generator, **When** coverage runs, **Then** fail (**M-11**, **M-12**).

---

### Edge Cases

- Length exactly 14 (minimum): still fits four guaranteed class chars + fill; all classes present.
- Length 24 (default) and 32 (kiosk/server): unchanged call-site lengths.
- Existing local user path (`Set-LocalUser` `:44`) vs new user (`New-LocalUser` `:47`) vs `net.exe` fallback (`:52`/`:54`) — all consume the same generated string; must not regress.
- Second B-5 install must still get a **different** fingerprint (new random password each install) while both passwords are complexity-valid.
- Upgrade server path that reuses existing `Password=` must remain untouched; only fresh `New-CheckpointRandomPassword` outputs are constrained by the new alphabet rules.
- RNG dispose: optional improvement if Stage 3 touches the Create()/GetBytes path; not required to kill M-01..M-12 if behaviour is otherwise correct.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `New-CheckpointRandomPassword` MUST guarantee ≥1 upper, ≥1 lower, ≥1 digit, and ≥1 symbol from the fixed safe ASCII symbol set in every output (**AC-1**).
- **FR-002**: Output length MUST equal requested `Length` exactly; `Length` &lt; 14 MUST throw; default 24; kiosk/server call sites remain 32 (**AC-2**).
- **FR-003**: All randomness MUST use `System.Security.Cryptography.RandomNumberGenerator`; index selection MUST be unbiased (rejection sampling or equivalent); guaranteed-class positions MUST be Fisher–Yates-shuffled with CSPRNG indices (**AC-3**).
- **FR-004**: Product MUST expose a test seam for injecting a fixed byte stream into the generator’s random draws (product-path code) so deterministic RED/GREEN proofs are possible without mocking Windows policy (**AC-3**, RED→GREEN).
- **FR-005**: On windows-2022 with complexity enabled, ≥200 generated passwords MUST succeed on `New-LocalUser`/`Set-LocalUser` (throwaway user cleaned up); B-5 and B-7 MUST be green on the exact Stage 3 SHA (**AC-4**).
- **FR-006**: Alphabet MUST be printable ASCII only and MUST exclude unsafe characters for net.exe args, connection strings, and cmd/Inno quoting; server `Password=` round-trip MUST remain valid (**AC-5**).
- **FR-007**: The plaintext password MUST never appear in stdout/stderr/Inno log/transcript/exception messages/watchdog logs; fingerprint-only logging may remain (**AC-6**).
- **FR-008**: Generator and call sites MUST run on Windows PowerShell 5.1 (no `GetInt32`, ternary, `??`, `?.`, `-Parallel`, `pwsh`) (**AC-7**).
- **FR-009**: Touched `.ps1`/`.psm1` with non-ASCII MUST be UTF-8 with BOM; `Test-StagedPayloadEncoding` MUST pass on the staged payload (**AC-8**).
- **FR-010**: All existing `installer/tests/*.Tests.ps1` MUST stay green; exit-150 / `checkpoint-setup-exit-codes.ps1` contract MUST stay unchanged (**AC-9**).
- **FR-011**: Stage 3 MUST kill product mutants **M-01..M-12** (0 survivors on product code).
- **FR-012**: Stage 3 file fence MUST be `installer/**` (named allow-list) + `specs/031-kiosk-postinstall-password/**` only; **0** `src/**`, **0** repo-root `tests/**`, **0** `.github/**`, **0** Lane 2 overlap.
- **FR-013**: Forbidden fixes MUST NOT be used: regenerate-until-success / generate-then-validate as substitute for guaranteed classes; regex-as-behavioural-proof; fake-green; sleeps/timeout bumps; hard-coded/reused passwords; plain-registry `DefaultPassword` or logging the password.

### Key Entities

- **Password alphabet**: Fixed printable-ASCII sets (upper / lower / digit / symbol) with documented unsafe exclusions.
- **Generated password**: Length-N string used by kiosk local account + server DB password; never logged in plaintext; fingerprint (SHA256) may be logged.
- **RNG test seam**: Injectable byte source for deterministic proofs; default production path remains live CSPRNG.
- **Exit contract**: `CheckpointSetupExitFailKioskPostinstall = 150` unchanged.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: ≥10,000 generated passwords under PS 5.1 semantics → 100% have all four classes (**AC-1**).
- **SC-002**: Deterministic fixed-byte-stream proof RED on base algorithm, GREEN on fixed; statistical RED→GREEN recorded (**§5**).
- **SC-003**: ≥200 real Windows `New-LocalUser`/`Set-LocalUser` applies → 0 `InvalidPasswordException` (**AC-4**).
- **SC-004**: Exact Stage 3 SHA → 5/5 `pull_request` CI green including windows-2022 installer B-5 and B-7 (**AC-4**, **AC-9**).
- **SC-005**: 0 surviving product mutants M-01..M-12 (**FR-011**).
- **SC-006**: Stream-capture leakage test finds 0 plaintext password hits; PS 5.1 static + encoding green (**AC-6..AC-8**).

## Assumptions

- Windows password complexity (“must meet complexity requirements”) remains enabled on windows-2022 runners and typical domain/GPO kiosk hosts (as in the failing CI evidence).
- Autologon continues to use LSA via existing `Set-CheckpointWinlogonAutoLogonPassword`; Stage 3 does not reintroduce plain `DefaultPassword` in registry.
- `New-CheckpointRandomSecret` stays out of scope.
- Fixing the shared generator is sufficient for `server-postinstall.ps1:149`; editing server-postinstall is not required unless AC-5 round-trip proof needs a fixture that already lives elsewhere.
- Lane 2 does not modify `installer/**`; specs dirs differ → overlap 0.
)
