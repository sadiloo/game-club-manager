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
const cpLayerPath = path.join(root, "src/GameClub.Server/wwwroot/operator/cp-layer.js");

function assert(cond, msg) {
  if (!cond) {
    console.error("s51-14-settings fail: " + msg);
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
function errRes(status, message, code) {
  return {
    ok: false,
    status,
    text: async () => JSON.stringify({ message, code }),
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
  win.__native = [];
  win.prompt = (...a) => (win.__native.push(["prompt", ...a]), null);
  win.alert = (...a) => (win.__native.push(["alert", ...a]), undefined);
  win.confirm = (...a) => (win.__native.push(["confirm", ...a]), false);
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
const clickBtn = (win, id) =>
  Promise.resolve(win.document.getElementById(id).onclick()).catch(() => {});
const fieldInput = (win, label) => {
  const lab = $$(win, ".cp-field-label").find((l) => l.textContent === label);
  assert(!!lab, "field label: " + label);
  return lab.parentElement.querySelector("input, textarea, select");
};
const jsonBody = (r) => JSON.parse(r.body);
const findCheck = (win, label) =>
  $$(win, "label.cp-check").find((l) => (l.textContent || "").trim() === label);

function baseHandler(extra) {
  return (req) => {
    if (extra) {
      const r = extra(req);
      if (r) return r;
    }
    if (req.method === "GET" && /\/settings\/rounding$/.test(req.url)) {
      return jsonRes(ROUNDING);
    }
    if (req.method === "GET" && /\/settings\/discount-cap$/.test(req.url)) {
      return jsonRes({ maxCombinedPercent: 100 });
    }
    if (req.method === "PUT") return jsonRes(ROUNDING, 200);
    return jsonRes({});
  };
}

console.log("s51-14-settings selftest start");

/* T2.1 button order after birthday (Lane 1 inserts write-off between rounding and discount-cap) */
{
  const win = boot(baseHandler());
  const bday = win.document.getElementById("mgrBirthdayBtn");
  const round = win.document.getElementById("mgrRoundingBtn");
  const writeOff = win.document.getElementById("mgrPcWriteOffCapBtn");
  const cap = win.document.getElementById("mgrDiscountCapBtn");
  assert(!!bday && !!round && !!writeOff && !!cap, "T2.1 buttons present");
  assert(bday.nextElementSibling === round, "T2.1 rounding after birthday");
  assert(round.nextElementSibling === writeOff, "T2.1 writeoff after rounding");
  assert(writeOff.nextElementSibling === cap, "T2.1 discount-cap after writeoff");
  assert(round.textContent === "رند کردن مبلغ", "T2.1 rounding label");
  assert(cap.textContent === "سقف مجموع تخفیف", "T2.1 cap label");
}

/* T2.2 / M-09 Operator: no GET */
{
  const win = boot(baseHandler(), { role: "Operator" });
  assert($(win, "#managerPanel").classList.contains("hidden"), "T2.2 panel hidden");
  await clickBtn(win, "mgrRoundingBtn");
  await clickBtn(win, "mgrDiscountCapBtn");
  await settle(40);
  assert(
    !requests.some((r) => /\/settings\/rounding$/.test(r.url)),
    "T2.2 / M-09 0 GET rounding"
  );
  assert(
    !requests.some((r) => /\/settings\/discount-cap$/.test(r.url)),
    "T2.2 / M-09 0 GET discount-cap"
  );
}

/* T2.3 / M-10 / M-11 F20 PUT body */
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrRoundingBtn");
  await until(() => layerOpen(win), "F20 open");
  assert($(win, ".cp-title").textContent === "رند کردن مبلغ", "T2.3 title");
  const down = $$(win, 'input[type="radio"][name="direction"]').find((i) => i.value === "Down");
  assert(!!down, "T2.3 Down radio");
  down.checked = true;
  down.dispatchEvent(new win.Event("change", { bubbles: true }));
  click(win, '[data-cp="primary"]');
  await until(() => requests.some((r) => r.method === "PUT" && /\/settings\/rounding$/.test(r.url)), "PUT rounding");
  const put = requests.find((r) => r.method === "PUT" && /\/settings\/rounding$/.test(r.url));
  const body = jsonBody(put);
  for (const k of [
    "enabled",
    "stepToman",
    "direction",
    "applyToWallet",
    "walletMinBillToman",
    "allowWalletShortBalanceDebt",
  ]) {
    assert(Object.prototype.hasOwnProperty.call(body, k), "T2.3 / M-10 key " + k);
  }
  assert(typeof body.stepToman === "number", "T2.3 / M-10 stepToman number");
  assert(body.applyToWallet === false, "Lane 1 forces applyToWallet false");
  assert(typeof body.walletMinBillToman === "number", "T2.3 / M-10 walletMin number");
  assert(body.direction === "Down", "T2.3 / M-11 PascalCase Down");
  await until(() => !layerOpen(win), "F20 closed");
  assert(
    $$(win, ".cp-toast").some((t) => t.textContent === "تنظیم رند کردن ذخیره شد."),
    "T2.4 / M-14 F20 toast"
  );
}

/* T2.4 f20BindDeps (Lane 1: wallet/debt rows removed) */
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /\/settings\/rounding$/.test(req.url)) {
        return jsonRes({ ...ROUNDING, enabled: true, applyToWallet: true });
      }
    })
  );
  clickBtn(win, "mgrRoundingBtn");
  await until(() => layerOpen(win), "F20 open deps");
  const enabled = findCheck(win, "رند کردن مبلغ فاکتور").querySelector("input");
  const step = fieldInput(win, "گام رند کردن (تومان)");
  const dirRadios = $$(win, 'input[type="radio"][name="direction"]');
  enabled.checked = false;
  enabled.dispatchEvent(new win.Event("change", { bubbles: true }));
  await settle(20);
  assert(step.disabled, "T2.4 step disabled when enabled off");
  assert(dirRadios.every((r) => r.disabled), "T2.4 direction disabled");
  assert(
    !findCheck(win, "رند کردن پرداخت از کیف پول"),
    "T2.4 wallet row removed"
  );
  assert(
    !findCheck(win, "ثبت باقی‌مانده به‌صورت نسیه"),
    "T2.4 debt row removed"
  );
  const help = $$(win, ".cp-field-helper").map((h) => h.textContent).join("\n");
  assert(
    help.includes("فقط روی پرداخت‌های پیشخوان اعمال می‌شود؛ شامل کیف پول و فروش فقط بوفه نمی‌شود."),
    "T2.4 locked helper"
  );
  click(win, '[data-cp="cancel"]');
  await until(() => !layerOpen(win), "closed");
}

