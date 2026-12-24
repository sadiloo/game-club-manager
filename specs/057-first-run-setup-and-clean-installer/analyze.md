# /speckit.analyze — First-run setup and clean installer (`specs/057-first-run-setup-and-clean-installer`)

**Date:** 2026-12-23  
**Inputs:** `spec.md`, `clarify-questions.md`, `plan.md`, `tasks.md`  
**Clarify lock:** **0 open**; BQ-1..BQ-6; Q1=C; Q2=C; T1..T10 approved (`@Ui/Ux` via بن, `ask-wpy2zo`, `2026-12-24 03:09 UTC+3:30`)  
**Base:** `e59b7d4c4b92cfe3b5d4555db996f2a925fb98cd`  
**Stage 0 sha256:** `e1eb221092ce90efe07e5d205e82949d5497efe22e461f431939f87ea1b580df`  
**UI/UX sha256:** `a61392ced6b1fdd0fa071a1fc53a7ce5e07ff7e542bf95b60f01c1cf700ef108`  
**Verdict:** **PASS** — Stage 1 complete (`specify` + `clarify` + `plan` + `tasks` + `analyze`); **STOP before implement**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks match the Stage 1 brief, locked BQ-1..BQ-6, locked Q1/Q2 Persian copy, approved T1..T10, UI spec panel copy, AC-1..AC-14, the BQ-6 localhost-only AC, and mutants M-1..M-19. Live `e59b7d4c` still creates installer account/backup pages, still requires three postinstall accounts, and still throws when an installed server has no `InitialUsers`. Stage 3 will start that server in 0-user setup mode, add loopback-only first-run setup, move the secondary backup folder to Manager/Owner Settings, and prove the change with behavioural HTTP, jsdom, seed, backup-daily, and Windows installer acceptance tests.

Stage 1 fence is **`specs/057-first-run-setup-and-clean-installer/**` only**. Planned Stage 3 allow-list includes installer, server, panel, tests, Windows acceptance scripts, and `docs/install/server-install.fa.md`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | UI spec used `setupRequired` and `POST /api/operator/setup/first-run` | **Accepted** — BQ-6 locks `needsSetup` / `canSetupHere` and `POST /api/operator/setup` |
| A2 | LOW | UI spec §1.3 phone/LAN security note conflicts with BQ-6 | **Accepted** — note omitted; LAN clients see the BQ-6 sentence |
| A3 | LOW | `OpenApiOperatorRoutesDriftTests` allows empty security only for login/logout | **Accepted** — T8 / T036 extend that exception to the two setup routes |
| A4 | LOW | `DatabaseSeedInitialUsersValidationTests` currently expects empty `InitialUsers` to throw | **Accepted** — T011 updates those two facts to the new 0-user success rule; other refusal facts stay |
| A5 | LOW | `Install-ServerSetup` always passes `/ACCOUNTS=` | **Accepted** — new B057 legs do not use that helper; B1 keeps it |
| A6 | LOW | `installer/README.md:38` still documents the old empty-list refuse | **Accepted** — T066 updates the English sentence; Q2 locks the Persian guide |
| A7 | LOW | Advisory constant `884_2003` is a plan choice | **Accepted** — live locks are `884_2001` and `884_2002`; T2 required a new constant |
| A8 | LOW | Interactive CI has no existing wizard driver | **Accepted** — T070 adds UI Automation; M-17 killer is the live wizard, not `.iss` regex |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 interactive clean install | US1 FR-001 FR-004 FR-021 SC-001 | §4 §9 B057-InteractiveClean | T011 T060 T061 T070 |
| AC-2 `/ACCOUNTS=` + exit 132 | US4 FR-003 SC-002 | §4 T6 | T063 T072 |
| AC-3 silent 0-user + status | US1 FR-002 FR-007 | §1 §2 §9 B057-SilentZeroUser | T011 T012 T063 T071 |
| AC-4 panel shows setup | US2 FR-014 | §6 | T022 T050 |
| AC-5 create users + login + BQ-1 | US2 FR-009 FR-011 FR-013 SC-003 | §2 §6 | T013 T022 T051 T071 |
| AC-6 validation writes nothing | US2 FR-010 | §2 | T014 T031 |
| AC-7 setup locked after users exist | US3 FR-008 SC-005 | T1 | T015 |
| AC-8 concurrent setup | US3 FR-012 | T2 | T016 |
| AC-9 upgrade default-PIN kept | US4 FR-005 BQ-2 | §4 | T060 T072 |
| AC-10 reinstall kept pg | US4 FR-006 | §9 B4 | T072 |
| AC-11 backup settings roles/validation | US5 FR-015 FR-016 BQ-4 | §5 | T020 T021 T042 |
| AC-12 daily backup uses saved folder | US5 FR-017 SC-006 | §5 T5 | T046 T047 |
| AC-13 settings warnings persist | US5 FR-018 | §5 §6 | T024 T048 |
| AC-14 CI + encoding | SC-007 FR-020 | §8 §9 | T068 T083 T085 |
| BQ-6 localhost-only | US3 FR-007 FR-008 FR-014 SC-004 | §3 M-19 | T017 T018 T019 T023 |
| Q1 welcome copy | FR-021 Clarifications | §4 | T061 T070 |
| Q2 install-guide copy | FR-021 Clarifications | allow-list | T065 |
| M-1 seed throw | mutants | §10 | T011 T030 T080 |
| M-2 setup after users exist | mutants | §10 | T015 T080 |
| M-3 lock / re-check | mutants | §10 | T016 T080 |
| M-4 partial commit | mutants | §10 | T014 T080 |
| M-5 drop Operator requirement | mutants | §10 | T014 T080 |
| M-6 drop Manager requirement | mutants | §10 | T014 T080 |
| M-7 skip PIN policy | mutants | §10 | T014 T080 |
| M-8 skip confirm | mutants | §10 | T014 T080 |
| M-9 case-sensitive duplicate | mutants | §10 | T014 T080 |
| M-10 status leak | mutants | §10 | T012 T080 |
| M-11 status requires auth | mutants | §10 | T012 T033 T080 |
| M-12 plaintext PIN | mutants | §10 | T013 T080 |
| M-13 Operator PUT backup | mutants | §10 | T020 T080 |
| M-14 warnings never shown | mutants | §10 | T024 T080 |
| M-15 backup-daily ignores setting | mutants | §10 | T046 T047 T080 |
| M-16 panel never shows setup | mutants | §10 | T022 T080 |
| M-17 pages still created | mutants | §10 | T070 T080 |
| M-18 three-account require | mutants | §10 | T063 T071 T080 |
| M-19 spoofed Host / X-Forwarded-For | mutants | §3 §10 | T018 T019 T080 |
| T1..T10 | Clarifications | Clarifications applied | T004 T031 T033 T036 T042 T063 T068 T072 |
| Encoding `.iss` / `.ps1` | FR-020 | §8 | T004 T046 T063 T068 |

