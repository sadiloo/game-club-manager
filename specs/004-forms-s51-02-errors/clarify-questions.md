# Clarify questions — S51-02 operator Persian server errors

**Feature dir**: `specs/004-forms-s51-02-errors`  
**Spec**: `spec.md` (draft until answers land in § Clarifications)  
**Round**: clarify — **do not answer here**. Only صادق answers **BUSINESS**; بن answers **TECHNICAL**. Record verbatim answers (msg id + time) into `spec.md` § Clarifications in a later turn.

LOCK-1 criteria C1–C6 are frozen. These questions only choose copy/layout/scope details that C1–C6 leave open. Nothing here adds or weakens a criterion.

---

## 1. Copy authority when PR #51 sources disagree

**Tag**: BUSINESS (صادق)

**Context**: Ui/Ux §11 is not in `docs/specs/` on base `00474351`. The brief says use PR #51 strings. For the same ApiException `code`, PR #51 sometimes has **different** Persian in (a) server throw-site strings (e.g. DomainServices / Operator* after localization) vs (b) client `cp-layer.js` `ERROR_MAP` (e.g. `station_busy`, `forbidden`, `stale_version`). C2 needs one server `message` per code in the middleware catalog. Invented text = defect.

**Options**

- **A)** Prefer PR #51 **server throw-site** Persian for each code when that branch localized it; use `ERROR_MAP` only when the server side stayed English or absent.
- **B)** Prefer PR #51 **`ERROR_MAP` / `CP_ERR`** as the operator-facing catalog for every overlapping code; ignore server throw-site wording on that branch.
- **C)** **Per-code pick list** supplied by صادق (table in the clarify answer): named codes use ERROR_MAP; the rest use server throw-site; any code missing both stays blocked until named.

**Trade-off**: A matches “server is source of truth for `message`”; B matches what the in-panel forms client already showed operators; C is slowest but avoids silent product picks.

---

## 2. One Persian per `forbidden` (and similar) vs context variants

**Tag**: BUSINESS (صادق)

**Context**: PR #51 `ERROR_MAP` special-cases `forbidden` by client `ctx.scope` (`void_invoice` / `level_ladder` / `manager_action`) with three different sentences. The server throws a single code `forbidden` from many sites (manager-only catalog, reports, void, unlock, etc.) with no scope extra today. This slice cannot invent extras or touch `app.js`. C2 requires Persian for code `forbidden` with status/`code` unchanged.

**Options**

- **A)** **One fixed** Persian for all operator `forbidden` responses (pick the PR #51 `forbidden_manager`-style general sentence, or another single sentence صادق names in the answer).
- **B)** Keep server `message` as **one generic** Persian now; context-specific sentences stay a **FOLLOW-UP** (client map or future `Extras.scope`) — still satisfies C2 with one catalog entry.
- **C)** Require **Extras.scope** (or similar) from call sites this slice — **rejected by default** because it needs call-site edits (money/auth risk) and is outside the allow-list unless بن widens scope.

**Trade-off**: A/B stay middleware-only; C likely forces allow-list / C5 conflict. If C is desired, treat as STOP / criteria amendment, not silent implement.

---

## 3. Generic fallback + HTTP 500 body text

**Tag**: BUSINESS (صادق)

**Context**: C1 unknown billing code → “generic Persian fallback” with code preserved. C3 unhandled → 500 with “generic Persian text”. PR #51 / `CP_ERR.generic` uses: «کار انجام نشد. دوباره تلاش کنید.» Auth/login strings must not change (out of scope).

**Options**

- **A)** Use **exactly** «کار انجام نشد. دوباره تلاش کنید.» for both C1 unknown fallback and C3 500 `message`.
- **B)** Same sentence for C1 unknown fallback; **different** 500 sentence that صادق supplies in the answer (still Persian, no technical detail).
- **C)** Block implement until Ui/Ux §11 is checked into the repo and names the generic/500 strings (FOLLOW-UP doc first).

**Trade-off**: A unblocks from PR #51; B allows a stricter product split; C delays the slice.

---

