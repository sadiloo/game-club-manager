# /speckit.analyze — Wallet-Rounding Removal + PC Overshoot Write-Off Cap (`specs/021-wallet-rounding-writeoff-cap`)

**Date:** 2026-12-20  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`; criteria sha256 `e3875e31fc1a2054fd346765acaef53d5b947029c82964024a0152b1295b044f`; ui-ux-copy sha256 `68e966b1fe5ffe8139d0f5c6f073712146432d9d6210816d989cb445c6383c47`  
**Clarify lock:** **0 open ambiguities** (`BA-1 = Option B`, `BA-2 = Option A`); no `clarify-questions.md`  
**Base:** `47950599925036ab7707057bb370c47029346888`  
**Verdict:** **PASS** — ready for implement gate only (no product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Gates **G1..G5**, acceptance **AC-1..AC-12**, DDD examples **E1–E18**, and mutant intents **MI-1..MI-14** are fully mapped. Locked BA-1/BA-2 appear in Clarifications, algorithms, oracles, and RED/GREEN tasks. Target file fence honors zero PR #112 overlap, forbids `ServerApplication.cs` / `GameClubWebApplicationFactory.cs`, and caps EF migrations at **1** after `011S51RoundingSettings`. All Persian strings cited are verbatim from `ui-ux-copy.md`. TDD (red first) and DDD (thin controllers) are mandatory in plan and tasks. **No CRITICAL** findings. **No blockers** for the Stage 1 deliverable set. Stage 3 still waits on review mutant lock + `APPROVED: implement specs/021-wallet-rounding-writeoff-cap`.

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, contradicts locked BA/AC, or allows implement outside file fence |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Concrete mutants are intents until review locks `mutants.md` | **Expected** — Stage 3 waits for review + APPROVED |
| A2 | LOW | Rounding GET/PUT may keep legacy `applyToWallet` / `walletMinBillToman` fields while UI removes them | **Documented** — plan forces never-wallet; AC-4 / MI-4 |
| A3 | LOW | `allowWalletShortBalanceDebt` removed from Rounding UI per AC-4; API/DB may retain for non-uplift short-remainder | **Documented** in spec Clarifications plan-level choices; uplift-from-rounding debt never triggers (AC-1) |
| A4 | MEDIUM | BA-2 oracle (`9,500` / `85,500`) differs from prior O17 covered-gross `5,556` / `44,444` write-off-exhaustion examples | **Accepted** — criteria AC-9 / BA-2 A is the lock for **capped** overshoot; new tests encode E13; PackageRemoval\* stay green without forced rewrite |

**CRITICAL / HIGH:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| G1 build/tests | Success / Hard rules | TDD + full verify | T600–T604 |
| G2 fence + 1 migration | Scope + forbid | Target file fence | T100–T101, T605–T607 |
| G3 oracle + conservation | E-table / AC-7/9 | Algorithms + test matrix | T014–T016, T400–T401 |
| G4 mutants | MI-1..MI-14 | Verification M-01..M-14 | T608 |
| G5 Persian + role auth | Locked Persian / AC-4/6/11 | UI + API notes | T023–T024, T030–T032, T303, T500–T501 |
| AC-1 never wallet round | Part A / E1–E3 | Rule 1 algorithm | T010, T200–T201 |
| AC-2 counter-only round | Part A / E4 | CounterOnly unchanged | T011, T020, T202 |
| AC-3 buffet exact | Part A / E5 | Buffet force Off | T022, T300 |
| AC-4 rounding UI/API | Part A + Persian | Settings + app.js | T023, T030, T301–T303 |
| AC-5 Mixed BA-1 B | Part A / E6–E8 | Mixed absorb/clamp | T012–T013, T021, T200–T202 |
| AC-6 settings API | Part B | Migration + member API | T100–T104, T024 |
| AC-7 cap > 0 | E9–E10 | Cap algorithm | T014, T400 |
| AC-8 cap 0 / disabled | E11–E12 | Cap algorithm | T015, T400 |
| AC-9 BA-2 A + grace | E13–E14 | O17 compose | T016–T017, T401–T402 |
| AC-10 surface + stale | E15 | previewToken extend | T025–T026, T403–T404 |
| AC-11 Manager card | Locked Persian | UI section | T031–T032, T500–T502 |
| AC-12 DDD/live/locks | Hard rules | TDD+DDD section | Phases 0/3–5/7 |

## Locked clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| BA-1 = Option B | Clarifications + AC-5 + E6–E8 | Mixed algorithm | T012–T013, T200–T202 |
| BA-2 = Option A | Clarifications + AC-9 + E13 | Settle oracle | T016, T401 |
| 0 open ambiguities | Clarifications section | Clarifications applied | Header |

## Scope creep / fence check

| Risk | Status |
|------|--------|
| `GameClub.Kiosk*/**` / `Server/Kiosk/**` | Forbidden |
| `ServerApplication.cs` | Forbidden |
| `DomainServices.cs` / `SessionInternetSupport.cs` | Forbidden |
| `GameClubWebApplicationFactory.cs` | Forbidden |
| `.github/**` | Forbidden |
| >1 EF migration | Forbidden (T101/T607) |
| Invented Persian | None — only ui-ux-copy strings |
| Answering business clarify unilaterally | None — 0 open; BA locked |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| BA-1 B / BA-2 A | Yes |
| BalanceOnly never / CounterOnly yes / Buffet never / Mixed absorb+clamp | Yes |
| Cap defaults, enabled false preserve, cap 0 = 0 write-off | Yes |
| previewToken includes write-off cap | Yes |
| TDD order RED → GREEN → verify → mutants | Yes |
| Allow-list vs forbid list | Yes |
| PackageRemoval\* untouched/passing | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Verbatim Persian in tasks | Yes |

## Persian copy audit (sample)

| String | Present in spec/plan/tasks | Source |
|--------|----------------------------|--------|
| `فقط روی پرداخت‌های پیشخوان اعمال می‌شود؛ شامل کیف پول و فروش فقط بوفه نمی‌شود.` | Yes | ui-ux §1 |
| `بخشش اضافه‌زمان PC` | Yes | ui-ux §2 |
| `فعال بودن بخشش اضافه‌زمان` | Yes | ui-ux §2 |
| `اگر خاموش باشد، کل هزینهٔ اضافه‌زمان PC در فاکتور حساب می‌شود.` | Yes | ui-ux §2 |
| `سقف بخشش (تومان)` | Yes | ui-ux §2 |
| Four Kind=Money errors + `ذخیره` / `انصراف` / success toast / `کار انجام نشد. دوباره تلاش کنید.` | Yes | ui-ux §2 |

No invented Persian detected in Stage 1 artifacts.

## Recommended follow-ups (non-blocking)

- Review locks concrete M-01..M-14 from plan § Verification before Stage 3.
- At implement: prefer shared helper for Mixed counter clamp used by Round result consumers and allocator to avoid MI-1/MI-2 drift.
- When touching O17 path, keep conservation asserts and name tests after AC-9 / BA-2 A.
- Re-run PackageRemoval\* early after Settle changes even if untouched.

## Analyze sign-off

**READY FOR IMPLEMENT GATE:** pending review mutant lock + `APPROVED: implement specs/021-wallet-rounding-writeoff-cap` only.  
**BLOCKED:** none.  
**HARD STOP** before `/speckit.implement` / push / PR.  
**Stage 1 confirmation:** zero `src/**` / `tests/**` edits; no push; no PR.

**Verdict: PASS**
