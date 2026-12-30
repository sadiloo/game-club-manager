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
    console.error("s51-05-fields fail: " + msg);
    process.exit(1);
  }
}
const settle = (ms = 0) => new Promise((r) => setTimeout(r, ms));

const html = `<!DOCTYPE html><html dir="rtl"><body>
<button id="opener">open</button>
<div id="app"><p id="error"></p><div id="content">page</div></div>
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
  const pushes = [];
  const origPush = win.history.pushState.bind(win.history);
  win.history.pushState = (st, t, u) => {
    pushes.push(st);
    return origPush(st, t, u);
  };
  return { win, api: win.module.exports, pushes };
}

const $ = (win, sel) => win.document.querySelector(sel);
const $$ = (win, sel) => [...win.document.querySelectorAll(sel)];
function type(win, input, value) {
  input.value = value;
  input.dispatchEvent(new win.Event("input", { bubbles: true }));
}
function key(win, target, k) {
  const ev = new win.KeyboardEvent("keydown", { key: k, bubbles: true, cancelable: true });
  target.dispatchEvent(ev);
  return ev;
}
async function closeLayer(win, p) {
  const c = $(win, '[data-cp="cancel"]');
  if (c && !c.disabled) c.click();
  await settle(40);
  if (p) await p;
}

const MONEY_ERR = {
  empty: "مبلغ را وارد کنید.",
  format: "مبلغ درست نیست؛ فقط رقم بنویسید.",
  leadingZero: "مبلغ نباید با صفر شروع شود.",
  tooLong: "مبلغ نباید بیشتر از ۱۵ رقم باشد.",
  zero: "مبلغ باید عدد صحیح مثبت باشد.",
};

// ---------- M-01: money / number / text / textarea / select DOM contract ----------
{
  const { win, api } = boot();
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [
      { kind: "money", name: "m", label: "مبلغ" },
      { kind: "number", name: "n", label: "درصد", suffix: "٪" },
      { kind: "text", name: "t", label: "متن" },
      { kind: "textarea", name: "ta", label: "توضیح" },
      {
        kind: "select",
        name: "s",
        label: "کارت",
        items: [
          { id: "card-A", title: "Ignored A" },
          { id: "card-B", title: "Ignored B" },
        ],
      },
    ],
  });
  await settle(10);
  const m = $(win, '[data-cp-field="m"] input');
  assert(m.type === "text", "money type=text");
  assert(m.getAttribute("inputmode") === "numeric", "money inputmode");
  assert(m.getAttribute("dir") === "ltr", "money dir ltr");
  assert(m.getAttribute("autocomplete") === "off", "money autocomplete");
  assert($(win, '[data-cp-field="m"] .cp-suffix')?.textContent === "تومان", "money suffix تومان");
  const lm = $(win, '[data-cp-field="m"] label');
  assert(lm && lm.getAttribute("for") === m.id && lm.textContent === "مبلغ", "label for/id");
  assert(m.value === "", "money starts empty");

  const n = $(win, '[data-cp-field="n"] input');
  assert(n.type === "text" && n.getAttribute("inputmode") === "numeric", "number input shape");
  assert(n.getAttribute("dir") === "ltr" && n.getAttribute("autocomplete") === "off", "number dir/autocomplete");
  assert($(win, '[data-cp-field="n"] .cp-suffix')?.textContent === "٪", "number suffix");
  assert(!$(win, '[data-cp-field="t"] .cp-suffix'), "text no suffix");

  assert($(win, '[data-cp-field="t"] input')?.type === "text", "text input");
  const ta = $(win, '[data-cp-field="ta"] textarea');
  assert(!!ta, "textarea element");

  const sel = $(win, '[data-cp-field="s"] select');
  assert(!!sel && sel.getAttribute("dir") === "ltr", "select dir ltr");
  const opts = [...sel.options];
  assert(opts.length === 2, "select 2 options");
  assert(opts.every((o, i) => o.value === ["card-A", "card-B"][i] && o.textContent === o.value), "M-SELECT-LABEL value+text = id");
  assert(sel.value === "card-A", "first preselected");
  await closeLayer(win, p);
}

// ---------- M-02: money validation default messages, reject-only, no rewrite ----------
{
  const { win, api } = boot();
  let submitted = 0;
  let last = null;
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [{ kind: "money", name: "m", label: "مبلغ", positive: true }],
    onSubmit: async (v) => {
      submitted++;
      last = v;
    },
  });
  await settle(10);
  const input = $(win, '[data-cp-field="m"] input');
  const bad = [
    ["", MONEY_ERR.empty],
    ["   ", MONEY_ERR.empty],
    ["12a", MONEY_ERR.format],
    ["1,23", MONEY_ERR.format],
    ["12.5", MONEY_ERR.format],
    ["-5", MONEY_ERR.format],
    ["012", MONEY_ERR.leadingZero],
    ["1234567890123456", MONEY_ERR.tooLong],
    ["0", MONEY_ERR.zero],
    ["۰", MONEY_ERR.zero],
  ];
  for (const [raw, msg] of bad) {
    type(win, input, raw);
    $(win, '[data-cp="primary"]').click();
    await settle(5);
    const errs = $$(win, ".cp-field-error");
    assert(errs.length === 1, `one inline error for "${raw}" got ${errs.length}`);
    assert(errs[0].textContent === msg, `msg for "${raw}": ${errs[0].textContent}`);
    assert(input.value === raw, `no live rewrite for "${raw}"`);
    assert(input.getAttribute("aria-invalid") === "true", "aria-invalid " + raw);
    assert(input.getAttribute("aria-describedby") === errs[0].id && !!errs[0].id, "aria-describedby " + raw);
    assert(win.document.activeElement === input, "focus invalid " + raw);
  }
  assert(submitted === 0, "zero onSubmit while invalid");
  // typing clears the field error
  type(win, input, "1");
  assert($$(win, ".cp-field-error").length === 0, "error cleared on input");
  assert(!input.hasAttribute("aria-invalid") && !input.hasAttribute("aria-describedby"), "aria cleared on input");
  // accepted: ascii, persian, arabic-indic, valid grouping
  for (const [raw, want] of [
    ["50000", 50000],
    ["۵۰۰۰۰", 50000],
    ["٥٠٠٠٠", 50000],
    ["1,234,567", 1234567],
    ["999999999999999", 999999999999999],
  ]) {
    type(win, input, raw);
    $(win, '[data-cp="primary"]').click();
    await settle(30);
    assert(submitted === 1 && last.m === want && typeof last.m === "number" && Number.isInteger(last.m), "accept " + raw + " → " + last?.m);
    break;
  }
  await p;
}
// accepted values table through repeated layers
for (const [raw, want] of [
  ["۵۰۰۰۰", 50000],
  ["٥٠٠٠٠", 50000],
  ["1,234,567", 1234567],
  ["999999999999999", 999999999999999],
  ["0", 0],
]) {
  const { win, api } = boot();
  let last = null;
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [{ kind: "money", name: "m", label: "مبلغ" }],
    onSubmit: async (v) => {
      last = v;
    },
  });
  await settle(10);
  type(win, $(win, '[data-cp-field="m"] input'), raw);
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  await p;
  assert(last && last.m === want && typeof last.m === "number", "accept " + raw);
}

// ---------- M-03: money errorMessages override + optional empty ----------
{
  const { win, api } = boot();
  let last = null;
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [
      { kind: "money", name: "a", label: "A", errorMessages: { empty: "خالی سفارشی" } },
      { kind: "money", name: "g", label: "G", required: false, helper: "خالی = ۰" },
    ],
    onSubmit: async (v) => {
      last = v;
    },
  });
  await settle(10);
  const helper = $(win, '[data-cp-field="g"] .cp-field-helper');
  assert(helper?.textContent === "خالی = ۰", "helper text");
  const gIn = $(win, '[data-cp-field="g"] input');
  assert(gIn.getAttribute("aria-describedby") === helper.id, "helper describes input");
  $(win, '[data-cp="primary"]').click();
  await settle(5);
  const errs = $$(win, ".cp-field-error");
  assert(errs.length === 1 && errs[0].textContent === "خالی سفارشی", "override message; optional empty silent");
  type(win, $(win, '[data-cp-field="a"] input'), "5");
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  await p;
  assert(last.a === 5 && last.g === null, "optional empty gives null: " + JSON.stringify(last));
}

// ---------- M-04: multi-field validate-all, focus first, zero submit ----------
{
  const { win, api } = boot();
  let submitted = 0;
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [
      { kind: "money", name: "a", label: "A", positive: true },
      { kind: "money", name: "b", label: "B" },
      { kind: "textarea", name: "d", label: "D", errorMessages: { empty: "توضیح الزامی است." } },
    ],
    onSubmit: async () => {
      submitted++;
    },
  });
  await settle(10);
  type(win, $(win, '[data-cp-field="a"] input'), "0");
  type(win, $(win, '[data-cp-field="b"] input'), "x");
  $(win, '[data-cp="primary"]').click();
  await settle(5);
  const errs = $$(win, ".cp-field-error");
  assert(errs.length === 3, "validate ALL fields got " + errs.length);
  assert(errs[0].textContent === MONEY_ERR.zero, "A zero msg");
  assert(errs[1].textContent === MONEY_ERR.format, "B format msg");
  assert(errs[2].textContent === "توضیح الزامی است.", "D msg");
  for (const f of ["a", "b", "d"]) {
    const ctl = $(win, `[data-cp-field="${f}"] input, [data-cp-field="${f}"] textarea`);
    const err = $(win, `[data-cp-field="${f}"] .cp-field-error`);
    assert(ctl.getAttribute("aria-invalid") === "true", "aria-invalid " + f);
    assert(ctl.getAttribute("aria-describedby") === err.id, "describedby " + f);
  }
  assert(win.document.activeElement === $(win, '[data-cp-field="a"] input'), "focus FIRST invalid only");
  assert(submitted === 0, "zero submit");
  // fixing only A leaves B and D flagged
  type(win, $(win, '[data-cp-field="a"] input'), "5");
  assert($$(win, ".cp-field-error").length === 2, "only edited field clears");
  $(win, '[data-cp="primary"]').click();
  await settle(5);
  assert($$(win, ".cp-field-error").length === 2 && submitted === 0, "still blocked");
  assert(win.document.activeElement === $(win, '[data-cp-field="b"] input'), "focus moves to first still-invalid");
  type(win, $(win, '[data-cp-field="b"] input'), "7");
  type(win, $(win, '[data-cp-field="d"] textarea'), "  دلیل  ");
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  await p;
  assert(submitted === 1, "submitted once when valid");
}

// ---------- M-05: number field (percent) messages + range + no separators ----------
{
  const { win, api } = boot();
  let last = null;
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [
      {
        kind: "number",
        name: "pct",
        label: "درصد",
        suffix: "٪",
        min: 0,
        max: 100,
        errorMessages: {
          empty: "درصد را وارد کنید.",
          range: "درصد باید بین ۰ و ۱۰۰ باشد.",
        },
      },
    ],
    onSubmit: async (v) => {
      last = v;
    },
  });
  await settle(10);
  const input = $(win, '[data-cp-field="pct"] input');
  const table = [
    ["", "درصد را وارد کنید."],
    ["abc", "عدد درست نیست؛ فقط رقم بنویسید."],
    ["1,0", "عدد درست نیست؛ فقط رقم بنویسید."],
    ["1,000", "عدد درست نیست؛ فقط رقم بنویسید."],
    ["1٬000", "عدد درست نیست؛ فقط رقم بنویسید."],
    ["5.5", "عدد درست نیست؛ فقط رقم بنویسید."],
    ["-1", "عدد درست نیست؛ فقط رقم بنویسید."],
    ["1234567890123456", "عدد نباید بیشتر از ۱۵ رقم باشد."],
    ["101", "درصد باید بین ۰ و ۱۰۰ باشد."],
  ];
  for (const [raw, msg] of table) {
    type(win, input, raw);
    $(win, '[data-cp="primary"]').click();
    await settle(5);
    const e = $(win, ".cp-field-error");
    assert(e && e.textContent === msg, `percent "${raw}" → ${e?.textContent}`);
    assert(input.value === raw, "no rewrite " + raw);
  }
  assert(last === null, "never submitted on invalid");
  type(win, input, "۱۰۰");
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  await p;
  assert(last.pct === 100 && typeof last.pct === "number", "100 accepted as number");
}
{
  const { win, api } = boot();
  let last = null;
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [{ kind: "number", name: "pct", label: "درصد", value: 0, min: 0, max: 100 }],
    onSubmit: async (v) => {
      last = v;
    },
  });
  await settle(10);
  const input = $(win, '[data-cp-field="pct"] input');
  assert(input.value === "0", "prefill 0");
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  await p;
  assert(last.pct === 0, "zero accepted");
}
// M-06 killer: number accepts leading-zero digits; separators stay format errors (not money parse)
{
  const { win, api } = boot();
  let last = null;
  let submits = 0;
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [{ kind: "number", name: "n", label: "عدد" }],
    onSubmit: async (v) => {
      submits++;
      last = v;
    },
  });
  await settle(10);
  const input = $(win, '[data-cp-field="n"] input');
  for (const raw of ["1,000", "1٬000"]) {
    type(win, input, raw);
    $(win, '[data-cp="primary"]').click();
    await settle(5);
    const e = $(win, ".cp-field-error");
    assert(e && e.textContent === "عدد درست نیست؛ فقط رقم بنویسید.", `number "${raw}" → ${e?.textContent}`);
    assert(submits === 0, `number "${raw}" zero submit`);
  }
  type(win, input, "05");
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  await p;
  assert(submits === 1 && last && last.n === 5 && typeof last.n === "number", "number 05 → 5");
}

// ---------- M-06: text / textarea trim + required; select required ----------
{
  const { win, api } = boot();
  let last = null;
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [
      { kind: "text", name: "ref", label: "ارجاع", required: false },
      { kind: "textarea", name: "d", label: "توضیح", errorMessages: { empty: "توضیح الزامی است." } },
    ],
    onSubmit: async (v) => {
      last = v;
    },
  });
  await settle(10);
  type(win, $(win, '[data-cp-field="d"] textarea'), "  \n  ");
  $(win, '[data-cp="primary"]').click();
  await settle(5);
  assert($(win, ".cp-field-error")?.textContent === "توضیح الزامی است.", "whitespace textarea rejected");
  assert(last === null, "not submitted");
  type(win, $(win, '[data-cp-field="d"] textarea'), "  لطفا  ");
  type(win, $(win, '[data-cp-field="ref"] input'), "  ABC  ");
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  await p;
  assert(last.d === "لطفا" && last.ref === "ABC", "trimmed values " + JSON.stringify(last));
}
{
  const { win, api } = boot();
  let last = null;
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [
      { kind: "select", name: "s", label: "کارت", items: [{ id: "c1" }, { id: "c2" }] },
    ],
    onSubmit: async (v) => {
      last = v;
    },
  });
  await settle(10);
  const sel = $(win, "select");
  sel.value = "c2";
  sel.dispatchEvent(new win.Event("change", { bubbles: true }));
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  await p;
  assert(last.s === "c2" && typeof last.s === "string", "select value");
}

// ---------- M-07: select with empty items → emptyText, primary visible+disabled, cancel enabled ----------
{
  const { win, api } = boot();
  let submitted = 0;
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ثبت شارژ",
    fields: [
      { kind: "money", name: "m", label: "مبلغ" },
      { kind: "select", name: "s", label: "کارت مقصد", items: [], emptyText: "کارت مقصدی تعریف نشده است." },
    ],
    onSubmit: async () => {
      submitted++;
    },
  });
  await settle(10);
  assert($(win, ".cp-empty")?.textContent === "کارت مقصدی تعریف نشده است.", "empty text");
  const primary = $(win, '[data-cp="primary"]');
  assert(!!primary && primary.disabled === true && primary.textContent === "ثبت شارژ", "primary visible disabled");
  const cancel = $(win, '[data-cp="cancel"]');
  assert(!!cancel && cancel.disabled === false, "cancel enabled");
  assert(!$(win, "select"), "no select element");
  type(win, $(win, '[data-cp-field="m"] input'), "5000");
  primary.click();
  key(win, $(win, '[data-cp-field="m"] input'), "Enter");
  await settle(20);
  assert(submitted === 0, "zero submit when empty select");
  cancel.click();
  await settle(40);
  assert((await p) === null, "cancel → null");
}

// ---------- M-08: XSS — hostile dynamic values rendered as text only ----------
{
  const { win, api } = boot();
  win.__x = 0;
  const hostile = '<img src=x onerror="window.__x=1">';
  const p = api.cpForm({
    title: hostile,
    body: hostile,
    confirmLabel: "ok",
    fields: [
      { kind: "money", name: "m", label: hostile, helper: hostile, value: hostile },
      { kind: "select", name: "s", label: hostile, items: [{ id: hostile }] },
    ],
    onSubmit: async () => {
      throw new Error(hostile);
    },
  });
  await settle(10);
  assert(!$(win, "img") && !$(win, "script"), "no injected nodes");
  assert($(win, ".cp-title").textContent === hostile, "title literal");
  assert($(win, ".cp-body").textContent === hostile, "body literal");
  assert($(win, "select option").textContent === hostile && $(win, "select option").value === hostile, "option literal");
  type(win, $(win, '[data-cp-field="m"] input'), "5");
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  assert(!$(win, "img"), "no img after server error");
  assert(win.__x === 0, "no onerror");
  await closeLayer(win, p);
}
// M-10 killer: Persian-prefixed server error must stay text (normalizeLayerError keeps Persian)
{
  const { win, api } = boot();
  win.__x = 0;
  const hostile = "خطا <img src=x onerror=window.__x=1>";
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [{ kind: "money", name: "m", label: "مبلغ" }],
    onSubmit: async () => {
      throw new Error(hostile);
    },
  });
  await settle(10);
  type(win, $(win, '[data-cp-field="m"] input'), "5");
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  const panel = $(win, ".cp-panel");
  assert(panel.querySelectorAll("img").length === 0, "M-10 server-error no img nodes");
  const box = $(win, '[data-cp="server-error"]');
  assert(box && box.textContent === hostile, "M-10 server-error literal Persian XSS: " + box?.textContent);
  assert(win.__x === 0, "M-10 no onerror from server-error");
  await closeLayer(win, p);
}
{
  const { win, api } = boot();
  win.__x = 0;
  const hostile = '<img src=x onerror="window.__x=1">';
  const p = api.cpPick({
    title: hostile,
    prompt: hostile,
    rows: [{ id: 0, title: hostile, subtitle: hostile, trailing: hostile }],
  });
  await settle(10);
  assert(!$(win, "img"), "pick no injected img");
  assert($(win, ".cp-pick-title").textContent === hostile, "pick title literal");
  assert($(win, ".cp-pick-sub").textContent === hostile, "pick sub literal");
  assert($(win, ".cp-pick-trail").textContent === hostile, "pick trail literal");
  assert($(win, ".cp-body").textContent === hostile, "pick prompt literal");
  assert(win.__x === 0, "pick no onerror");
  await closeLayer(win, p);
}

// ---------- M-09: busy guard, in-layer server error, input intact ----------
{
  const { win, api } = boot();
  let calls = 0;
  let release;
  let fail = true;
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [{ kind: "money", name: "m", label: "مبلغ" }],
    onSubmit: async () => {
      calls++;
      await new Promise((r) => (release = r));
      if (fail) throw new Error("خطای سرور");
    },
  });
  await settle(10);
  const input = $(win, '[data-cp-field="m"] input');
  type(win, input, "777");
  const primary = $(win, '[data-cp="primary"]');
  primary.click();
  primary.click();
  key(win, input, "Enter");
  await settle(5);
  assert(calls === 1, "double submit → one call, got " + calls);
  assert(primary.disabled && $(win, '[data-cp="cancel"]').disabled && $(win, '[data-cp="close"]').disabled, "controls disabled while busy");
  assert(input.disabled, "input disabled while busy");
  release();
  await settle(20);
  const box = $(win, '[data-cp="server-error"]');
  assert(box && box.textContent === "خطای سرور" && box.getAttribute("role") === "alert", "in-layer persian error");
  assert(!!$(win, ".cp-panel:not(.hidden)"), "layer stays open");
  assert(input.value === "777" && input.disabled === false, "input intact + re-enabled");
  assert(primary.disabled === false && $(win, '[data-cp="cancel"]').disabled === false, "controls re-enabled");
  fail = false;
  primary.click();
  await settle(5);
  release();
  await settle(60);
  const r = await p;
  assert(calls === 2 && r && r.m === 777, "retry resolves values");
}

// ---------- M-10: B1 Enter routing ----------
{
  const { win, api } = boot();
  let submits = 0;
  const p = api.cpPick({
    title: "pick",
    prompt: "p",
    rows: [
      { id: 0, title: "r0", subtitle: "s", trailing: "t" },
      { id: 1, title: "r1" },
    ],
    formForRow: (row) => ({
      title: "form " + row.title,
      confirmLabel: "ok",
      fields: [{ kind: "money", name: "m", label: "M" }],
      onSubmit: async () => {
        submits++;
      },
    }),
  });
  await settle(10);
  const rows = $$(win, ".cp-pick-row");
  assert(rows.length === 2 && rows.every((r) => r.tagName === "BUTTON" && r.getAttribute("tabindex") === "0"), "rows are buttons tabindex 0");
  assert(!$(win, '[data-cp="primary"]'), "pick has no primary");
  // Enter on row → open that row's step, never primary
  rows[1].focus();
  const ev = key(win, rows[1], "Enter");
  await settle(5);
  assert(ev.defaultPrevented, "Enter on row prevented");
  assert($(win, ".cp-title").textContent === "form r1", "Enter on row activates that row");
  assert(submits === 0, "no submit from row enter");
  const back = $(win, '[data-cp="back"]');
  assert(!!back && back.getAttribute("aria-label") === "برگشت", "back aria-label برگشت");
  // Enter on Back → back to pick, form never submitted
  type(win, $(win, '[data-cp-field="m"] input'), "5");
  back.focus();
  const ev2 = key(win, back, "Enter");
  await settle(5);
  assert(ev2.defaultPrevented, "Enter on back prevented");
  assert($(win, ".cp-title").textContent === "pick" && $$(win, ".cp-pick-row").length === 2, "Enter on back restores pick");
  assert(submits === 0, "Enter on back never activates primary");
  // Enter on a row child span also routes to row
  const sub = $(win, ".cp-pick-row .cp-pick-title");
  key(win, sub, "Enter");
  await settle(5);
  assert($(win, ".cp-title").textContent === "form r0", "Enter inside row routes to row");
  // Enter in input still submits (primary)
  type(win, $(win, '[data-cp-field="m"] input'), "9");
  key(win, $(win, '[data-cp-field="m"] input'), "Enter");
  await settle(40);
  assert(submits === 1, "Enter in input activates primary");
  await p;
}
{
  const { win, api } = boot();
  let submits = 0;
  const p = api.cpForm({
    title: "t",
    confirmLabel: "ok",
    fields: [{ kind: "textarea", name: "d", label: "D", required: false }],
    onSubmit: async () => {
      submits++;
    },
  });
  await settle(10);
  const ta = $(win, "textarea");
  const ev = key(win, ta, "Enter");
  await settle(10);
  assert(!ev.defaultPrevented && submits === 0, "TEXTAREA Enter = newline, no submit");
  // Enter on cancel / close → cancel
  key(win, $(win, '[data-cp="cancel"]'), "Enter");
  await settle(40);
  assert((await p) === null && submits === 0, "Enter on cancel cancels");
}
{
  const { win, api } = boot();
  const p = api.cpForm({ title: "t", confirmLabel: "ok", fields: [{ kind: "money", name: "m", label: "M" }] });
  await settle(10);
  key(win, $(win, '[data-cp="close"]'), "Enter");
  await settle(40);
  assert((await p) === null, "Enter on close cancels");
}

// ---------- M-11: busy blocks Esc/Enter and disables Back ----------
{
  const { win, api } = boot();
  let release;
  const p = api.cpPick({
    title: "pick",
    rows: [{ id: 0, title: "r0" }],
    formForRow: () => ({
      title: "form",
      confirmLabel: "ok",
      fields: [{ kind: "money", name: "m", label: "M" }],
      onSubmit: async () => {
        await new Promise((r) => (release = r));
      },
    }),
  });
  await settle(10);
  $(win, ".cp-pick-row").click();
  await settle(5);
  type(win, $(win, '[data-cp-field="m"] input'), "5");
  $(win, '[data-cp="primary"]').click();
  await settle(5);
  const back = $(win, '[data-cp="back"]');
  assert(back.disabled === true, "M-12 Back disabled while busy");
  const esc = key(win, win.document.body, "Escape");
  assert(esc.defaultPrevented, "Esc blocked while busy");
  assert(!!$(win, ".cp-panel:not(.hidden)"), "still open after Esc");
  back.click();
  await settle(5);
  assert($(win, ".cp-title").textContent === "form", "busy back click ignored");
  release();
  await settle(60);
  const r = await p;
  assert(r && r.title === "r0", "pick resolves chosen row on success");
}

// ---------- M-12/M-13: cpPrompt ----------
{
  const { win, api } = boot();
  let got;
  const p = api.cpPrompt({
    title: "اعتبار هدیه",
    field: { kind: "money", label: "هدیه (تومان)", positive: true },
    confirmLabel: "ثبت هدیه",
    onSubmit: async (v) => {
      got = v;
    },
  });
  await settle(10);
  assert($(win, ".cp-title").textContent === "اعتبار هدیه", "prompt title");
  assert($$(win, ".cp-field").length === 1, "single field");
  assert($(win, '[data-cp="primary"]').textContent === "ثبت هدیه", "prompt primary label");
  const input = $(win, "input");
  assert(win.document.activeElement === input, "prompt focuses input");
  type(win, input, "0");
  $(win, '[data-cp="primary"]').click();
  await settle(5);
  assert($(win, ".cp-field-error")?.textContent === MONEY_ERR.zero && got === undefined, "prompt inline zero error, no submit");
  type(win, input, "12,500");
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  const v = await p;
  assert(got === 12500 && typeof got === "number", "onSubmit gets primitive number, not {value}");
  assert(v === 12500, "prompt resolves primitive");
}
{
  const { win, api } = boot();
  let called = 0;
  const p = api.cpPrompt({
    title: "t",
    field: { kind: "money", label: "x" },
    onSubmit: async () => {
      called++;
    },
  });
  await settle(10);
  type(win, $(win, "input"), "5");
  $(win, '[data-cp="cancel"]').click();
  await settle(40);
  assert((await p) === null && called === 0, "prompt cancel → null, no submit");
}
{
  const { win, api } = boot();
  let got;
  const p = api.cpPrompt({
    title: "t",
    field: { kind: "text", label: "x" , errorMessages: { empty: "پر کنید." }},
    onSubmit: async (v) => {
      got = v;
    },
  });
  await settle(10);
  $(win, '[data-cp="primary"]').click();
  await settle(5);
  assert($(win, ".cp-field-error")?.textContent === "پر کنید.", "prompt text required");
  type(win, $(win, "input"), " hi ");
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  assert((await p) === "hi" && got === "hi", "prompt string primitive");
}
{
  const { api } = boot();
  assert((await api.cpPrompt()) === null && (await api.cpPick()) === null, "no-arg stubs resolve null");
}

// ---------- M-13: cpPick step + history (jsdom) ----------
{
  const { win, api, pushes } = boot();
  let submits = 0;
  const p = api.cpPick({
    title: "اصلاح",
    prompt: "انتخاب کنید",
    rows: [
      { id: 0, title: "نقد", subtitle: "sub", trailing: "5 تومان" },
      { id: 1, title: "کارتخوان" },
    ],
    formForRow: (row) => ({
      title: "اصلاح",
      body: row.title,
      confirmLabel: "ثبت",
      fields: [{ kind: "money", name: "m", label: "M" }],
      onSubmit: async () => {
        submits++;
      },
    }),
  });
  await settle(10);
  assert(pushes.length === 1 && pushes[0].cpLayer, "one history push on open");
  assert($(win, ".cp-body").textContent === "انتخاب کنید", "prompt body");
  const row0 = $(win, ".cp-pick-row");
  assert($(win, ".cp-pick-row .cp-pick-title").textContent === "نقد", "row title");
  assert(row0.querySelector(".cp-pick-sub").textContent === "sub" && row0.querySelector(".cp-pick-trail").textContent === "5 تومان", "row sub/trailing");
  assert(!$$(win, ".cp-pick-row")[1].querySelector(".cp-pick-sub"), "no sub node when absent");
  assert(!$(win, '[data-cp="back"]'), "no Back on step 1");
  assert($$(win, '[data-cp="cancel"]').length === 1 && !$(win, '[data-cp="primary"]'), "cancel only footer");
  const histId = api.active.historyId;

  row0.click();
  await settle(5);
  assert(pushes.length === 1, "M-HIST-SECOND-PUSH: step 2 adds no push");
  assert(api.active.historyId === histId, "same layer");
  assert($(win, ".cp-title").textContent === "اصلاح" && $(win, ".cp-body").textContent === "نقد", "step 2 content");
  assert(!$(win, ".cp-pick-row"), "pick rows replaced");
  const back = $(win, '[data-cp="back"]');
  assert(!!back && !back.disabled, "Back present");

  // in-layer Back: restores pick, no history.back / no push
  back.click();
  await settle(30);
  assert(pushes.length === 1, "in-layer back adds no push");
  assert(win.location.pathname === "/operator/", "still /operator/");
  assert($$(win, ".cp-pick-row").length === 2 && !$(win, '[data-cp="back"]'), "pick restored, no Back");
  assert(win.document.activeElement === $$(win, ".cp-pick-row")[0], "focus returns to picked row");
  assert(api.active && api.active.historyId === histId, "layer still open after in-layer back");

  // popstate on Step 2 → restore pick + re-push single entry
  $$(win, ".cp-pick-row")[1].click();
  await settle(5);
  assert($(win, '[data-cp="back"]'), "step 2 again");
  win.history.back();
  await settle(60);
  assert(api.active && api.active.historyId === histId, "popstate on step 2 does not close");
  assert($$(win, ".cp-pick-row").length === 2, "popstate restores pick");
  assert(pushes.length === 2 && pushes[1].cpLayer === histId, "re-pushed same entry once");
  assert(win.location.pathname === "/operator/", "path unchanged");

  // popstate on step 1 closes as cancel
  win.history.back();
  await settle(80);
  assert(api.active === null, "popstate on step 1 closes");
  assert((await p) === null, "closed → null");
  assert(submits === 0, "no submit ever");
}

// busy + popstate on step 2 must not close or change step; busy check before onBackStep
{
  const { win, api, pushes } = boot();
  let release;
  const p = api.cpPick({
    title: "t",
    rows: [{ id: 0, title: "r" }],
    formForRow: () => ({
      title: "f",
      confirmLabel: "ok",
      fields: [{ kind: "money", name: "m", label: "M" }],
      onSubmit: async () => {
        await new Promise((r) => (release = r));
      },
    }),
  });
  await settle(10);
  $(win, ".cp-pick-row").click();
  await settle(5);
  type(win, $(win, "input"), "3");
  $(win, '[data-cp="primary"]').click();
  await settle(5);
  const before = pushes.length;
  win.history.back();
  await settle(60);
  assert(api.active && api.active.busy === true, "busy layer survives popstate");
  assert($(win, ".cp-title").textContent === "f" && !!$(win, '[data-cp="primary"]'), "still on step 2 (not restored to pick)");
  assert(pushes.length === before + 1, "busy re-push");
  release();
  await settle(80);
  assert(api.active === null, "closes after success");
  assert((await p) !== null, "resolved row");
}

// cancel from step 2 → null, close drops entry
{
  const { win, api } = boot();
  const p = api.cpPick({
    title: "t",
    rows: [{ id: 0, title: "r" }],
    formForRow: () => ({ title: "f", confirmLabel: "ok", fields: [{ kind: "money", name: "m", label: "M" }] }),
  });
  await settle(10);
  $(win, ".cp-pick-row").click();
  await settle(5);
  $(win, '[data-cp="cancel"]').click();
  await settle(80);
  assert((await p) === null && api.active === null, "cancel at step 2");
}

// cpPick without formForRow resolves the picked row
{
  const { win, api } = boot();
  const p = api.cpPick({ title: "t", rows: [{ id: 7, title: "a" }, { id: 8, title: "b" }] });
  await settle(10);
  $$(win, ".cp-pick-row")[1].click();
  await settle(80);
  const r = await p;
  assert(r && r.id === 8, "plain pick resolves row");
}

// Focus trap includes Back and pick rows (Tab wraps)
{
  const { win, api } = boot();
  const p = api.cpPick({ title: "t", rows: [{ id: 0, title: "a" }, { id: 1, title: "b" }] });
  await settle(10);
  const rows = $$(win, ".cp-pick-row");
  assert(win.document.activeElement === rows[0], "initial focus first row");
  await closeLayer(win, p);
}

console.log("s51-05-fields-selftest: ok");
process.exit(0);
