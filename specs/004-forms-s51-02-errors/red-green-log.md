# Red-green log — S51-02

**Branch**: `cursor/forms-s51-02`  
**Base**: `4f66d084b736a97527026c6a764df5b8f0b46797`  
**Rule**: each entry shows command + assertion failure (RED) or pass (GREEN). Mutant kills at end.

## origin/main preflight

```
git rev-parse origin/main
00474351355f74093fb5a590d81fdbd1ece9543b
```

Unchanged vs base `0047435` (no merge needed).

---

## Phase 1 — Catalog (T001–T004)

### RED (T001–T003)

Command:

```
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj \
  --filter "FullyQualifiedName~S51_02_BillingExceptionUserMessagesTests"
```

Result (stub catalog / empty ForCode):

```
Failed!  - Failed:   122, Passed:     0, Skipped:     0, Total:   122
Assert.Equal() Failure: Strings differ
Expected: "…" (locked Persian)
Actual:   ""
```

Evidence: `/tmp/s51-02-catalog-red.txt`

### GREEN (T004)

After `BillingExceptionUserMessages.cs` populated:

```
Passed!  - Failed:     0, Passed:   122, Skipped:     0, Total:   122
```

Evidence: `/tmp/s51-02-catalog-green.txt`  
(Later +2 free_idle cases → catalog theory count rose with free_idle_* entries.)

---

## Phase 2–3 — Middleware (T010–T021)

### RED (T010–T015, T020)

Passthrough middleware (ex.Message / English conflicts):

```
scripts/agent/test.sh … --filter "FullyQualifiedName~S51_02_ApiExceptionMiddlewareTests"
Failed!  - Failed:   125, Passed:     2, Skipped:     0, Total:   127
Assert.Equal() Failure: Expected catalog Persian; Actual: "ENGLISH_SWEEP_…" / billing leak
```

Evidence: `/tmp/s51-02-mw-red.txt`

### GREEN (T016, T021)

Full `ApiExceptionMiddleware` mapping (BillingException→400 catalog; operator ApiException→catalog; auth passthrough; conflict catalog; abort rethrow; 500 `internal_error`):

```
Passed!  - Failed:     0, Passed:   249, Skipped:     0, Total:   249
(filter: S51_02_ApiExceptionMiddlewareTests | S51_02_BillingExceptionUserMessagesTests)
```

Evidence: `/tmp/s51-02-mw-green.txt`

---

## Phase 4 — app.js three sentences (T030–T033)

### RED (T030–T032)

```
scripts/agent/test.sh … --filter "FullyQualifiedName~S51_02_OperatorErrorsJsTests"
Failed!  - Failed:     1, Passed:     0
S51-02 assert fail: api() Error.message must be approved not_pending,
got: این مورد قبلاً انجام شده است.
```

Evidence: `/tmp/s51-02-js-red.txt`

### GREEN (T033)

Only three `app.js` lines changed to approved texts:

```
Passed!  - Failed:     0, Passed:     1
```

Evidence: `/tmp/s51-02-js-green.txt`  
`git diff -U0 -- wwwroot/operator/app.js` → lines 130, 3688, 3859 only.

---

## Phase 5 — Verification (T040–T042)

### Release build (Server net10.0)

```
dotnet build src/GameClub.Server/GameClub.Server.csproj -c Release -f net10.0
Build succeeded. 0 Warning(s) 0 Error(s)
```

### Full Server.Tests + PackageRemoval

```
GAMECLUB_TEST_DATABASE=Host=127.0.0.1;Port=55432;…
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj
Passed!  - Failed:     0, Passed:  1212, Skipped:     0, Total:  1212
```

PackageRemoval*:

```
--filter "FullyQualifiedName~PackageRemoval"
Passed!  - Failed:     0, Passed:    59, Skipped:     0, Total:    59
```

### Final-newline scan

All changed files end with `\n` (none missing).

---

## Locked mutant kills (T042)

Each mutant applied **alone**, killer RED, then restored. Log: `/tmp/s51-02-mutant-kills-console.txt` / `/tmp/s51-02-mutant-kills.log`