/* T2.5 / M-13 discount-cap */
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrDiscountCapBtn");
  await until(() => layerOpen(win), "cap open");
  assert($(win, ".cp-title").textContent === "سقف مجموع تخفیف", "T2.5 title");
  const input = fieldInput(win, "حداکثر درصد تخفیف");
  input.value = "101";
  input.dispatchEvent(new win.Event("input", { bubbles: true }));
  click(win, '[data-cp="primary"]');
  await settle(30);
  assert(layerOpen(win), "T2.5 stays open on 101");
  assert($(win, ".cp-field-error")?.textContent === "درصد باید بین ۰ و ۱۰۰ باشد.", "T2.5 range");
  assert(
    !requests.some((r) => r.method === "PUT" && /discount-cap/.test(r.url)),
    "T2.5 / M-13 0 PUT on 101"
  );
  input.value = "40";
  input.dispatchEvent(new win.Event("input", { bubbles: true }));
  click(win, '[data-cp="primary"]');
  await until(
    () => requests.some((r) => r.method === "PUT" && /\/members\/settings\/discount-cap$/.test(r.url)),
    "PUT cap"
  );
  const put = requests.find((r) => r.method === "PUT" && /discount-cap/.test(r.url));
  const body = jsonBody(put);
  assert(typeof body.maxCombinedPercent === "number", "T2.5 / M-13 number type");
  assert(body.maxCombinedPercent === 40, "T2.5 value 40");
  assert(/\/api\/operator\/members\/settings\/discount-cap$/.test(put.url), "T2.5 T1 A path");
  await until(() => !layerOpen(win), "cap closed");
  assert(
    $$(win, ".cp-toast").some((t) => t.textContent === "سقف مجموع تخفیف ذخیره شد."),
    "T2.5 / M-14 cap toast"
  );
}

/* T2.6 server error inline + XSS */
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "PUT" && /discount-cap/.test(req.url)) {
        return errRes(400, '<img src=x onerror=window.__x=1> بد', "invalid_cap");
      }
    })
  );
  clickBtn(win, "mgrDiscountCapBtn");
  await until(() => layerOpen(win), "cap err open");
  const input = fieldInput(win, "حداکثر درصد تخفیف");
  input.value = "50";
  input.dispatchEvent(new win.Event("input", { bubbles: true }));
  click(win, '[data-cp="primary"]');
  await settle(60);
  assert(layerOpen(win), "T2.6 sheet stays open");
  const err = $(win, '[data-cp="server-error"]');
  assert(!!err && err.textContent.includes("بد"), "T2.6 inline error");
  assert($$(win, '[data-cp="server-error"] img').length === 0, "T2.6 / M-15 no img");
  assert(win.__x !== 1, "T2.6 no onerror");
  assert($(win, "#error").textContent === "", "T2.6 #error clean under layer");
}

/* T2.7 cp-layer untouched */
{
  const st = fs.statSync(cpLayerPath);
  const buf = fs.readFileSync(cpLayerPath);
  assert(buf.length > 1000, "T2.7 cp-layer present");
  // Diff against git: must match HEAD for this file (no local edits).
  // Checked by Stage 3 allow-list / git status in verification — here ensure file loads.
  assert(st.isFile(), "T2.7 cp-layer is file");
}

/* T2.8 PLL / kioskpw / users sections intact after form open/close */
{
  const win = boot(baseHandler());
  // Simulate dynamic sections already present (as PLL/kioskpw/users inject).
  const mgr = win.document.getElementById("managerPanel");
  for (const id of ["pllIpLocksSection", "kioskPasswordsSection", "usersAdminSection"]) {
    if (!win.document.getElementById(id)) {
      const sec = win.document.createElement("section");
      sec.id = id;
      sec.setAttribute("data-test-marker", id);
      mgr.appendChild(sec);
    }
  }
  clickBtn(win, "mgrRoundingBtn");
  await until(() => layerOpen(win), "open");
  click(win, '[data-cp="cancel"]');
  await until(() => !layerOpen(win), "closed");
  clickBtn(win, "mgrDiscountCapBtn");
  await until(() => layerOpen(win), "cap open");
  click(win, '[data-cp="cancel"]');
  await until(() => !layerOpen(win), "cap closed");
  for (const id of ["pllIpLocksSection", "kioskPasswordsSection", "usersAdminSection"]) {
    const el = win.document.getElementById(id);
    assert(!!el && el.getAttribute("data-test-marker") === id, "T2.8 / M-12 section " + id);
  }
}

console.log("s51-14-settings-selftest: ok");
