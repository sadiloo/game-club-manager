# /speckit.clarify — 063-shell-autostart-nonfatal (**RESOLVED**)

**Feature dir**: `specs/063-shell-autostart-nonfatal`  
**Resolved**: coordinator بن, ask-hs5emn, 2026-12-29 03:51 (UTC+3:30) — answers verbatim in [spec.md](./spec.md) § Clarifications.

**0 open clarify questions.** Stage 1 r3 addresses PLAN NO-GO on r2 ([REPORT-r2](/cursor/stores/bot/briefs/shell-autostart-p0/plan/stage2/REPORT-r2.md)). **STOP before implement** until `APPROVED`.

**Q3 verbatim copy file (F-6)**: `/cursor/stores/bot/briefs/shell-autostart-p0/q3-copy.md` (sha256 `87d391d0551d4fdf4a1a59179e9dfcf6df7f1378ed63aaf89ad1326b6556f671`).

---

## Q1 — Long-term ownership of Shell autostart at Windows logon

**Tag**: BUSINESS (صادق)

**Answer (locked)**: **C** — P0 hotfix only. Current HKCU writes become non-fatal with a log line. The A/B ownership decision is deferred to a separate spec; don't block on it.

**Options** (historical):

- **A)** Installer owns HKLM Run — **deferred**
- **B)** Shell owns HKCU Run — **deferred**
- **C)** P0 non-fatal only ← **LOCKED**

---

## Q2 — Warning log observation and format

**Tag**: TECHNICAL (بن)

**Answer (locked)**: **B + B** — `ShellSeams.ShellLogWrite` (default `ShellFileLog.Write`). Format: `autostart-register-failed hive=HKCU key=Run value=CheckpointShell exception={TypeName}`. Read failures: `autostart-read-failed …`. At least one test reads the real shell log file (**F-5**).

**Options** (historical):

- Observation **B)** Injectable sink ← **LOCKED**
- Format **B)** hive/key constants ← **LOCKED**

---

## Q3 — Tray autostart toggle

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Answer (locked)**: Non-fatal plus short **Warning** balloon (verbatim [q3-copy.md](/cursor/stores/bot/briefs/shell-autostart-p0/q3-copy.md)). After failure: checkbox reverts to **real** registry state; if read fails → unchecked/unknown. Tests assert strings by Unicode code point (no U+2068/U+2069; `اجازهٔ` = U+0647 U+0654).

**Options** (historical): strict-throw **B** rejected; locked answer combines non-fatal + balloon UX (former **C**-style, with specified copy).

---

## Stop condition

**0 open.** Implement blocked only on `APPROVED` token, not on clarify.
