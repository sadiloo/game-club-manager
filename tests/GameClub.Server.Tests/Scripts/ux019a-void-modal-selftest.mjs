/**
 * UX-019A void modal — TC-V12, UI-α, UI-β, UI-γ (jsdom, behavioural only).
 */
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

const INLINE_CLOSED =
  "این فاکتور قابل ابطال نیست، چون شیفت آن بسته شده است. حساب‌های شیفت بسته‌شده باید بدون تغییر بمانند. راه جایگزین یا استثنایی برای ابطال این فاکتور وجود ندارد.";
const LAYER_BODY_CLOSED =
  "شیفت این فاکتور بسته شده است و حساب‌های شیفت بسته‌شده باید بدون تغییر بمانند. با این درخواست هیچ تغییری ثبت نشد. راه جایگزین یا استثنایی برای ابطال این فاکتور وجود ندارد.";

function assert(cond, msg) {
  if (!cond) {
    console.error("ux019a-void-modal fail: " + msg);
    process.exit(1);
  }
}
const settle = (ms = 0) => new Promise((r) => setTimeout(r, ms));

let requests = [];

function jsonRes(obj, status = 200) {
  return {
    ok: status >= 200 && status < 300,
    status,
    text: async () => (status === 204 ? "" : JSON.stringify(obj)),
  };
}

