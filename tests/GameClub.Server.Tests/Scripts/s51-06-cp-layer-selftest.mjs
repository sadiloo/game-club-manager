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
    console.error("s51-06-cp-layer fail: " + msg);
    process.exit(1);
  }
}
const settle = (ms = 0) => new Promise((r) => setTimeout(r, ms));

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

function key(win, target, k) {
  target.dispatchEvent(new win.KeyboardEvent("keydown", { key: k, bubbles: true, cancelable: true }));
}

async function closeLayer(win, p) {
  const c = $(win, '[data-cp="cancel"]');
  if (c && !c.disabled) c.click();
  await settle(40);
  if (p) await p;
}

// M-01 / M-02: optional empty select — primary enabled, no .cp-empty
{
  let submitted = 0;
  const { win, api } = boot();
  const p = api.cpForm({
    title: "c2c",
    confirmLabel: "افزودن",
    fields: [{ kind: "select", name: "destinationCardId", label: "کارت مقصد", required: false, items: [] }],
    onSubmit: async () => {
      submitted++;
    },
  });
  await settle(15);
  const primary = $(win, '[data-cp="primary"]');
  assert(primary && primary.disabled === false, "M-01 primary enabled when optional select empty");
  assert($(win, ".cp-empty") === null, "M-02 no .cp-empty when emptyText omitted");
  assert(!!$(win, "select.cp-select"), "optional empty still renders select");
  primary.click();
  await settle(40);
  assert(submitted === 1, "M-01 optional empty select submits");
  await p;
}

// required empty select still disables (S51-05 non-regression)
{
  const { win, api } = boot();
  const p = api.cpForm({
    title: "req",
    fields: [{ kind: "select", name: "card", label: "کارت", required: true, items: [], emptyText: "خالی" }],
  });
  await settle(10);
  assert($(win, '[data-cp="primary"]')?.disabled === true, "required empty select disables primary");
  assert($(win, ".cp-empty")?.textContent === "خالی", "required empty shows emptyText");
  await closeLayer(win, p);
}

// M-03 / Q12: blank uses label; non-blank uses id
{
  const { win, api } = boot();
  const p = api.cpForm({
    title: "sel",
    fields: [
      {
        kind: "select",
        name: "card",
        required: false,
        items: [
          { id: "", label: "بدون انتخاب" },
          { id: "c1", label: "Melli" },
        ],
        value: "",
      },
    ],
  });
  await settle(10);
  const opts = [...$(win, "select").options];
  assert(opts[0].value === "" && opts[0].textContent === "بدون انتخاب", "M-03 blank label");
  assert(opts[1].value === "c1" && opts[1].textContent === "c1", "M-03 non-blank id text (S51-05 M-07)");
  await closeLayer(win, p);
}

// M-04: blank optional select validates
{
  let got;
  const { win, api } = boot();
  const p = api.cpForm({
    title: "sel",
    confirmLabel: "ok",
    fields: [
      {
        kind: "select",
        name: "destinationCardId",
        required: false,
        items: [
          { id: "", label: "بدون انتخاب" },
          { id: "c1" },
        ],
        value: "",
      },
    ],
    onSubmit: async (v) => {
      got = v.destinationCardId;
    },
  });
  await settle(10);
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  assert(got === undefined, "M-04 blank optional → undefined, no inline error");
  assert(!$(win, ".cp-field-error"), "M-04 no field error");
  await p;
}

// M-05: danger form focuses cancel
{
  const { win, api } = boot();
  const p = api.cpForm({
    tone: "danger",
    title: "void?",
    fields: [{ kind: "textarea", name: "reason", label: "دلیل باطل" }],
  });
  await settle(15);
  assert($(win, ".cp-panel").getAttribute("role") === "alertdialog", "danger role alertdialog");
  assert(win.document.activeElement === $(win, '[data-cp="cancel"]'), "M-05 focus cancel");
  await closeLayer(win, p);
}

// M-06: Enter on non-primary in danger form does not submit
{
  let submits = 0;
  const { win, api } = boot();
  const p = api.cpForm({
    tone: "danger",
    title: "void?",
    fields: [
      { kind: "text", name: "x", label: "x", required: false },
      { kind: "textarea", name: "reason", label: "دلیل باطل", required: false },
    ],
    onSubmit: async () => {
      submits++;
    },
  });
  await settle(15);
  const inp = $(win, '[data-cp-field="x"] input');
  inp.focus();
  key(win, inp, "Enter");
  await settle(20);
  assert(submits === 0, "M-06 Enter on non-primary input does not submit danger form");
  const ta = $(win, "textarea");
  ta.focus();
  key(win, ta, "Enter");
  await settle(10);
  assert(submits === 0 && ta.value === "", "Enter in textarea does not submit (newline path)");
  $(win, '[data-cp="primary"]').focus();
  key(win, $(win, '[data-cp="primary"]'), "Enter");
  await settle(40);
  assert(submits === 1, "Enter on primary submits danger form");
  await p;
}

// M-07: selectOnFocus
{
  const { win, api } = boot();
  let selectCalls = 0;
  const p = api.cpPrompt({
    title: "pay",
    field: { kind: "money", label: "مبلغ", value: "50000", selectOnFocus: true, positive: true },
    confirmLabel: "افزودن",
  });
  await settle(20);
  const inp = $(win, "input");
  const orig = inp.select.bind(inp);
  inp.select = () => {
    selectCalls++;
    return orig();
  };
  // re-focus path: call select manually via focusing again after spy — initial focus already happened
  // Re-open with spy installed before open:
  await closeLayer(win, p);
}
{
  const { win, api } = boot();
  let selectCalls = 0;
  const OrigInput = win.HTMLInputElement.prototype.select;
  win.HTMLInputElement.prototype.select = function () {
    selectCalls++;
    return OrigInput.call(this);
  };
  const p = api.cpPrompt({
    title: "pay",
    selectOnFocus: true,
    field: { kind: "money", label: "مبلغ", value: "50000", positive: true },
    confirmLabel: "افزودن",
  });
  await settle(25);
  assert(selectCalls === 1, "M-07 / N2 selectOnFocus calls select once: " + selectCalls);
  win.HTMLInputElement.prototype.select = OrigInput;
  await closeLayer(win, p);
}

// M-08: XSS via setServerError — textNode not innerHTML
{
  const { win, api } = boot();
  let rejectOnce = true;
  const p = api.cpPrompt({
    title: "f1",
    field: { kind: "money", label: "مبلغ (تومان)", positive: true },
    confirmLabel: "افزودن",
    onSubmit: async () => {
      if (rejectOnce) {
        rejectOnce = false;
        throw new Error("خطا <img src=x onerror=window.__x=1>");
      }
    },
  });
  await settle(10);
  const inp = $(win, "input");
  inp.value = "1000";
  inp.dispatchEvent(new win.Event("input", { bubbles: true }));
  $(win, '[data-cp="primary"]').click();
  await settle(40);
  assert($(win, '[data-cp="server-error"]')?.textContent.includes("خطا"), "M-08 persian error text");
  assert($$(win, ".cp-panel img").length === 0, "M-08 no img injection");
  assert(win.__x !== 1, "M-08 no onerror");
  await closeLayer(win, p);
}

console.log("s51-06-cp-layer-selftest: ok");
process.exit(0);
