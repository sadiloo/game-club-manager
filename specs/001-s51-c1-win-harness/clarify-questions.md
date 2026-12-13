# Clarify questions — S51-C1 Windows integration harness

Coordinator: answer each question by option letter (or short text if "Other"). Answers will be copied verbatim into `spec.md` § Clarifications. Do not assume defaults.

---

## 1. Windows CI Postgres port and `GAMECLUB_TEST_DATABASE`

**Context**: Workflow and `ci-integration.ps1` default to `localhost:5432` and shared `gameclub_test_ci`. Task policy cites `55432` + `gameclub`/`gameclub` and unique `gameclub_test_*` names.

**Options**

- **A)** Keep Chocolatey Postgres on **5432** for the service; harness only mints **unique `gameclub_test_<id>`** names on that port (no second listener).
- **B)** Add or require a **55432** listener (or sidecar Postgres) for all integration test traffic; workflow/harness env uses **55432** + `gameclub` credentials; 5432 is install-only or health-check only.
- **C)** **Hybrid**: main job service stays on 5432; OOP live server and harness-created DBs use **55432** with unique names; shared reset paths use one documented primary port per phase.

**Trade-off**: A is smallest workflow change but highest collision risk on a busy runner; B aligns with Linux Server.Tests policy but is more install/ops work on Windows; C splits complexity between phases and owners.

---

## 2. Deadman versus phase/global time caps

**Context**: `ci-integration-deadman.ps1` uses a fixed ~18-minute UTC deadline; phase watchdogs use `WATCHDOG TIMEOUT` / exit 124. T21: deadman stopped firewall before the phase cap.

**Options**

- **A)** Keep the **wall-clock supervisor** only; improve messages so deadman vs `WATCHDOG TIMEOUT` vs `GlobalDeadline` are clearly labeled (no new idle detection).
- **B)** Add a separate **idle/no-output deadman** (heartbeat or phase-log stall for N seconds) and keep wall-clock + phase caps; three distinct failure strings.
- **C)** **Replace** the 18-minute wall supervisor with idle-only deadman + existing phase/global caps (no parallel wall deadman).

**Trade-off**: A is minimal code but may not fix stall-vs-cap confusion; B is clearest for triage but needs tuning N and heartbeat plumbing; C reduces early kills on long-but-active phases but weakens an absolute backstop if caps are misconfigured.

---

## 3. Phase inventory enforcement scope

**Context**: Firewall phase already compares trx to discovered count; live-checkpoint has a count check. R6 asks for counts per phase and fail on 0 or early stop.

**Options**

- **A)** **MVP**: Enforce inventory only on **firewall** (`PcInternetFirewall`) and **live-checkpoint** phases (extend current asserts to pass/fail/skip summary).
- **B)** **Full**: Enforce on every phase listed in `spec.md` (builds through oracle) with discovered vs executed and console/trx reconciliation.
- **C)** **Full list + builds optional**: All **dotnet test** phases as in B; **build** phases log only (no fail on inventory), still fail build errors normally.

**Trade-off**: A ships fastest and targets known gaps (T21/C1); B gives a complete audit trail but more harness code and flaky trx edge cases; C avoids pretending build steps have “tests” while covering all test phases.

---

## 4. Documentation location for harness behaviour

**Context**: KERNEL asks docs in the same commit when behaviour changes; product specs stay in `docs/specs/`.

**Options**

- **A)** Document harness behaviour only under **`specs/001-s51-c1-win-harness/`** (plan/tasks + short harness README in feature dir).
- **B)** Add or update a **durable `docs/` page** (e.g. `docs/ci/windows-kiosk-integration.md`) referenced from README or AGENTS; feature dir holds Spec Kit artifacts only.
- **C)** **Both**: feature dir for Spec Kit traceability; **`docs/`** gets a user-facing runbook with log markers and failure cheatsheet.

**Trade-off**: A avoids doc churn outside allowed paths debate; B helps operators who do not read Spec Kit dirs; C is most complete but duplicates unless cross-linked tightly.
