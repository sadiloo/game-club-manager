# Locked mutants — S51-02

**Status**: LOCKED by بن after plan review of `39b5f66f755f0205c971e7e0fcb4b9500d8ce867`  
**Scope**: app code only (middleware, catalog, three `app.js` sentences)  
**Rule**: each mutant is applied **alone**; the named behavioural or response assertion must go RED. A source-text Contains scan alone does **not** kill any mutant.

| ID | Alone change | Killed by |
| --- | --- | --- |
| **M-CAT-FALLBACK** | Unknown code returns English or empty instead of «کار انجام نشد. دوباره تلاش کنید.» | Catalog unknown-code behavioural unit (`ForCode` / fallback assert) |
| **M-C1-MSG** | `BillingException` path writes `ex.Message` or English instead of catalog | C1 response assert: Persian catalog `message` for a billing code (never `ex.Message`) |
| **M-C1-STATUS** | `BillingException` uses a non-400 status | C1 response assert: HTTP 400 |
| **M-C2-PASS** | Operator non-auth `ApiException` passes `ex.Message` through instead of catalog | C2 response assert: catalog Persian `message` for a sweep code |
| **M-C2-CODE** | Mapping alters `code`/`error` or HTTP status | C2 response assert: status and `code`/`error` unchanged |
| **M-C3-ABORT** | Abort on `RequestAborted` is logged at Error and/or written as 500 | Abort behavioural unit: no Error log, not 500 |
| **M-C3-500** | Unhandled 500 leaks `ex.Message`/stack, or uses non-Persian text, or code other than `internal_error` | Unhandled 500 response assert: `internal_error` + «کار انجام نشد. دوباره تلاش کنید.»; no leak |
| **M-C4-ERROR** | Drops the `error` key on operator JSON | C4 response shape assert: `error` present |
| **M-C4-AUTH** | Remaps `/api/operator/auth` message via catalog | Auth behavioural/response assert: message byte-compatible with main (catalog not applied) |
| **M-Q5-CONFLICT** | `WriteConflictAsync` leaves English for `station_busy`, `already_paused`, or `closed` | Conflict response assert: catalog Persian for each of the three codes |
| **M-JS-NOTPENDING** | `app.js` reverts `not_pending` to the old sentence | Behavioural node/jsdom (`NodeScriptRunner`): operator-visible text «این مورد قبلاً انجام شده است. صفحه را تازه کنید.» |
| **M-JS-FORB-3688** | `app.js` restores the old 403 sentence around line 3688 | Behavioural node/jsdom (`NodeScriptRunner`): operator-visible text «شما اجازهٔ این کار را ندارید.» |
| **M-JS-FORB-3859** | `app.js` restores the old sentence in `pllShowForbidden` | Behavioural node/jsdom (`NodeScriptRunner`): operator-visible text «شما اجازهٔ این کار را ندارید.» |