| Mutant | Killer | RED evidence |
| --- | --- | --- |
| **M-CAT-FALLBACK** | `unknown_code_returns_generic_persian_fallback` | Failed 1/1 — Expected «کار انجام نشد…» Actual `"Something went wrong."` |
| **M-C1-MSG** | `billing_exception_on_operator_returns_400_catalog_persian_never_ex_message` | Failed (theory) — Actual `ENGLISH_BILLING_INTERNAL_DETAIL_DO_NOT_LEAK` |
| **M-C1-STATUS** | same C1 theory | Failed 15/15 — Expected 400 Actual 422 |
| **M-C2-PASS** | `operator_api_exception_uses_catalog_keeps_status_and_code` | Failed — Actual `ENGLISH_SWEEP_*` |
| **M-C2-CODE** | same C2 theory | Failed — Expected 400 Actual 418 / code suffix `_mut` |
| **M-C3-ABORT** | `request_aborted_operation_canceled_is_rethrown_without_error_log_or_500` | Failed 1/1 |
| **M-C3-500** | `unhandled_exception_returns_500_internal_error_generic_persian_no_leak` | Failed 1/1 — code/message leak |
| **M-C4-ERROR** | `operator_api_exception_json_keeps_error_key` | Failed 1/1 — missing `error` key |
| **M-C4-AUTH** | `operator_auth_api_exception_message_not_remapped_by_catalog` | Failed 1/1 — auth remapped |
| **M-Q5-CONFLICT** | `dbupdate_conflict_returns_409_catalog_persian` | Failed 3/3 — English conflict text |
| **M-JS-NOTPENDING** | `S51_02_OperatorErrorsJsTests` | `assert fail: … got: این مورد قبلاً انجام شده است.` |
| **M-JS-FORB-3688** | same jsdom | `403 form path must show approved forbidden, got: فقط مدیر…` |
| **M-JS-FORB-3859** | same jsdom | `pllShowForbidden must show approved forbidden, got: فقط مدیر…` |

---

## Stop (implement)

Local commit only. **No push. No T043.**

---

# Direct fix after implement review (parent `b564ef4`)

## Preflight

```
git rev-parse HEAD
b564ef47bccc167a242ef4ed4eb059314b25eba3
git rev-parse origin/main
00474351355f74093fb5a590d81fdbd1ece9543b
```

Brief sha256 `afb531e76bbe59474eccdab9f0e73280dc4315b624228ab953135404f8ed4e74` matched (3528 bytes).

## Fix 1 — money-slice-later pass-through

### RED

```
scripts/agent/test.sh … --filter "FullyQualifiedName~money_slice_later_api_exception_keeps_thrown_message"
Failed!  - Failed:     6, Passed:     0
Assert.Equal() Failure:
Expected: "At least one positive payment line is required."
Actual:   "جمع پرداخت غیرنقدی از مبلغ قابل پرداخت بیشتر است."
```

Evidence: `/tmp/s51-02-fix-money-red.txt`

### GREEN

Middleware `IsMoneySliceLater` on ApiException + BillingException paths.

```
… money_slice_later_* + S51_02_* …
Passed!  (included in /tmp/s51-02-fix-green2.txt / full suite)
```

## Fix 2 — invalid_rate literal «عدد معتبر وارد کنید.»

### RED (catalog unit)

```
sweep_code_maps_to_locked_persian(code: "invalid_rate", expected: "عدد معتبر وارد کنید.")
Failed!  - Failed:     1, Passed:   106
Assert.Equal() Failure: Actual old night-rate sentence
```

Evidence: `/tmp/s51-02-fix-catalog-invalid-rate-red.txt`

### RED (response literals)

```
PcRates_Manager_put_empty_body / FixR1_F2_invalid_hourly_rate
Expected: "عدد معتبر وارد کنید."
Actual:   "نرخ شبانه بازی باید خالی یا بیشتر از صفر …"
```

Evidence: `/tmp/s51-02-fix-invalid-rate-red.txt`

### GREEN

Catalog `invalid_rate` set to «عدد معتبر وارد کنید.»; response tests pin that literal.

## Verification (fix)

```
dotnet build … -c Release -f net10.0 → 0 Warning(s) 0 Error(s)
scripts/agent/test.sh GameClub.Server.Tests → Passed! 1224/1224
PackageRemoval* → Passed! 59/59
final-newline scan → none missing
app.js → untouched vs b564ef4
```

## Locked mutants re-kill (after fix)

Log: `/tmp/s51-02-fix-mutant-kills-console.txt` + `/tmp/s51-02-fix-mc2-pass.txt`

| Mutant | RED |
| --- | --- |
| M-CAT-FALLBACK | Failed 1/1 |
| M-C1-MSG | Failed (billing theory / English leak) |
| M-C1-STATUS | Failed 15/15 |
| **M-C2-PASS** | Failed on **`code: "forbidden"`** (in-scope sweep, not money) — Expected catalog Persian, Actual `ENGLISH_SWEEP_forbidden` |
| M-C2-CODE | Failed — Expected 400 Actual 418 |
| M-C3-ABORT | Failed 1/1 |
| M-C3-500 | Failed 1/1 |
| M-C4-ERROR | Failed 1/1 |
| M-C4-AUTH | Failed 1/1 |
| M-Q5-CONFLICT | Failed 3/3 |
| M-JS-NOTPENDING | Failed 1/1 |
| M-JS-FORB-3688 | Failed 1/1 |
| M-JS-FORB-3859 | Failed 1/1 |

## Stop (fix)

One local commit only. **NO PUSH. No PR.**
