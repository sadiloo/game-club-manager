# Clarify questions — S51-01 test-DB isolation

**Feature dir**: `specs/003-forms-s51-01-testdb`  
**Spec**: `spec.md` (draft until LOCK-1)  
**Round**: specify → **clarify STOP** (agent does **not** answer below)

Coordinator / owners: pick **one option letter per question** (or short "Other: …"). Answers are copied verbatim into `spec.md` § Clarifications. Tag shows who decides.

---

## 1. Criterion 8 — leftover `gameclub_test_*` DBs listed in the log

**Tag**: TECHNICAL (بن)

**Context**: Criterion 8 requires leftover `gameclub_test_*` databases after the ubuntu net10 Server suite to be **listed in the log** (and effectively zero). The allow-list permits only **exactly four** `ci.yml` line changes (port map + two Port= env lines + one `psql -p`). No new workflow step is in that four-line budget.

**Options**

- **A)** Print the leftover list from **inside the Server.Tests suite** (e.g. assembly fixture / collection teardown on the factory path) so `ci.yml` stays at the four port lines only.
- **B)** Keep listing in **CI workflow**, accepting that criterion 2's "exactly four lines" is amended after LOCK-1 to add one small leftover-list/`psql` step (explicit criteria mutant — only if بن amends).
- **C)** **Hybrid**: suite prints leftovers it can see on the test connection; workflow four-line port change only; no extra workflow step; leftover proof for criterion 8 is the suite log lines on the CI SHA.

**Trade-off**: A/C keep the four-line `ci.yml` gate; B is the most familiar ops shape but needs a criteria amendment; A needs careful teardown ordering so the list runs after dispose.

---

## 2. Criterion 8 — leftovers: list-only vs fail the job

**Tag**: TECHNICAL (بن)

**Context**: Criterion 8 says leftovers are "listed in the log" and "No leftover `gameclub_test_*` DBs after the run". Unclear whether a non-zero leftover count must **fail** the suite/job or only appear as evidence for review.

**Options**

- **A)** **Fail loud** if any `gameclub_test_*` remains after teardown (non-zero count → test/job failure).
- **B)** **List only** (always print count + names); review/QA judge zero; suite stays green if tests passed.
- **C)** **Fail loud in CI / Release only**; list-only for local Debug runs.

**Trade-off**: A matches "no leftover" as a hard gate; B is weaker for automation; C splits environments and needs a clear CI signal.

---

## 3. DONE list D3 vs بن allow-list (LOCK-1 wording)

**Tag**: BUSINESS (صادق)

**Context**: DONE D3 (صادق-approved text) says only `GameClubWebApplicationFactory` + the new test file change, **no CI yaml**. بن rulings + GO criteria item 2 widen the allow-list to `GameClubPrefixedTestDatabase.cs` and the **exact four** `ci.yml` lines. Spec already records the widen; LOCK-1 needs an explicit owner OK so D3 is not read as forbidding those files.

**Options**

- **A)** **Accept بن widen for LOCK-1**: D3 means "no `src` / shell / WPF"; PrefixedTestDatabase + four-line `ci.yml` are in scope as already ruled.
- **B)** **Keep D3 literal**: forbid `ci.yml` and PrefixedTestDatabase edits; reopen with بن how G1–G3 and criterion 2 can ship.
- **C)** **Rewrite D3 text** in the locked criteria/DONE list to name the four allow-list paths explicitly (same substance as A, clearer audit trail).

**Trade-off**: A unblocks implement with current brief; B is a hard conflict/STOP risk; C is documentation hygiene for LOCK-1.

---

## 4. Existing `Dispose` catch on drop failure

**Tag**: TECHNICAL (بن)

**Context**: `GameClubPrefixedTestDatabase.Dispose` today catches drop exceptions, writes to `Console.Error`, and does **not** rethrow (`GameClubPrefixedTestDatabase.cs` ~L68–81). Criterion 10 forbids new catch-ignore / `|| true`. Unclear whether this existing swallow must change in this topic (file is on the allow-list) or stay untouched as pre-existing harness behaviour.

**Options**

- **A)** **Leave the catch as-is** this round; do not treat it as a new catch-ignore; leftover listing (Q1/Q2) is the visibility path for failed drops.
- **B)** **Rethrow after log** so a failed drop fails the test/process; may surface new reds if drop races exist.
- **C)** **Defer** any Dispose-catch change to a FOLLOW-UP; implement G1–G3 + isolation without touching the catch block.

**Trade-off**: A/C minimize scope; B strengthens "drop yours" but can churn CI if drops flake; C keeps the diff surgical for G1–G3.

---

## 5. G1 after remove silent default — local/dev expectation

**Tag**: BUSINESS (صادق)

**Context**: G1 removes the silent `localhost:55432/postgres` fallback. Local and agent runs of `GameClub.Server.Tests` will **fail at startup** unless `GAMECLUB_TEST_DATABASE` is set (Host=localhost; Port=55432; …). Docs/`scripts/**` are **not** on the allow-list for this topic.

**Options**

- **A)** **Fail loud only** — no docs/script changes this round; developers/agents must export the env (FOLLOW-UP for docs if needed).
- **B)** Require a **same-PR** note somewhere on the allow-list only (e.g. comment on the throw in PrefixedTestDatabase) stating the required env shape.
- **C)** **STOP / FOLLOW-UP first** — do not implement G1 until a docs or script path is separately approved (would need allow-list amendment).

**Trade-off**: A matches current allow-list and criterion 3; B is minimal discoverability; C delays the topic.
