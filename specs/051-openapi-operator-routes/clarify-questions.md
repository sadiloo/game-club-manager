# /speckit.clarify — 051-openapi-operator-routes (**RESOLVED**)

**Feature dir**: `specs/051-openapi-operator-routes`  
**Spec**: `spec.md` § Clarifications — **answers locked** (Q1=B, Q2=B, Q3=B, Q4=A, Q5=A + Persian English/codes-only = بن, **2026-12-22 16:18 Tehran**).  
**Round**: clarify complete. This file remains the question roster; do **not** edit options to “pick” winners here. Answers are recorded verbatim in `spec.md`.

**0 open clarify questions.** Proceed through `plan` → `tasks` → `analyze`. **STOP before implement.**

---

## BUSINESS

### Q1. Always-404 package routes — document or omit?

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Answer (بن, 2026-12-22 16:18 Tehran): Q1 = B**

Omit the 3 always-404 removed hourly-package tombstone routes from `openapi.json`, since hourly time packages were explicitly removed from Checkpoint's product scope. Keep them in an explicit, commented exclusion list in the drift-guard test (and assert they are NOT in `openapi.json`).

Paths:

- `GET /api/operator/members/packages`
- `PUT /api/operator/members/packages/{productId}`
- `POST /api/operator/members/customers/{customerId}/packages/sell`

**Options** (historical)

- **A)** Document all three in `openapi.json` as live routes with **404**
- **B)** **Omit** from `openapi.json` + exclusion list in drift-guard; assert NOT in openapi ← **LOCKED**
- **C)** بن/صادق name an exact include/exclude list

---

## TECHNICAL

### Q2. Drift-guard assertion depth — what does “covers / drifted” mean?

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 16:18 Tehran): Q2 = B**

Bidirectional drift guard — fail if any live `/api/operator/*` `(normalized path, HTTP method)` (minus the 3 Q1 tombstones) is missing from `openapi.json`, AND fail if `openapi.json` lists any stale/extra `/api/operator/*` operation that is not live. Also validate JSON/OpenAPI structure and that every `$ref` resolves cleanly.

**Options** (historical)

- **A)** Route+method only (no stale-extra / no `$ref` checks)
- **B)** Route+method + stale-extra + JSON/OpenAPI/`$ref` resolve ← **LOCKED**
- **C)** Deep contract machine-check of schemas/status beyond route+method

### Q3. OpenAPI documentation richness for newly added operator operations

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 16:18 Tehran): Q3 = B**

Accurate contract — document path/query parameters, request body schemas when present, primary success responses, auth/security requirements (noting Manager/Owner role requirements where enforced), and error responses/codes aligned with live controllers/services.

**Options** (historical)

- **A)** Sparse parity with existing thin operator entries
- **B)** Accurate contract (params, schemas, success, auth, errors/codes) ← **LOCKED**
- **C)** Hybrid sparse + بن-named full subset

### Q4. Non-`/api/operator/*` content in `openapi.json`

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 16:18 Tehran): Q4 = A**

Leave non-`/api/operator/*` paths untouched (only add needed `components/schemas` and `components/securitySchemes` entries).

**Options** (historical)

- **A)** Leave non-operator paths untouched; add needed components only ← **LOCKED**
- **B)** Allow drive-by cleanup of non-operator paths/schemas
- **C)** بن lists exact non-operator keys that may change

### Q5. Security scheme documentation for `/api/operator/*`

**Tag**: TECHNICAL (بن)

**Answer (بن, 2026-12-22 16:18 Tehran): Q5 = A**

Document the cookie/operator-session scheme (`gameclub_operator`) in `components.securitySchemes`, apply it to authenticated `/api/operator/*` operations, mark unauthenticated endpoints (login and any live anonymous operator routes) as `security: []`, and preserve existing `ApiKey` for non-operator paths.

**Options** (historical)

- **A)** Cookie `OperatorSession` + `security: []` on anonymous; keep ApiKey for non-operator ← **LOCKED**
- **B)** Keep document-level ApiKey only
- **C)** بن specifies exact security text

---

## PERSIAN UI COPY

**Answer (بن, 2026-12-22 16:18 Tehran): Confirmed**

English descriptions and exact API error **codes** only in `openapi.json`; **zero** invented Persian text. Do **not** embed Persian catalog `message` strings into openapi descriptions.
