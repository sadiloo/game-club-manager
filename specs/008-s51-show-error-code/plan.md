# Implementation Plan: S51 show-error-code setting

**Branch**: `cursor/s51-show-code` | **Date**: 2026-12-16 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/008-s51-show-error-code/spec.md` (clarify Q1–Q4 locked).

**Plan model**: plain Auto (صادق 2026-12-16 23:35 Tehran) — **plan stage only**. Do not tasks/implement until `APPROVED: implement specs/008-s51-show-error-code`.

**Base**: `3c8312249cde41b2652ef911d92146420f9659e9` on `cursor/s51-show-code`.

## Summary

Add boolean **show error code** on `BranchCafeSettings` (default **false**), exposed on `GET /api/operator/shift/state` and `PUT /api/operator/shift/settings`, with a Manager/Owner checkbox in `#cafeSettings` labelled `نمایش کد خطا` (no helper text). When ON, the operator panel’s central `api()` helper formats as `message + " (کد: " + code + ")"` (C7: missing/empty code → message only). When OFF, `api()` paint stays byte-identical to today. Server JSON error bodies and free-idle/`fetch` paths are unchanged.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / .NET 10 (`GameClub.Server`); panel JS `wwwroot/operator/app.js` + `index.html` |
| Storage | PostgreSQL via EF Core — column on `branch_cafe_settings` |
| Testing | xUnit via `scripts/agent/test.sh`; domain/service unit tests **without** HTTP host; panel `api()` via `NodeScriptRunner` / jsdom |
| Stack | No new dependencies |
| Allowed (later implement) | `BranchCafeSettingsEntity` + one migration; shift settings service/controller DTOs; `wwwroot/operator/app.js` + `index.html` (`#cafeSettings` + `api()` only); `tests/GameClub.Server.Tests/**`; `specs/008-s51-show-error-code/**` |
| Forbidden | Money/billing/lease; `PackageRemoval*`; kiosk client; `ApiMiddleware.cs` behaviour/shape changes; free-idle independent `fetch` path; any Persian copy other than locked Q1/Q4 strings |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q2 A (بن, 23:35 Tehran) | Bool default false on `BranchCafeSettings`; GET `shift/state` + PUT `shift/settings`; checkbox in `#cafeSettings`; one migration; existing settings auth | Extend entity + `UpdateSettingsAsync` / `GetLiveStateAsync` / `SettingsRequest`; Manager/Owner gate unchanged |
| Q3 A (بن, 23:35 Tehran) | Only central `api()` helper; free-idle fetch unchanged; kiosk excluded | Format only inside `api()` before `showError` / `Error.message`; no free-idle / kiosk edits |
| Q1 BUSINESS (صادق via بن, 23:36 Tehran) | ON = «\<message\> (کد: \<code\>)»; example «این ایستگاه الان نمی‌تواند جلسه بگیرد. (کد: station_busy)»; C7 no-code → message only | Constant `SHOW_CODE_FORMAT` carries that exact pattern |
| Q4 BUSINESS (صادق via بن, 23:36 Tehran) | Label «نمایش کد خطا», no helper text | Constant `SHOW_CODE_LABEL` = that exact string |

## Persian copy constants (locked)

| Constant | Exact value | Notes |
| --- | --- | --- |
| `SHOW_CODE_FORMAT` | message + one space + `(کد: ` + code + `)` | Equivalent to «\<message\> (کد: \<code\>)». Applied only when setting ON and `code` is non-empty. |
| `SHOW_CODE_LABEL` | `نمایش کد خطا` | Checkbox label in `#cafeSettings`; **no** helper/description text. |

Approved byte-exact ON example (Q1): `این ایستگاه الان نمی‌تواند جلسه بگیرد. (کد: station_busy)`

## Approach

### 1. Domain / service (DDD) — TDD first

**Setting logic lives in the domain/service layer; controllers only delegate.**

