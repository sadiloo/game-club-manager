# Feature Specification: PR-R5 — OD-06 mobile BottomNav + «بیشتر» Bottom Sheet

**Feature branch (implementation)**: `cursor/batch01-pr-r5-mobile-bottomnav`  
**SpecKit dir**: `specs/061-pr-r5-od-06-mobile-bottomnav`  
**Created**: 2026-12-28 · **Clarified**: 2026-12-29 · **Plan**: r7 (2026-12-29)  
**Status**: Spec Kit — **`specify` + `clarify` + `plan` + `tasks`** (r7). **0 open clarify**. **STOP before implement**. **NO product or test code** until explicit approval.

**Stage 2 reviews**: `REPORT-r6.md` sha256 `11288de160a835ca31cd27cd3e1c2a42c893c22962cc98fc28a1498500b7eb5a` (r7 fixes below); prior reports under `stage2/`.

**Base commit**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`, Merge PR #163).

**Locked inputs (sha256 verified)**:

| Document | sha256 |
| --- | --- |
| `/cursor/stores/bot/briefs/batch-01/pr-r5/PR-R5-OD-06-MOBILE-BOTTOMNAV-AND-MORE-SHEET-SPEC.md` | `4bb1e084f8e2ad08c0be7aa3436f040ffee2aef02dcd36c450a56a6c6eeb5ca0` |
| `/cursor/stores/bot/briefs/batch-01/locked/05-UX-003-AND-OD-06-LOCKED-SPEC.md` | `4dbedaf010d5f8d02a953e55a982c7972d8edc352615aa8af77d64ab75ecd4a1` |
| `/cursor/stores/bot/briefs/batch-01/locked/01-LOCKED-DECISIONS-REGISTER.md` | `b674f4fc3c525e41eba4288e4c17821169d81b7d41ce9ec8722d68ee8b4c1a5e` |

**Clarifications source**: `/cursor/stores/bot/briefs/batch-01/batch-01-pr-r1-copy-and-pr-r5-clarifications.md` sha256 `f6e4cfac151c9b70571cff5c4fe6b5abfbeede90f394a9d7597a7b3135bac010`.

**Classification**: operator panel `wwwroot/operator/*` + Playwright/Node UI tests only. **No** server C#, **no** migrations.

---

## Clarifications (Ui/Ux — verbatim from answer doc §2)

**Citation**: `batch-01-pr-r1-copy-and-pr-r5-clarifications.md` sha256 `f6e4cfac151c9b70571cff5c4fe6b5abfbeede90f394a9d7597a7b3135bac010`.

### Q1 — A

```text
Q1: ترتیب «بیشتر» از بالا به پایین برای مدیر: دستگیره (فقط کمتر از ۶۰۰ پیکسل)، عنوان «بیشتر»، «گزارش‌ها و فاکتورها»، «نرخ‌ها و تنظیمات»، «کاربران و امنیت»، ردیف تم، «خروج»، و دکمهٔ موجود «بستن». برای اپراتور فقط مقصد «گزارش‌ها و فاکتورها» نمایش داده شود و پس از آن ردیف تم، «خروج» و «بستن» بیاید. ماژول‌های ایستگاه‌ها، نرخ پایه و بوفه و خدمات به‌صورت مقصد جدا به «بیشتر» اضافه نشوند.

همهٔ ردیف‌ها button type="button"، تمام‌عرض، راست‌به‌چپ، با متن راست‌چین، حداقل ارتفاع ۴۴ پیکسل، شعاع --cp-radius-md و متن Vazirmatn Medium ۱۴ پیکسل باشند. مقصدها زمینهٔ --cp-surface2 و متن --cp-text دارند. مطابق فیگما، ردیف تم زمینهٔ شفاف، متن --cp-text و حاشیهٔ ۱ پیکسلی --cp-border دارد؛ خط جداکنندهٔ دیگری اضافه نشود. «خروج» زمینهٔ شفاف و متن --cp-error-fg دارد. یادداشت توضیحیِ پایین فریم فیگما («ترتیب شیت: پیشنهاد طراحی…») به رابط محصول منتقل نشود.

دکمهٔ موجود تم در سرصفحهٔ پنل (#appHeaderThemeToggle، با متن «تم») که در کد مبنا زیر ۱۰۲۴ پیکسل دیده می‌شود، در این PR بدون تغییر بماند. هر دو کنترل از همان تابع تغییر تم استفاده کنند و برچسب ردیف تم هنگام باز شدن لایه با تم جاری همگام باشد. در ۱۰۲۴ پیکسل و بیشتر فقط کنترل تم موجودِ فوتر سایدبار بماند.
```

### Q2 — B

```text
Q2: نوار پایین در تمام عرض‌های کمتر از ۱۰۲۴ پیکسل، مطابق media query فعلی، نمایش داده شود و مرزهای عرض تغییر نکند. در تمام این عرض‌ها، از جمله ۶۰۰ تا ۱۰۲۳ پیکسل، همان پنج خانه برای مدیر و اپراتور با ترتیب راست‌به‌چپ «سالن»، «در انتظارها»، «مشتریان»، «شیفت و صندوق» و «بیشتر» و با همان حالت فعال، بج و ARIA اعمال شود. محتوای «بیشتر» هم یکسان باشد.

در کمتر از ۶۰۰ پیکسل، «بیشتر» شیت پایین با دقیقاً یک دستگیره در بالا باز کند. از ۶۰۰ تا ۱۰۲۳ پیکسل، «بیشتر» دیالوگ وسط cp-layer را بدون دستگیره باز کند. در ۱۰۲۴ پیکسل و بیشتر، نوار پایین پنهان و سایدبار ۲۴۰ پیکسلی نمایش داده شود. اگر عرض هنگام باز بودن لایه از مرز ۶۰۰ یا معکوس آن عبور کرد، لایه با همان محتوا و فوکوس به ظرف مناسب تبدیل شود. اگر عرض به ۱۰۲۴ پیکسل یا بیشتر رسید، لایه بسته شود و فوکوس به آیتم متناظر سایدبار یا عنوان صفحهٔ جاری برود.

AC-NV15 اصلاح شود: مرزهای نمایش نوار پایین و سایدبار در تبلت حفظ می‌شوند و محتوای ناوبری تبلت با OD-06 یکسان می‌شود. تست‌هایی که ترتیب یا برچسب قبلی را انتظار دارند، متناسب با همین تغییر به‌روزرسانی شوند.
```

### Q3 — A

```text
Q3: ردیف تم یک دکمه با متن دیداری باشد. اگر تم فعلی روشن است، متن دیداری و نام دسترس‌پذیر آن:

تم تیره

اگر تم فعلی تیره است، متن دیداری و نام دسترس‌پذیر آن:

تم روشن

برچسب، تم مقصد را نشان می‌دهد. aria-label جداگانهٔ متفاوت و aria-pressed استفاده نشود. با فعال کردن دکمه، تم فوراً تغییر کند و لایه باز بماند؛ برچسب همان لحظه به تم مقابل تغییر کند، فوکوس روی همین دکمه بماند و دستگیره تکراری یا حذف نشود. آیکون‌های تزئینی، در صورت وجود، aria-hidden="true" باشند.
```

### Q4 — B

```text
Q4: قاعدهٔ body.cp-layer-open #navBottomNav { display: none !important; } حذف شود. با باز شدن «بیشتر» یا هر cp-layer دیگر، از جمله لایه‌های تأیید و خطر، نوار پایین در عرض کمتر از ۱۰۲۴ پیکسل در DOM و در جای خود زیر پرده بماند. پردهٔ موجود با z-index=1000 و پنل با z-index=1001 روی نوار با z-index=900 قرار دارند. تا وقتی لایه باز است، نوار همراه #app حالت inert و aria-hidden داشته باشد و کلیک یا فوکوس نپذیرد.

پس از بسته شدن آخرین لایه، نوار بدون جابه‌جایی و با حالت درست صفحهٔ جاری در دسترس باشد. اگر فوکوس باید به «بیشتر» برگردد، ابتدا inert برداشته شود و سپس فوکوس به «بیشتر» برود. در ۱۰۲۴ پیکسل و بیشتر، نوار پایین در همهٔ حالت‌ها پنهان بماند.
```

### Q5 — C

```text
Q5: خانهٔ فعال نوار پایین زمینهٔ --cp-primary-soft، متن و آیکون --cp-primary-soft-text، وزن ۷۰۰ و یک نوار افقی به ارتفاع ۳ پیکسل با --cp-primary در لبهٔ بالای همان خانه داشته باشد. این نوار با ::before یا ::after، به‌صورت position: absolute، در بالا و با فاصلهٔ ۸ پیکسل از دو طرف خانه، با شعاع --cp-radius-pill و pointer-events: none ساخته شود تا ارتفاع یا جای خانه تغییر نکند. در حالت forced-colors، نوار با رنگ سیستمی Highlight نمایش داده شود.

خانه‌های غیرفعال زمینهٔ شفاف و متن --cp-muted دارند. همهٔ برچسب‌ها مطابق §4.5 وزن ۷۰۰ را حفظ کنند؛ بنابراین شاخص دیداریِ غیررنگیِ اصلی، همان نوار ۳ پیکسلی است. خانهٔ صفحهٔ جاری aria-current="page" داشته باشد و از بقیهٔ خانه‌ها aria-current کاملاً حذف شود. اگر صفحهٔ جاری reports، settings یا security است، همین حالت فعال روی «بیشتر» اعمال شود. صرف باز شدن لایهٔ «بیشتر» صفحهٔ جاری را تغییر ندهد؛ باز بودن آن با aria-expanded="true" اعلام شود.
```

### Q6 — A

```text
Q6: بج «در انتظارها» در نوار پایین (#navBottomNav .nav-pending-badge، یعنی #navPendingBadgeBottom) در هر دو تم زمینهٔ --cp-error-dot و متن --cp-on-primary داشته باشد و شعاع آن --cp-radius-pill باشد. بج سایدبار دسکتاپ تغییر نکند.

بج فقط برای شمار بیشتر از صفر نمایش داده شود و ارقام آن فارسی باشند. نمایش «۹۹+» برای بیش از ۹۹ و aria-live="polite" حفظ شود. نام دسترس‌پذیر خانه وقتی بج دارد، الگوی زیر با رقم فارسی باشد (عدد، شمار واقعی است):

در انتظارها، ۳ مورد

برای شمارهای دیگر نیز همین الگو با همان شمار استفاده شود. وقتی شمار صفر است، نام دسترس‌پذیر فقط «در انتظارها» باشد.
```

### Q7 — A

```text
Q7: نام دسترس‌پذیر nav#navBottomNav به صورت زیر ثابت شود:

aria-label="ناوبری اصلی"

عنصر همچنان nav با role="navigation" بماند. نام ناوبری دیگر پنل، nav#navMenu با «بخش‌های پنل»، تغییر نکند.
```

---

## Goal

LD-01 / OD-06: identical **5 bottom slots** for Manager and Operator; «بیشتر» opens cp-layer as **bottom sheet** (&lt;600px) or **center dialog** (600–1023px); clarified styling, ARIA, badge, and layer/nav stacking. **No** server or migration changes.

---

## Acceptance criteria (amended)

| ID | Criterion |
| --- | --- |
| AC-NV1 | &lt;1024px: both roles see identical 5 slots, labels, RTL order (§4.1 + Q2) |
| AC-NV2 | &lt;600px: «بیشتر» is bottom sheet with handle (Q2) |
| AC-NV3 | Handle survives reopen (Q1/Q5) |
| AC-NV4 | Operator never sees Manager-only sheet rows (Q1) |
| AC-NV5 | Reports in sheet; 4 primary tabs not in sheet |
| AC-NV6 | 44×44 targets; safe-area |
| AC-NV7 | Q5 active chrome + `aria-current` rules |
| AC-NV8 | Q7 + «بیشتر» `aria-expanded` / `aria-controls="cpMoreSheet"` |
| AC-NV9 | Focus trap; dismiss paths; Q4 inert lift before focus return |
| AC-NV10 | Browser back closes sheet only |
| AC-NV11 | Q6 badge rules |
| AC-NV12 | ≥1024px: no bottom nav; sidebar theme only; `#appHeaderThemeToggle` unchanged below 1024 per Q1 |
| AC-NV13 | Version C tokens only |
| AC-NV14 | Old order / «شیفت» label gone |
| AC-NV15 | **Amended (Q2)**: sidebar/bottom-nav **visibility breakpoints** unchanged; **content** (order, labels, sheet, ARIA) unified with OD-06 through 600–1023px |

Visual QA viewports (answer doc §4): **320, 390, 599, 600, 768, 1023, 1024** px, light + dark.

---

## Persian copy (implementation)

Use **only** strings from: UX spec §6 locked table, sidebar `NAV_ITEMS` labels, clarification blocks above, and existing cp-layer strings (`بستن`, `خروج`). Theme row: **تم تیره** / **تم روشن** (Q3). Nav: **ناوبری اصلی** (Q7).

---

## Implementation requirements (plan r5)

### R3-1 / BL-1 — `cpCustom.cancelOnly` + scoped initial focus

- Add **additive** `cancelOnly` to `cpCustom` (~1612–1706), **outside** PR-R1 checkbox branch (~1371–1382).
- **Initial focus rule applies only when** `options.cancelOnly === true` **or** `options.initialFocusSelector` is set. All other `cpCustom` callers (e.g. **جدول سطح‌ها** at `app.js:3307`, `wide`, `primaryDisabled`) keep the **existing** focus expression: `input:not([disabled]), button[data-cp="primary"], button[data-cp="cancel"]` (~1700).
- When `cancelOnly`: footer **only** [«بستن»]; focus first destination row (or `initialFocusSelector`). Regression test **T023** locks ladder-table dialog initial focus to base behaviour.

### R4-1 / BL-2 — `cpMoreSheet` id + more-layer identity (R4-1)

- `layer.kind` stays **`"custom"`** always.
- **`cpCustom({ isNavMoreSheet: true, … })`**: additive option; **cp-layer.js** copies `options.isNavMoreSheet === true` onto the internal `layer` object (~1640–1650). **app.js cannot assign on the layer** (not exposed via `mountApi`). Existing callers omit the option.
- Alternate detection (implementation detail only): `active.isNavMoreSheet` **or** `panel.id === 'cpMoreSheet'` while open.
- Id: set/clear on `#cpLayerRoot .cp-panel` in `onMount` / `onClose` (not via `mountApi.panel`).
- **T034**: id present while open; leak checks after Back and ≥1024 resize.

### R4-2 / BL-3 — Resize, ≥1024 close, scoped desktop focus (option **a**)

**Chosen fix (a)** — do **not** move focus on every `onClose`:

1. **`syncLayerPresentationForViewport`** (cp-layer.js): when `active.isNavMoreSheet` and width crosses to **≥1024**, set internal flag **`layer.desktopNavFocusAfterClose = true`**, then close **only** that layer. Other layers unchanged. **`closeActive` returns nothing**; if the close does not run because `layer.busy && !opts.force` (cp-layer.js ~571), the caller detects refusal by checking **`layer.busy` before** the call or that **`active` is still that layer** after — then **clear `desktopNavFocusAfterClose`**.
2. **`layer.onClosed`** invokes `options.onClose(reason, meta)` **inside `onClosed`, after `opener.focus()` in `finish`** (cp-layer.js ~577–582). Pass `meta.desktopNavFocus === true` **only** when `layer.desktopNavFocusAfterClose` was set **and** `innerWidth >= 1024` at close time; clear the flag after read.
3. **app.js `onClose`**: if `meta?.desktopNavFocus`, focus `#navMenu .nav-item[data-nav-target="<pageId>"]` or `#navPageTitle` / `#appHeader h1` (`tabindex="-1"`). **Else no focus logic** — preserves AC-NV9 / **T042** (dismiss → «بیشتر») and **T053** (row pick → destination title via `navGo` after close, not via `onClose`).
4. **`skipOpenerFocus`**: not used on public more-close paths in this design. (Internal `closeAll` unchanged.)

**600px** sheet↔dialog: same DOM + focus; handle count 1/0.

**Tests**: **T036** (resize 768→1024, focus sidebar — hall + reports; sheet stays closed @1024). **T024** (resize history — **no Back**): open more @768 → resize **1024** → wait until history drop finishes (sheet closed, no stale cpLayer state); assert URL still `/operator/…`, `#app` visible, `history.length` === value **before** open; `activeElement` === sidebar item for **hall** and **reports**; optionally **Forward** → sheet does **not** reopen. **Do not** press Back after resize — `closeActive` already consumed the sheet history entry via `history.back()`. **T042** / **T053** unchanged.

### R6-1 / T048 — Safe-area via `--cp-safe-bottom` (AC-NV6, M-R5-24)

**Product** (`index.html` nav block): define **`--cp-safe-bottom: env(safe-area-inset-bottom, 0px)`** and **`#navBottomNav { padding-bottom: var(--cp-safe-bottom); }`** (replace direct `env()` on padding if present). If main content bottom padding must follow the inset, wire the same token into that calc (e.g. `calc(88px + var(--cp-safe-bottom))` or equivalent in the nav block).

**T048** viewport **390×844** on Chromium (CI Playwright). **Never** `Skip=` or a skip note. **No** reading CSS rule text or stylesheet source.

**Mandatory** (always runs):

1. Record baseline: `padding-bottom` on `#navBottomNav`, nav `getBoundingClientRect()`, each tab rect, and content bottom padding if it uses the inset.
2. At runtime set **`--cp-safe-bottom: 34px`** via `style.setProperty` on `:root` or `#navBottomNav`.
3. Assert **(a)** computed `padding-bottom` on `#navBottomNav` is exactly **`34px`**; **(b)** nav **`rect.bottom`** equals viewport height (flush to bottom); **(c)** every bottom-tab **`rect.bottom <= nav.rect.bottom - 34`** (tabs above inset); **(d)** if content padding uses the inset, its computed bottom padding grows by **34px** vs baseline.

**44×44**: tab hit targets meet minimum width/height at the same viewport (bounding-box asserts).

**Optional CDP** (does not replace mandatory steps): send **`Emulation.setSafeAreaOverride`**; treat protocol **“wasn't found”** as unsupported; **log** probe outcome. If supported, set a non-zero bottom inset and assert `padding-bottom` equals that inset **exactly** in addition to or instead of step 2’s `34px` override (custom-property test still **required**).

### Visual / typography (follow-ups in this PR)

- Tab label typography: UX §4.5 **Bold 11px / 16px line-height** (Vazirmatn stack unchanged).
- Tab/home radius: UX §4.2 / CP Mobile BottomNav — **8px** (`--cp-radius-md` if 8px in tokens, else explicit 8px on bottom-tab only).
- **≤360px**: keep `font-size: 0` on labels if already in base; **accessible name** on each tab must remain the full Persian label (Q5/Q6 patterns).
- **Forced-colors**: Q5 3px active bar uses system **Highlight** (Playwright `forcedColors: 'active'` probe).

### Regression gate (with PR-R1 merged)

**T004** / **T062** (unchanged): after rebase and after GREEN, run **PR-R1 void UI tests** at **390** and **768** — checkbox default ON; **409** dialog. **PR-R5 must not edit PR-R1 test files**; report selector drift to PR-R1 lane instead.

### Wave 1 selector updates

`W1_T13`, `W1_T16`, `W1_T30` (**T060**): new row selectors only; **same** behaviour. No Skip, no weaken.

### R3-3 — Killer precision (see `plan.md` mutant table)

Strengthen **T034**, **T036**, **T042**, **T043**, **T049**, **T053** with full observable assertions (no shortened “or” at 375+).

---

## Spec Kit progress

| Step | Status |
| --- | --- |
| `/speckit.specify` | Done |
| `/speckit.clarify` | **Done — 0 open** |
| `/speckit.plan` | Done — `plan.md` (r5) |
| `/speckit.tasks` | Done — `tasks.md` (r5; Phase 2 = T130+) |
| `/speckit.implement` | **NOT AUTHORIZED** |

**Gate**: `APPROVED: implement specs/061-pr-r5-od-06-mobile-bottomnav` after PLAN GO.
