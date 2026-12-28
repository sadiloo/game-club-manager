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
    console.error("s51-05-wallet-flows fail: " + msg);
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

let requests = [];
function jsonRes(obj, status = 200) {
  return {
    ok: status >= 200 && status < 300,
    status,
    text: async () => (status === 204 ? "" : JSON.stringify(obj)),
  };
}
function errRes(status, message) {
  return { ok: false, status, text: async () => JSON.stringify({ message }) };
}

const LINKED = { id: "cust-1", name: "علی رضایی", mobile: "09120000000", membershipCode: "M1" };
const CARDS = [
  { id: "card-A", label: "Label A" },
  { id: "card-B", label: "Label B" },
];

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
      withUrl() {
        return this;
      }
      withAutomaticReconnect() {
        return this;
      }
      configureLogging() {
        return this;
      }
      build() {
        return { start: async () => {}, on: () => {}, stop: async () => {} };
      }
    },
  };
  const ctx = dom.getInternalVMContext();
  vm.runInContext(cpCode, ctx);
  vm.runInContext(appCode, ctx);
  win.__set = (code) => vm.runInContext(code, ctx);
  win.__native = [];
  win.prompt = (...a) => (win.__native.push(["prompt", ...a]), null);
  win.alert = (...a) => (win.__native.push(["alert", ...a]), undefined);
  win.confirm = (...a) => (win.__native.push(["confirm", ...a]), false);
  win.__pushes = 0;
  const origPush = win.history.pushState.bind(win.history);
  win.history.pushState = (s, t, u) => {
    win.__pushes++;
    return origPush(s, t, u);
  };
  if (opts.linked !== null) {
    win.__set(`displayedLinkedCustomer = ${JSON.stringify(opts.linked || LINKED)};`);
  }
  win.__set(`destinationCards = ${JSON.stringify(opts.cards || CARDS)};`);
  return win;
}

const $ = (win, sel) => win.document.querySelector(sel);
const $$ = (win, sel) => [...win.document.querySelectorAll(sel)];
const BRAND_IMG_IDS = new Set(["loginBrandLockup", "appHeaderMark", "firstRunBrandLockup", "firstRunLanLockup"]);
const injectedImg = (win) => $$(win, "img").some((img) => !BRAND_IMG_IDS.has(img.id));
function type(win, input, value) {
  input.value = value;
  input.dispatchEvent(new win.Event("input", { bubbles: true }));
}
const layerOpen = (win) => !!$(win, ".cp-panel:not(.hidden)");
const fieldInput = (win, label) => {
  const lab = $$(win, ".cp-field-label").find((l) => l.textContent === label);
  assert(!!lab, "field label present: " + label);
  return lab.parentElement.querySelector("input, textarea, select");
};
const posts = (url) => requests.filter((r) => r.method === "POST" && r.url.endsWith(url));
const mutating = () => requests.filter((r) => r.method !== "GET");
const click = (win, sel) => $(win, sel).click();
const clickBtn = (win, id) => {
  void Promise.resolve(win.document.getElementById(id).onclick()).catch(() => {});
};
const intNum = (v) => typeof v === "number" && Number.isInteger(v);
const jsonBody = (r) => JSON.parse(r.body);
const noNative = (win, ctx) => assert(win.__native.length === 0, "C1 native dialog called in " + ctx + ": " + JSON.stringify(win.__native));
async function closeByCancel(win) {
  click(win, '[data-cp="cancel"]');
  await until(() => !layerOpen(win), "layer closed");
}

function baseHandler(extra) {
  return (req) => {
    if (extra) {
      const r = extra(req);
      if (r) return r;
    }
    if (req.method === "GET" && /\/wallet$/.test(req.url)) {
      return jsonRes({ realToman: 1, giftToman: 2, spendableToman: 3 });
    }
    return jsonRes({});
  };
}

const MONEY_ERR = {
  empty: "مبلغ را وارد کنید.",
  format: "مبلغ درست نیست؛ فقط رقم بنویسید.",
  leadingZero: "مبلغ نباید با صفر شروع شود.",
  tooLong: "مبلغ نباید بیشتر از ۱۵ رقم باشد.",
  zero: "مبلغ باید عدد صحیح مثبت باشد.",
};

/* ===================== F2 wallet top-up ===================== */

// no linked customer → no layer, showError
{
  const win = boot(baseHandler(), { linked: null });
  clickBtn(win, "walletTopUpCash");
  await settle(50);
  assert(!layerOpen(win), "F2 no layer without link");
  assert($(win, "#error").textContent === "عضوی پیوسته نیست.", "F2 no-link error: " + $(win, "#error").textContent);
  assert(requests.length === 0, "F2 no-link zero requests");
  noNative(win, "F2 no link");
}

