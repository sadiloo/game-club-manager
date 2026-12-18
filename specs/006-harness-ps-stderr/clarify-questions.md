# /speckit.clarify — harness PowerShell stderr (unanswered)

Generated from Stage 1 `spec.md`. **Coordinator / owner answer only** — agent did not resolve these.

---

## Q1 — Behaviour when `WaitForExit(60_000)` times out (FR-R3)

**Spec reference**: FR-R3; Edge Cases (timeout).

**Question**: If the PowerShell child has not exited within 60_000 ms, what MUST `Run` do?

- **A)** Kill the process tree (same spirit as Guard hang tests), then throw with a message that states timeout, includes captured stdout/stderr so far, and does **not** treat `ExitCode` as authoritative. **(Recommended)** — avoids reading exit code of a live or zombie child and matches integration harness needs.
- **B)** Kill only the root `powershell.exe` process, throw with timeout message and partial streams; do not document tree-kill guarantees.
- **C)** Do not kill; throw immediately when `WaitForExit` returns false, with partial streams only.

---

## Q2 — Stdout/stderr read strategy (FR-D1)

**Spec reference**: FR-D1; FR-R1.

**Question**: Which implementation approach should the plan mandate?

- **A)** Keep `BeginOutputReadLine` / `BeginErrorReadLine`, then after process exit call parameterless `WaitForExit()` (or equivalent) so async handlers drain to EOF before reading `StringBuilder`s. **(Recommended)** — minimal diff from current structure; cite Learn docs in plan.
- **B)** Replace with synchronous `StandardOutput.ReadToEnd` / `StandardError.ReadToEnd` on two tasks to avoid classic pipe deadlock.
- **C)** Either A or B; plan must justify with Microsoft Learn citations only.

---

## Q3 — CLIXML and native PowerShell error stream

**Spec reference**: User Story 1 (tests use raw `[Console]::Error.WriteLine`); ROOT-CAUSE §1 (production Guard decodes CLIXML; harness does not).

**Question**: For **caller scripts that emit PowerShell CLIXML on stderr** (terminating errors), should this topic change harness output?

- **A)** No — store and surface stderr **exactly as captured** (raw bytes/lines); no CLIXML decode in the harness. **(Recommended)** — scope matches diagnostic capture, not Guard parity.
- **B)** Decode CLIXML to human-readable text in the exception message when detectable.
- **C)** Decode CLIXML only in new harness tests, not in `Run` production path.

---

## Q4 — Exception message layout and assert substrings (FR-R2, AC-3)

**Spec reference**: FR-R2; User Story 1 acceptance scenarios; base message `PowerShell exit {code}. stderr: {err}. script: {script}`.

**Question**: What exact message shape should tests assert?

- **A)** Extend base pattern: keep `PowerShell exit {code}.`; add labelled `stdout: ...` and `stderr: ...` sections (order: exit line, stdout, stderr, script). Tests assert contains markers anywhere in `Message`. **(Recommended)** — backward-compatible prefix for grep/CI logs.
- **B)** New structured multi-line layout with fixed headers (`stdout:` / `stderr:` / `exit code:` / `script:`) and tests assert each section independently.
- **C)** Single line only (no newlines inside message); tests assert substrings only.

---

## Q5 — Very large stdout/stderr in the exception message

**Spec reference**: User Story 1 scenario 2 (many stderr lines); FR-R2.

**Question**: Is there a maximum size for text embedded in `InvalidOperationException.Message`?

- **A)** No cap — full captured stdout and stderr always appear in the message (subject to .NET string limits). Large-payload test uses a bounded but multi-kilobyte stderr (e.g. 500–2000 lines) chosen in plan. **(Recommended)** — matches “complete” requirement.
- **B)** Cap message total length (coordinator specifies max characters); truncation must be labelled in the message.
- **C)** Cap only stderr; stdout always full.
