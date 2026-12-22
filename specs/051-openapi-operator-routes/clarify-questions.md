# /speckit.clarify — 051-openapi-operator-routes (**OPEN**)

**Feature dir**: `specs/051-openapi-operator-routes`  
**Spec**: `spec.md`  
**Round**: Stage 1 Specify done; **Clarify OPEN**.  
**Instruction**: Humans answer; agents must **not** pick options. Until every question below is answered, do **not** write `plan.md` / `tasks.md` / `analyze.md`, do **not** implement, do **not** open a PR.

**Open clarify question count: 5**

---

## BUSINESS

### Q1. Always-404 package routes — document or omit?

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

Three live MVC actions always return `NotFound()` today:

- `GET /api/operator/members/packages`
- `PUT /api/operator/members/packages/{productId}`
- `POST /api/operator/members/customers/{customerId}/packages/sell`

They still appear in endpoint metadata (counted in the **122** inventory).

**Options**

- **A)** **Document all three** in `openapi.json` as live routes with success/response **404** (and keep them in the drift-guard expected set).
- **B)** **Omit** them from `openapi.json` and from the drift-guard expected set (treat as non-product / stub surface).
- **C)** بن/صادق name an exact include/exclude list (may be a subset of the three).

---

## TECHNICAL

### Q2. Drift-guard assertion depth — what does “covers / drifted” mean?

**Tag**: TECHNICAL (بن)

Issue text asks openapi to document paths, methods, parameters, schemas, auth/roles, status codes, and error codes, while the automated guard is described as verifying every route/method (and failing when missing or drifted).

**Options**

- **A)** **Route+method only** — assert every live `/api/operator/*` `(normalized path, HTTP method)` exists in `openapi.json`. Do **not** assert schemas, status codes, parameters, auth, or error codes in the test. (Documentation richness for those fields is still guided by Q3, but not machine-checked.)
- **B)** **Route+method + stale-extra** — same as A, and also fail if `openapi.json` lists any `/api/operator/*` operation that is **not** live.
- **C)** **Deep contract** — A or B **plus** machine-check of at least request/response schema presence and/or declared success status codes (بن specifies the exact fields if C).

### Q3. OpenAPI documentation richness for newly added operator operations

**Tag**: TECHNICAL (بن)

Existing `openapi.json` operator entries are mostly sparse (`tags` + one status description; little or no request/response schema). Non-operator legacy entries are similarly thin, with a few `$ref` request schemas.

**Options**

- **A)** **Sparse parity** — match existing operator style: tags + primary success status (and path params only as needed). No full DTO schemas / error matrices required in this issue.
- **B)** **Accurate contract** — for every operator operation: path/query params, request body schema when present, primary success response, auth/security requirement, and documented error responses/codes aligned with live controllers/services (may add many `components.schemas`).
- **C)** **Hybrid** — sparse for all operations **except** a بن-named subset that gets full schemas (name the subset if C).

### Q4. Non-`/api/operator/*` content in `openapi.json`

**Tag**: TECHNICAL (بن)

**Options**

- **A)** **Leave untouched** — do not add/remove/edit non-operator paths or unrelated schemas except what is strictly required to `$ref` from new operator operations (if Q3 needs shared schemas).
- **B)** **Allow drive-by cleanup** of non-operator paths/schemas in the same Stage 3 change.
- **C)** بن lists exact non-operator keys that may change.

### Q5. Security scheme documentation for `/api/operator/*`

**Tag**: TECHNICAL (بن)

Live behaviour: operator session cookie `gameclub_operator` (login public); document-level OpenAPI currently declares only `ApiKey` (`X-Api-Key`). Unauthenticated operator calls get middleware **401** plain text; JSON `401`/`403` appear from some controller/service `ApiException` paths.

**Options**

- **A)** Document operator routes with a **cookie / operator-session** security scheme (and mark login as security `[]`); leave global ApiKey as-is for non-operator paths.
- **B)** Keep document-level **ApiKey only** in openapi (even if live operator auth is cookie-based) — no new security scheme.
- **C)** بن specifies exact `security` / `securitySchemes` text for operator vs login vs other paths.

---

## PERSIAN UI COPY

None expected for OpenAPI JSON + drift-guard tests.

**Confirm**: Stage 3 must **not** invent new operator-visible Persian strings. If Q3=B would copy existing Persian `message` text from `BillingExceptionUserMessages` / controllers into openapi description fields, treat that as **embedding existing catalog text** (not new copy) only if بن explicitly allows it when answering Q3; otherwise keep openapi descriptions English and codes-only.

No separate open `PERSIAN UI COPY` question unless بن wants Persian message text embedded — if so, reply under Q3 or add a follow-up.