// Cash: render + submit
{
  const win = boot(baseHandler());
  clickBtn(win, "walletTopUpCash");
  await until(() => layerOpen(win), "F2 open");
  assert($(win, ".cp-title").textContent === "شارژ نقدی کیف پول", "F2 cash title = button label");
  assert($(win, ".cp-body").textContent === "علی رضایی", "F2 body shows name");
  const amount = fieldInput(win, "مبلغ شارژ (تومان)");
  const gift = fieldInput(win, "اعتبار هدیه (تومان)");
  assert(amount.value === "" && gift.value === "", "M-DEFAULT-SAMPLE F2 fields start empty");
  assert(amount.getAttribute("inputmode") === "numeric" && amount.getAttribute("dir") === "ltr", "money attrs");
  assert($$(win, ".cp-suffix").filter((s) => s.textContent === "تومان").length === 2, "تومان suffixes");
  assert(gift.closest(".cp-field").querySelector(".cp-field-helper")?.textContent === "خالی = ۰", "gift helper");
  assert($(win, '[data-cp="primary"]').textContent === "ثبت شارژ", "primary label");
  assert($(win, '[data-cp="cancel"]').textContent === "انصراف", "cancel label");
  assert(!$(win, ".cp-panel select"), "no select for cash");
  assert(!/در انتظار/.test($(win, ".cp-panel").textContent), "M-PENDING-UI none");
  assert(!requests.some((r) => r.url.includes("destination-cards")), "M-CARDS-REFETCH none (Q7)");

  // validation: both invalid → both errors, zero POST
  type(win, amount, "0");
  type(win, gift, "x");
  click(win, '[data-cp="primary"]');
  await settle(10);
  const errs = $$(win, ".cp-field-error").map((e) => e.textContent);
  assert(errs.length === 2 && errs[0] === MONEY_ERR.zero && errs[1] === MONEY_ERR.format, "F2 both errors: " + errs);
  assert(win.document.activeElement === amount, "focus first invalid");
  assert(mutating().length === 0, "zero POST on validation error");
  type(win, amount, "");
  click(win, '[data-cp="primary"]');
  await settle(10);
  assert($(win, ".cp-field-error").textContent === MONEY_ERR.empty, "amount empty msg");
  type(win, amount, "50,000");
  type(win, gift, "");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "F2 closes on success");
  const p = posts("/wallet/top-up");
  assert(p.length === 1, "one POST");
  assert(p[0].url === "/api/operator/members/customers/cust-1/wallet/top-up", "F2 url " + p[0].url);
  const b = jsonBody(p[0]);
  assert(Object.keys(b).sort().join(",") === "amountToman,commandId,giftToman,method", "F2 cash keys " + Object.keys(b));
  assert(b.method === "Cash" && b.amountToman === 50000 && b.giftToman === 0, "F2 cash body " + p[0].body);
  assert(intNum(b.amountToman) && intNum(b.giftToman), "C3 integers");
  assert(typeof b.commandId === "string" && b.commandId.length > 0, "commandId");
  assert(!$(win, ".cp-toast"), "F2 no toast on success");
  assert($(win, "#customerChip").textContent.includes("علی رضایی"), "renderCustomerChip ran");
  assert(requests.some((r) => r.method === "GET" && r.url.endsWith("/wallet")), "wallet balance refreshed");
  assert(win.__set("walletTopUpCommandId") === null && win.__set("walletTopUpDraftKey") === null, "resetWalletTopUpForm on success");
  assert(win.document.getElementById("walletTopUpCash").disabled === false, "buttons re-enabled");
  noNative(win, "F2 cash");
}

// CardReader with gift
{
  const win = boot(baseHandler());
  clickBtn(win, "walletTopUpCard");
  await until(() => layerOpen(win), "open");
  assert($(win, ".cp-title").textContent === "شارژ کارتخوان", "card title");
  type(win, fieldInput(win, "مبلغ شارژ (تومان)"), "۱۰۰۰۰۰");
  type(win, fieldInput(win, "اعتبار هدیه (تومان)"), "2,000");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const b = jsonBody(posts("/wallet/top-up")[0]);
  assert(b.method === "CardReader" && b.amountToman === 100000 && b.giftToman === 2000, "card body " + JSON.stringify(b));
  assert(!("destinationCardId" in b) && !("reference" in b), "no c2c fields on card reader");
}

// Gift 0 explicit allowed
{
  const win = boot(baseHandler());
  clickBtn(win, "walletTopUpCash");
  await until(() => layerOpen(win), "open");
  type(win, fieldInput(win, "مبلغ شارژ (تومان)"), "10");
  type(win, fieldInput(win, "اعتبار هدیه (تومان)"), "0");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  assert(jsonBody(posts("/wallet/top-up")[0]).giftToman === 0, "explicit zero gift allowed");
}

// CardToCard
{
  const win = boot(baseHandler());
  clickBtn(win, "walletTopUpC2c");
  await until(() => layerOpen(win), "open");
  assert($(win, ".cp-title").textContent === "شارژ کارت‌به‌کارت", "c2c title");
  const sel = fieldInput(win, "کارت مقصد");
  assert(sel.tagName === "SELECT" && sel.getAttribute("dir") === "ltr", "select ltr");
  assert([...sel.options].map((o) => o.value + "|" + o.textContent).join(",") === "card-A|card-A,card-B|card-B", "M-SELECT-LABEL id/id (Q8)");
  assert(sel.value === "card-A", "first preselected");
  assert(!!fieldInput(win, "ارجاع"), "reference field");
  const labels = $$(win, ".cp-field-label").map((l) => l.textContent);
  assert(labels.join("|") === "مبلغ شارژ (تومان)|اعتبار هدیه (تومان)|کارت مقصد|ارجاع", "field order " + labels.join("|"));
  type(win, fieldInput(win, "مبلغ شارژ (تومان)"), "7000");
  sel.value = "card-B";
  sel.dispatchEvent(new win.Event("change", { bubbles: true }));
  type(win, fieldInput(win, "ارجاع"), "  REF-1  ");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const b = jsonBody(posts("/wallet/top-up")[0]);
  assert(b.method === "CardToCard" && b.destinationCardId === "card-B" && b.reference === "REF-1", "c2c body " + JSON.stringify(b));
  assert(b.amountToman === 7000 && b.giftToman === 0, "c2c amounts");
  assert(!requests.some((r) => r.url.includes("destination-cards")), "Q7 no refetch");
}
// C2C blank reference → omitted; whitespace-only → omitted
for (const ref of ["", "   "]) {
  const win = boot(baseHandler());
  clickBtn(win, "walletTopUpC2c");
  await until(() => layerOpen(win), "open");
  type(win, fieldInput(win, "مبلغ شارژ (تومان)"), "7000");
  type(win, fieldInput(win, "ارجاع"), ref);
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const r = posts("/wallet/top-up")[0];
  const b = jsonBody(r);
  assert(!("reference" in b) && !r.body.includes("reference"), "reference omitted when blank");
  assert(b.destinationCardId === "card-A", "default first card");
}

