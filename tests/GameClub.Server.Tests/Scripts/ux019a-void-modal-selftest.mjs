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
async function until(win, fn, msg, ms = 2500) {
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

function restockCheckbox(win) {
  return win.document.querySelector(".cp-field-void-restock input[type=\"checkbox\"]");
}

function voidReasonField(win) {
  return win.document.querySelector(".cp-panel .cp-textarea, .cp-layer .cp-textarea");
}

function voidSubmitBtn(win) {
  return [...win.document.querySelectorAll("button")].find((b) => b.textContent.trim() === "باطل کن");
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
  win.console = console;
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
      return jsonRes({ number: Number(n), ...invoiceFactory(n) });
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
  void Promise.resolve(win.document.getElementById("voidInvoiceBtn").onclick()).catch((e) => {
    console.error("ux019a-void-modal void-onclick:", e);
    process.exit(1);
  });
  await until(
    win,
    () => !!win.document.querySelector(".cp-panel:not(.hidden), .cp-layer:not(.hidden)"),
    "void cpForm open",
  );
}

async function main() {
  {
    const win = boot(n => ({ status: n === "42" ? "void" : "issued" }));
    await win.__login("Manager");
    const el = id => win.document.getElementById(id);
    const input = el("invoiceNumber");
    const btn = el("voidInvoiceBtn");
    assert(btn.disabled, "void requires loaded invoice");
    input.value = "41";
    await el("loadInvoiceBtn").onclick();
    assert(!btn.disabled, "issued invoice enables void");
    input.value = "42";
    await btn.onclick();
    assert(btn.disabled && !voidSubmitBtn(win) && !voidPosts().length, "edited number cannot redirect void");
    await el("loadInvoiceBtn").onclick();
    assert(btn.disabled, "already void");
    input.value = "41";
    await el("loadInvoiceBtn").onclick();
    input.dispatchEvent(new win.Event("input"));
    assert(btn.disabled && !el("invoiceDetail").textContent, "edits clear snapshot");
  }
  {
    let release41b;
    const hold41b = new Promise((r) => {
      release41b = r;
    });
    const win = boot(() => ({}));
    const baseFetch = win.fetch;
    win.fetch = async (url, o = {}) => {
      const entry = { url: String(url), method: (o.method || "GET").toUpperCase(), body: o.body || null };
      requests.push(entry);
      if (entry.method === "GET" && /\/invoices\/41$/.test(entry.url)) {
        const payload = await hold41b;
        return jsonRes({ number: 41, ...payload });
      }
      return baseFetch(url, o);
    };
    await win.__login("Manager");
    const input = win.document.getElementById("invoiceNumber");
    const btn = win.document.getElementById("voidInvoiceBtn");
    input.value = "41";
    void win.document.getElementById("loadInvoiceBtn").onclick();
    input.value = "42";
    input.dispatchEvent(new win.Event("input"));
    release41b({ status: "issued", collectibleToman: 1, timeGrossToman: 1, buffetGrossToman: 0, servicesGrossToman: 0, unroundedPayableToman: 1, roundingToman: 0 });
    await settle(50);
    assert(btn.disabled && win.voidInvoiceLoaded == null && !win.document.getElementById("invoiceDetail").textContent, "stale invoice load ignored");
  }
  {
    const win = boot(() => ({}));
    win.refreshPrepaidStatus = async () => {};
    for (const groupKind of ["Console", "TimedTable", "Pc"]) {
      await win.onTileClick({ id: "s", groupId: "pc-test", groupKind, status: "Playing", sessionId: "s1" });
      for (const id of ["playerCountBtn", "prepaidDurationBtn", "prepaidAmountBtn"]) {
        assert(win.document.getElementById(id).classList.contains("hidden") === (groupKind !== "Console"), groupKind + id);
      }
      assert(win.ss14EnsureSessionGameControls().btn.classList.contains("hidden") === (groupKind !== "Console"), groupKind + " picker");
      if (groupKind === "TimedTable") assert(!win.document.getElementById("openBillBtn").classList.contains("hidden"), "table bill");
    }
  }
  {
    const win = boot(() => ({}));
    const query = selector => win.document.querySelector(selector);
    win.w2LoadBuffet = async () => {};
    const fetch = win.fetch;
    win.fetch = (url, opts) => opts?.method === "PUT"
      ? (requests.push({ method: "PUT", body: opts.body }), Promise.resolve(jsonRes({})))
      : fetch(url, opts);
    void win.w2BuffetOpenForm(null);
    await settle(30);
    function fill(name, value) {
      const field = query('[data-cp-field="' + name + '"] input');
      field.value = value;
      field.dispatchEvent(new win.Event("input", { bubbles: true }));
    }
    const save = () => query('[data-cp="primary"]').click();
    const puts = () => requests.filter(r => r.method === "PUT");
    fill("id", "sample");
    fill("name", "sample");
    fill("unitPriceToman", "100");
    save();
    assert(!puts().length, "missing stock rejected");
    query('input[value="ServiceFixed"]').click();
    assert(!win.document.querySelector(".cp-radio-id"), "buffet kind radios hide raw ids");
    const priceErr = () => win.document.querySelector('[data-cp-field="unitPriceToman"] .cp-field-error');
    for (const [price, want] of [
      ["", "قیمت را وارد کنید."],
      ["0", "قیمت باید بیشتر از صفر باشد."],
      ["abc", "مبلغ درست نیست؛ فقط رقم بنویسید."],
    ]) {
      fill("unitPriceToman", price);
      save();
      assert(!puts().length, "invalid price rejected");
      assert(priceErr()?.textContent === want, "catalog price error text");
    }
    fill("unitPriceToman", "100");
    save();
    await settle(30);
    assert(puts().length === 1, "fixed service saved");
    const body = JSON.parse(puts()[0].body);
    assert(body.kind === "ServiceFixed" && body.unitPriceToman === 100 && !("stockQuantity" in body), "service contract");
  }
  {
    const catalogFixture = [
      {
        name: "food",
        items: [
          { id: "legacy-zero", name: "کیک", kind: "Stocked", unitPriceToman: 0 },
          { id: "ok-stock", name: "آب", kind: "Stocked", unitPriceToman: 1000 },
          { id: "custom", name: "دلخواه", kind: "ServiceCustom", unitPriceToman: null },
        ],
      },
    ];
    const win = boot(() => ({}));
    const baseFetch = win.fetch;
    win.fetch = async (url, o) => (/\/catalog/.test(String(url)) && (o?.method || "GET") === "GET"
      ? jsonRes(catalogFixture)
      : baseFetch(url, o));
    await win.loadCatalog();
    win.renderBuffetCategories();
  const btns = [...win.document.querySelectorAll("#buffetCategories button.cat-item")];
    assert(btns.length === 3, "buffet category buttons");
    assert(btns[0].disabled === true, "zero-price stocked disabled");
    assert(btns[1].disabled === false, "positive stocked enabled");
    assert(btns[2].disabled === false, "custom service enabled");
  }
  for (const kind of ["ServiceCustom", "Unstocked"]) {
    const win = boot(() => ({}));
    let payload;
    win.w2LoadBuffet = async () => {};
    win.fetch = async (_, options) => {
      if (options?.method === "PUT") payload = JSON.parse(options.body);
      return jsonRes({});
    };
    void win.w2BuffetOpenForm({ id: "old", name: "old", kind, unitPriceToman: kind === "Unstocked" ? 15 : null });
    await settle(30);
    win.document.querySelector('[data-cp="primary"]').click();
    await settle(30);
    assert(payload?.kind === kind && payload.unitPriceToman === (kind === "Unstocked" ? 15 : null), "preserve " + kind);
  }
  for (const w of [390, 768]) {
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
    win.innerWidth = w;
    await win.__login("Manager");
    await openVoidForm(win, "1002");
    const cb = restockCheckbox(win);
    assert(!!cb, `void modal ok at width ${w}`);
  }
  /* V-1 / LD-04: operator — closed invoice: no warning, button stays hidden */
  {
    const win = boot(() => ({
      closeRecordId: "close-op",
      hasStockedBuffetLines: false,
      collectibleToman: 1000,
      timeGrossToman: 1000,
      buffetGrossToman: 0,
      servicesGrossToman: 0,
      unroundedPayableToman: 1000,
      roundingToman: 0,
    }));
    await win.__login("Operator");
    win.document.getElementById("invoiceNumber").value = "8001";
    await Promise.resolve(win.document.getElementById("loadInvoiceBtn").onclick());
    await settle(20);
    const btn = win.document.getElementById("voidInvoiceBtn");
    const warn = win.document.getElementById("voidInvoiceClosedWarning");
    assert(btn.classList.contains("hidden"), "V-1: operator void button hidden");
    assert(warn.classList.contains("hidden"), "V-1: operator no closed-shift message");
  }

  /* UI-α: closed invoice inline warning + disabled void (manager) */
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
    const cb = restockCheckbox(win);
    assert(!!cb, "UI-γ: restock checkbox present");
    assert(cb.checked === true, "UI-γ: default checked");
    const helper = win.document.querySelector(".cp-field-void-restock .cp-field-helper");
    const label = win.document.querySelector(".cp-field-void-restock label.cp-check");
    assert(!!helper, "UI-γ: helper sibling");
    assert(!!label, "UI-γ: label present");
    assert(helper.parentElement === label.parentElement, "M-V18: helper parent is field wrap not label");
    assert(!label.contains(helper), "M-V18: helper not inside label");
    assert(cb.getAttribute("aria-describedby") === helper.id, "UI-γ: aria-describedby on checkbox");
    const checkRow = win.document.querySelector(".cp-field-void-restock .cp-check");
    const minH = parseFloat(win.getComputedStyle(checkRow).minHeight) || 0;
    assert(minH >= 44, "V-3: checkbox row min-height 44px");
    cb.checked = false;
    cb.dispatchEvent(new win.Event("change", { bubbles: true }));
    const reason = voidReasonField(win);
    assert(!!reason, "UI-γ: reason field");
    reason.value = "test";
    reason.dispatchEvent(new win.Event("input", { bubbles: true }));
    const submit = voidSubmitBtn(win);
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
    assert(!restockCheckbox(win), "UI-γ M-V16: no checkbox without stocked lines");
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
      const method = (o.method || "GET").toUpperCase();
      if (method === "POST" && /\/void$/.test(String(url))) {
        requests.push({ url: String(url), method, body: o.body || null });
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
    const reason = voidReasonField(win);
    assert(!!reason, "UI-β: reason field");
    reason.value = "x";
    reason.dispatchEvent(new win.Event("input", { bubbles: true }));
    const submit = voidSubmitBtn(win);
    assert(!!submit, "UI-β: submit button");
    await Promise.resolve(submit.click());
    await until(win, () => voidPosts().length === 1, "UI-β void POST");
    await until(
      win,
      () => (win.document.body.textContent || "").includes("فاکتور باطل نشد"),
      "UI-β inform title",
    );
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
    const reason = voidReasonField(win);
    assert(!!reason, "TC-V12: reason field");
    reason.value = "dup";
    reason.dispatchEvent(new win.Event("input", { bubbles: true }));
    const submit = voidSubmitBtn(win);
    submit.click();
    submit.click();
    await settle(100);
    assert(voidPosts().length <= 1, "TC-V12: at most one void POST on double click");
  }

  console.log("ux019a-void-modal-selftest: ok");
}

main().catch((e) => {
  console.error(e);
  process.exit(1);
});
