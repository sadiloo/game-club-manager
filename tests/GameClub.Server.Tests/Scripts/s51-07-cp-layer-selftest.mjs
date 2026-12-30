import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const cpPath = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/cp-layer.js");
const cpCode = fs.readFileSync(cpPath, "utf8");

function assert(cond, msg) {
  if (!cond) {
    console.error("s51-07-cp-layer fail: " + msg);
    process.exit(1);
  }
}
const settle = (ms = 0) => new Promise((r) => setTimeout(r, ms));
async function until(fn, msg, ms = 2000) {
  const t0 = Date.now();
  while (Date.now() - t0 < ms) {
    if (fn()) return;
    await settle(10);
  }
  assert(false, "timeout: " + msg);
}

const html = `<!DOCTYPE html><html dir="rtl"><body>
<button id="opener">open</button>
<div id="cpLayerRoot"></div>
</body></html>`;

function boot() {
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  win.atob = (s) => Buffer.from(s, "base64").toString("binary");
  win.Buffer = Buffer;
  win.scrollTo = () => {};
  win.module = { exports: {} };
  win.exports = {};
  vm.createContext(win);
  vm.runInContext(cpCode, win);
  return { win, api: win.module.exports };
}

const $ = (win, sel) => win.document.querySelector(sel);
const $$ = (win, sel) => [...win.document.querySelectorAll(sel)];

async function closeLayer(win, p) {
  const c = $(win, '[data-cp="cancel"]');
  if (c && !c.disabled) c.click();
  await settle(40);
  if (p) await p;
}

// M-01 / M-02: negative money
{
  let got;
  const { win, api } = boot();
  const p = api.cpPrompt({
    title: "سقف",
    label: "سقف نسیه (تومان)",
    negative: true,
    required: false,
    confirmLabel: "ذخیره",
    onSubmit: async (v) => {
      got = v;
    },
  });
  await settle(15);
  const pref = $(win, ".cp-neg-prefix");
  assert(pref && pref.textContent === "\u2212", "M-02 prefix U+2212");
  const inp = $(win, "input");
  inp.value = "۵۰٬۰۰۰";
  inp.dispatchEvent(new win.Event("input", { bubbles: true }));
  $(win, '[data-cp="primary"]').click();
  await p;
  assert(got === -50000, "M-01 negates positive digits: " + got);
}
{
  let got;
  const { win, api } = boot();
  const p = api.cpPrompt({
    title: "سقف",
    label: "سقف",
    negative: true,
    required: false,
    confirmLabel: "ذخیره",
    onSubmit: async (v) => {
      got = v;
    },
  });
  await settle(15);
  assert(!!$(win, ".cp-neg-prefix"), "M-02 prefix on empty open");
  $(win, '[data-cp="primary"]').click();
  await p;
  assert(got === null, "M-02 empty → null not 0: " + got);
}
{
  let got;
  const { win, api } = boot();
  const p = api.cpPrompt({
    title: "سقف",
    label: "سقف",
    negative: true,
    required: false,
    confirmLabel: "ذخیره",
    onSubmit: async (v) => {
      got = v;
    },
  });
  await settle(15);
  const inp = $(win, "input");
  inp.value = "۰";
  inp.dispatchEvent(new win.Event("input", { bubbles: true }));
  $(win, '[data-cp="primary"]').click();
  await p;
  assert(got === 0, "M-02 zero stays 0: " + got);
}

// M-03: radios preselect enables primary
{
  const { win, api } = boot();
  const p = api.cpForm({
    title: "f12",
    confirmLabel: "ذخیره",
    fields: [
      {
        kind: "radios",
        name: "windowKind",
        label: "بازهٔ تخفیف",
        value: "birth_month",
        hideId: true,
        items: [
          { id: "birth_month", title: "کل ماه تولد" },
          { id: "exact_day", title: "فقط روز تولد" },
        ],
      },
    ],
  });
  await settle(15);
  assert($(win, '[data-cp="primary"]')?.disabled === false, "M-03 primary enabled when value preselected");
  assert($$(win, "input[type=radio]").find((r) => r.value === "birth_month")?.checked === true, "M-03 birth_month checked");
  assert($$(win, ".cp-radio-id").length === 0, "hideId omits subtitle");
  await closeLayer(win, p);
}

