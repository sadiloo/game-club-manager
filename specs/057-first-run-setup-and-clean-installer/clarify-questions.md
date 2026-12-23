# /speckit.clarify — 057-first-run-setup-and-clean-installer (**OPEN**)

**Feature dir**: `specs/057-first-run-setup-and-clean-installer`  
**Spec**: `spec.md` § Clarifications — BQ-1..BQ-6 recorded verbatim.  
**Round**: clarify stopped. **2 open questions.**  
**STOP before `plan`.** Do not write `plan.md`, `tasks.md`, or `analyze.md` until Q1 and Q2 are answered.

Locked sources already used, and not re-asked:

- BQ-1..BQ-6 from the Stage 1 brief
- `@Ui/Ux` panel copy, taken verbatim, except the phone/LAN note replaced by BQ-6
- Live `e59b7d4c` behaviour named in `spec.md`

---

## BUSINESS

None open. BQ-1..BQ-6 close the Stage 0 business list and UI-spec items ب-۱, ب-۲, and ب-۵.

---

## TECHNICAL

None open. These are locked here as technical defaults and will be copied into `plan.md` after Q1 and Q2 are answered:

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

**Status**: OPEN

Live `ServerWizard.inc.iss:1100` sets the first-install welcome body to:

`این برنامه سرور چک‌پوینت، پایگاه داده و پنجرهٔ پیشخوان را روی این رایانه نصب می‌کند. در چند مرحلهٔ بعد، حساب‌های مدیر و اپراتور را با رمز تازه می‌سازید.`

After BQ-5 the later steps no longer create those accounts. The UI spec and BQ-1..BQ-6 do not give a replacement welcome sentence. Stage 1 must not invent Persian copy.

**Options**

- **A)** Leave the current welcome sentence unchanged.
- **B)** Keep only the first existing sentence and delete the second sentence, adding no new words: `این برنامه سرور چک‌پوینت، پایگاه داده و پنجرهٔ پیشخوان را روی این رایانه نصب می‌کند.`
- **C)** Owner supplies the exact replacement welcome sentence.

### Q2. Install-guide sentence that an empty initial-user list fails install

**Tag**: PERSIAN UI COPY

**Status**: OPEN

Shipped guide `docs/install/server-install.fa.md:39` (copied to `{app}\docs` by `CheckpointServer.iss:65`) says:

`سرور نصب‌شده هرگز رمزهای پیش‌فرض ۱۲۳۴/۱۱۱۱ نمی‌سازد: فهرست کاربران اولیه باید دست‌کم یک مدیر (Manager) داشته باشد، نقش فقط با نام پذیرفته می‌شود (`Owner`، `Manager`، `Operator`؛ عددهایی مثل `0` رد می‌شوند) و فهرست خالی یعنی شکست نصب.`

After BQ-5, a clean install with empty `InitialUsers` starts in 0-user setup mode. The last clause is then false. The UI spec and BQ-1..BQ-6 do not give replacement guide copy. The guide also does not tell the owner to open `/operator` on the server machine.

**Options**

- **A)** Leave `docs/install/server-install.fa.md:39` unchanged.
- **B)** Delete only the existing clause `و فهرست خالی یعنی شکست نصب` and add no new words.
- **C)** Owner supplies the exact replacement paragraph, including any first-run instruction that `/operator` must be opened on the server machine.

---

## Stop condition

**2 open clarify questions (Q1, Q2).**  
**STOP before `plan`.**  
`plan.md`, `tasks.md`, and `analyze.md` are not written in this round.