// C2C empty cards
{
  const win = boot(baseHandler(), { cards: [] });
  clickBtn(win, "walletTopUpC2c");
  await until(() => layerOpen(win), "open");
  assert($(win, ".cp-empty").textContent === "کارت مقصدی تعریف نشده است.", "empty cards text");
  const primary = $(win, '[data-cp="primary"]');
  assert(!!primary && primary.disabled && primary.textContent === "ثبت شارژ", "M-EMPTY-CARDS-HIDE-PRIMARY visible disabled");
  assert(!$(win, ".cp-panel select"), "no select");
  assert($(win, '[data-cp="cancel"]').disabled === false, "cancel enabled");
  type(win, fieldInput(win, "مبلغ شارژ (تومان)"), "5000");
  primary.click();
  win.document.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Enter", bubbles: true, cancelable: true }));
  fieldInput(win, "مبلغ شارژ (تومان)").dispatchEvent(new win.KeyboardEvent("keydown", { key: "Enter", bubbles: true, cancelable: true }));
  await settle(40);
  assert(posts("/wallet/top-up").length === 0, "M-EMPTY-CARDS-POST zero POST");
  await closeByCancel(win);
  assert(mutating().length === 0, "still zero mutating");
}

// Cancel: zero POST + draft reset after a failed attempt
{
  let fail = true;
  const win = boot(baseHandler((req) => {
    if (req.method === "POST" && req.url.endsWith("/wallet/top-up") && fail) return errRes(503, "سرویس در دسترس نیست");
  }));
  clickBtn(win, "walletTopUpCash");
  await until(() => layerOpen(win), "open");
  type(win, fieldInput(win, "مبلغ شارژ (تومان)"), "5000");
  click(win, '[data-cp="primary"]');
  await until(() => $(win, '[data-cp="server-error"]')?.textContent === "سرویس در دسترس نیست", "503 error in layer");
  assert(layerOpen(win) && fieldInput(win, "مبلغ شارژ (تومان)").value === "5000", "layer open, input intact");
  assert(typeof win.__set("walletTopUpCommandId") === "string", "draft command id kept for retry");
  assert(win.document.getElementById("walletTopUpCash").disabled === false, "buttons re-enabled after failure");
  // C5: Escape cancels with draft reset
  win.document.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Escape", bubbles: true, cancelable: true }));
  await until(() => !layerOpen(win), "closed by Esc");
  assert(posts("/wallet/top-up").length === 1, "no extra POST on cancel");
  await until(() => win.__set("walletTopUpCommandId") === null && win.__set("walletTopUpDraftKey") === null, "M-CANCEL-RESET draft reset");
}

// 503 retry same commandId; changed draft → new commandId; busy guard
{
  let n = 0;
  let release = null;
  const win = boot(baseHandler((req) => {
    if (req.method === "POST" && req.url.endsWith("/wallet/top-up")) {
      n++;
      if (n === 1) return errRes(503, "سرویس در دسترس نیست");
      if (n === 3) return new Promise((r) => (release = () => r(jsonRes({}))));
    }
  }));
  clickBtn(win, "walletTopUpCash");
  await until(() => layerOpen(win), "open");
  type(win, fieldInput(win, "مبلغ شارژ (تومان)"), "5000");
  click(win, '[data-cp="primary"]');
  await until(() => $(win, '[data-cp="server-error"]')?.textContent === "سرویس در دسترس نیست", "503 error");
  click(win, '[data-cp="primary"]');
  await until(() => posts("/wallet/top-up").length === 2, "retry posted");
  await until(() => !layerOpen(win), "retry success closes");
  const [a, b] = posts("/wallet/top-up").map(jsonBody);
  assert(a.commandId === b.commandId, "M-CMD-NEWID same commandId on retry");

  // changed draft after failure → new id
  n = -1; // next POST (n=0) falls through to success; set n so that first is fail
  n = 0;
  clickBtn(win, "walletTopUpCash");
  await until(() => layerOpen(win), "reopen");
  type(win, fieldInput(win, "مبلغ شارژ (تومان)"), "5000");
  click(win, '[data-cp="primary"]'); // n=1 → 503
  await until(() => $(win, '[data-cp="server-error"]')?.textContent === "سرویس در دسترس نیست", "503 again");
  const failedId = jsonBody(posts("/wallet/top-up")[2]).commandId;
  type(win, fieldInput(win, "مبلغ شارژ (تومان)"), "6000");
  click(win, '[data-cp="primary"]'); // n=2 → success path
  await until(() => !layerOpen(win), "closed 2");
  const changed = jsonBody(posts("/wallet/top-up")[3]);
  assert(changed.commandId !== failedId && changed.amountToman === 6000, "changed draft → new commandId");

  // busy guard: double click → single POST; buttons disabled in flight
  clickBtn(win, "walletTopUpCash");
  await until(() => layerOpen(win), "reopen 3");
  type(win, fieldInput(win, "مبلغ شارژ (تومان)"), "100");
  const before = posts("/wallet/top-up").length;
  click(win, '[data-cp="primary"]'); // n=3 → pending
  click(win, '[data-cp="primary"]');
  win.document.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Enter", bubbles: true, cancelable: true }));
  await until(() => !!release, "pending POST");
  assert(posts("/wallet/top-up").length === before + 1, "double submit → one POST");
  assert($(win, '[data-cp="primary"]').disabled && $(win, '[data-cp="cancel"]').disabled && $(win, '[data-cp="close"]').disabled, "busy controls disabled");
  for (const id of ["walletTopUpCash", "walletTopUpCard", "walletTopUpC2c"]) {
    assert(win.document.getElementById(id).disabled === true, "in-flight button disabled " + id);
  }
  release();
  await until(() => !layerOpen(win), "closed 3");
  for (const id of ["walletTopUpCash", "walletTopUpCard", "walletTopUpC2c"]) {
    assert(win.document.getElementById(id).disabled === false, "button re-enabled " + id);
  }
  noNative(win, "F2 retry");
}

