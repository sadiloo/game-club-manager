# /speckit.clarify — 057-first-run-setup-and-clean-installer (**RESOLVED**)

**Feature dir**: `specs/057-first-run-setup-and-clean-installer`  
**Spec**: `spec.md` § Clarifications — BQ-1..BQ-6, Q1, Q2, localhost-only message, and T1..T10 recorded verbatim.  
**Round**: clarify complete. This file remains the question roster. Answers are recorded verbatim in `spec.md`.  
**Lock**: `@Ui/Ux` locked copy via بن, `ask-wpy2zo`, `2026-12-24 03:09 UTC+3:30`.

**0 open clarify questions.** Stage 1 continues through `plan` → `tasks` → `analyze`. **STOP before implement.**

---

## BUSINESS

None open. BQ-1..BQ-6 close the Stage 0 business list and UI-spec items ب-۱, ب-۲, and ب-۵.

---

## TECHNICAL

None open. **T1..T10 approved as written.**

- **T1.** Already-completed setup returns **409** (`setup_already_done`). Non-loopback setup returns **403**. UI spec §1.10 uses 409 for the race banner. BQ-6 uses 403 for non-loopback.
- **T2.** Setup uses one DB transaction, `pg_advisory_xact_lock` with a new constant, then re-checks `operator_users` count inside the lock. Precedent: `OperatorShiftCloseService` and `OperatorMemberServices`.
- **T3.** `canSetupHere` is `LocalOpenSessionsController.IsLoopbackAddress(Connection.RemoteIpAddress, allowAnonymousNull: false)`. `Host` and `X-Forwarded-For` are ignored. The server does not enable forwarded-headers middleware.
- **T4.** Anonymous allow-lists gain exact paths `/api/operator/setup/status` and `/api/operator/setup` in `OperatorAuthorizationMiddleware` and `ApiKeyMiddleware`. Status stays anonymous even after setup is finished.
- **T5.** Secondary folder is stored in one new single-row table via one migration named after spec `057`. On save, the server writes `C:\ProgramData\Checkpoint\config\backup-settings.json` (tests may override the path). `backup-daily.ps1` reads that file when `-SecondaryBackupDir` is omitted. An explicit `-SecondaryBackupDir` argument still wins, so current B-3 flag tests keep working. The scheduled task stays 09:00 Tehran / SYSTEM. The server does not re-register the task on save (service identity is LocalSystem, but file read avoids an admin task rewrite).
- **T6.** `/ACCOUNTS=` keeps the current three-account JSON, including optional `secondaryBackupDir`, so B1 / B3 / B4 / B13 stay compatible. Interactive install and silent install without `/ACCOUNTS=` pass an accounts path that does not exist; the accounts phase writes `server.json` without `InitialUsers` and does not require three accounts.
- **T7.** Development and `gameclub_test_*` keep seeding `manager`/`1234` and `operator`/`1111`. First-run tests use a host that starts with zero users.
- **T8.** New operator routes are added to `openapi.json`. `OpenApiOperatorRoutesDriftTests` stays the drift guard. Setup routes use `"security": []`.
- **T9.** `.iss` files: UTF-8 without BOM + LF. Edited `.ps1` / `.psm1` files that contain Persian: UTF-8 with BOM.
- **T10.** Windows `windows-2022 installer` acceptance adds: (1) interactive clean install Next → Install with no account/backup pages; (2) silent 0-user install without `/ACCOUNTS=`, then status + loopback setup + login; (3) existing `/ACCOUNTS=` silent legs, invalid `/ACCOUNTS=` exit 132, and upgrade default-PIN preservation. The leg-table SHA pin is updated with the new legs.

---

## PERSIAN UI COPY

### Q1. First-install welcome sentence after account pages are removed

**Tag**: PERSIAN UI COPY

**Status**: RESOLVED

**Answer (`@Ui/Ux` locked copy via بن, `ask-wpy2zo`, `2026-12-24 03:09 UTC+3:30`): Q1 = C**

**`Q1` (`installer/server/ServerWizard.inc.iss:1100` — Option C, exact locked copy):**
`این برنامه سرور چک‌پوینت، پایگاه داده و پنجرهٔ پیشخوان را روی این رایانه نصب می‌کند. پس از پایان نصب، در اولین اجرای پنل روی همین رایانه، حساب‌های مدیر و اپراتور را می‌سازید.`

**Options** (historical)

- **A)** Leave the current welcome sentence unchanged.
- **B)** Keep only the first existing sentence and delete the second sentence, adding no new words.
- **C)** Owner supplies the exact replacement welcome sentence. ← **LOCKED**

### Q2. Install-guide sentence that an empty initial-user list fails install

**Tag**: PERSIAN UI COPY

**Status**: RESOLVED

**Answer (`@Ui/Ux` locked copy via بن, `ask-wpy2zo`, `2026-12-24 03:09 UTC+3:30`): Q2 = C**

**`Q2` (`docs/install/server-install.fa.md:39` — Option C, exact locked copy):**
`سرور نصب‌شده هرگز رمزهای پیش‌فرض ۱۲۳۴/۱۱۱۱ نمی‌سازد. در نصب تازه بدون /ACCOUNTS= (با فهرست کاربران خالی)، سرور در حالت راه‌اندازی اولیه بالا می‌آید تا در اولین اجرای پنل (/operator) روی خود رایانهٔ سرور، حساب‌های مدیر و اپراتور را بسازید. اگر /ACCOUNTS= با فهرست کاربر داده شود، باید دست‌کم یک مدیر (Manager) داشته باشد و نقش فقط با نام پذیرفته می‌شود (Owner، Manager، Operator؛ عددهایی مثل 0 رد می‌شوند).`

**Options** (historical)

- **A)** Leave `docs/install/server-install.fa.md:39` unchanged.
- **B)** Delete only the existing clause `و فهرست خالی یعنی شکست نصب` and add no new words.
- **C)** Owner supplies the exact replacement paragraph. ← **LOCKED**

### Localhost-only message in `#firstRunSetup`

**Tag**: PERSIAN UI COPY

**Status**: RESOLVED (confirmed verbatim)

`راه‌اندازی اولیه فقط از خود رایانهٔ سرور قابل انجام است. پنل را روی رایانهٔ سرور باز کنید و حساب‌ها را بسازید.`

---

## Stop condition

**0 open clarify questions.** Stage 1 `plan` / `tasks` / `analyze` follow. **STOP before implement.**