## Ground-truth symbol verification (`e59b7d4c`)

| Symbol / claim | Verified |
|----------------|----------|
| First-install pages `ServerWizard.inc.iss:1135–1171` | Yes |
| `ShouldSkipPage` silent `/ACCOUNTS` `:857–860` | Yes |
| Upgrade backup page `NeedUpgradeBackupPage` `:499–502`, `:1192–1214` | Yes |
| Default-PIN pages `:1174–1189` | Yes |
| Welcome body `:1100` | Yes |
| `SaveAccountsJson` `:690–704`; `GetAccountsFile` `:1295–1301` | Yes |
| `ServerPostinstallRun.iss` `-AccountsFile` `:6–8`, `:61` | Yes |
| Three-account throw `server-postinstall.ps1:307–308` | Yes |
| Missing-secondary flag write `:357–358` | Yes |
| `Register-CheckpointDailyBackup.ps1` optional `-SecondaryBackupDir` | Yes |
| `backup-daily.ps1:62–71` copy / unavailable flag | Yes |
| `DatabaseSeed.EnsureAsync` throw `DomainServices.cs:1559–1564` | Yes |
| Seed refusal tests `DatabaseSeedInitialUsersValidationTests.cs:101–107` | Yes |
| Login `OperatorControllers.cs:18–34` | Yes |
| `CreateAsync` exact duplicate `OperatorAuthService.cs:384–416` | Yes |
| Allow-lists `OperatorMiddleware.cs:41–42`, `ApiMiddleware.cs:23–24` | Yes |
| `MapOperatorMessage` `ApiMiddleware.cs:144–154` | Yes |
| `LocalOpenSessionsController.IsLoopbackAddress` `:49–66` | Yes |
| `NonLoopbackRemoteIpStartupFilter` | Yes |
| Advisory locks `884_2001` / `884_2002` | Yes |
| `#login` `index.html:240–246`; `loginBtn` `app.js:1086` | Yes |
| `#usersAdminSection` insert `app.js:6815–6831` | Yes |
| Latest migration `20261222162335_053AuditActorSweepMachineStop` | Yes |
| OpenAPI drift empty-security exception login/logout `:345–351` | Yes |
| Leg pin `15ff5b7a49b449ef9845da60d3f587f6123de038784b93e62ba8ced4c6264442` | Yes |
| Ledger `$markers` `Test-CiInstallerAcceptanceLedger.ps1:10–31` | Yes |
| B1 `/ACCOUNTS=` + 3 `InitialUsers` | Yes |
| R8f invalid accounts exit 132 | Yes |
| B13 `/DEFAULTPINS=` | Yes |
| `.iss` UTF-8 no BOM + LF; postinstall/backup-daily UTF-8 BOM | Yes |
| `docs/install/server-install.fa.md:39` empty-list failure sentence | Yes |
| `installer/README.md:38` empty `InitialUsers` refuse | Yes |
| `Install-ServerSetup` always `/ACCOUNTS=` `Invoke-AcceptanceCommon.ps1:548–549` | Yes |
| Job `windows-2022 installer` `.github/workflows/ci.yml:376` | Yes |

## Stage 1 file list (this push)

- `specs/057-first-run-setup-and-clean-installer/spec.md`
- `specs/057-first-run-setup-and-clean-installer/clarify-questions.md`
- `specs/057-first-run-setup-and-clean-installer/plan.md`
- `specs/057-first-run-setup-and-clean-installer/tasks.md`
- `specs/057-first-run-setup-and-clean-installer/analyze.md`

## Constitution / fence

- Stage 1 writes specs only.
- No `src/**`, `tests/**`, `installer/**`, `docs/**`, or `scripts/**` edits.
- No PR.
- No implement.

**PASS.** Stage 1 complete. **STOP before implement.** Do not write `APPROVED: implement specs/057-first-run-setup-and-clean-installer`. No PR.