// C2C retry same commandId
{
  let n = 0;
  const win = boot(baseHandler((req) => {
    if (req.method === "POST" && req.url.endsWith("/wallet/top-up") && ++n === 1) return errRes(503, "سرویس در دسترس نیست");
  }));
  clickBtn(win, "walletTopUpC2c");
  await until(() => layerOpen(win), "open");
  type(win, fieldInput(win, "مبلغ شارژ (تومان)"), "5000");
  click(win, '[data-cp="primary"]');
  await until(() => !!$(win, '[data-cp="server-error"]'), "err");
  await settle(10);
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const [a, b] = posts("/wallet/top-up").map(jsonBody);
  assert(a.commandId === b.commandId && a.destinationCardId === b.destinationCardId, "c2c same commandId on retry");
}

// F2 XSS
{
  const hostile = '<img src=x onerror="window.__x=1">';
  const win = boot(baseHandler((req) => {
    if (req.method === "POST") return errRes(400, hostile);
  }), { linked: { ...LINKED, name: hostile }, cards: [{ id: hostile, label: hostile }] });
  win.__x = 0;
  clickBtn(win, "walletTopUpC2c");
  await until(() => layerOpen(win), "open");
  assert($(win, ".cp-body").textContent === hostile && !$(win, ".cp-panel img"), "name as text");
  assert($(win, ".cp-panel select option").textContent === hostile && $(win, ".cp-panel select option").value === hostile, "card id as text");
  type(win, fieldInput(win, "مبلغ شارژ (تومان)"), "5000");
  click(win, '[data-cp="primary"]');
  await until(() => !!$(win, '[data-cp="server-error"]') && !$(win, '[data-cp="primary"]').disabled, "server error shown");
  assert(!injectedImg(win) && win.__x === 0, "server error not interpreted as HTML");
  assert($$(win, ".cp-panel *").every((n) => n.tagName !== "IMG"), "M-INNERHTML no element created from text");
  await closeByCancel(win);
}

/* ===================== F3 wallet correction ===================== */

const GUID1 = "11111111-1111-1111-1111-111111111111";
const GUID2 = "22222222-2222-2222-2222-222222222222";
const GUID3 = "33333333-3333-3333-3333-333333333333";
const TOPUPS = [
  { topUpGroupId: GUID1, atUtc: "2026-12-01T08:00:00Z", method: "Cash", currentAmountToman: 10000, currentGiftToman: 500, actorUserId: "u" },
  { topUpGroupId: GUID2, atUtc: "2026-12-03T08:00:00Z", method: "CardReader", currentAmountToman: 20000, currentGiftToman: null, actorUserId: "u" },
  { topUpGroupId: GUID3, atUtc: "2026-12-02T08:00:00Z", method: "CardToCard", currentAmountToman: 0, currentGiftToman: 0, actorUserId: "u" },
];
const topUpsHandler = (extra) =>
  baseHandler((req) => {
    if (extra) {
      const r = extra(req);
      if (r) return r;
    }
    if (req.method === "GET" && req.url.endsWith("/wallet/top-ups")) return jsonRes(TOPUPS);
  });
const fmt = (iso) =>
  new Intl.DateTimeFormat("fa-IR", { timeZone: "Asia/Tehran", dateStyle: "short", timeStyle: "short" }).format(new Date(iso));

// no linked
{
  const win = boot(baseHandler(), { linked: null });
  clickBtn(win, "walletCorrectBtn");
  await settle(50);
  assert(!layerOpen(win) && $(win, "#error").textContent === "عضوی پیوسته نیست.", "F3 no link");
  assert(requests.length === 0, "F3 no link zero requests");
}

// empty list → info toast, no layer
{
  const win = boot(baseHandler((req) => {
    if (req.url.endsWith("/wallet/top-ups")) return jsonRes([]);
  }));
  clickBtn(win, "walletCorrectBtn");
  await until(() => !!$(win, ".cp-toast"), "toast");
  const t = $(win, ".cp-toast");
  assert(t.textContent === "شارژ قابل اصلاحی نیست." && t.getAttribute("data-tone") === "info", "empty toast info");
  assert(!layerOpen(win) && win.__pushes === 0, "no layer / no history");
  noNative(win, "F3 empty");
}

// GET failure → no layer, #error, zero mutating
{
  const win = boot(baseHandler((req) => {
    if (req.url.endsWith("/wallet/top-ups")) return errRes(500, "خطای سرور");
  }));
  clickBtn(win, "walletCorrectBtn");
  await until(() => $(win, "#error").textContent === "خطای سرور", "#error painted");
  assert(!layerOpen(win) && !$(win, ".cp-toast") && win.__pushes === 0, "Q9 no layer, no toast");
  assert(mutating().length === 0, "zero mutating");
}

// pick rows
{
  const win = boot(topUpsHandler());
  clickBtn(win, "walletCorrectBtn");
  await until(() => layerOpen(win), "pick open");
  assert($(win, ".cp-title").textContent === "اصلاح شارژ (موقت)", "pick title");
  assert($(win, ".cp-body").textContent === "شارژی را که می‌خواهید اصلاح کنید انتخاب کنید.", "pick prompt");
  const rows = $$(win, ".cp-pick-row");
  assert(rows.length === 3, "3 rows");
  const titles = rows.map((r) => r.querySelector(".cp-pick-title").textContent);
  assert(titles.join(",") === "کارتخوان,کارت‌به‌کارت,نقد", "newest-first + Persian methods: " + titles);
  assert(rows[0].querySelector(".cp-pick-sub").textContent === `${fmt(TOPUPS[1].atUtc)} · هدیه 0 تومان`, "sub row0: " + rows[0].querySelector(".cp-pick-sub").textContent);
  assert(rows[2].querySelector(".cp-pick-sub").textContent === `${fmt(TOPUPS[0].atUtc)} · هدیه 500 تومان`, "sub row2");
  assert(rows[0].querySelector(".cp-pick-trail").textContent === "20000 تومان", "trailing amount");
  const dump = $(win, ".cp-panel").innerHTML + $(win, ".cp-panel").textContent;
  assert(!dump.includes(GUID1) && !dump.includes(GUID2) && !dump.includes(GUID3), "GUID never displayed");
  assert(win.__pushes === 1, "one history push on open");
  assert(rows.every((r) => r.tagName === "BUTTON"), "rows buttons");
  assert(!$(win, '[data-cp="primary"]') && !$(win, '[data-cp="back"]'), "step 1 has no primary/back");
  await closeByCancel(win);
  assert(mutating().length === 0, "cancel step 1 zero mutating");
  noNative(win, "F3 pick");
}

