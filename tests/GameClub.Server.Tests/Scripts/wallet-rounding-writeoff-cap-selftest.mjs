import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, "../../..");
const cpCode = fs.readFileSync(path.join(root, "src/GameClub.Server/wwwroot/operator/cp-layer.js"), "utf8");
const appCode = fs.readFileSync(path.join(root, "src/GameClub.Server/wwwroot/operator/app.js"), "utf8");
const indexHtml = fs.readFileSync(path.join(root, "src/GameClub.Server/wwwroot/operator/index.html"), "utf8");
const bareHtml = indexHtml.replace(/<script[\s\S]*?<\/script>/gi, "");

function assert(cond, msg) {
  if (!cond) {
    console.error("wallet-rounding-writeoff-cap fail: " + msg);
    process.exit(1);
  }
}
const settle = (ms = 0) => new Promise((r) => setTimeout(r, ms));
async function until(fn, msg, ms = 2500) {
  const t0 = Date.now();
  while (Date.now() - t0 < ms) {
    if (fn()) return;
    await settle(10);
  }
  assert(false, "timeout: " + msg);
}

let requests = [];
function jsonRes(obj, status = 200) {
  return {
    ok: status >= 200 && status < 300,
    status,
    text: async () => (status === 204 ? "" : JSON.stringify(obj)),
  };
}

const ROUNDING = {
  enabled: true,
  stepToman: 5000,
  direction: "Up",
  applyToWallet: true,
  walletMinBillToman: 5000,
  allowWalletShortBalanceDebt: false,
};

const WRITEOFF = { enabled: true, capToman: 5000 };

function boot(handler, opts = {}) {
  requests = [];
  const dom = new JSDOM(bareHtml, {
    url: "http://panel.test/operator/",
    pretendToBeVisual: true,
    runScripts: "outside-only",
  });
  const win = dom.window;
  win.setInterval = () => 0;
  win.clearInterval = () => {};
  win.scrollTo = () => {};
  win.atob = (s) => Buffer.from(s, "base64").toString("binary");
  win.Buffer = Buffer;
  win.console = console;
  win.matchMedia = (q) => ({
    matches: String(q).includes("768") ? !!opts.wide : false,
    addListener: () => {},
    removeListener: () => {},
    addEventListener: () => {},
    removeEventListener: () => {},
  });
  win.fetch = async (url, o = {}) => {
    const entry = {
      url: String(url),
      method: (o.method || "GET").toUpperCase(),
      body: o.body || null,
    };
    requests.push(entry);
    return handler(entry);
  };
  win.signalR = {
    HubConnectionBuilder: class {
      withUrl() { return this; }
      withAutomaticReconnect() { return this; }
      configureLogging() { return this; }
      build() {
        return { start: async () => {}, on: () => {}, stop: async () => {} };
      }
    },
  };
  const ctx = dom.getInternalVMContext();
  vm.runInContext(cpCode, ctx);
  vm.runInContext(appCode, ctx);
  win.__set = (code) => vm.runInContext(code, ctx);
  win.__eval = (code) => vm.runInContext(code, ctx);
  win.__set(`currentRole = ${JSON.stringify(opts.role || "Manager")};`);
  const mgr = win.document.getElementById("managerPanel");
  if (mgr) {
    const role = opts.role || "Manager";
    mgr.classList.toggle("hidden", role !== "Manager" && role !== "Owner");
  }
  return win;
}

const $ = (win, sel) => win.document.querySelector(sel);
const $$ = (win, sel) => [...win.document.querySelectorAll(sel)];
const layerOpen = (win) => !!$(win, ".cp-panel:not(.hidden)");
const click = (win, sel) => $(win, sel).click();
// Do not await — cpForm resolves only on close (same pattern as s51-14-settings-selftest).
const clickBtn = (win, id) =>
  Promise.resolve(win.document.getElementById(id).onclick()).catch(() => {});
const fieldInput = (win, label) => {
  const lab = $$(win, ".cp-field-label").find((l) => l.textContent === label);
  assert(!!lab, "field label: " + label);
  return lab.parentElement.querySelector("input, textarea, select");
};
const findCheck = (win, label) =>
  $$(win, "label.cp-check").find((l) => (l.textContent || "").trim() === label);

function baseHandler(extra) {
  return (req) => {
    if (extra) {
      const r = extra(req);
      if (r) return r;
    }
    if (req.method === "GET" && /\/settings\/rounding$/.test(req.url)) return jsonRes(ROUNDING);
    if (req.method === "GET" && /pc-writeoff-cap$/.test(req.url)) return jsonRes(WRITEOFF);
    if (req.method === "GET" && /discount-cap$/.test(req.url)) return jsonRes({ maxCombinedPercent: 100 });
    if (req.method === "PUT") return jsonRes({}, 200);
    return jsonRes({});
  };
}

console.log("wallet-rounding-writeoff-cap selftest start");

