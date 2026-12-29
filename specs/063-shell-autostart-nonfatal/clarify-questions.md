# /speckit.clarify — 063-shell-autostart-nonfatal (unanswered)

Generated from `specs/063-shell-autostart-nonfatal/spec.md` (Stage 1 PLAN lane).

**Owner / coordinator answer only** — the planning agent did **not** select options.

**Stop condition**: Answer Q1–Q3 (and update `spec.md` § Clarifications), then proceed to implement approval. Until then, Stage 3 is blocked.

---

## Q1 — Long-term ownership of Shell autostart at Windows logon

**Tag**: BUSINESS (صادق) — product / deployment

**Context (verified on base `8817b74f`)**:

- Shell writes **`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`** value **`CheckpointShell`** (`AutostartRegistry.cs:20`, `125-132`; `ShellPaths.cs:26`).
- Installer does **not** create a Run entry; it only launches Shell once post-install (`installer/server/CheckpointServer.iss:146`).
- Server PCs may use per-operator Windows accounts (e.g. admin **SL King**) or a shared station user (e.g. **`gamenet`** on kiosks — different product surface).

**Question**: After P0 “never crash”, which direction should Checkpoint take for **logon autostart**?

**Kiosk / multi-user implications**:

| Option | Hive | Who gets Shell at logon | Typical write privilege |
| --- | --- | --- | --- |
| **A** | **HKLM** `...\Run` (installer sets during elevated Setup) | **All users** on the machine | Installer / admin once; Shell reads/verifies only |
| **B** | **HKCU** `...\Run` (Shell writes, current code path) | **Only the Windows user** who ran Shell / toggled tray | Standard user can write own HKCU; per-user opt-out (`CheckpointShellDisabled`) |
| **C** | Keep **B’s hive and write attempts**, but **P0 = non-fatal only** (no installer/registry policy change yet) | Same as B | Same as B; failures are logged and ignored |

- **A)** Installer (elevated) owns **`HKLM\...\Run`** `CheckpointShell`; Shell on load **must not** write Run — only read/verify path matches installed `GameClub.Shell.exe` and log mismatch. Tray “autostart” may require elevating or delegating to installer repair.
- **B)** Shell continues to **own HKCU Run** (status quo intent); ensure writes stay HKCU; P0 non-fatal catch still required.
- **C)** **P0 hotfix only**: wrap current HKCU writes in non-fatal try/catch + log; defer A vs B product decision.

*Plan note for coordinator: option **C** is the smallest Stage 3 diff; A/B are follow-up specs (`tasks.md` Phase 5).*

---

## Q2 — Warning log shape for autostart registration failure

**Tag**: TECHNICAL (بن) — observability / tests

**Context**:

- Shell already logs English technical lines via `ShellFileLog.Write` (`ShellFileLog.cs:9-16`); file pattern `shell-{yyyyMMdd}.log` under `ShellPaths.ShellLogsDir`.
- FR-001 requires a **warning** when catch triggers. Tests must assert logging **behaviourally** (no regex on `MainWindow` source).

**Question**: How should tests observe the warning?

- **A)** **File-based**: production calls `ShellFileLog.Write` with a fixed token prefix (e.g. `autostart-register-failed exception=UnauthorizedAccessException`) — integration test tails today’s log file after load.
- **B)** **Injectable sink**: add `ShellSeams.ShellLogWrite` (default `ShellFileLog.Write`); production uses seam; unit/integration tests capture messages in memory (single code path, same pattern as `ShellBlankRaceTrace`).
- **C)** **Outcome-only**: tests assert load survival + `WebViewReadyForTests` only; logging content is verified manually in Stage 3 evidence, not automated.

**Question**: Exact **log line format** (pick or supply):

- **A)** Single English line: `autostart-register-failed exception={TypeName}` (no Persian; no PII paths).
- **B)** Include normalized hive/key constant only: `autostart-register-failed hive=HKCU key=Run value=CheckpointShell exception={TypeName}`.
- **C)** Coordinator supplies a different fixed format (must stay English technical; no invented operator-facing Persian).

---

## Q3 — Tray menu autostart toggle (`SetEnabled`) fault tolerance

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Context**:

- Tray item `اجرای خودکار پنجره با ویندوز` toggles `AutostartRegistry.SetEnabled` (`ShellTrayHost.cs:42-46`, `94-96`), which calls `SetRunValue` / `DeleteRunValue` — same registry surface as load path.
- P0 incident was **startup** (`OnLoadedAsync`), but toggle can throw the same exceptions.

**Question**: Should **FR-001** apply to tray toggle as well?

- **A)** **Yes** — `SetEnabled` uses the same catch/log/non-fatal pattern; toggle may no-op on failure (checkbox state may not match registry until retry).
- **B)** **No** — only `OnLoadedAsync` is guarded; toggle remains strict-throw (operator sees crash only when using menu).
- **C)** **Yes, but UX**: non-fatal + show existing balloon/message pattern via `ShellSeams.Notifications` with **coordinator-supplied** copy (no agent-invented Persian).