// pick → form → Back → pick → form → submit
{
  const win = boot(topUpsHandler());
  clickBtn(win, "walletCorrectBtn");
  await until(() => layerOpen(win), "pick");
  $$(win, ".cp-pick-row")[2].click(); // نقد
  await settle(10);
  assert(win.__pushes === 1, "M-HIST-SECOND-PUSH none on step 2");
  assert($(win, ".cp-title").textContent === "اصلاح شارژ (موقت)", "form title");
  assert($(win, ".cp-body").textContent === "نقد · 10000 تومان + هدیه 500 تومان", "form subtitle: " + $(win, ".cp-body").textContent);
  const amount = fieldInput(win, "مبلغ پرداختی درست (تومان)");
  const gift = fieldInput(win, "هدیه درست (تومان)");
  const desc = fieldInput(win, "توضیح");
  assert(amount.value === "10000" && gift.value === "500", "prefill");
  assert(desc.tagName === "TEXTAREA" && desc.value === "", "description textarea empty");
  assert($(win, '[data-cp="primary"]').textContent === "ثبت اصلاح", "primary label");
  const back = $(win, '[data-cp="back"]');
  assert(back && back.getAttribute("aria-label") === "برگشت", "Back control");
  // in-layer Back
  back.click();
  await settle(30);
  assert($$(win, ".cp-pick-row").length === 3 && win.__pushes === 1 && layerOpen(win), "Back restores pick, no push");
  assert(win.location.pathname === "/operator/", "stays on /operator/");
  // pick the null-gift row: prefill 0
  $$(win, ".cp-pick-row")[0].click();
  await settle(10);
  assert($(win, ".cp-body").textContent === "کارتخوان · 20000 تومان + هدیه 0 تومان", "null gift → 0 in subtitle");
  assert(fieldInput(win, "هدیه درست (تومان)").value === "0", "null gift prefill 0");
  // description required (whitespace)
  type(win, fieldInput(win, "توضیح"), "   ");
  click(win, '[data-cp="primary"]');
  await settle(10);
  assert($(win, ".cp-field-error").textContent === "توضیح الزامی است.", "description required msg");
  assert(mutating().length === 0, "zero POST on invalid");
  // zero amount allowed
  type(win, fieldInput(win, "مبلغ پرداختی درست (تومان)"), "0");
  type(win, fieldInput(win, "توضیح"), "  اشتباه تایپی  ");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const p = posts(`/wallet/top-ups/${GUID2}/correct`);
  assert(p.length === 1 && p[0].url === `/api/operator/members/wallet/top-ups/${GUID2}/correct`, "F3 url");
  const b = jsonBody(p[0]);
  assert(Object.keys(b).sort().join(",") === "commandId,description,newAmountToman,newGiftToman", "F3 keys");
  assert(b.newAmountToman === 0 && b.newGiftToman === 0 && b.description === "اشتباه تایپی", "F3 body " + p[0].body);
  assert(intNum(b.newAmountToman) && intNum(b.newGiftToman), "C3 ints");
  const toast = $(win, ".cp-toast");
  assert(toast && toast.textContent === "اصلاح ثبت شد." && toast.getAttribute("data-tone") === "success", "success toast");
  assert($(win, "#customerChip").textContent.includes("علی رضایی"), "chip rendered");
  assert(win.__set("walletCorrectCommandId") === null && win.__set("walletCorrectDraftKey") === null, "reset on success");
  assert(win.document.getElementById("walletCorrectBtn").disabled === false, "correct btn re-enabled");
  noNative(win, "F3 submit");
}

// FU-1: distinct non-zero amount/gift (Persian-grouped) — kills QA-M-03 family
{
  const win = boot(topUpsHandler());
  clickBtn(win, "walletCorrectBtn");
  await until(() => layerOpen(win), "FU-1 pick");
  $$(win, ".cp-pick-row")[2].click(); // نقد / GUID1
  await settle(10);
  type(win, fieldInput(win, "مبلغ پرداختی درست (تومان)"), "۴۰٬۰۰۰");
  type(win, fieldInput(win, "هدیه درست (تومان)"), "۲٬۰۰۰");
  type(win, fieldInput(win, "توضیح"), "  اصلاح مبلغ  ");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "FU-1 closed");
  const p = posts(`/wallet/top-ups/${GUID1}/correct`);
  assert(p.length === 1 && p[0].url === `/api/operator/members/wallet/top-ups/${GUID1}/correct`, "FU-1 url");
  const b = jsonBody(p[0]);
  assert(Object.keys(b).sort().join(",") === "commandId,description,newAmountToman,newGiftToman", "FU-1 keys");
  assert(b.newAmountToman === 40000, "FU-1 newAmountToman " + p[0].body);
  assert(b.newGiftToman === 2000, "FU-1 newGiftToman " + p[0].body);
  assert(intNum(b.newAmountToman) && intNum(b.newGiftToman), "FU-1 ints");
  assert(b.description === "اصلاح مبلغ", "FU-1 description trimmed");
  const toast = $(win, ".cp-toast");
  assert(toast && toast.textContent === "اصلاح ثبت شد." && toast.getAttribute("data-tone") === "success", "FU-1 success toast");
  noNative(win, "FU-1 submit");
}