/* M-15 layout + rounding cleanup */
{
  const win = boot(baseHandler());
  const round = win.document.getElementById("mgrRoundingBtn");
  const writeOff = win.document.getElementById("mgrPcWriteOffCapBtn");
  const cap = win.document.getElementById("mgrDiscountCapBtn");
  assert(!!round && !!writeOff && !!cap, "M-15 buttons present");
  assert(round.nextElementSibling === writeOff, "M-15 writeoff after rounding");
  assert(writeOff.nextElementSibling === cap, "M-15 discount after writeoff");
  assert(writeOff.textContent === "بخشش اضافه‌زمان PC", "M-15 writeoff title");

  clickBtn(win, "mgrRoundingBtn");
  await until(() => layerOpen(win), "F20 open");
  assert(
    !$$(win, "input, textarea, select, button").some((el) =>
      ["applyToWallet", "walletMinBillToman", "allowWalletShortBalanceDebt"].includes(el.name)
    ),
    "M-15 no wallet/debt inputs"
  );
  const help = $$(win, ".cp-field-helper").map((h) => h.textContent).join("\n");
  assert(
    help.includes("فقط روی پرداخت‌های پیشخوان اعمال می‌شود؛ شامل کیف پول و فروش فقط بوفه نمی‌شود."),
    "M-15 locked rounding helper"
  );
  click(win, '[data-cp="cancel"]');
  await until(() => !layerOpen(win), "F20 closed");
}

/* M-16 write-off card deps + validation + toast */
{
  let stored = { ...WRITEOFF };
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /pc-writeoff-cap$/.test(req.url)) return jsonRes(stored);
      if (req.method === "PUT" && /pc-writeoff-cap$/.test(req.url)) {
        stored = JSON.parse(req.body);
        return jsonRes({}, 200);
      }
    })
  );
  clickBtn(win, "mgrPcWriteOffCapBtn");
  await until(() => layerOpen(win), "writeoff open");
  assert($(win, ".cp-title").textContent === "بخشش اضافه‌زمان PC", "M-16 title");

  const enabled = findCheck(win, "فعال بودن بخشش اضافه‌زمان").querySelector("input");
  const capInput = fieldInput(win, "سقف بخشش (تومان)");
  assert(
    capInput.value === "5000" ||
      capInput.value === "5,000" ||
      Number(String(capInput.value).replace(/,/g, "")) === 5000,
    "M-16 prefill"
  );

  enabled.checked = false;
  enabled.dispatchEvent(new win.Event("change", { bubbles: true }));
  await settle(20);
  assert(
    capInput.disabled ||
      capInput.getAttribute("aria-disabled") === "true" ||
      !!capInput.closest("[aria-disabled='true']"),
    "M-16 OFF aria-disabled"
  );
  click(win, '[data-cp="primary"]');
  await until(() => requests.some((r) => r.method === "PUT" && /pc-writeoff-cap$/.test(r.url)), "PUT off");
  assert(stored.enabled === false, "M-16 PUT enabled false");
  assert(Number(stored.capToman) === 5000, "M-16 preserved cap when OFF");
  await until(() => !layerOpen(win), "closed after OFF save");
  assert(
    $$(win, ".cp-toast").some((t) => t.textContent === "تنظیم بخشش اضافه‌زمان PC ذخیره شد."),
    "M-16 success toast"
  );

  // reopen ON path
  stored = { enabled: true, capToman: 0 };
  requests = [];
  clickBtn(win, "mgrPcWriteOffCapBtn");
  await until(() => layerOpen(win), "reopen");
  const enabled2 = findCheck(win, "فعال بودن بخشش اضافه‌زمان").querySelector("input");
  const cap2 = fieldInput(win, "سقف بخشش (تومان)");
  enabled2.checked = true;
  enabled2.dispatchEvent(new win.Event("change", { bubbles: true }));
  await settle(20);
  cap2.disabled = false;
  cap2.removeAttribute("aria-disabled");
  cap2.value = "0";
  cap2.dispatchEvent(new win.Event("input", { bubbles: true }));
  click(win, '[data-cp="primary"]');
  await until(() => requests.some((r) => r.method === "PUT" && /pc-writeoff-cap$/.test(r.url)), "PUT zero");
  assert(Number(JSON.parse(requests.at(-1).body).capToman) === 0, "M-16 accepts 0");

  // invalid cases
  for (const [raw, err] of [
    ["", "مبلغ را وارد کنید."],
    ["-5", "مبلغ درست نیست؛ فقط رقم بنویسید."],
    ["05", "مبلغ نباید با صفر شروع شود."],
    ["1234567890123456", "مبلغ نباید بیشتر از ۱۵ رقم باشد."],
  ]) {
    requests = [];
    clickBtn(win, "mgrPcWriteOffCapBtn");
    await until(() => layerOpen(win), "open invalid " + raw);
    const en = findCheck(win, "فعال بودن بخشش اضافه‌زمان").querySelector("input");
    en.checked = true;
    en.dispatchEvent(new win.Event("change", { bubbles: true }));
    await settle(20);
    const inp = fieldInput(win, "سقف بخشش (تومان)");
    inp.disabled = false;
    inp.removeAttribute("aria-disabled");
    const wrap = inp.closest("[data-cp-field]") || inp.parentElement;
    if (wrap) wrap.removeAttribute("aria-disabled");
    inp.value = raw;
    inp.dispatchEvent(new win.Event("input", { bubbles: true }));
    click(win, '[data-cp="primary"]');
    await settle(40);
    assert(layerOpen(win), "stays open for " + JSON.stringify(raw));
    const errEl = $(win, ".cp-field-error");
    assert(!!errEl && errEl.textContent === err, "exact error for " + JSON.stringify(raw) + " got " + errEl?.textContent);
    assert(!requests.some((r) => r.method === "PUT"), "no PUT for " + JSON.stringify(raw));
    click(win, '[data-cp="cancel"]');
    await until(() => !layerOpen(win), "cancel invalid");
  }
}

console.log("wallet-rounding-writeoff-cap-selftest: ok");
