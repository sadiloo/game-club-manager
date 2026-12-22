# Feature Specification: OpenAPI coverage for `/api/operator/*` (Issue #16)

**Feature Branch**: `cursor/openapi-operator-routes` (git); SpecKit dir `specs/051-openapi-operator-routes`

**Created**: 2026-12-22

**Status**: Stage 1 — **Specify complete; Clarify OPEN**. **STOP before plan / tasks / analyze / implement.** Do **not** write `APPROVED: implement 051-openapi-operator-routes`. **NO PR**.

**Input**: Spec Kit Stage 1+2 brief — Issue **#16** (`[PR5 review D11] openapi.json not updated for /api/operator/*`). Committed OpenAPI must document live operator routes; automated drift-guard must fail RED when `openapi.json` misses or drifts from live `/api/operator/*` endpoints.

**Base commit (this branch root)**: `37b8711285af306cc7ef26b0b7e5221cf66a5b43` (`main`, Merge PR #141).

**Classification**: Documentation + contract-test gate for server OpenAPI. **Not** a Money behavioural product change. TDD for the drift-guard (RED on base first). Zero Persian UI copy expected. `PackageRemoval*` untouched.

**Strict Lane Fence (MANDATORY — also required in `plan.md` when Stage 2 runs)**:

### Stage 1/2 this push — ONLY

- `specs/051-openapi-operator-routes/**` (this turn: `spec.md` + `clarify-questions.md` only while clarify is open)

### Stage 3 allow-list (planned; locked by fence — implement only after explicit approve)

- `specs/051-openapi-operator-routes/**`
- `src/GameClub.Server/openapi.json`
- Tests under `tests/GameClub.Server.Tests/` for the OpenAPI operator-routes drift guard (new file name TBD in plan after clarify; e.g. `OpenApiOperatorRoutesDriftTests.cs`)

### Strictly READ-ONLY in Stage 3 (zero edits)

- `src/GameClub.Server/Controllers/OperatorControllers.cs`
- `src/GameClub.Server/Services/DomainServices.cs`
- All other `.cs` product sources (controllers/services/middleware remain evidence-only reads)
- `src/GameClub.Server/wwwroot/**`
- EF migrations / `AppDbContext` model changes
- `PackageRemoval*` tests and product paths

### Strictly forbidden

- Opening / closing / merging any PR in Spec Kit Stage 1–2
- Implementing before `APPROVED: implement 051-openapi-operator-routes`
- Invented Persian UI copy
- Touching non-allow-list paths in Stage 3

---

## Goal

1. Update committed `src/GameClub.Server/openapi.json` so every live `/api/operator/*` route exposed by the ASP.NET Core app is documented (exact path template, HTTP method, and — subject to Clarify — path/query parameters, request/response schemas, auth/role requirements, success status codes, and error codes matching live controllers/services).
2. Add an automated drift-guard test that boots `GameClubWebApplicationFactory`, inspects live endpoint metadata (`EndpointDataSource` and/or `IApiDescriptionGroupCollectionProvider`), and asserts `openapi.json` covers every live `/api/operator/*` route/method (fails RED when missing or drifted — exact depth of “drifted” is a Clarify question).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `37b8711285af306cc7ef26b0b7e5221cf66a5b43` |
| Feature dir | **PASS** — `specs/051-openapi-operator-routes` |
| Git branch | **PASS** — `cursor/openapi-operator-routes` |
| Goal already met on base? | **NO** — `openapi.json` has **6** `/api/operator/*` operations; live controllers expose **122** |
| `OperatorControllers.cs` / `DomainServices.cs` edits? | **FORBIDDEN** — READ-ONLY fence |
| `wwwroot/**` / migrations / `PackageRemoval*` | **PASS** — out of Stage 3 allow-list |
| Existing OpenAPI/endpoint drift tests? | **NONE** found under `tests/GameClub.Server.Tests/` |
| Spec Kit installed | **PASS** — `.specify/` present |
| Clarify | **OPEN** — see `clarify-questions.md` (**do not answer here**) |

### Observed base (`37b87112`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| OpenAPI version | `openapi: 3.0.1`, `info.title=GameClub.Server`, `info.version=1.0` |
| Global security | Document declares `ApiKey` (`X-Api-Key`) as document-level `security` |
| Operator paths in openapi today | 5 path keys / **6** operations: `POST .../pairing-code`, `POST .../force-logout`, `GET+POST .../games`, `PUT .../games/{id}`, `POST .../manual-settle` |
| Live operator route sources | `OperatorControllers.cs`, `Operator*Controller*.cs`, plus `/api/operator/*` actions in `KioskControllers.cs` (`KioskOperatorController`) and `KioskInstallerControllers.cs` (`KioskCredentialsController`) |
| Live inventory count | **122** distinct `(method, path-template)` pairs (constraints like `:guid` stripped for OpenAPI template form `{name}`) |
| Operator session auth | Cookie `gameclub_operator` via `OperatorSessionMiddleware`; `OperatorAuthorizationMiddleware` returns **401** plain text `"Operator login required."` for unauthenticated `/api/operator/*` except `/api/operator/auth/login` |
| API key middleware | `/api/operator/auth/login` and authenticated operator session skip `X-Api-Key`; unauthenticated non-login `/api/operator/*` still hits operator-auth middleware first |
| JSON errors | `ApiExceptionMiddleware` writes `{ error, code, message, ...extras }` for `ApiException` / mapped `BillingException` (operator API → catalog via `BillingExceptionUserMessages` except money-slice-later codes) |
| Always-404 live stubs | `GET/PUT .../members/packages*`, `POST .../members/customers/{customerId}/packages/sell` → `NotFound()` |
| Hard-forbidden customer edit | `PUT /api/operator/customers/{customerId}` → **403** `{ code: forbidden, ... }` |
| Drift-guard harness | `GameClubWebApplicationFactory` exists; no current OpenAPI coverage test |

---

## User Scenarios & Testing

### User Story 1 — OpenAPI documents every live operator route (Priority: P1)

A maintainer or API consumer opens committed `openapi.json` and finds every live `/api/operator/*` HTTP route the running server exposes, with accurate method and path template (and further fields per Clarify answers).

**Why this priority**: Issue #16 / PR5 D11 — committed contract is stale (6 of 122).

**Independent Test**: Diff live endpoint metadata vs `openapi.json` operator paths; every live pair must be present.

**Acceptance Scenarios**:

1. **Given** base `openapi.json`, **When** compared to live `/api/operator/*` endpoints, **Then** at least 116 operations are missing (characterization on `37b87112`).
2. **Given** Stage 3 complete (after approve), **When** the same comparison runs, **Then** every live `/api/operator/*` `(method, path)` is present in `openapi.json`.

### User Story 2 — Drift-guard fails RED on missing/drifted operator routes (Priority: P1)

CI / `scripts/agent/test.sh` runs a Server.Tests drift-guard that discovers live operator endpoints from the test host and asserts `openapi.json` coverage.

**Why this priority**: Without automation, `openapi.json` will rot again.

**Independent Test**: Mutate a copy of openapi (remove one live operator path) → test RED; restore → GREEN. On unmodified base before openapi update → RED.

**Acceptance Scenarios**:

1. **Given** current base `openapi.json` and live app, **When** drift-guard runs, **Then** it fails RED (missing coverage).
2. **Given** openapi updated to cover all live operator routes (Clarify depth), **When** drift-guard runs, **Then** GREEN.
3. **Given** a mutant that deletes one covered operator path/method from `openapi.json`, **When** drift-guard runs, **Then** RED.

### User Story 3 — Non-operator OpenAPI surface stays stable (Priority: P2)

Subject to Clarify: non-`/api/operator/*` paths and unrelated schemas in `openapi.json` are not rewritten as part of this issue.

**Why this priority**: Keeps the PR reviewable and avoids unrelated contract churn.

**Independent Test**: `git diff` of `openapi.json` shows only operator-path (and agreed components) changes.

**Acceptance Scenarios**:

1. **Given** Clarify locks non-operator untouched, **When** Stage 3 lands, **Then** non-operator path keys remain byte-stable aside from formatting only if explicitly allowed (default: no drive-by edits).

### Edge Cases

- ASP.NET route constraints (`{sessionId:guid}`) vs OpenAPI templates (`{sessionId}`) — inventory uses OpenAPI form; drift-guard must normalize equivalently.
- Duplicate path keys / method merge under one OpenAPI path object.
- Stale operator entries in openapi that are **not** live (none today among the 6; future risk — Clarify).
- Always-404 package stubs still appear in `EndpointDataSource` — Clarify whether to document.
- Middleware **401** plain text vs JSON `ApiException` **401/403** bodies.
- Manager/Owner gates enforced in controllers **or** in services (`OperatorUserService`, `DestinationCardService`, panel-login services, member settings, etc.) while those service files stay READ-ONLY — OpenAPI must still describe the live gate by reading them.

---

## Requirements

### Functional Requirements

- **FR-001**: Committed `openapi.json` MUST document every live `/api/operator/*` route/method from the running app’s endpoint metadata (inventory § Route inventory — **122** on base).
- **FR-002**: Path templates in OpenAPI MUST use unconstrained parameter names consistent with existing file style (`{sessionId}`, not `{sessionId:guid}`).
- **FR-003**: A Server.Tests drift-guard MUST discover live `/api/operator/*` endpoints via `GameClubWebApplicationFactory` + `EndpointDataSource` and/or `IApiDescriptionGroupCollectionProvider` and compare against committed `openapi.json`.
- **FR-004**: Drift-guard MUST fail RED when a live operator route/method is missing from `openapi.json` (TDD: RED on base before openapi update).
- **FR-005**: Drift-guard MUST fail RED on an intentional mutant that removes a previously covered operator route/method from `openapi.json`.
- **FR-006**: Stage 3 MUST NOT edit `OperatorControllers.cs`, `DomainServices.cs`, `wwwroot/**`, EF migrations, or `PackageRemoval*`.
- **FR-007**: Request/response schemas, status codes, auth/role, error-code documentation depth, stale-extra handling, and non-operator path policy are **bound by Clarify answers** (see `clarify-questions.md`) — not invented here.
- **FR-008**: No new user-visible Persian strings. OpenAPI description language / embedding of existing Persian catalog text is a Clarify/`PERSIAN UI COPY` item.

### Key Entities

- **Live operator endpoint**: `(HTTP method, normalized path template)` exposed under `/api/operator` by MVC controllers on the test host.
- **Committed OpenAPI operation**: path item + method verb under `paths` in `src/GameClub.Server/openapi.json`.
- **Operator session**: HttpOnly cookie `gameclub_operator` established by `POST /api/operator/auth/login`.
- **Error envelope** (JSON): `{ "error": "<code>", "code": "<code>", "message": "<text>", ... }` from `ApiExceptionMiddleware` (not used for middleware plain-text 401).

---

## Success Criteria

- **SC-001**: Live inventory count equals openapi operator operation count for the agreed coverage set (122 on this base if all live routes are in scope).
- **SC-002**: Drift-guard RED on unmodified base; GREEN after openapi update; RED again under path/method deletion mutant.
- **SC-003**: Stage 3 diff touches only the allow-list; zero edits to `OperatorControllers.cs` / `DomainServices.cs` / `wwwroot/**` / migrations / `PackageRemoval*`.
- **SC-004**: `scripts/agent/build.sh` + targeted Server.Tests + full `scripts/agent/test.sh all` green on implement SHA (Stage 3).

---

## Auth / role / error model (documentation ground truth)

| Concern | Live behaviour on base |
| --- | --- |
| Login | `POST /api/operator/auth/login` — public; sets cookie; **200** `{ id, username, role }` |
| Default operator API | Requires operator session (`OperatorAuthorizationMiddleware`) — else **401** plain text |
| Manager\|Owner | Controllers call `RequireManager` / `EnsureManager` / `EnsureMayWrite`, or services throw `ApiException(403, "forbidden", ...)` — documented per-route in inventory where known |
| Billing / domain errors | Typically **400** JSON with `code` from exception / `BillingExceptionUserMessages` |
| Conflicts | Some unique violations → **409** with codes like `station_busy`, `already_paused`, `closed` |
| Unhandled | **500** `internal_error` |

Exact per-route error-code catalogs in OpenAPI are **Clarify-gated** (full enumeration vs success+common envelope only).

---

## Request DTO index (controller records — Stage 3 schema source)

Use these C# records as the schema source of truth when Clarify requires request bodies. Nested types (`PaymentWire`, `WorkingDayInput`, `CloseSessionAction`, `OpeningBalanceRequest`, `ManualSettleRequest`) live in services/other controllers — **read-only** inspection at implement time.

| Record | Fields (summary) |
| --- | --- |
| `LoginRequest` | `Username`, `Pin` |
| `CreateCustomerRequest` | `Name`, `Mobile`, `MembershipCode?`, `LinkSessionId?`, `LinkOpenSaleId?` |
| `LinkCustomerRequest` | `CustomerId?` |
| `ConsoleStartBody` | `GameTitleId?` |
| `GameChangeBody` | `GameTitleId?`, `ExpectedVersion`, `CommandId` |
| `InternetChangeBody` | `On`, `ExpectedVersion?`, `CommandId` |
| `UpdateDefaultsRequest` | `PlayerCount?`, `Mode?` |
| `PlayerCountBody` | `PlayerCount` |
| `TransferBody` | `TargetStationId`, `MarkSourceBroken`, `ExpectedVersion?`, `CommandId` |
| `SurchargeRequest` | `Reason?` |
| `ConfirmRequest` | `Payments`, `PreviewToken?`, `SettleShortRemainderAsDebt` |
| `PrepaidDurationBody` | `Minutes` |
| `PrepaidAmountBody` | `AmountToman` (JsonElement) |
| `InvoiceNoteRequest` | `Note?` |
| `VoidRequest` | `Reason?` |
| `PutCatalogItemRequest` | `CategoryId`, `Name`, `Kind`, `UnitPriceToman`, `StockQuantity?`, `LowStockWarningThreshold?` |
| `StockAdjustRequest` | `Delta`, `Reason?` |
| `SaleLineRequest` | `CatalogItemId`, `CustomAmountToman?` |
| `PutCardRequest` | `Label` |
| `UnlockClientIpRequest` | `ClientIp` |
| `PutPanelLoginIpLockSettingsRequest` | `WrongLimit`, `FailureWindowMinutes`, `LockMinutes` |
| `CreateUserRequest` | `Username?`, `Pin?`, `Role?` |
| `SaveGameTitleBody` / `RateRowBody` | game-title tariff rows |
| `TopUpRequest` | `Method`, `AmountToman`, `GiftToman`, `DestinationCardId?`, `Reference?`, `CommandId?` |
| `OperatorGiftCapRequest` | `MaxToman`, `MaxPercent` |
| `CorrectTopUpBody` | `NewAmountToman`, `NewGiftToman`, `Description`, `CommandId?` |
| `GiftRequest` | `GiftToman` |
| `DebtFloorRequest` | `FloorToman?` |
| `LevelRow` | `Name`, `MinimumLifetimeHours`, `DiscountPercent` |
| `BirthdaySettingsBody` | `Percent`, `WindowKind?`, `WindowDays`, `Anchor` |
| `DiscountCapBody` | `MaxCombinedPercent` |
| `CustomerBirthdayBody` | `Year`, `Month`, `Day` |
| `SettingsRequest` | `ShiftsEnabled?`, `MultiOperatorEnabled?`, `ShowErrorCode?` |
| `KioskFreeIdleMinutesRequest` | `KioskFreeUseIdleMinutes` |
| `OpenShiftRequest` | `OpeningFloatToman` |
| `CloseRequest` | `WorkingDay`, `ActualCashToman`, `ActualCardReaderToman`, `DiscrepancyExplanation?`, `SessionActions?`, `NextRecipientUserId?` |
| `KioskProfileRequest` | `IsTestMode`, `NearEndMinutes?`, `AlertSoundId?` |
| `StartGuestBody` | `PrepaidKind?`, `Minutes?`, `AmountToman?`, `OpenPayAtEnd` |
| `CredentialBody` | `LoginName`, `Password` |
| `GameCreateBody` / `GameUpdateBody` | kiosk game catalog fields |
| `PutCredentialRequest` | `NewPassword` |
| Rounding PUT | raw JSON body (parsed manually; role check before parse) |
| PC rates PUT / writeoff cap PUT | `JsonElement` / raw JSON |

---

## Route inventory (live `/api/operator/*` on `37b87112`)

**Count: 122** — GET 49, POST 44, PUT 24, PATCH 2, DELETE 3.

OpenAPI path templates below strip ASP.NET constraints. Success column is the primary happy-path status from the action (not the full error matrix). Auth/role notes combine controller checks and known service-level `RequireManager`/`EnsureManager` (services remain READ-ONLY).

| # | Method | Path (OpenAPI template) | Action | Controller | Request body | Query | Success | Auth / role |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/operator/stations/{stationId}/pairing-code` | `PairingCode` | `KioskOperatorController` | `—` | `—` | 200 | any authenticated operator session |
| 2 | `PUT` | `/api/operator/stations/{stationId}/kiosk-profile` | `KioskProfile` | `KioskOperatorController` | `KioskProfileRequest` | `—` | 200 | Manager|Owner (controller) |
| 3 | `POST` | `/api/operator/sessions/{sessionId}/force-logout` | `ForceLogout` | `KioskOperatorController` | `—` | `—` | 204 | any authenticated operator session |
| 4 | `POST` | `/api/operator/stations/{stationId}/start-guest` | `StartGuest` | `KioskOperatorController` | `StartGuestBody` | `—` | 201 | any authenticated operator session |
| 5 | `PUT` | `/api/operator/customers/{customerId}/credential` | `SetCredential` | `KioskOperatorController` | `CredentialBody` | `—` | 204 | any authenticated operator session |
| 6 | `GET` | `/api/operator/games` | `ListGames` | `KioskOperatorController` | `—` | `—` | 200 | any authenticated operator session |
| 7 | `POST` | `/api/operator/games` | `CreateGame` | `KioskOperatorController` | `GameCreateBody` | `—` | 201 | Manager|Owner (controller) |
| 8 | `PUT` | `/api/operator/games/{id}` | `UpdateGame` | `KioskOperatorController` | `GameUpdateBody` | `—` | 200 | Manager|Owner (controller) |
| 9 | `GET` | `/api/operator/kiosk-credentials` | `Get` | `KioskCredentialsController` | `—` | `—` | 200 | Manager|Owner (controller) |
| 10 | `PUT` | `/api/operator/kiosk-credentials/{role}` | `Put` | `KioskCredentialsController` | `PutCredentialRequest` | `—` | 204 | Manager|Owner (controller) |
| 11 | `POST` | `/api/operator/auth/login` | `Login` | `OperatorAuthController` | `LoginRequest` | `—` | 200 | public (no session) |
| 12 | `GET` | `/api/operator/grid` | `Grid` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 13 | `GET` | `/api/operator/customers/search` | `SearchCustomers` | `OperatorPanelController` | `—` | `string? q` | 200 | any authenticated operator session |
| 14 | `POST` | `/api/operator/customers` | `CreateCustomer` | `OperatorPanelController` | `CreateCustomerRequest` | `—` | 201 | any authenticated operator session |
| 15 | `PUT` | `/api/operator/sessions/{sessionId}/customer` | `LinkSessionCustomer` | `OperatorPanelController` | `LinkCustomerRequest` | `—` | 200/204 | any authenticated operator session |
| 16 | `PUT` | `/api/operator/buffet-only/{openSaleId}/customer` | `LinkBuffetCustomer` | `OperatorPanelController` | `LinkCustomerRequest` | `—` | 200/204 | any authenticated operator session |
| 17 | `PUT` | `/api/operator/customers/{customerId}` | `UpdateCustomer` | `OperatorPanelController` | `—` | `—` | 403 | any authenticated operator session (hard-forbidden) |
| 18 | `POST` | `/api/operator/stations/{stationId}/start` | `StartStation` | `OperatorPanelController` | `ConsoleStartBody` | `—` | 201 | any authenticated operator session |
| 19 | `POST` | `/api/operator/sessions/{sessionId}/game` | `ChangeGame` | `OperatorPanelController` | `GameChangeBody` | `—` | 200 | any authenticated operator session |
| 20 | `POST` | `/api/operator/sessions/{sessionId}/internet` | `ChangeInternet` | `OperatorPanelController` | `InternetChangeBody` | `—` | 200 | any authenticated operator session |
| 21 | `PATCH` | `/api/operator/stations/{stationId}/defaults` | `UpdateDefaults` | `OperatorPanelController` | `UpdateDefaultsRequest` | `—` | 200 | any authenticated operator session |
| 22 | `POST` | `/api/operator/sessions/{sessionId}/bill/open` | `OpenBill` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 23 | `GET` | `/api/operator/sessions/{sessionId}/bill` | `GetBill` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 24 | `GET` | `/api/operator/sessions/{sessionId}/close-settle-preview` | `CloseSettlePreview` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 25 | `POST` | `/api/operator/sessions/{sessionId}/bill/preview` | `PreviewBill` | `OperatorPanelController` | `ConfirmRequest` | `—` | 200 | any authenticated operator session |
| 26 | `POST` | `/api/operator/sessions/{sessionId}/pause` | `PauseSession` | `OperatorPanelController` | `—` | `—` | 204 | any authenticated operator session |
| 27 | `POST` | `/api/operator/sessions/{sessionId}/resume` | `ResumeSession` | `OperatorPanelController` | `—` | `—` | 204 | any authenticated operator session |
| 28 | `PATCH` | `/api/operator/sessions/{sessionId}/player-count` | `ChangePlayerCount` | `OperatorPanelController` | `PlayerCountBody` | `—` | 204 | any authenticated operator session |
| 29 | `POST` | `/api/operator/sessions/{sessionId}/transfer` | `TransferSession` | `OperatorPanelController` | `TransferBody` | `—` | 200 | any authenticated operator session |
| 30 | `POST` | `/api/operator/sessions/{sessionId}/bill/cancel` | `CancelBill` | `OperatorPanelController` | `—` | `—` | 204 | any authenticated operator session |
| 31 | `POST` | `/api/operator/sessions/{sessionId}/bill/surcharge` | `Surcharge` | `OperatorPanelController` | `SurchargeRequest` | `—` | 200 | any authenticated operator session |
| 32 | `POST` | `/api/operator/sessions/{sessionId}/prepaid/duration` | `PrepaidDuration` | `OperatorPanelController` | `PrepaidDurationBody` | `—` | 200 | any authenticated operator session |
| 33 | `POST` | `/api/operator/sessions/{sessionId}/prepaid/amount` | `PrepaidAmount` | `OperatorPanelController` | `PrepaidAmountBody` | `—` | 200 | any authenticated operator session |
| 34 | `GET` | `/api/operator/sessions/{sessionId}/prepaid` | `PrepaidStatus` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 35 | `POST` | `/api/operator/sessions/{sessionId}/prepaid/dismiss-alert` | `DismissPrepaidAlert` | `OperatorPanelController` | `—` | `—` | 204 | any authenticated operator session |
| 36 | `POST` | `/api/operator/sessions/{sessionId}/bill/confirm` | `ConfirmBill` | `OperatorPanelController` | `ConfirmRequest` | `—` | 200 | any authenticated operator session |
| 37 | `GET` | `/api/operator/manual-settle-queue` | `ManualSettleQueue` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 38 | `POST` | `/api/operator/sessions/{sessionId}/manual-settle` | `ResolveManualSettle` | `OperatorPanelController` | `ManualSettleRequest` | `—` | 200 | any authenticated operator session |
| 39 | `GET` | `/api/operator/invoices/{number}` | `GetInvoice` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 40 | `POST` | `/api/operator/invoices/{number}/void` | `VoidInvoice` | `OperatorPanelController` | `VoidRequest` | `—` | 204 | any authenticated operator session |
| 41 | `PUT` | `/api/operator/invoices/{number}/note` | `InvoiceNote` | `OperatorPanelController` | `InvoiceNoteRequest` | `—` | 204 | any authenticated operator session |
| 42 | `POST` | `/api/operator/payments/{paymentLineId}/confirm` | `ConfirmPayment` | `OperatorPanelController` | `—` | `—` | 204 | any authenticated operator session |
| 43 | `POST` | `/api/operator/payments/{paymentLineId}/reject` | `RejectPayment` | `OperatorPanelController` | `—` | `—` | 204 | any authenticated operator session |
| 44 | `GET` | `/api/operator/payments/pending-card-to-card` | `PendingCardToCardPayments` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 45 | `GET` | `/api/operator/catalog` | `Catalog` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 46 | `GET` | `/api/operator/catalog/low-stock` | `LowStock` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 47 | `PUT` | `/api/operator/catalog/items/{id}` | `PutCatalogItem` | `OperatorPanelController` | `PutCatalogItemRequest` | `—` | 200 | any authenticated operator session |
| 48 | `POST` | `/api/operator/catalog/items/{id}/stock-adjust` | `AdjustStock` | `OperatorPanelController` | `StockAdjustRequest` | `—` | 204 | any authenticated operator session |
| 49 | `GET` | `/api/operator/sessions/{sessionId}/sale` | `GetSessionSale` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 50 | `POST` | `/api/operator/sessions/{sessionId}/sale/lines` | `AddSessionSaleLine` | `OperatorPanelController` | `SaleLineRequest` | `—` | 200 | any authenticated operator session |
| 51 | `DELETE` | `/api/operator/sessions/{sessionId}/sale/lines/{lineId}` | `RemoveSessionSaleLine` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 52 | `POST` | `/api/operator/buffet-only/start` | `StartBuffetOnly` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 53 | `GET` | `/api/operator/buffet-only/{openSaleId}` | `GetBuffetOnly` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 54 | `POST` | `/api/operator/buffet-only/{openSaleId}/lines` | `AddBuffetOnlyLine` | `OperatorPanelController` | `SaleLineRequest` | `—` | 200 | any authenticated operator session |
| 55 | `DELETE` | `/api/operator/buffet-only/{openSaleId}/lines/{lineId}` | `RemoveBuffetOnlyLine` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 56 | `POST` | `/api/operator/buffet-only/{openSaleId}/bill/preview` | `PreviewBuffetOnlyBill` | `OperatorPanelController` | `ConfirmRequest` | `—` | 200 | any authenticated operator session |
| 57 | `POST` | `/api/operator/buffet-only/{openSaleId}/checkout` | `CheckoutBuffetOnly` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 58 | `POST` | `/api/operator/buffet-only/{openSaleId}/confirm` | `ConfirmBuffetOnly` | `OperatorPanelController` | `ConfirmRequest` | `—` | 200 | any authenticated operator session |
| 59 | `GET` | `/api/operator/destination-cards` | `DestinationCards` | `OperatorPanelController` | `—` | `—` | 200 | any authenticated operator session |
| 60 | `PUT` | `/api/operator/destination-cards/{id}` | `PutDestinationCard` | `OperatorPanelController` | `PutCardRequest` | `—` | 200 | Manager|Owner (DestinationCardService.UpsertAsync) |
| 61 | `GET` | `/api/operator/users` | `ListUsers` | `OperatorPanelController` | `—` | `—` | 200 | Manager|Owner (OperatorUserService.ListAsync) |
| 62 | `POST` | `/api/operator/users/{id}/unlock` | `UnlockUser` | `OperatorPanelController` | `—` | `—` | 204 | Manager|Owner (OperatorUserService.UnlockAsync) |
| 63 | `GET` | `/api/operator/panel-login-lock/client-ips` | `ListLockedClientIps` | `OperatorPanelController` | `—` | `—` | 200 | Manager|Owner (PanelLoginLockAdminService) |
| 64 | `POST` | `/api/operator/panel-login-lock/client-ips/unlock` | `UnlockClientIp` | `OperatorPanelController` | `UnlockClientIpRequest` | `—` | 204 | Manager|Owner (PanelLoginLockAdminService) |
| 65 | `GET` | `/api/operator/panel-login-lock/ip-settings` | `GetPanelLoginIpLockSettings` | `OperatorPanelController` | `—` | `—` | 200 | Manager|Owner (PanelLoginLockAdminService / settings) |
| 66 | `PUT` | `/api/operator/panel-login-lock/ip-settings` | `PutPanelLoginIpLockSettings` | `OperatorPanelController` | `PutPanelLoginIpLockSettingsRequest` | `—` | 200 | Manager|Owner (PanelLoginIpLockSettingsService) |
| 67 | `POST` | `/api/operator/users` | `CreateUser` | `OperatorPanelController` | `CreateUserRequest` | `—` | 201 | Manager|Owner (OperatorUserService.CreateAsync) |
| 68 | `GET` | `/api/operator/game-titles` | `List` | `OperatorGameTariffController` | `—` | `—` | 200 | Manager|Owner (controller) |
| 69 | `GET` | `/api/operator/game-titles/console-options` | `ConsoleOptions` | `OperatorGameTariffController` | `—` | `—` | 200 | Manager|Owner (controller) |
| 70 | `GET` | `/api/operator/game-titles/selectable` | `ListSelectable` | `OperatorGameTariffController` | `—` | `string mode, int playerCount` | 200 | any authenticated operator session |
| 71 | `POST` | `/api/operator/game-titles` | `Create` | `OperatorGameTariffController` | `SaveGameTitleBody` | `—` | 201 | Manager|Owner (controller) |
| 72 | `PUT` | `/api/operator/game-titles/{id}` | `Update` | `OperatorGameTariffController` | `SaveGameTitleBody` | `—` | 200 | Manager|Owner (controller) |
| 73 | `DELETE` | `/api/operator/game-titles/{id}` | `Delete` | `OperatorGameTariffController` | `—` | `—` | 204 | Manager|Owner (controller) |
| 74 | `GET` | `/api/operator/reports/income/monthly-days` | `MonthlyDays` | `OperatorIncomeMonthDaysController` | `—` | `int year, int month` | 200 | any authenticated operator session |
| 75 | `GET` | `/api/operator/members/customers/{customerId}/wallet` | `GetWallet` | `OperatorMemberController` | `—` | `—` | 200 | any authenticated operator session |
| 76 | `POST` | `/api/operator/members/customers/{customerId}/wallet/top-up` | `TopUp` | `OperatorMemberController` | `TopUpRequest` | `—` | 200 | any authenticated operator session |
| 77 | `GET` | `/api/operator/members/settings/operator-gift-cap` | `GetOperatorGiftCap` | `OperatorMemberController` | `—` | `—` | 200 | any authenticated operator session |
| 78 | `PUT` | `/api/operator/members/settings/operator-gift-cap` | `SetOperatorGiftCap` | `OperatorMemberController` | `OperatorGiftCapRequest` | `—` | 204 | Manager|Owner (EnsureManager in wallet svc) |
| 79 | `GET` | `/api/operator/members/customers/{customerId}/wallet/top-ups` | `ListCorrectableTopUps` | `OperatorMemberController` | `—` | `—` | 200 | any authenticated operator session |
| 80 | `POST` | `/api/operator/members/wallet/top-ups/{topUpGroupId}/correct` | `CorrectTopUp` | `OperatorMemberController` | `CorrectTopUpBody` | `—` | 200 | Manager|Owner |
| 81 | `GET` | `/api/operator/members/wallet/corrections` | `ListCorrections` | `OperatorMemberController` | `—` | `from:DateTime?, to:DateTime?` | 200 | Manager|Owner |
| 82 | `POST` | `/api/operator/members/wallet/pending/{pendingId}/confirm` | `ConfirmTopUp` | `OperatorMemberController` | `—` | `—` | 204 | any authenticated operator session |
| 83 | `POST` | `/api/operator/members/wallet/pending/{pendingId}/reject` | `RejectTopUp` | `OperatorMemberController` | `—` | `—` | 204 | any authenticated operator session |
| 84 | `POST` | `/api/operator/members/customers/{customerId}/wallet/gift` | `Gift` | `OperatorMemberController` | `GiftRequest` | `—` | 200 | any authenticated operator session |
| 85 | `POST` | `/api/operator/members/customers/{customerId}/opening-balance` | `OpeningBalance` | `OperatorMemberController` | `OpeningBalanceRequest` | `—` | 200 | Manager|Owner |
| 86 | `PUT` | `/api/operator/members/settings/debt-floor` | `DebtFloor` | `OperatorMemberController` | `DebtFloorRequest` | `—` | 204 | Manager|Owner |
| 87 | `PUT` | `/api/operator/members/settings/level-ladder` | `LevelLadder` | `OperatorMemberController` | `LevelRow[]` | `—` | 204 | Manager|Owner |
| 88 | `GET` | `/api/operator/members/settings/level-ladder` | `GetLevelLadder` | `OperatorMemberController` | `—` | `—` | 200 | any authenticated operator session |
| 89 | `GET` | `/api/operator/members/packages` | `ListPackages` | `OperatorMemberController` | `—` | `—` | 404 | any authenticated operator session |
| 90 | `PUT` | `/api/operator/members/packages/{productId}` | `UpsertPackage` | `OperatorMemberController` | `—` | `—` | 404 | any authenticated operator session |
| 91 | `POST` | `/api/operator/members/customers/{customerId}/packages/sell` | `SellPackage` | `OperatorMemberController` | `—` | `—` | 404 | any authenticated operator session |
| 92 | `GET` | `/api/operator/members/wallet/pending` | `ListPendingWalletTopUps` | `OperatorMemberController` | `—` | `—` | 200 | any authenticated operator session |
| 93 | `GET` | `/api/operator/members/settings/birthday` | `GetBirthdaySettings` | `OperatorMemberController` | `—` | `—` | 200 | any authenticated operator session |
| 94 | `PUT` | `/api/operator/members/settings/birthday` | `BirthdaySettings` | `OperatorMemberController` | `BirthdaySettingsBody` | `—` | 204 | Manager|Owner |
| 95 | `GET` | `/api/operator/members/settings/discount-cap` | `GetDiscountCap` | `OperatorMemberController` | `—` | `—` | 200 | any authenticated operator session |
| 96 | `PUT` | `/api/operator/members/settings/discount-cap` | `DiscountCap` | `OperatorMemberController` | `DiscountCapBody` | `—` | 204 | Manager|Owner |
| 97 | `GET` | `/api/operator/members/settings/pc-writeoff-cap` | `GetPcWriteOffCap` | `OperatorMemberController` | `—` | `—` | 200 | any authenticated operator session |
| 98 | `PUT` | `/api/operator/members/settings/pc-writeoff-cap` | `PutPcWriteOffCap` | `OperatorMemberController` | `JsonElement` | `—` | 204 | Manager|Owner |
| 99 | `PUT` | `/api/operator/members/customers/{customerId}/birthday` | `SetCustomerBirthday` | `OperatorMemberController` | `CustomerBirthdayBody` | `—` | 204 | any authenticated operator session |
| 100 | `GET` | `/api/operator/pc-rates` | `List` | `OperatorPcRatesController` | `—` | `—` | 200 | Manager|Owner (controller) |
| 101 | `GET` | `/api/operator/pc-rates/{groupId}` | `GetOne` | `OperatorPcRatesController` | `—` | `—` | 200 | Manager|Owner (controller) |
| 102 | `PUT` | `/api/operator/pc-rates/{groupId}` | `Put` | `OperatorPcRatesController` | `JsonElement` | `—` | 200 | Manager|Owner (controller) |
| 103 | `GET` | `/api/operator/settings/rounding` | `Get` | `OperatorRoundingSettingsController` | `—` | `—` | 200 | any authenticated operator session |
| 104 | `PUT` | `/api/operator/settings/rounding` | `Put` | `OperatorRoundingSettingsController` | `—` | `—` | 200 | Manager|Owner (controller) |
| 105 | `GET` | `/api/operator/server-status` | `Get` | `OperatorServerStatusController` | `—` | `—` | 200 | any authenticated operator session |
| 106 | `GET` | `/api/operator/shift/state` | `State` | `OperatorShiftController` | `—` | `—` | 200 | any authenticated operator session |
| 107 | `PUT` | `/api/operator/shift/settings` | `Settings` | `OperatorShiftController` | `SettingsRequest` | `—` | 200 | any authenticated operator session |
| 108 | `PUT` | `/api/operator/shift/settings/kiosk-free-idle` | `KioskFreeIdle` | `OperatorShiftController` | `KioskFreeIdleMinutesRequest` | `—` | 200 | any authenticated operator session |
| 109 | `POST` | `/api/operator/shift/open` | `Open` | `OperatorShiftController` | `OpenShiftRequest` | `—` | 200 | any authenticated operator session |
| 110 | `GET` | `/api/operator/shift/close/preview` | `Preview` | `OperatorShiftController` | `—` | `—` | 200 | any authenticated operator session |
| 111 | `GET` | `/api/operator/shift/jalali/{jalaliYear}/{jalaliMonth}/{jalaliDay}` | `JalaliToGregorian` | `OperatorShiftController` | `—` | `—` | 200 | any authenticated operator session |
| 112 | `GET` | `/api/operator/shift/gregorian/{year}/{month}/{day}` | `GregorianToJalali` | `OperatorShiftController` | `—` | `—` | 200 | any authenticated operator session |
| 113 | `POST` | `/api/operator/shift/close` | `Close` | `OperatorShiftController` | `CloseRequest` | `—` | 200 | any authenticated operator session |
| 114 | `GET` | `/api/operator/reports/income/daily` | `Daily` | `OperatorReportsController` | `—` | `int year, int month, int day` | 200 | any authenticated operator session |
| 115 | `GET` | `/api/operator/reports/income/monthly` | `Monthly` | `OperatorReportsController` | `—` | `int year, int month` | 200 | any authenticated operator session |
| 116 | `GET` | `/api/operator/reports/income/yearly` | `Yearly` | `OperatorReportsController` | `—` | `int year` | 200 | any authenticated operator session |
| 117 | `GET` | `/api/operator/reports/history` | `History` | `OperatorReportsController` | `—` | `DateTime? fromUtc, DateTime? toUtc, string? stationId, Guid? customerId, Guid? operatorId, string? method` | 200 | any authenticated operator session |
| 118 | `GET` | `/api/operator/reports/history/export` | `Export` | `OperatorReportsController` | `—` | `DateTime? fromUtc, DateTime? toUtc, string? stationId, Guid? customerId, Guid? operatorId, string? method` | 200 | any authenticated operator session |
| 119 | `GET` | `/api/operator/reports/usage` | `Usage` | `OperatorReportsController` | `—` | `DateTime fromUtc, DateTime toUtc` | 200 | any authenticated operator session |
| 120 | `GET` | `/api/operator/reports/free-use` | `FreeUse` | `OperatorReportsController` | `—` | `DateTime fromUtc, DateTime toUtc` | 200 | any authenticated operator session |
| 121 | `GET` | `/api/operator/reports/wallet/cu8` | `Cu8` | `OperatorReportsController` | `—` | `—` | 200 | any authenticated operator session |
| 122 | `GET` | `/api/operator/reports/close/{closeRecordId}/income` | `CloseIncome` | `OperatorReportsController` | `—` | `—` | 200 | any authenticated operator session |

---

## Drift-guard requirements (TDD)

### RED → GREEN plan (Stage 3; after Clarify + approve)

1. **RED (base)**: Add drift-guard test first against unmodified `openapi.json` → assert fails because live operator endpoints are not covered.
2. **GREEN**: Update `openapi.json` per Clarify-locked documentation depth until the guard passes.
3. **Mutants (must stay RED)**:
   - **M1**: Remove one live operator path’s method from `openapi.json`.
   - **M2**: Change one documented method verb (e.g. `get` → `post`) for a live path.
   - **M3** (only if Clarify requires stale-extra detection): Add a fake `/api/operator/__drift_probe` operation → fail; or leave as N/A if out of scope.
4. Guard must use live app metadata — **not** source-regex over controller `.cs` files.

### Implementation notes (non-binding until plan)

- Prefer `IApiDescriptionGroupCollectionProvider` for method+path+parameters; `EndpointDataSource` acceptable for route/method discovery.
- Normalize templates (strip `:guid`/`:int`/`:long`) before compare.
- Filter to paths starting with `/api/operator` (case-insensitive).

---

## Assumptions (non-Clarify defaults used only for inventory)

- Inventory includes every MVC action under `[Route("api/operator...")]` including always-404 package stubs and hard-403 customer update.
- OpenAPI path parameter style matches existing file (`{id}` not `{id:int}`).
- Stage 3 will not regenerate the entire openapi document from Swashbuckle unless Clarify says so; expected approach is surgical edits to committed JSON plus the new test.

---

## Clarifications

**Status: OPEN** — numbered questions in [`clarify-questions.md`](./clarify-questions.md). **Do not invent answers.** Stage 2 (`plan.md` / `tasks.md` / `analyze.md`) waits until **0** open clarify questions.