// 503 retry same commandId; in-flight disables #walletCorrectBtn; changed draft → new id
{
  let n = 0;
  let release = null;
  const win = boot(topUpsHandler((req) => {
    if (req.method === "POST" && req.url.endsWith("/correct")) {
      n++;
      if (n === 1) return errRes(503, "سرویس در دسترس نیست");
      if (n === 3) return new Promise((r) => (release = () => r(jsonRes({}))));
    }
  }));
  clickBtn(win, "walletCorrectBtn");
  await until(() => layerOpen(win), "pick");
  $$(win, ".cp-pick-row")[2].click();
  await settle(10);
  type(win, fieldInput(win, "توضیح"), "دلیل");
  click(win, '[data-cp="primary"]');
  await until(() => $(win, '[data-cp="server-error"]')?.textContent === "سرویس در دسترس نیست", "503");
  assert(layerOpen(win) && fieldInput(win, "توضیح").value === "دلیل", "layer open w/ values");
  assert(win.document.getElementById("walletCorrectBtn").disabled === false, "button re-enabled after failure");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "retry ok");
  const [a, b] = posts(`/correct`).map(jsonBody);
  assert(a.commandId === b.commandId, "M-CMD-NEWID F3 same commandId on retry");

  // new draft: fail then change description → new id
  n = 0;
  clickBtn(win, "walletCorrectBtn");
  await until(() => layerOpen(win), "pick 2");
  $$(win, ".cp-pick-row")[2].click();
  await settle(10);
  type(win, fieldInput(win, "توضیح"), "الف");
  click(win, '[data-cp="primary"]'); // n=1 → 503
  await until(() => !!$(win, '[data-cp="server-error"]'), "503 2");
  const failed = jsonBody(posts("/correct")[2]).commandId;
  type(win, fieldInput(win, "توضیح"), "ب");
  click(win, '[data-cp="primary"]'); // n=2 ok
  await until(() => !layerOpen(win), "closed 2");
  assert(jsonBody(posts("/correct")[3]).commandId !== failed, "changed draft → new commandId");

  // in-flight
  clickBtn(win, "walletCorrectBtn");
  await until(() => layerOpen(win), "pick 3");
  $$(win, ".cp-pick-row")[2].click();
  await settle(10);
  type(win, fieldInput(win, "توضیح"), "ج");
  const before = posts("/correct").length;
  click(win, '[data-cp="primary"]'); // n=3 pending
  click(win, '[data-cp="primary"]');
  await until(() => !!release, "pending");
  assert(posts("/correct").length === before + 1, "double submit single POST");
  assert(win.document.getElementById("walletCorrectBtn").disabled === true, "#walletCorrectBtn disabled in flight");
  assert($(win, '[data-cp="back"]').disabled && $(win, '[data-cp="cancel"]').disabled && $(win, '[data-cp="close"]').disabled, "Back/cancel/close disabled when busy");
  release();
  await until(() => !layerOpen(win), "closed 3");
  assert(win.document.getElementById("walletCorrectBtn").disabled === false, "re-enabled");
}

// cancel from step 2 / step 1 → zero POST and draft reset
{
  let n = 0;
  const win = boot(topUpsHandler((req) => {
    if (req.method === "POST" && req.url.endsWith("/correct") && ++n === 1) return errRes(503, "سرویس در دسترس نیست");
  }));
  clickBtn(win, "walletCorrectBtn");
  await until(() => layerOpen(win), "pick");
  $$(win, ".cp-pick-row")[2].click();
  await settle(10);
  type(win, fieldInput(win, "توضیح"), "x");
  click(win, '[data-cp="primary"]');
  await until(() => !!$(win, '[data-cp="server-error"]'), "503");
  assert(typeof win.__set("walletCorrectCommandId") === "string", "draft primed");
  click(win, '[data-cp="close"]');
  await until(() => !layerOpen(win), "closed by ×");
  assert(posts("/correct").length === 1, "no extra POST");
  await until(() => win.__set("walletCorrectCommandId") === null && win.__set("walletCorrectDraftKey") === null, "M-CANCEL-RESET F3 step 2");
}
{
  const win = boot(topUpsHandler());
  win.__set(`walletCorrectCommandId = "stale"; walletCorrectDraftKey = "k";`);
  clickBtn(win, "walletCorrectBtn");
  await until(() => layerOpen(win), "pick");
  win.document.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Escape", bubbles: true, cancelable: true }));
  await until(() => !layerOpen(win), "closed by esc");
  await until(() => win.__set("walletCorrectCommandId") === null, "reset on step 1 cancel");
  assert(mutating().length === 0, "zero mutating");
}

// F3 XSS
{
  const hostile = '<img src=x onerror="window.__x=1">';
  const win = boot(topUpsHandler((req) => {
    if (req.method === "POST") return errRes(400, hostile);
  }));
  win.__x = 0;
  // swap in hostile method text
  const list = [{ ...TOPUPS[0], method: hostile }];
  const handler = win.fetch;
  win.fetch = async (url, o = {}) => {
    if (String(url).endsWith("/wallet/top-ups")) {
      requests.push({ url: String(url), method: "GET", body: null });
      return jsonRes(list);
    }
    return handler(url, o);
  };
  clickBtn(win, "walletCorrectBtn");
  await until(() => layerOpen(win), "pick");
  assert(!injectedImg(win) && $(win, ".cp-pick-title").textContent === hostile, "hostile method as text");
  $(win, ".cp-pick-row").click();
  await settle(10);
  assert(!injectedImg(win) && $(win, ".cp-body").textContent.startsWith(hostile), "form subtitle as text");
  type(win, fieldInput(win, "توضیح"), "x");
  click(win, '[data-cp="primary"]');
  await until(() => !!$(win, '[data-cp="server-error"]') && !$(win, '[data-cp="primary"]').disabled, "err");
  assert(!injectedImg(win) && win.__x === 0, "server error as text");
  await closeByCancel(win);
}

