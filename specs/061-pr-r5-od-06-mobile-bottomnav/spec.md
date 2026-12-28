# Feature Specification: PR-R5 — OD-06 mobile BottomNav + «بیشتر» Bottom Sheet

**Feature branch (implementation)**: `cursor/batch01-pr-r5-mobile-bottomnav`  
**SpecKit dir**: `specs/061-pr-r5-od-06-mobile-bottomnav`  
**Created**: 2026-12-28 · **Clarified**: 2026-12-29 · **Plan r3**: 2026-12-29 (Stage 2 review fixes)  
**Status**: Spec Kit — **`specify` + `clarify` + `plan` + `tasks`** (r3). **0 open clarify**. **STOP before implement**. **NO product or test code** until explicit approval.

**Stage 2 review**: `/cursor/stores/bot/briefs/batch-01/pr-r5/stage2/REPORT.md` sha256 `14de1bd2b41a092ff0ab45bd6861fc0cffd2b79a1b953fcff42f9227b8920048` — blockers addressed in `plan.md` / `tasks.md` (BL-1..BL-4).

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

## Implementation requirements (plan r3 — from Stage 2 review)

### BL-1 — More sheet via `cpCustom` with `cancelOnly`

- Add an **additive** `cancelOnly` option to `cpCustom` in `cp-layer.js`, implemented **outside** PR-R1’s checkbox helper branch (~1371–1382). When `cancelOnly: true`, footer shows **only** cancel `buildFooter(..., { cancelOnly: true })` with label **بستن** — **no** primary «تأیید».
- Initial focus: **first destination row** in the more body (not primary/cancel). Header × keeps existing accessible name **بستن**.
- `navOpenMoreSheet` mounts Q1 rows in `onMount`; does **not** use `cpPick`.

### BL-2 — `cpMoreSheet` id lifecycle

- Set `panel.id = "cpMoreSheet"` **only** while the «بیشتر» layer is active (`kind` or host flag). Clear `panel.id` in that layer’s `onClosed` / close path before the next layer reuses the singleton `.cp-panel`.
- «بیشتر» button: `aria-controls="cpMoreSheet"`. After more closes, opening e.g. a confirm layer must **not** expose `id="cpMoreSheet"` on the panel.

### BL-3 — Resize and ≥1024 close (Q2)

- **600px sheet ↔ dialog**: On width change while «بیشتر» is open, **keep the same DOM content** and **preserve focused element** (e.g. theme row). Below 600: `cp-mode-sheet`, exactly **one** `.cp-sheet-handle`. At ≥600 and &lt;1024: centred dialog, **zero** handles. Re-run `appendSheetHandleIfMobile` / `prependSheetHandleIfMobile` after conversion.
- **≥1024**: Close **only** the «بیشتر» layer (identify by host `kind` / `navMoreLayer` flag — **not** `closeActive` on every open layer). **All other layers stay open**, including PR-R1 void `cpForm`, confirm, and danger dialogs.
- **Focus after ≥1024 more close**: `#navMenu .nav-item[data-nav-target="<current page>"]` if visible, else `#navPageTitle` / `#appHeader h1` for the current page.

### Visual / typography (follow-ups in this PR)

- Tab label typography: UX §4.5 **Bold 11px / 16px line-height** (Vazirmatn stack unchanged).
- Tab/home radius: UX §4.2 / CP Mobile BottomNav — **8px** (`--cp-radius-md` if 8px in tokens, else explicit 8px on bottom-tab only).
- **≤360px**: keep `font-size: 0` on labels if already in base; **accessible name** on each tab must remain the full Persian label (Q5/Q6 patterns).
- **Forced-colors**: Q5 3px active bar uses system **Highlight** (Playwright `forcedColors: 'active'` probe).

### Regression gate (with PR-R1 merged)

After rebase onto `main` containing PR-R1, **PR-R1 void UI tests** (buffet checkbox default ON; closed-shift **409** dialog copy) must pass at viewports **390** and **768** with layers open — proves shared `cp-layer` chrome did not break void UX.

### Wave 1 selector updates

`W1_T13`, `W1_T16`, `W1_T30`: update selectors off `.cp-pick-row` to the new more-sheet row buttons; **same behavioural assertions** (logout → login; operator omits manager rows; owner sees manager rows). **No** `Skip=`, **no** weakened asserts.

---

## Spec Kit progress

| Step | Status |
| --- | --- |
| `/speckit.specify` | Done |
| `/speckit.clarify` | **Done — 0 open** |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.implement` | **NOT AUTHORIZED** |

**Gate**: `APPROVED: implement specs/061-pr-r5-od-06-mobile-bottomnav` after PLAN GO.