## 4. Catalog overwrite vs pass-through when `ApiException.Message` is already Persian

**Tag**: TECHNICAL (بن)

**Context**: Some sweep codes are already FA at throw sites on main (game tariffs, session internet/game support, etc.). C2 still requires catalog coverage + Contains asserts. Middleware can either always replace `message` from the catalog for sweep codes, or pass through when the thrown message already contains Persian letters.

**Options**

- **A)** **Always overwrite** from the catalog for every sweep-list code (and every known billing code). Throw-site language becomes irrelevant for operator responses (still no throw-site edits).
- **B)** **Pass through** when `message` matches `[\u0600-\u06FF]`; otherwise catalog or generic fallback. Catalog still required for EN codes; FA-only codes need catalog entries only if A is not chosen — under B, FA pass-through may leave Contains asserts tied to throw-site text.
- **C)** Overwrite for EN/MIXED codes; pass through for codes whose **all** main throw sites are already FA (hybrid).

**Trade-off**: A makes one swappable resource the sole operator-visible source (clean mutants); B/C reduce duplicate strings but couple tests to throw sites that this slice must not edit.

---

## 5. `DbUpdateException` conflict messages in `ApiMiddleware`

**Tag**: TECHNICAL (بن)

**Context**: On main, `WriteConflictAsync` still emits English for `station_busy`, `already_paused`, `closed` (`ApiMiddleware.cs:85–104`). These are **not** `ApiException` throws, so they are outside the literal C2 “ApiException code” wording, but they are operator-visible English on the same JSON shape. Allow-list includes `ApiMiddleware.cs`.

**Options**

- **A)** **In scope this slice**: map those three conflict writes through the same catalog (Persian `message`, keep status 409 and `code` / `error`). Not a new LOCK-1 criterion — implementation detail under C2 spirit + allow-list.
- **B)** **Out of scope**: leave the three English conflict strings unchanged; FOLLOW-UP only.
- **C)** Out of scope for Persian text, but add a **test that documents** current English so a later slice cannot regress silently — still no Persian claim.

**Trade-off**: A closes an obvious English leak in the only file we edit; B keeps the diff smaller and sticks to ApiException/BillingException letters of C1–C2.

---

## 6. Unhandled 500 JSON `code` / `error` value

**Tag**: TECHNICAL (بن)

**Context**: C3 requires 500 + generic Persian text and no leak. C4 requires the `error` key kept and no problem+json. Main has no catch-all today. PR #51 used `text/plain` “Internal Server Error” (incompatible with C3 Persian + C4 `error` key). Need a stable `code`/`error` string for the JSON body.

**Options**

- **A)** Use fixed code **`internal_error`** for both `error` and `code`, `message` = generic Persian (Q3), `Content-Type: application/json`.
- **B)** Use fixed code **`server_error`** (same shape as A).
- **C)** Omit a dedicated code string and set `error`/`code` to a **generic** token بن names in the answer; still JSON with `error` key.

**Trade-off**: A/B are boring and test-stable; naming is the only product-adjacent bit (kept TECHNICAL as wire contract for kiosk/other clients).

---

## 7. Catalog type layout (still one swappable resource)

**Tag**: TECHNICAL (بن)

**Context**: Brief names new `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` and “Persian message catalog as ONE swappable resource (code → text)”. C1 is billing-focused; C2 needs ApiException sweep codes too. R2b: mapper testable without HTTP host.

**Options**

- **A)** **Single type/file** `BillingExceptionUserMessages` (or rename-equivalent) holding **all** code→text entries (billing + sweep) and `ForCode` / fallback.
- **B)** One **resource** (e.g. shared dictionary module) with two thin façades (`BillingExceptionUserMessages` + `OperatorApiExceptionUserMessages`) that read the same map.
- **C)** Billing-only file as named in the brief; ApiException map inlined beside middleware tests — still one dictionary instance wired once in middleware (no second source of truth).

**Trade-off**: A is simplest; B mirrors naming without duplicating strings; C risks two sources unless review enforces a single map object.

---

End of clarify questions. **STOP** after this file is committed locally (no push; no self-answers).