/* ===================== F9 manager gift ===================== */

{
  const win = boot(baseHandler(), { linked: null });
  clickBtn(win, "mgrGiftBtn");
  await settle(50);
  assert(!layerOpen(win) && $(win, "#error").textContent === "عضو پیوسته نیست.", "F9 no link");
  assert(requests.length === 0, "zero requests");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrGiftBtn");
  await until(() => layerOpen(win), "F9 open");
  assert($(win, ".cp-title").textContent === "اعتبار هدیه", "F9 title");
  const input = fieldInput(win, "هدیه (تومان)");
  assert(input.value === "", "F9 starts empty (no 10000 default)");
  assert($(win, '[data-cp="primary"]').textContent === "ثبت هدیه", "F9 primary");
  assert($$(win, ".cp-field").length === 1, "single field");
  const table = [
    ["", MONEY_ERR.empty],
    ["abc", MONEY_ERR.format],
    ["012", MONEY_ERR.leadingZero],
    ["1234567890123456", MONEY_ERR.tooLong],
    ["0", MONEY_ERR.zero],
    ["۰", MONEY_ERR.zero],
  ];
  for (const [raw, msg] of table) {
    type(win, input, raw);
    click(win, '[data-cp="primary"]');
    await settle(10);
    assert($(win, ".cp-field-error")?.textContent === msg, `F9 "${raw}" → ${$(win, ".cp-field-error")?.textContent}`);
  }
  assert(mutating().length === 0, "M-GIFT-ZERO zero POST for invalid input");
  assert(!requests.some((r) => r.url.endsWith("/wallet") ), "no refresh yet");
  type(win, input, "25,000");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "F9 closed");
  const p = posts("/wallet/gift");
  assert(p.length === 1 && p[0].url === "/api/operator/members/customers/cust-1/wallet/gift", "F9 url");
  const b = jsonBody(p[0]);
  assert(Object.keys(b).join(",") === "giftToman" && b.giftToman === 25000 && intNum(b.giftToman), "F9 body " + p[0].body);
  await until(() => requests.some((r) => r.method === "GET" && r.url.endsWith("/wallet")), "refreshWalletBalance after gift");
  assert(requests.indexOf(p[0]) < requests.findIndex((r) => r.method === "GET" && r.url.endsWith("/wallet")), "refresh after POST");
  assert(!$(win, ".cp-toast"), "F9 no toast");
  noNative(win, "F9");
}
// cancel → zero requests (fixes Number(null)===0 bug)
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrGiftBtn");
  await until(() => layerOpen(win), "open");
  type(win, fieldInput(win, "هدیه (تومان)"), "5");
  await closeByCancel(win);
  await settle(30);
  assert(requests.length === 0, "M-GIFT-ZERO cancel → zero requests (even GET)");
  clickBtn(win, "mgrGiftBtn");
  await until(() => layerOpen(win), "open 2");
  click(win, '[data-cp="close"]');
  await until(() => !layerOpen(win), "closed ×");
  assert(requests.length === 0, "× zero requests");
}
// F9 server error stays in layer, no refresh
{
  const win = boot(baseHandler((req) => {
    if (req.method === "POST") return errRes(400, "سقف هدیه رد شد");
  }));
  clickBtn(win, "mgrGiftBtn");
  await until(() => layerOpen(win), "open");
  type(win, fieldInput(win, "هدیه (تومان)"), "500");
  click(win, '[data-cp="primary"]');
  await until(() => $(win, '[data-cp="server-error"]')?.textContent === "سقف هدیه رد شد", "F9 error in layer");
  assert(fieldInput(win, "هدیه (تومان)").value === "500", "input intact");
  assert(!requests.some((r) => r.method === "GET" && r.url.endsWith("/wallet")), "no refresh after failure");
  await closeByCancel(win);
}

/* ===================== F15 gift cap ===================== */

const capHandler = (cap, extra) =>
  baseHandler((req) => {
    if (extra) {
      const r = extra(req);
      if (r) return r;
    }
    if (req.url.endsWith("/settings/operator-gift-cap") && req.method === "GET") return jsonRes(cap);
  });
const PERCENT_ERR = {
  empty: "درصد را وارد کنید.",
  format: "عدد درست نیست؛ فقط رقم بنویسید.",
  tooLong: "عدد نباید بیشتر از ۱۵ رقم باشد.",
  range: "درصد باید بین ۰ و ۱۰۰ باشد.",
};