// M-04: F4 radios without value — primary disabled + id span
{
  const { win, api } = boot();
  const p = api.cpForm({
    title: "f4",
    fields: [
      {
        kind: "radios",
        name: "target",
        items: [
          { id: "a", title: "A", subtitle: "sta" },
          { id: "b", title: "B", subtitle: "stb" },
        ],
      },
    ],
  });
  await settle(15);
  assert($(win, '[data-cp="primary"]')?.disabled === true, "M-04 primary disabled without value");
  assert($$(win, ".cp-radio-id").length === 2, "M-04 .cp-radio-id present");
  await closeLayer(win, p);
}

// M-05: visibleWhen skip validation
{
  let submitted = 0;
  const { win, api } = boot();
  const p = api.cpForm({
    title: "vis",
    confirmLabel: "ok",
    fields: [
      {
        kind: "radios",
        name: "windowKind",
        value: "birth_month",
        hideId: true,
        items: [
          { id: "birth_month", title: "کل ماه تولد" },
          { id: "day_window", title: "چند روز" },
        ],
      },
      {
        kind: "number",
        name: "windowDays",
        label: "تعداد روزها",
        required: true,
        min: 1,
        value: "",
        visibleWhen: (v) => v.windowKind === "day_window",
        errorMessages: { empty: "دست‌کم ۱ روز.", range: "دست‌کم ۱ روز." },
      },
    ],
    onSubmit: async () => {
      submitted++;
    },
  });
  await settle(15);
  assert($(win, '[data-cp-field="windowDays"]')?.classList.contains("cp-field-hidden"), "M-05 hidden class");
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  assert(submitted === 1, "M-05 hidden required field does not block submit");
  await p;
}

// M-06: per-field validate errors
{
  const { win, api } = boot();
  const p = api.cpForm({
    title: "f10",
    confirmLabel: "ثبت",
    fields: [
      { kind: "money", name: "realToman", label: "واقعی (تومان)", required: false },
      { kind: "money", name: "debtToman", label: "بدهی (تومان)", required: false },
    ],
    validate: () => ({ debtToman: "مانده واقعی و بدهی را با هم وارد نکنید." }),
  });
  await settle(15);
  const debt = $$(win, ".cp-field-label").find((l) => l.textContent === "بدهی (تومان)").parentElement.querySelector("input");
  debt.value = "1";
  debt.dispatchEvent(new win.Event("input", { bubbles: true }));
  $(win, '[data-cp="primary"]').click();
  await settle(20);
  const wrap = debt.closest(".cp-field");
  assert(wrap.querySelector(".cp-field-error")?.textContent === "مانده واقعی و بدهی را با هم وارد نکنید.", "M-06 field error");
  assert(debt.getAttribute("aria-invalid") === "true", "M-06 aria-invalid");
  assert(!$(win, '[data-cp="server-error"]'), "M-06 not only server-error");
  await closeLayer(win, p);
}

