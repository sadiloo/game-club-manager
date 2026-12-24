# /speckit.clarify — 058-selectable-install-path (**OPEN**)

**Feature dir**: `specs/058-selectable-install-path`  
**Spec**: `spec.md` § Clarifications — `BQ-1`..`BQ-10` recorded verbatim. Open items below are **not** answered.  
**Round**: first clarify. **STOP.** Do **not** run `plan`, `tasks`, `analyze`, or `implement`.  
**Rule**: these questions are for بن / صادق / `@Ui/Ux`. This agent does not choose an option.

**Open BUSINESS**: Q1, Q2.  
**Open PERSIAN UI COPY**: Q3, Q4.  
**TECHNICAL**: none that need an owner answer before `plan`.

---

## BUSINESS

### Q1. After uninstall, when kept Checkpoint data exists, is interactive `wpSelectDir` locked or editable?

**Tag**: BUSINESS

**Status**: OPEN

**Why this is not already locked**

- UI/UX §2.5.2 (authoritative for wizard pages): reinstall with kept pgdata (`GReinstallWithKeptPgData`) **shows** the dir page, **read-only**, locked to the previous data root, Browse disabled, with this note: `داده‌های قبلی چک‌پوینت در این پوشه نگه داشته شده‌اند، پس محل نصب قابل تغییر نیست.`
- **BQ-9**: reinstall after uninstall **at a new path** is a fresh install at the new path and leftover data at the old path stays untouched.
- **BQ-4** locks the dir page only on **Upgrade**, not after uninstall.
- If the interactive page is locked, a user cannot choose the new path that BQ-9 describes, except by silent `/DIR=`. If the page stays editable, UI/UX §2.5.2 is not followed.

**Options**

- **A)** Follow UI/UX §2.5.2 on interactive reinstall with kept data: show `wpSelectDir` read-only, locked to the previous root, Browse disabled, show the §2.5.2 note. **BQ-9** applies only when a new path is actually used (for example silent `/DIR=` after uninstall).
- **B)** After uninstall the product is not installed, so `wpSelectDir` stays editable. Same path + valid kept pgdata reuses that cluster (`AC-13`). A different path is **BQ-9** (fresh install; old path untouched). Do not show the §2.5.2 lock note.
- **C)** Owner names another interactive rule for this case.

---

### Q2. Reinstall after uninstall of a **legacy split** install (Program Files + ProgramData)

**Tag**: BUSINESS

**Status**: OPEN

**Why this is not already locked**

- Today, uninstall keeps `C:\ProgramData\Checkpoint\pgdata`. Reinstall detects that cluster and reuses it. Default dir is `C:\Program Files\Checkpoint\Server`.
- After this feature, a **fresh** default is `C:\Checkpoint` (`BQ-1`) and fresh installs put data under `{app}` (`BQ-2`).
- **BQ-3** covers **upgrade** of a still-installed legacy split layout. It does not cover uninstall then reinstall.
- **BQ-9** says a new path is a fresh install and leftovers stay untouched. Accepting the new default `C:\Checkpoint` after a legacy uninstall **is** a new path relative to Program Files / ProgramData. Treating that as fresh would leave the cafe database in ProgramData while the new server starts empty.
- UI/UX §2.5.2 says lock to “the previous data root”. Legacy data has no single `{app}` that contains both binaries and ProgramData.

**Options**

- **A)** Detect leftover valid ProgramData pgdata after a legacy uninstall. Treat reinstall as kept-data on the **legacy split layout** (data stays in `C:\ProgramData\Checkpoint`; binaries return to the previous Program Files locations). Do not start an empty database at `C:\Checkpoint`.
- **B)** Treat reinstall after legacy uninstall as a fresh install at the path the user (or default `C:\Checkpoint`) selects. Leave `C:\ProgramData\Checkpoint` completely untouched (**BQ-9** + **BQ-2**). The leftover cluster is not attached automatically.
- **C)** Owner names another rule (for example: reuse ProgramData only when the chosen path is the old Program Files root; any other path is B).

---

## PERSIAN UI COPY

### Q3. Fixed non-NTFS volume — which Persian sentence?

**Tag**: PERSIAN UI COPY

**Status**: OPEN

**Why this is not already locked**

- **BQ-7** requires rejecting removable/**non-NTFS** locations.
- Stage 0 **AC-17** lists non-NTFS among refused targets.
- UI/UX §3 has **13** rules. Row 6 rejects non-`DRIVE_FIXED` (flash / removable) with: `نصب روی فلش یا دیسک جداشدنی ممکن نیست. یک پوشه روی دیسک ثابت همین رایانه انتخاب کنید.`
- A **fixed** FAT32/exFAT volume can pass row 6. ACL hardening (`AC-15`) cannot run without NTFS. None of the 13 sentences names NTFS. Inventing a 14th sentence is forbidden.

**Options**

- **A)** Owner / `@Ui/Ux` supplies the exact Persian `mbError` sentence for a fixed non-NTFS volume. Silent `/DIR=` logs the same reason.
- **B)** Reuse UI/UX row 6 verbatim for fixed non-NTFS as well as removable drives. No new sentence.
- **C)** Reuse UI/UX row 10 verbatim (`نصاب نمی‌تواند در این پوشه بنویسد. پوشهٔ دیگری انتخاب کنید یا نصاب را با دسترسی مدیر اجرا کنید.`) when the volume cannot take the required ACLs. No new sentence.

---

### Q4. Junction / reparse install path — which Persian sentence?

**Tag**: PERSIAN UI COPY

**Status**: OPEN

**Why this is not already locked**

- Stage 0 **MI-24**: a junction/reparse install dir must be rejected so ACL hardening cannot be bypassed.
- UI/UX §3 does not mention junctions. None of the 13 sentences names a junction or reparse point. Inventing a sentence is forbidden.
- Interactive Next needs a user-visible `mbError`. Silent `/DIR=` needs a log reason.

**Options**

- **A)** Owner / `@Ui/Ux` supplies the exact Persian `mbError` sentence for a junction/reparse path.
- **B)** Reuse UI/UX row 10 verbatim when any path component is a reparse point. No new sentence.
- **C)** Reuse UI/UX row 5 verbatim (`نصب روی پوشهٔ شبکه ممکن نیست. یک پوشه روی دیسک همین رایانه انتخاب کنید.`) for reparse paths. No new sentence.

---

## TECHNICAL

None open for owner answer.

UI/UX already assigns these to develop; they will be decided in `plan` **after** Q1–Q4 lock:

- Exit code for upgrade `/DIR=` mismatch and for silent invalid `/DIR=`.
- Required free-space megabytes for rule 11 (keep the 120-character root limit unless develop must change only the number inside the existing row 9 sentence).
- Layout marker versus executable-relative discovery for Server/Shell/SetupCli.
- `DirExistsWarning=no`; LTR path field; FSI/PDI in messages.

---

## Stop condition

**Open clarify questions remain (Q1, Q2, Q3, Q4).**  
Push only `specs/058-selectable-install-path/spec.md` and `specs/058-selectable-install-path/clarify-questions.md`.  
**Do not** write `plan.md`, `tasks.md`, or `analyze.md`.  
**STOP before implement.** **NO PR.**