function boot(invoiceFactory) {
  requests = [];
  const dom = new JSDOM(bareHtml, { url: "http://panel.test/operator/", pretendToBeVisual: true, runScripts: "outside-only" });
  const win = dom.window;
  win.setInterval = () => 1;
  win.clearInterval = () => {};
  win.scrollTo = () => {};
  win.atob = (s) => Buffer.from(s, "base64").toString("binary");
  win.Buffer = Buffer;
  let loginRole = "Manager";
  win.fetch = async (url, o = {}) => {
    const entry = { url: String(url), method: (o.method || "GET").toUpperCase(), body: o.body || null };
    requests.push(entry);
    if (entry.method === "POST" && /\/auth\/login$/.test(entry.url)) {
      return jsonRes({ id: "m1", username: "manager", role: loginRole });
    }
    if (entry.method === "GET" && /\/shift\/state$/.test(entry.url)) {
      return jsonRes({ shiftsEnabled: false, multiOperatorEnabled: false, showErrorCode: false, kioskFreeUseIdleMinutes: 5, openShift: null });
    }
    if (entry.method === "GET" && /\/invoices\/\d+$/.test(entry.url)) {
      const n = entry.url.replace(/.*\/invoices\//, "");
      return jsonRes(invoiceFactory(n));
    }
    if (entry.method === "POST" && /\/void$/.test(entry.url)) {
      return jsonRes({}, 204);
    }
  };
  const ctx = dom.getInternalVMContext();
  vm.runInContext(cpCode, ctx);
  vm.runInContext(appCode, ctx);
  win.__login = async (role) => {
    loginRole = role;
    win.document.getElementById("username").value = "manager";
    win.document.getElementById("pin").value = "1234";
    await Promise.resolve(win.document.getElementById("loginBtn").onclick());
    await settle(30);
  };
  return win;
}

function voidPosts() {
  return requests.filter((r) => r.method === "POST" && /\/void$/.test(r.url));
}

async function openVoidForm(win, invoiceNumber = "1001") {
  win.document.getElementById("invoiceNumber").value = invoiceNumber;
  await Promise.resolve(win.document.getElementById("loadInvoiceBtn").onclick());
  await settle(20);
  const p = Promise.resolve(win.document.getElementById("voidInvoiceBtn").onclick());
  await settle(40);
  return p;
}

/* UI-α: closed invoice inline warning + disabled void */
{
  const win = boot(() => ({
    closeRecordId: "close-1",
    hasStockedBuffetLines: false,
    collectibleToman: 1000,
    timeGrossToman: 1000,
    buffetGrossToman: 0,
    servicesGrossToman: 0,
    unroundedPayableToman: 1000,
    roundingToman: 0,
  }));
  await win.__login("Manager");
  win.document.getElementById("invoiceNumber").value = "9001";
  await Promise.resolve(win.document.getElementById("loadInvoiceBtn").onclick());
  await settle(20);
  const btn = win.document.getElementById("voidInvoiceBtn");
  const warn = win.document.getElementById("voidInvoiceClosedWarning");
  assert(btn.disabled === true, "UI-α: voidInvoiceBtn disabled when closeRecordId set");
  assert(btn.getAttribute("aria-describedby") === "voidInvoiceClosedWarning", "UI-α: aria-describedby");
  assert(!warn.classList.contains("hidden"), "UI-α: warning visible");
  assert(warn.textContent.includes(INLINE_CLOSED), "UI-α: verbatim §1.الف text");
  await Promise.resolve(btn.onclick());
  await settle(30);
  assert(voidPosts().length === 0, "UI-α: no void POST when closed");
}

/* UI-γ: checkbox only when stocked; default checked; POST explicit false */
{
  const win = boot(() => ({
    closeRecordId: null,
    hasStockedBuffetLines: true,
    collectibleToman: 5000,
    timeGrossToman: 0,
    buffetGrossToman: 5000,
    servicesGrossToman: 0,
    unroundedPayableToman: 5000,
    roundingToman: 0,
  }));
  await win.__login("Manager");
  await openVoidForm(win);
  const cb = win.document.querySelector('input[name="restockBuffet"]');
  assert(!!cb, "UI-γ: restock checkbox present");
  assert(cb.checked === true, "UI-γ: default checked");
  const helper = win.document.querySelector(".cp-field-void-restock .cp-field-helper");
  assert(!!helper, "UI-γ: helper sibling");
  assert(cb.getAttribute("aria-describedby") === helper.id, "UI-γ: aria-describedby on checkbox");
  cb.checked = false;
  cb.dispatchEvent(new win.Event("change", { bubbles: true }));
  const reason = win.document.querySelector('textarea[name="reason"]');
  reason.value = "test";
  reason.dispatchEvent(new win.Event("input", { bubbles: true }));
  const submit = [...win.document.querySelectorAll("button")].find((b) => b.textContent.trim() === "باطل کن");
  assert(!!submit, "UI-γ: submit button");
  await Promise.resolve(submit.click());
  await settle(50);
  assert(voidPosts().length === 1, "UI-γ: one void POST");
  const body = JSON.parse(voidPosts()[0].body);
  assert(body.restockBuffet === false, "UI-γ: POST restockBuffet false when unchecked");
}

/* UI-γ: time-only invoice hides checkbox */
{
  const win = boot(() => ({
    closeRecordId: null,
    hasStockedBuffetLines: false,
    collectibleToman: 110000,
    timeGrossToman: 110000,
    buffetGrossToman: 0,
    servicesGrossToman: 0,
    unroundedPayableToman: 110000,
    roundingToman: 0,
  }));
  await win.__login("Manager");
  await openVoidForm(win);
  assert(!win.document.querySelector('input[name="restockBuffet"]'), "UI-γ M-V16: no checkbox without stocked lines");
}

/* UI-β: 409 closed period morph */
{
  const win = boot(() => ({
    closeRecordId: null,
    hasStockedBuffetLines: false,
    collectibleToman: 1000,
    timeGrossToman: 1000,
    buffetGrossToman: 0,
    servicesGrossToman: 0,
    unroundedPayableToman: 1000,
    roundingToman: 0,
  }));
  const origFetch = win.fetch;
  win.fetch = async (url, o = {}) => {
    if (o.method === "POST" && /\/void$/.test(String(url))) {
      return {
        ok: false,
        status: 409,
        text: async () => JSON.stringify({ code: "invoice_in_closed_period", message: "closed" }),
      };
    }
    return origFetch(url, o);
  };
  await win.__login("Manager");
  await openVoidForm(win);
  const reason = win.document.querySelector('textarea[name="reason"]');
  reason.value = "x";
  reason.dispatchEvent(new win.Event("input", { bubbles: true }));
  const submit = [...win.document.querySelectorAll("button")].find((b) => b.textContent.trim() === "باطل کن");
  await Promise.resolve(submit.click());
  await settle(80);
  const titles = [...win.document.querySelectorAll(".cp-panel-title, .cp-layer-title, h2")].map((e) => e.textContent);
  assert(titles.some((t) => (t || "").includes("فاکتور باطل نشد")), "UI-β: inform title");
  const bodyText = win.document.body.textContent || "";
  assert(bodyText.includes(LAYER_BODY_CLOSED), "UI-β: inform body §1.الف-۲");
  const closeBtn = [...win.document.querySelectorAll("button")].find((b) => b.textContent.trim() === "بستن");
  assert(!!closeBtn, "UI-β: sole بستن button");
}

/* TC-V12: double-click باطل کن → ≤1 void POST */
{
  const win = boot(() => ({
    closeRecordId: null,
    hasStockedBuffetLines: false,
    collectibleToman: 2000,
    timeGrossToman: 2000,
    buffetGrossToman: 0,
    servicesGrossToman: 0,
    unroundedPayableToman: 2000,
    roundingToman: 0,
  }));
  await win.__login("Manager");
  await openVoidForm(win);
  const reason = win.document.querySelector('textarea[name="reason"]');
  reason.value = "dup";
  reason.dispatchEvent(new win.Event("input", { bubbles: true }));
  const submit = [...win.document.querySelectorAll("button")].find((b) => b.textContent.trim() === "باطل کن");
  submit.click();
  submit.click();
  await settle(100);
  assert(voidPosts().length <= 1, "TC-V12: at most one void POST on double click");
}

console.log("ux019a-void-modal-selftest: ok");
