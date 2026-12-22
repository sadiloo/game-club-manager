# Tasks: OpenAPI coverage for `/api/operator/*` (Issue #16)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/openapi-operator-routes`  
**Status**: Stage 2 complete — Stage 3 implement only after explicit `APPROVED: implement 051-openapi-operator-routes`. **NO PR** this turn.  
**Rule**: TDD — **RED drift-guard first** on base `37b87112`, then GREEN `openapi.json` update. Fence: plan.md Stage 3 allow-list. Bidirectional drift (**Q2=B**). Accurate contract (**Q3=B**). Omit 3 tombstones (**Q1=B**). Cookie `OperatorSession` (**Q5=A**). Non-operator paths untouched (**Q4=A**). English + error **codes** only — zero invented Persian. Zero edits to `OperatorControllers.cs` / `DomainServices.cs` / `wwwroot/**` / migrations / `PackageRemoval*` / other product `.cs`.

**Coverage**: Live **122** = document **119** + tombstones **3**.

---

## Phase 0 — Gate (before any product/openapi/test edit)

- [ ] T000 Confirm explicit `APPROVED: implement 051-openapi-operator-routes` (parent GO) before writing Stage 3 code or editing `openapi.json`
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list in `plan.md` / `spec.md`; working tree has no accidental out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** + **Q1=B / Q2=B / Q3=B / Q4=A / Q5=A** + Persian English/codes-only still hold (بن, 2026-12-22 16:18 Tehran)
- [ ] T003 [P] Confirm base ancestry from `37b8711285af306cc7ef26b0b7e5221cf66a5b43`; ground truth: openapi has 6 operator ops; live 122; tombstones 3
- [ ] T004 [P] Confirm fence never includes `OperatorControllers.cs`, `DomainServices.cs`, `wwwroot/**`, migrations, `AppDbContext` model, `PackageRemoval*`, other product `.cs`
- [ ] T005 [P] Confirm test file name `OpenApiOperatorRoutesDriftTests.cs` and arithmetic `122 = 119 + 3`

**Checkpoint**: Implement unlocked; fence + Q locks confirmed. No code/openapi yet.

---

## Phase 1 — RED tests (no openapi green yet)

**Harness**: `GameClubWebApplicationFactory`; discover via `IApiDescriptionGroupCollectionProvider` and/or `EndpointDataSource`. Load committed `openapi.json`. Normalize path templates. **No** source-regex over controllers. No sleeps/retries. No `Skip=`.

**File**: `tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs` (NEW)

- [ ] T1.1 Add test class with explicit **commented** `PackageTombstones` exclusion list (3 paths) (**Q1=B**)
- [ ] T1.2 [P] Assert `openapi.json` parses as JSON; `openapi` version is 3.x; `paths` is object (**Q2=B**)
- [ ] T1.3 [P] Assert every `$ref` in the document resolves (**Q2=B**)
- [ ] T1.4 Discover live `/api/operator/*` `(method, normalized path)` set; assert count **122** on this base (or soft: ≥119 and contains all inventory paths)
- [ ] T1.5 Build `expected = live − PackageTombstones` (**119**); assert every expected op exists in openapi operator ops — **must RED on base** (only 6 ops today) (**MI-1**, **FR-004**)
- [ ] T1.6 Assert no openapi `/api/operator/*` op outside `live` (**stale-extra**) (**Q2=B**)
- [ ] T1.7 Assert none of the 3 tombstones appear in openapi (**Q1=B**) — may already pass on base; keep as regression
- [ ] T1.8 [P] Assert `live.Count == openapiOperatorOps.Count + PackageTombstones.Length` when all tombstones are still live (**SC-001**)
- [ ] T1.9 Record RED evidence (log path / filter) for T1.5 failure reason (missing coverage)

**Checkpoint**: Phase 1 tests exist; **T1.5 fails for the right reason on unmodified base**. No Skip. No openapi green yet.

---

## Phase 2 — GREEN openapi (allow-list only)

**Allow-list**: `src/GameClub.Server/openapi.json`, `OpenApiOperatorRoutesDriftTests.cs`, `specs/051-openapi-operator-routes/**`.  
**Never**: `OperatorControllers.cs`, `DomainServices.cs`, any other product `.cs`, `wwwroot/**`, migrations, `PackageRemoval*`, non-operator `paths` (**Q4=A**).

### 2A — Components

