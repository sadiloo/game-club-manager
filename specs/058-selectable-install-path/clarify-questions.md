# /speckit.clarify — 058-selectable-install-path (**RESOLVED**)

**Feature dir**: `specs/058-selectable-install-path`  
**Spec**: `spec.md` § Clarifications — `BQ-1`..`BQ-10`, updated `BQ-10`, and `Q1`..`Q4` recorded verbatim.  
**Round**: clarify complete. This file remains the question roster. Answers are recorded verbatim in `spec.md`.  
**Lock**: 2026-12-24 via بن / صادق / `@Ui/Ux`. UI/UX spec **v1.2** sha256 `48fcbf806bc1ddd6367b42b2a1628ee8815a3273a1133725d9f961502b5ba385`.

**0 open clarify questions.** Stage 1 continues through `plan` → `tasks` → `analyze`. **STOP before implement.**

---

## BUSINESS

### Q1. After uninstall, when kept Checkpoint data exists, is interactive `wpSelectDir` locked or editable?

**Tag**: BUSINESS

**Status**: RESOLVED

**Answer (2026-12-24 via بن / صادق / `@Ui/Ux`): Q1 = B**

**`Q1 → B` (verbatim):** چون بعد از Uninstall محصول نصب نیست، `wpSelectDir` در نصب مجدد تعاملی قابل ویرایش بماند (اگر کاربر همان مسیر قبلی با `pgdata` سالم را نگه دارد، از دادهٔ موجود استفادهٔ مجدد شود طبق `AC-13`؛ و اگر مسیر جدید خالی انتخاب کند، نصب تازه طبق `BQ-9` انجام شود و دیتای پوشهٔ قبلی دست‌نخورده بماند). اسپک Ui/Ux `v1.2` (بند ۲.۵ و معیار ۱۱) با همین تصمیم همگام شده است.

**Options** (historical)

- **A)** Follow the withdrawn v1.0 §2.5.2 lock.
- **B)** After uninstall, `wpSelectDir` stays editable. Same path + valid kept pgdata reuses that cluster (`AC-13`). A different empty path is `BQ-9`. ← **LOCKED**
- **C)** Owner names another interactive rule.

### Q2. Reinstall after uninstall of a **legacy split** install (Program Files + ProgramData)

**Tag**: BUSINESS

**Status**: RESOLVED

**Answer (2026-12-24 via بن / صادق / `@Ui/Ux`): Q2 = B**

**`Q2 → B` (verbatim):** در نصب مجدد بعد از Uninstallِ یک نصب قدیمی split (`Program Files` + `ProgramData`)، نصب تازه در مسیر انتخابی/پیش‌فرض `C:\Checkpoint` انجام شود و `C:\ProgramData\Checkpoint` دست‌نخورده بماند (هرجا اپلکیشن تازه نصب می‌شود، منبع همان‌جاست و هیچ نصب تازه‌ای مخفیانه به `ProgramData` وصل نمی‌شود).

**Options** (historical)

- **A)** Reuse leftover ProgramData on the legacy split layout.
- **B)** Fresh install at the chosen/default path; leave `C:\ProgramData\Checkpoint` untouched. ← **LOCKED**
- **C)** Owner names another rule.

---

## PERSIAN UI COPY

### Q3. Fixed non-NTFS volume — which Persian sentence?

**Tag**: PERSIAN UI COPY

**Status**: RESOLVED

**Answer (2026-12-24 via بن / صادق / `@Ui/Ux`): Q3 = A** (UI/UX v1.2 row 7ب)

**`mbError`:** `درایو ⁨X:⁩ با فرمت ⁨NTFS⁩ نیست و برای ذخیرهٔ پایگاه دادهٔ چک‌پوینت مناسب نیست. یک پوشه روی درایو ⁨NTFS⁩ انتخاب کنید (مثل درایو ⁨C:⁩).`

**Silent log:** `درایو X: با فرمت NTFS نیست.` (or `non-NTFS drive X:`)

**Options** (historical)

- **A)** Owner / `@Ui/Ux` supplies the exact Persian sentence. ← **LOCKED**
- **B)** Reuse row 6.
- **C)** Reuse row 10.

### Q4. Junction / reparse install path — which Persian sentence?

**Tag**: PERSIAN UI COPY

**Status**: RESOLVED

**Answer (2026-12-24 via بن / صادق / `@Ui/Ux`): Q4 = A** (UI/UX v1.2 row 9ب, `MI-24`)

**`mbError`:** `این مسیر به‌جای پوشهٔ واقعی، به پوشهٔ دیگری وصل شده است و برای نصب پذیرفته نمی‌شود. یک پوشهٔ معمولی روی دیسک همین رایانه انتخاب کنید، مثل ⁨D:\Checkpoint⁩.`

**Silent log:** `مسیر انتخابی پیوند سیستمی (junction/symlink) است.` (or `reparse point rejected`)

**Options** (historical)

- **A)** Owner / `@Ui/Ux` supplies the exact Persian sentence. ← **LOCKED**
- **B)** Reuse row 10.
- **C)** Reuse row 5.

---

## TECHNICAL

None open for owner answer. Develop-owned choices are locked in `plan.md`:

- **T1.** Silent invalid `/DIR=` exits **145**. Upgrade `/DIR=` mismatch exits **146**.
- **T2.** Rule 11 required free space is **2048** MB. Root length stays **120**.
- **T3.** Layout discovery uses `{dataRoot}\config\install-layout.json` plus executable-relative `{app}\Server` → parent `{app}`. Existing env / `Checkpoint:ProgramDataRoot` overrides stay for tests. Fresh installs never attach leftover ProgramData (`Q2=B`).
- **T4.** `DirExistsWarning=no`; `AllowUNCPath=no`; `AllowNetworkDrive=no`; `AllowRootDirectory=no`; `UsePreviousAppDir=yes`; `AppendDefaultDirName=no`.
- **T5.** `WizardForm.DirEdit.BiDiMode := bdLeftToRight`.
- **T6.** FSI/PDI written as `#$2068` / `#$2069` in Inno.

Updated **BQ-10** (`t2256s8177`) is recorded in `spec.md` and follows UI/UX v1.2 §4ب.

---

## Stop condition

**0 open clarify questions.** Stage 1 `plan` / `tasks` / `analyze` follow. **STOP before implement.**