// M-07 / M-08: jalali date
{
  let got;
  const { win, api } = boot();
  const p = api.cpForm({
    title: "bd",
    confirmLabel: "ذخیره",
    fields: [{ kind: "jalaliDate", name: "birth", required: true }],
    onSubmit: async (v) => {
      got = v.birth;
    },
  });
  await settle(15);
  assert($(win, ".cp-field-helper")?.textContent === "تاریخ شمسی", "shared helper");
  const cells = $$(win, ".cp-date-cell input");
  assert(cells.length === 3, "3 date inputs");
  cells[0].value = "1380";
  cells[1].value = "۰۵";
  cells[2].value = "۰۷";
  cells.forEach((c) => c.dispatchEvent(new win.Event("input", { bubbles: true })));
  $(win, '[data-cp="primary"]').click();
  await p;
  assert(got && got.year === 1380 && got.month === 5 && got.day === 7, "M-07 leading zero ok: " + JSON.stringify(got));
}
{
  const { win, api } = boot();
  const p = api.cpForm({
    title: "bd",
    confirmLabel: "ذخیره",
    fields: [{ kind: "jalaliDate", name: "birth", required: true }],
    onSubmit: async () => {},
  });
  await settle(15);
  const cells = $$(win, ".cp-date-cell input");
  cells[0].value = "1380";
  cells[1].value = "005";
  cells[2].value = "07";
  cells.forEach((c) => c.dispatchEvent(new win.Event("input", { bubbles: true })));
  $(win, '[data-cp="primary"]').click();
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === "تاریخ درست نیست.", "M-07 >2 digits rejected");
  await closeLayer(win, p);
}
{
  const { win, api } = boot();
  const p = api.cpForm({
    title: "bd",
    confirmLabel: "ذخیره",
    fields: [{ kind: "jalaliDate", name: "birth", required: true }],
    onSubmit: async () => {},
  });
  await settle(15);
  const cells = $$(win, ".cp-date-cell input");
  // non-leap Esfand 30
  cells[0].value = "1402";
  cells[1].value = "12";
  cells[2].value = "30";
  cells.forEach((c) => c.dispatchEvent(new win.Event("input", { bubbles: true })));
  $(win, '[data-cp="primary"]').click();
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === "تاریخ درست نیست.", "M-08 non-leap 12/30");
  await closeLayer(win, p);
}
{
  const { win, api } = boot();
  const nowY = api.cpCurrentJalaliYear();
  const p = api.cpForm({
    title: "bd",
    confirmLabel: "ذخیره",
    fields: [{ kind: "jalaliDate", name: "birth", required: true }],
    onSubmit: async () => {},
  });
  await settle(15);
  const cells = $$(win, ".cp-date-cell input");
  cells[0].value = "1299";
  cells[1].value = "1";
  cells[2].value = "1";
  cells.forEach((c) => c.dispatchEvent(new win.Event("input", { bubbles: true })));
  $(win, '[data-cp="primary"]').click();
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === "تاریخ درست نیست.", "M-08 year < 1300");
  cells[0].value = String(nowY + 1);
  cells[0].dispatchEvent(new win.Event("input", { bubbles: true }));
  $(win, '[data-cp="primary"]').click();
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === "تاریخ درست نیست.", "M-08 year > now");
  await closeLayer(win, p);
}

// M-09: cpCustom busy lock
{
  let calls = 0;
  let resolveSubmit;
  const pending = new Promise((r) => {
    resolveSubmit = r;
  });
  const { win, api } = boot();
  const p = api.cpCustom({
    title: "custom",
    confirmLabel: "ok",
    onMount: () => {},
    onSubmit: async () => {
      calls++;
      await pending;
    },
  });
  await settle(15);
  $(win, '[data-cp="primary"]').click();
  await settle(20);
  assert(calls === 1, "M-09 first submit");
  $(win, '[data-cp="primary"]').click();
  win.document.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Escape", bubbles: true, cancelable: true }));
  await settle(20);
  assert(calls === 1, "M-09 no second submit while busy");
  assert(!!$(win, ".cp-panel:not(.hidden)"), "M-09 stays open while busy");
  resolveSubmit();
  await settle(40);
  await p;
}

// M-10: XSS textNode (Persian-prefixed so normalizeLayerError keeps literal text)
{
  const hostile = '<img src=x onerror="window.__x=1">';
  const errHostile = "خطا <img src=x onerror=window.__x=1>";
  const { win, api } = boot();
  win.__x = 0;
  const p = api.cpForm({
    title: hostile,
    body: hostile,
    confirmLabel: "ok",
    fields: [{ kind: "text", name: "t", label: "l", required: false }],
    onSubmit: async () => {
      throw new Error(errHostile);
    },
  });
  await settle(15);
  assert($(win, ".cp-title").textContent === hostile, "M-10 title text");
  assert($(win, ".cp-body").textContent === hostile, "M-10 body text");
  assert($$(win, "img").length === 0, "M-10 no img from title/body");
  $(win, '[data-cp="primary"]').click();
  await until(() => $(win, '[data-cp="server-error"]'), "server error");
  assert($(win, '[data-cp="server-error"]').textContent === errHostile, "M-10 error text");
  assert($$(win, "img").length === 0 && win.__x === 0, "M-10 no injection");
  await closeLayer(win, p);
}

console.log("s51-07-cp-layer-selftest: ok");
process.exit(0);