- [ ] P2.1 Add `components.securitySchemes.OperatorSession` cookie `gameclub_operator` (**Q5=A**); preserve `ApiKey`
- [ ] P2.2 Add shared `components.schemas.OperatorApiError` (`error`, `code`, `message`; `additionalProperties: true`) — English descriptions; **no** Persian
- [ ] P2.3 Add request/body schemas from spec DTO index as needed for `$ref` (PaymentWire / ManualSettleRequest reuse, LevelRow, RateRowBody, WorkingDayInput, CloseSessionAction, OpeningBalanceRequest, all controller request records for in-scope ops)

### 2B — Document 119 operations

- [ ] P2.4 For each in-scope inventory route (all **122** minus **3** tombstones): ensure path+method exists with accurate-contract fields (**Q3=B**):
  - path + query parameters
  - requestBody `$ref` or object schema when present
  - primary success response (200/201/204/…)
  - `security: []` for login; `OperatorSession` for all other operator ops (**Q5=A**)
  - Manager\|Owner note + **403** `forbidden` on the 31 gated ops (plan list)
  - error responses with **codes** (401/400/403/404/409/500 as applicable) — English only
- [ ] P2.5 Upgrade the existing 6 sparse operator ops to the same accurate-contract depth
- [ ] P2.6 **Omit** the 3 package tombstones entirely from `paths` (**Q1=B**)
- [ ] P2.7 Do **not** modify non-`/api/operator/*` path entries (**Q4=A**); only add needed schemas/securitySchemes
- [ ] P2.8 Grep/review: **zero** Persian script characters introduced in `openapi.json`

### 2C — Verify green + build

- [ ] P2.9 All T1.* green against updated openapi; openapi operator op count **119**
- [ ] P2.10 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` + targeted `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "OpenApiOperatorRoutesDrift"` green
- [ ] P2.11 Release build `-warnaserror` **0W/0E**
- [ ] P2.12 Diff fence: only allow-list files; CRLF=0; trailing LF; no new `Skip=`

**Checkpoint**: Drift GREEN; 119 documented; tombstones absent; fence clean; warnaserror clean.

---

## Phase 3 — Mutants / failure proofs

Apply one at a time on Stage 3 head (temp mutate openapi or use test helper that loads a mutated document); named RED; restore; `git status --short` clean of mutant residue.

- [ ] V1 **MI-1** (already shown in Phase 1): unmodified base → RED missing — record evidence
- [ ] V2 **MI-2** Remove one in-scope operator method from openapi → RED missing → restore → GREEN
- [ ] V3 **MI-3** Change one documented verb (e.g. `get`→`post`) → RED → restore → GREEN
- [ ] V4 **MI-4** Add stale `POST /api/operator/__drift_probe` → RED stale-extra → restore → GREEN
- [ ] V5 **MI-5** Add one package tombstone path to openapi → RED tombstone assert → restore → GREEN
- [ ] V6 **MI-6** Break a `$ref` (point to missing schema) → RED ref resolve → restore → GREEN
- [ ] V7 **MI-7** Invalid JSON / truncated openapi (via helper) → RED parse → restore → GREEN
- [ ] V8 Record kill evidence for all mutants; full `scripts/agent/test.sh all` (net10.0) once at end; trailing LF / CRLF=0

**Checkpoint**: All listed mutants killed; zero survivors; no regex proofs.

---

## Phase 4 — Polish / stop

- [ ] T4.1 Confirm Stage 3 diff name-only ⊆ allow-list
- [ ] T4.2 Confirm **no** `APPROVED` self-issue; PR only when later process asks (this Spec Kit Stage 2/3 brief: **NO PR** until instructed)
- [ ] T4.3 Update spec/plan notes only if live discovery count drifts; keep `122 = 119 + 3` arithmetic explicit

---

## Task → criterion map

| Criterion | Tasks |
| --- | --- |
| FR-001 / SC-001 (119 docs) | P2.4–P2.6, P2.9, T1.8 |
| FR-003..006 drift + `$ref` + tombstones | T1.*, V2–V7 |
| FR-008 accurate contract | P2.3–P2.5 |
| FR-009 / Q4=A | P2.7, T4.1 |
| FR-010 / Q5=A | P2.1, P2.4 security |
| FR-011 Persian | P2.8 |
| FR-007 fence | T004, P2.12, T4.1 |
| warnaserror | P2.11 |