{
  const win = boot(capHandler({}, (req) => {
    if (req.url.endsWith("/settings/operator-gift-cap")) return errRes(500, "خطای سرور");
  }));
  clickBtn(win, "mgrGiftCapBtn");
  await until(() => $(win, "#error").textContent === "خطای سرور", "F15 GET fail painted");
  assert(!layerOpen(win) && mutating().length === 0 && win.__pushes === 0, "F15 GET failure → no layer");
}
{
  const win = boot(capHandler({ maxToman: 40000, maxPercent: 15 }));
  clickBtn(win, "mgrGiftCapBtn");
  await until(() => layerOpen(win), "F15 open");
  assert(requests[0].method === "GET" && requests[0].url === "/api/operator/members/settings/operator-gift-cap", "GET first");
  assert($(win, ".cp-title").textContent === "سقف هدیه اپراتور (موقت)", "F15 title");
  const money = fieldInput(win, "سقف مبلغ هدیه (تومان)");
  const pct = fieldInput(win, "سقف درصد هدیه");
  assert(money.value === "40000" && pct.value === "15", "prefill from server");
  assert(pct.closest(".cp-field").querySelector(".cp-suffix").textContent === "٪", "percent suffix");
  assert($(win, '[data-cp="primary"]').textContent === "ذخیره", "primary ذخیره");
  const table = [
    ["", PERCENT_ERR.empty],
    ["x", PERCENT_ERR.format],
    ["1,0", PERCENT_ERR.format],
    ["1.5", PERCENT_ERR.format],
    ["-1", PERCENT_ERR.format],
    ["1234567890123456", PERCENT_ERR.tooLong],
    ["101", PERCENT_ERR.range],
  ];
  for (const [raw, msg] of table) {
    type(win, pct, raw);
    click(win, '[data-cp="primary"]');
    await settle(10);
    assert($(win, ".cp-field-error")?.textContent === msg, `F15 percent "${raw}" → ${$(win, ".cp-field-error")?.textContent}`);
  }
  // money errors + multi-field
  type(win, money, "1,2");
  type(win, pct, "200");
  click(win, '[data-cp="primary"]');
  await settle(10);
  const errs = $$(win, ".cp-field-error").map((e) => e.textContent);
  assert(errs.length === 2 && errs[0] === MONEY_ERR.format && errs[1] === PERCENT_ERR.range, "F15 both errors " + errs);
  assert(win.document.activeElement === money, "focus first invalid");
  assert(mutating().length === 0, "zero PUT on invalid");
  type(win, money, "0");
  type(win, pct, "0");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "F15 closed with zeros");
  const put = requests.filter((r) => r.method === "PUT");
  assert(put.length === 1 && put[0].url === "/api/operator/members/settings/operator-gift-cap", "F15 PUT url");
  const b = jsonBody(put[0]);
  assert(b.maxToman === 0 && b.maxPercent === 0 && intNum(b.maxToman) && intNum(b.maxPercent), "zero allowed, ints " + put[0].body);
  assert(Object.keys(b).sort().join(",") === "maxPercent,maxToman", "F15 keys");
  const toast = $(win, ".cp-toast");
  assert(toast && toast.textContent === "سقف هدیه ذخیره شد." && toast.getAttribute("data-tone") === "success", "F15 success toast");
  noNative(win, "F15");
}
{
  const win = boot(capHandler({ maxToman: null, maxPercent: null }));
  clickBtn(win, "mgrGiftCapBtn");
  await until(() => layerOpen(win), "open");
  assert(fieldInput(win, "سقف مبلغ هدیه (تومان)").value === "0" && fieldInput(win, "سقف درصد هدیه").value === "0", "null → 0 prefill");
  type(win, fieldInput(win, "سقف مبلغ هدیه (تومان)"), "۵۰,۰۰۰");
  type(win, fieldInput(win, "سقف درصد هدیه"), "۱۰۰");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const b = jsonBody(requests.find((r) => r.method === "PUT"));
  assert(b.maxToman === 50000 && b.maxPercent === 100, "persian digits parsed " + JSON.stringify(b));
}
// cancel → zero PUT
{
  const win = boot(capHandler({ maxToman: 1, maxPercent: 1 }));
  clickBtn(win, "mgrGiftCapBtn");
  await until(() => layerOpen(win), "open");
  await closeByCancel(win);
  clickBtn(win, "mgrGiftCapBtn");
  await until(() => layerOpen(win), "open2");
  click(win, '[data-cp="close"]');
  await until(() => !layerOpen(win), "closed ×");
  assert(mutating().length === 0 && !$(win, ".cp-toast"), "M-GIFT-CAP-CANCEL zero PUT, no toast");
}
// F15 server error in layer
{
  const win = boot(capHandler({ maxToman: 1, maxPercent: 1 }, (req) => {
    if (req.method === "PUT") return errRes(400, "سقف نامعتبر است")
  }));
  clickBtn(win, "mgrGiftCapBtn");
  await until(() => layerOpen(win), "open");
  click(win, '[data-cp="primary"]');
  await until(() => $(win, '[data-cp="server-error"]')?.textContent === "سقف نامعتبر است", "error in layer");
  assert(!$(win, ".cp-toast") && layerOpen(win), "no toast on failure; layer open");
  await closeByCancel(win);
}

/* ===================== scope guard (C12) ===================== */
{
  const win = boot((req) => {
    if (req.url.includes("/wallet/corrections")) return jsonRes([]);
    return baseHandler()(req);
  });
  void Promise.resolve(win.document.getElementById("mgrCorrectionsBtn").onclick()).catch(() => {});
  await until(() => layerOpen(win), "corrections cp-layer");
  assert(win.__native.length === 0, "no native alert for corrections");
  const title = $(win, ".cp-title");
  assert(title && title.textContent.trim() === "اصلاح‌های شارژ (موقت)", "corrections alert title");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "layer closed");
}

/* ===================== M-8: multiline corrections body ===================== */
{
  const win = boot((req) => {
    if (req.url.includes("/wallet/corrections")) {
      return jsonRes([
        { atUtc: "2026-06-01T10:00:00Z", beforeAmountToman: 1000, afterAmountToman: 2000, beforeGiftToman: 0, afterGiftToman: 100 },
        { atUtc: "2026-06-02T11:00:00Z", beforeAmountToman: 2000, afterAmountToman: 2500, beforeGiftToman: 100, afterGiftToman: 150 },
      ]);
    }
    return baseHandler()(req);
  });
  void Promise.resolve(win.document.getElementById("mgrCorrectionsBtn").onclick()).catch(() => {});
  await until(() => layerOpen(win), "corrections multiline open");
  const body = $(win, ".cp-body");
  assert(body, "M-8 body node");
  const lines = (body.textContent || "").split("\n").map((l) => l.trim()).filter(Boolean);
  assert(lines.length >= 2, "M-8 at least two correction lines, got " + lines.length);
  assert((body.textContent || "").includes("\n"), "M-8 newline preserved in body");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "M-8 closed");
}

console.log("s51-05-wallet-flows-selftest: ok");
process.exit(0);