- Extend `BranchCafeSettingsEntity` with `bool ShowErrorCode { get; set; }` CLR default **`false`**.
- `OperatorShiftCloseService.GetLiveStateAsync`: include `showErrorCode` in the anonymous state object (same casing style as existing flags).
- `OperatorShiftCloseService.UpdateSettingsAsync`: accept optional `bool? showErrorCode`; persist when provided; keep **Manager/Owner** gate at `OperatorShiftCloseService.cs:62–64` (do not move auth into the controller).
- Prefer extracting a small focused service/helper for “read/write show-error-code + default OFF” if that keeps unit tests free of HTTP — still called from `OperatorShiftCloseService` / gate load path. Controllers remain thin.
- Pure **display format function** (JS in panel; optional mirrored pure C# helper for unit tests — must not change API responses):

```text
formatOperatorErrorDisplay(message, code, settingOn) -> string
  if !settingOn -> return message unchanged (C2)
  if code is null/undefined/"" (after trim) -> return message only (C7)
  else -> message + " " + "(کد: " + code + ")"   # SHOW_CODE_FORMAT
```

### 2. HTTP surface (controllers delegate)

- `OperatorShiftController.SettingsRequest`: add `bool? ShowErrorCode`.
- `PUT /api/operator/shift/settings`: pass through to service.
- `GET /api/operator/shift/state`: returns `showErrorCode` (default false).
- **Do not** change `ApiMiddleware` / error JSON (`error`/`code`/`message`) — C4.

### 3. Migration (C1)

- One EF migration named after this spec ID (e.g. `008S51ShowErrorCode`).
- Add column on `branch_cafe_settings` with **database default `false`** so fresh install and upgrade of existing rows are OFF without backfill.
- Update `AppDbContextModelSnapshot`.

### 4. Panel UI + `api()` (Q3 A)

- `#cafeSettings`: checkbox bound to `showErrorCode`; label text = `SHOW_CODE_LABEL` (`نمایش کد خطا`); **no** helper text.
- `refreshCafeSettingsUi`: load from `shift/state`.
- `saveCafeSettingsBtn`: include `showErrorCode` in PUT body (alongside existing toggles).
- Cache the flag in a module-level variable updated on refresh/save.
- `api()` non-OK path: after resolving today’s `msg` (including `not_pending` overwrite), set display string via `formatOperatorErrorDisplay(msg, code, showErrorCodeOn)` then `showError` / `Error.message`.
- Free-idle `fetch` path (`app.js:2829–2844`) **unchanged**.

### 5. Tests — mandatory TDD (red before green)

Order in later implement: write failing tests first, then production code.

#### Named behavioural tests (required)

| Test id | Criterion | Behaviour |
| --- | --- | --- |
| **BT-C2-OFF-BYTE-IDENTICAL** | C2 | With setting OFF, `api()` non-OK paint for a fixture `{code, message}` equals today’s message-only string (same as pre-feature / setting ignored). Assert on the operator-visible error text (jsdom / `NodeScriptRunner`), not a source scan. |
| **BT-C3-ON-BYTE-EXACT** | C3 | With setting ON, `message` = `این ایستگاه الان نمی‌تواند جلسه بگیرد.` and `code` = `station_busy` → visible string **byte-identical** to `این ایستگاه الان نمی‌تواند جلسه بگیرد. (کد: station_busy)`. |
| **BT-C7-NO-CODE** | C7 | With setting ON and missing/empty/`undefined` code → visible string equals `message` only (no `undefined`, no empty brackets). |
| **BT-C4-API-UNCHANGED** | C4 | Same operator API error request with setting ON vs OFF yields **byte-identical** (or property-equal) JSON body `{error, code, message, …}`; middleware file behaviour unchanged. |

#### Domain/service unit tests (no HTTP host)

| Area | Assert |
| --- | --- |
| Default OFF | New entity / Ensure row → `ShowErrorCode == false` |
| Persist | Manager update true → reload true; false → false |
| Auth | Operator update → forbidden (same pattern as cafe settings) |
| Format helper | OFF → message unchanged; ON + code → `message + " (کد: " + code + ")"`; ON + missing/empty code → message only (C7); approved example byte-exact |

#### Integration / panel

| Area | Assert |
| --- | --- |
| GET state | Includes `showErrorCode: false` on fresh DB |
| PUT settings | Manager persists; Operator 403 |
| Migration | Existing row after migrate reads false |
| `api()` ON | **BT-C3-ON-BYTE-EXACT** + **BT-C7-NO-CODE** via jsdom / `NodeScriptRunner` |
| Free-idle | Still message-only path (regression: unchanged behaviour) |
| Label | Checkbox accessible name / label text equals `نمایش کد خطا`; no helper paragraph added |

### 6. App-code mutants each test must kill

Mutants are **planned** here; locked after plan review / before implement (not a separate lock file this run unless بن adds one later).

| Mutant id | App-code fault | Killed by |
| --- | --- | --- |
| **M-DEFAULT-ON** | CLR or migration default `ShowErrorCode = true` | Default-OFF unit + GET state / migrate tests |
| **M-FORMAT-WHILE-OFF** | Format applied when setting is OFF | **BT-C2-OFF-BYTE-IDENTICAL** |
| **M-C7-REMOVED** | ON path appends code/`undefined`/empty `()` when code missing | **BT-C7-NO-CODE** |
| **M-FORMAT-WRONG** | ON format differs from `message + " (کد: " + code + ")"` | **BT-C3-ON-BYTE-EXACT** |
| **M-LABEL-WRONG** | Checkbox label ≠ `نمایش کد خطا` or helper text added | Label assert |
| **M-AUTH-REMOVED** | Update allowed without Manager/Owner | Auth unit / Operator PUT 403 |
| **M-MIDDLEWARE-CHANGED** | `ApiMiddleware` edits or response gains setting-dependent fields | **BT-C4-API-UNCHANGED** (+ allow-list / diff review) |
| **M-STATE-OMIT** | `GetLiveStateAsync` omits `showErrorCode` | GET state integration |
| **M-PUT-DROP** | PUT ignores `showErrorCode` body field | Persist unit / Manager PUT then GET |
| **M-FREEIDLE-TOUCHED** | Free-idle fetch formats code when ON | Free-idle regression (must stay message path) |

## Project structure (feature)

```text
specs/008-s51-show-error-code/
├── spec.md
├── clarify-questions.md
├── plan.md                 # this file
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── shift-settings-show-error-code.md
└── tasks.md                # NOT this run (/speckit.tasks later)

# Later implement (not this run):
src/GameClub.Server/Data/Entities/ShiftEntities.cs          # +ShowErrorCode
src/GameClub.Server/Data/Migrations/*008*ShowErrorCode*    # one migration, default false
src/GameClub.Server/Operator/OperatorShiftCloseService.cs  # get/update
src/GameClub.Server/Controllers/OperatorShiftControllers.cs # SettingsRequest only
src/GameClub.Server/wwwroot/operator/index.html            # checkbox + SHOW_CODE_LABEL
src/GameClub.Server/wwwroot/operator/app.js                # state/save + api() format
tests/GameClub.Server.Tests/**                            # red-first
```

## Constitution / gates

- **R2a TDD**: red tests before production code; never delete/skip/loosen.
- **R2b DDD**: setting read/write (+ default OFF) in domain/service; controllers delegate only.
- **MONEY**: no money/billing/lease edits; `PackageRemoval*` stays **59/59**.
- **C4**: no `ApiMiddleware` response-shape change.
- **C5**: kiosk client out of scope.
- Invented UI text = defect; Q1/Q4 strings above are the only allowed copy for format/label.

## Complexity tracking

None — reuses existing cafe-settings singleton and auth.

## Build & test commands (later rounds)

Linux (this environment / CI net10):

```bash
scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~ShowErrorCode|FullyQualifiedName~S51_Show"
scripts/agent/test.sh all   # once at end; net10.0 on Linux
```

net48: Linux may **compile** kiosk/guard with `scripts/agent/build.sh` but must **not** run/test them here. Windows CI runs net48. This slice does not require kiosk/guard changes; still note for later full CI:

```bash
# Windows CI only (not Linux agent):
# dotnet test for net48 projects as configured in CI workflows
```

## STOP (plan stage)

Plan artifacts written; Q1–Q4 locked. No tasks.md, no implement, no push/PR this run.
