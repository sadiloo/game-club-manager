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
    console.error("s51-06-bill-flows fail: " + msg);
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
function errRes(status, message) {
  return { ok: false, status, text: async () => JSON.stringify({ message }) };
}

const LINKED = { id: "cust-1", name: "علی", mobile: "0912", membershipCode: "M1" };
const CARDS = [{ id: "card-A", label: "Label A" }, { id: "card-B", label: "Label B" }];
const MONEY_ZERO = "مبلغ باید عدد صحیح مثبت باشد.";
const CUSTOM_SALE_ZERO = "مبلغ باید بیشتر از صفر باشد.";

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
  if (opts.linked !== null) {
    win.__set(`displayedLinkedCustomer = ${JSON.stringify(opts.linked === undefined ? LINKED : opts.linked)};`);
  } else {
    win.__set(`displayedLinkedCustomer = null;`);
  }
  win.__set(`destinationCards = ${JSON.stringify(opts.cards !== undefined ? opts.cards : CARDS)};`);
  if (opts.sessionId) win.__set(`selectedSessionId = ${JSON.stringify(opts.sessionId)};`);
  if (opts.buffet) {
    win.__set(`buffetMode = "buffet-only"; buffetOpenSaleId = "sale-1";`);
  }
  return win;
}

const $ = (win, sel) => win.document.querySelector(sel);
const $$ = (win, sel) => [...win.document.querySelectorAll(sel)];
function type(win, input, value) {
  input.value = value;
  input.dispatchEvent(new win.Event("input", { bubbles: true }));
}
const layerOpen = (win) => !!$(win, ".cp-panel:not(.hidden)");
const fieldInput = (win, label) => {
  const lab = $$(win, ".cp-field-label").find((l) => l.textContent === label);
  assert(!!lab, "field label: " + label);
  return lab.parentElement.querySelector("input, textarea, select");
};
const click = (win, sel) => $(win, sel).click();
const clickBtn = (win, id) =>
  Promise.resolve(win.document.getElementById(id).onclick()).catch(() => {});
const intNum = (v) => typeof v === "number" && Number.isInteger(v);
const jsonBody = (r) => JSON.parse(r.body);
const noNative = (win, ctx) =>
  assert(win.__native.length === 0, "native dialog in " + ctx + ": " + JSON.stringify(win.__native));
const previewPosts = () => requests.filter((r) => r.method === "POST" && /\/bill\/preview$/.test(r.url));
async function closeByCancel(win) {
  click(win, '[data-cp="cancel"]');
  await until(() => !layerOpen(win), "layer closed");
}

function billHandler(extra) {
  return (req) => {
    if (req.method === "GET" && req.url === "/api/operator/invoices/123") return jsonRes({ number: 123 });
    if (extra) {
      const r = extra(req);
      if (r) return r;
    }
    if (req.method === "GET" && /\/wallet$/.test(req.url)) {
      return jsonRes({ realToman: 10000, giftToman: 20000, spendableToman: 30000 });
    }
    if (req.method === "GET" && /\/prepaid$/.test(req.url)) {
      return jsonRes({ prepaidKind: "Duration", remainingActiveSeconds: 120 });
    }
    if (req.method === "POST" && /\/bill\/preview$/.test(req.url)) {
      return jsonRes({
        collectibleToman: 80000,
        unroundedPayableToman: 80000,
        roundingToman: 0,
        timeGrossToman: 80000,
        buffetGrossToman: 0,
        servicesGrossToman: 0,
        saleLines: [],
        segments: [],
      });
    }
    if (req.method === "POST" && /\/lines$/.test(req.url)) return jsonRes({});
    if (req.method === "GET" && /\/sale$/.test(req.url)) {
      return jsonRes({ lines: [], linkedCustomer: LINKED });
    }
    if (req.method === "GET" && /buffet-only\//.test(req.url)) {
      return jsonRes({ lines: [], linkedCustomer: LINKED, bill: { collectibleToman: 0 } });
    }
    if (req.method === "GET" && /\/bill$/.test(req.url)) {
      return jsonRes({
        collectibleToman: 80000,
        unroundedPayableToman: 80000,
        roundingToman: 0,
        timeGrossToman: 80000,
        buffetGrossToman: 0,
        servicesGrossToman: 0,
        saleLines: [],
        segments: [],
        linkedCustomer: LINKED,
      });
    }
    return jsonRes({});
  };
}

/* ===================== F1 ===================== */
{
  const win = boot(billHandler(), { buffet: true });
  const pOpen = win.__eval(`addCatalogLine({ id: "s1", kind: "ServiceCustom", name: "" })`);
  await until(() => layerOpen(win), "F1 open");
  assert($(win, ".cp-title").textContent === "خدمت دلخواه", "M-10 title fallback");
  assert(fieldInput(win, "مبلغ (تومان)").value === "", "M-09 empty default");
  noNative(win, "F1 open");
  type(win, fieldInput(win, "مبلغ (تومان)"), "0");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === CUSTOM_SALE_ZERO, "M-11 zero inline");
  assert(!requests.some((r) => r.method === "POST" && /\/lines$/.test(r.url)), "M-11 zero POST");
  await closeByCancel(win);
  await pOpen;
  await settle(30);
  assert(!requests.some((r) => r.method === "POST" && /\/lines$/.test(r.url)), "M-13 cancel 0 POST");
}
{
  const win = boot(billHandler(), { buffet: true });
  const p = win.__eval(`addCatalogLine({ id: "s1", kind: "ServiceCustom", name: "چای" })`);
  await until(() => layerOpen(win), "F1 named");
  assert($(win, ".cp-title").textContent === "چای", "F1 uses item.name");
  type(win, fieldInput(win, "مبلغ (تومان)"), "۲۵٬۰۰۰");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "F1 closed");
  await p;
  const post = requests.find((r) => r.method === "POST" && /\/buffet-only\/sale-1\/lines$/.test(r.url));
  assert(!!post, "F1 buffet POST");
  const b = jsonBody(post);
  assert(b.catalogItemId === "s1" && b.customAmountToman === 25000 && intNum(b.customAmountToman), "M-12 number body");
  assert(
    requests.some((r) => r.method === "GET" && /\/api\/operator\/buffet-only\/sale-1$/.test(r.url)),
    "M-14 buffet sale refresh after F1 success"
  );
  noNative(win, "F1 submit");
}
{
  const win = boot(billHandler(), { buffet: true });
  await Promise.resolve(win.__eval(`addCatalogLine({ id: "reg", kind: "Buffet", name: "آب" })`));
  await settle(40);
  assert(!layerOpen(win), "M-14 non-custom no layer");
  assert(requests.some((r) => r.method === "POST" && /\/lines$/.test(r.url)), "M-14 non-custom POST");
}
{
  // M-14 session mode: success refreshes visible #bill
  const win = boot(billHandler(), { sessionId: "sess-1" });
  win.__set(`billTarget = "session";`);
  win.document.getElementById("bill").classList.remove("hidden");
  const beforeBillGets = () => requests.filter((r) => r.method === "GET" && /\/sessions\/sess-1\/bill$/.test(r.url)).length;
  const n0 = beforeBillGets();
  const p = win.__eval(`addCatalogLine({ id: "s1", kind: "ServiceCustom", name: "چای" })`);
  await until(() => layerOpen(win), "F1 session open");
  type(win, fieldInput(win, "مبلغ (تومان)"), "10000");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "F1 session closed");
  await p;
  await settle(30);
  assert(beforeBillGets() > n0, "M-14 session bill refresh after F1 success");
  assert(requests.some((r) => r.method === "GET" && /\/sessions\/sess-1\/sale$/.test(r.url)), "M-14 session sale refresh");
}

/* ===================== F5 remaining / push / anti-U9 ===================== */
{
  const win = boot(billHandler());
  win.__set(`selectedSessionId = "sess-1"; billTarget = "session";`);
  win.__eval(`renderBill({
    collectibleToman: 80000,
    unroundedPayableToman: 80000,
    roundingToman: 0,
    timeGrossToman: 80000,
    buffetGrossToman: 0,
    servicesGrossToman: 0,
    saleLines: [],
    segments: [],
    linkedCustomer: null
  })`);
  assert(win.__eval(`lastBillCollectibleToman`) === 80000, "M-15 lastBillCollectibleToman");
  clickBtn(win, "addCashLineBtn");
  await until(() => layerOpen(win), "cash open");
  assert(fieldInput(win, "مبلغ نقد (تومان)").value === "80000", "M-15 prefill remaining");
  assert(
    fieldInput(win, "مبلغ نقد (تومان)").closest(".cp-field").querySelector(".cp-field-helper")?.textContent ===
      "باقی‌مانده: ۸۰٬۰۰۰ تومان",
    "M-16 helper persian"
  );
  type(win, fieldInput(win, "مبلغ نقد (تومان)"), "0");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === MONEY_ZERO, "M-17 cash zero");
  assert(win.__eval(`paymentDraft.length`) === 0, "M-17 no push");
  type(win, fieldInput(win, "مبلغ نقد (تومان)"), "۴۰٬۰۰۰");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win) && win.__eval(`paymentDraft.length`) === 1, "cash closed + push");
  assert(win.__eval(`paymentDraft[0].amountToman === 40000 && typeof paymentDraft[0].amountToman === "number"`), "M-18 int");
  await until(() => previewPosts().length >= 1, "preview after add");
  await settle(250);
  const afterAdd = previewPosts().length;
  assert(afterAdd === 1, "M-26 add ≤1 preview: " + afterAdd);

  // M-19: cancel Cash sheet — must not push / must not preview
  const beforeCancelLen = win.__eval(`paymentDraft.length`);
  const cashCancelP = clickBtn(win, "addCashLineBtn");
  await until(() => layerOpen(win), "cash cancel open");
  await closeByCancel(win);
  await cashCancelP;
  await settle(30);
  assert(win.__eval(`paymentDraft.length`) === beforeCancelLen, "M-19 cancel no push");
  assert(previewPosts().length === afterAdd, "M-19 cancel no extra preview");

  // remaining after draft
  const cardP = clickBtn(win, "addCardLineBtn");
  await until(() => layerOpen(win), "card open");
  assert(fieldInput(win, "مبلغ کارتخوان (تومان)").value === "40000", "M-16 subtract draft");
  assert(
    fieldInput(win, "مبلغ کارتخوان (تومان)").closest(".cp-field").querySelector(".cp-field-helper")?.textContent ===
      "باقی‌مانده: ۴۰٬۰۰۰ تومان",
    "helper 40k"
  );
  await closeByCancel(win);
  await cardP;

  // fill to remaining 0 → hide helper
  win.__set(`paymentDraft = [{ method: "Cash", amountToman: 80000 }];`);
  const rem0P = clickBtn(win, "addCashLineBtn");
  await until(() => layerOpen(win), "cash rem0");
  assert(fieldInput(win, "مبلغ نقد (تومان)").value === "", "M-16 empty when rem 0");
  assert(!fieldInput(win, "مبلغ نقد (تومان)").closest(".cp-field").querySelector(".cp-field-helper"), "M-16 hide helper");
  await closeByCancel(win);
  await rem0P;
}

/* Wallet */
{
  const win = boot(
    billHandler((req) => {
      if (req.method === "GET" && /\/sale$/.test(req.url)) {
        return jsonRes({ lines: [], linkedCustomer: null });
      }
    }),
    { linked: null }
  );
  win.__set(`selectedSessionId = "sess-1"; billTarget = "session"; lastBillCollectibleToman = 80000;`);
  clickBtn(win, "addWalletLineBtn");
  await settle(60);
  assert(!layerOpen(win), "M-20 no layer without link");
  assert($(win, "#error").textContent === "برای پرداخت کیف پول، عضو را پیوند دهید.", "M-20 error");
}
{
  const win = boot(billHandler((req) => {
    if (req.method === "GET" && /\/wallet$/.test(req.url)) return errRes(500, "خطای کیف");
  }));
  win.__set(`selectedSessionId = "sess-1"; lastBillCollectibleToman = 80000;`);
  clickBtn(win, "addWalletLineBtn");
  await settle(60);
  assert(!layerOpen(win), "M-21 GET fail no sheet");
  assert(win.__eval(`paymentDraft.length`) === 0, "M-21 no push");
}
{
  const win = boot(billHandler());
  win.__set(`selectedSessionId = "sess-1"; billTarget = "session"; lastBillCollectibleToman = 80000; paymentDraft = [];`);
  clickBtn(win, "addWalletLineBtn");
  await until(() => layerOpen(win), "wallet open");
  assert(requests.some((r) => r.method === "GET" && /\/wallet$/.test(r.url)), "M-21 GET on open");
  assert($(win, ".cp-body")?.textContent === "موجودی کیف پول: ۳۰٬۰۰۰ تومان", "M-22 body Q3 B");
  assert(fieldInput(win, "مبلغ کیف پول (تومان)").value === "80000", "M-22 uncapped prefill");
  type(win, fieldInput(win, "مبلغ کیف پول (تومان)"), "50000");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win) && win.__eval(`paymentDraft.length`) === 1, "wallet closed + push");
  assert(win.__eval(`paymentDraft[0].amountToman === 50000`), "M-22 allow > spendable");
}

/* C2C */
{
  const win = boot(billHandler(), { cards: [] });
  win.__set(`selectedSessionId = "sess-1"; lastBillCollectibleToman = 80000; paymentDraft = [];`);
  clickBtn(win, "addC2cLineBtn");
  await until(() => layerOpen(win), "c2c empty cards");
  assert($(win, '[data-cp="primary"]').disabled === false, "M-23 primary enabled empty cards");
  assert(!$(win, ".cp-empty"), "Q13 no empty chrome");
  type(win, fieldInput(win, "مبلغ کارت‌به‌کارت (تومان)"), "80000");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win) && win.__eval(`paymentDraft.length`) === 1, "c2c closed + push");
  const line = win.__eval(`paymentDraft[0]`);
  assert(line.method === "CardToCard" && line.amountToman === 80000, "c2c push");
  assert(line.destinationCardId === undefined && line.reference === undefined, "M-24 omit blanks");
}
{
  const win = boot(billHandler(), { cards: CARDS });
  win.__set(`selectedSessionId = "sess-1"; lastBillCollectibleToman = 80000; paymentDraft = [];`);
  clickBtn(win, "addC2cLineBtn");
  await until(() => layerOpen(win), "c2c cards");
  const sel = fieldInput(win, "کارت مقصد");
  assert(sel.options[0].textContent === "بدون انتخاب" && sel.value === "", "M-23 blank default");
  type(win, fieldInput(win, "مبلغ کارت‌به‌کارت (تومان)"), "80000");
  sel.value = "card-A";
  sel.dispatchEvent(new win.Event("change", { bubbles: true }));
  type(win, fieldInput(win, "ارجاع"), "ref-9");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win) && win.__eval(`paymentDraft.length`) === 1, "closed + push");
  const line = win.__eval(`paymentDraft[0]`);
  assert(line.destinationCardId === "card-A" && line.reference === "ref-9", "M-24 filled kept");
}

/* anti-U9 delete */
{
  const win = boot(billHandler());
  win.__set(`selectedSessionId = "sess-1"; billTarget = "session"; lastBillCollectibleToman = 80000;`);
  win.__set(`paymentDraft = [{ method: "Cash", amountToman: 30000 }, { method: "Cash", amountToman: 20000 }];`);
  win.__eval(`renderPaymentLines()`);
  await until(() => previewPosts().length >= 1, "initial preview");
  const before = previewPosts().length;
  click(win, ".pay-line button");
  await settle(80);
  assert(previewPosts().length === before + 1, "M-25 delete ≤1 preview: before=" + before + " after=" + previewPosts().length);
  // delete last
  const mid = previewPosts().length;
  click(win, ".pay-line button");
  await settle(80);
  assert(previewPosts().length === mid, "M-25 delete last → 0 new preview");
  assert(win.__eval(`paymentDraft.length`) === 0, "draft empty");
}

/* ===================== F6 ===================== */
{
  const win = boot(billHandler());
  win.document.getElementById("invoiceNumber").value = "  ";
  assert(win.document.getElementById("voidInvoiceBtn").disabled, "void disabled before load");
  clickBtn(win, "loadInvoiceBtn");
  await settle(30);
  assert(!layerOpen(win), "M-27 no sheet empty invoice");
  assert($(win, "#error").textContent === "شمارهٔ فاکتور را وارد کنید.", "M-27 error");
}
{
  const win = boot(billHandler());
  win.__eval('currentRole = "Manager"');
  win.document.getElementById("invoiceNumber").value = "123";
  await win.document.getElementById("loadInvoiceBtn").onclick();
  // AC-5 / FU-1 (ADJ-4): seed sentinel AND snapshot textContent + innerHTML before open.
  const invoiceDetail = win.document.getElementById("invoiceDetail");
  invoiceDetail.textContent = "قبلی";
  const invoiceDetailSnap = { textContent: invoiceDetail.textContent, innerHTML: invoiceDetail.innerHTML };
  const voidP = clickBtn(win, "voidInvoiceBtn");
  await until(() => layerOpen(win), "F6 open");
  assert($(win, ".cp-panel").getAttribute("role") === "alertdialog", "M-28 alertdialog");
  assert(win.document.activeElement === $(win, '[data-cp="cancel"]'), "M-28 focus cancel");
  assert($(win, ".cp-title").textContent === "باطل کردن فاکتور ۱۲۳؟", "M-28 title digits");
  type(win, fieldInput(win, "دلیل باطل"), "   ");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === "دلیل باطل را وارد کنید.", "M-29 empty reason");
  assert(!requests.some((r) => /\/void$/.test(r.url)), "M-29 no POST");
  await closeByCancel(win);
  await voidP;
  await settle(30);
  assert(!requests.some((r) => /\/void$/.test(r.url)), "M-30 cancel 0 POST");
  assert(
    invoiceDetail.textContent === invoiceDetailSnap.textContent &&
      invoiceDetail.innerHTML === invoiceDetailSnap.innerHTML,
    "FU-1 cancel preserves invoiceDetail"
  );
  assert(invoiceDetail.textContent !== "باطل شد.", "FU-1 cancel preserves invoiceDetail");
}
{
  const win = boot(billHandler());
  win.__eval('currentRole = "Manager"');
  win.document.getElementById("invoiceNumber").value = "123";
  await win.document.getElementById("loadInvoiceBtn").onclick();
  const submitVoid = clickBtn(win, "voidInvoiceBtn");
  await until(() => layerOpen(win), "F6 open2");
  type(win, fieldInput(win, "دلیل باطل"), "  اشتباه  ");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "F6 closed");
  await submitVoid;
  const post = requests.find((r) => r.method === "POST" && /\/invoices\/123\/void$/.test(r.url));
  assert(!!post && jsonBody(post).reason === "اشتباه", "M-31 trimmed reason");
  assert($(win, "#invoiceDetail").textContent === "باطل شد.", "M-31 success text");
  assert(!$(win, ".cp-toast"), "M-31 no toast");
}

/* ===================== F7 / F8 ===================== */
{
  const win = boot(billHandler());
  win.__set(`selectedSessionId = null;`);
  clickBtn(win, "prepaidDurationBtn");
  await settle(20);
  assert(!layerOpen(win), "M-32 no session no sheet");
}
{
  const win = boot(billHandler(), { sessionId: "sess-1" });
  clickBtn(win, "prepaidDurationBtn");
  await until(() => layerOpen(win), "F7 open");
  assert($(win, ".cp-title").textContent === "رزرو زمان", "F7 title");
  assert(fieldInput(win, "دقیقه").value === "", "M-32 empty default");
  assert($$(win, ".cp-suffix").some((s) => s.textContent === "دقیقه"), "F7 suffix");
  noNative(win, "F7");
  type(win, fieldInput(win, "دقیقه"), "0");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === "دقیقه باید بیشتر از صفر باشد.", "M-33 zero");
  type(win, fieldInput(win, "دقیقه"), "");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === "دقیقه را وارد کنید.", "M-33 empty");
  type(win, fieldInput(win, "دقیقه"), "1,000");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === "عدد درست نیست؛ فقط رقم بنویسید.", "M-34 commas rejected");
  assert(!requests.some((r) => /\/prepaid\/duration$/.test(r.url)), "M-34 no POST");
  await closeByCancel(win);
  assert(!requests.some((r) => /\/prepaid\/duration$/.test(r.url)), "M-35 cancel 0 POST");
}
{
  const win = boot(billHandler(), { sessionId: "sess-1" });
  clickBtn(win, "prepaidDurationBtn");
  await until(() => layerOpen(win), "F7 open2");
  type(win, fieldInput(win, "دقیقه"), "۴۵");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "F7 closed");
  const post = requests.find((r) => r.method === "POST" && /\/prepaid\/duration$/.test(r.url));
  assert(!!post && jsonBody(post).minutes === 45 && intNum(jsonBody(post).minutes), "M-35 minutes number");
  const postIdx = requests.indexOf(post);
  await until(
    () => requests.some((r, i) => i > postIdx && r.method === "GET" && /\/prepaid$/.test(r.url)),
    "F7 refreshPrepaidStatus"
  );
  assert(
    requests.some((r, i) => i > postIdx && r.method === "GET" && /\/prepaid$/.test(r.url)),
    "M-35 refreshPrepaidStatus"
  );
}
{
  const win = boot(billHandler());
  win.__set(`selectedSessionId = null;`);
  clickBtn(win, "prepaidAmountBtn");
  await settle(20);
  assert(!layerOpen(win), "M-36 no session");
}
{
  const win = boot(billHandler(), { sessionId: "sess-1" });
  clickBtn(win, "prepaidAmountBtn");
  await until(() => layerOpen(win), "F8 open");
  assert(fieldInput(win, "مبلغ (تومان)").value === "", "M-36 empty");
  noNative(win, "F8");
  type(win, fieldInput(win, "مبلغ (تومان)"), "0");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === MONEY_ZERO, "M-37 zero");
  await closeByCancel(win);
  assert(!requests.some((r) => /\/prepaid\/amount$/.test(r.url)), "M-38 cancel");
}
{
  const win = boot(billHandler(), { sessionId: "sess-1" });
  clickBtn(win, "prepaidAmountBtn");
  await until(() => layerOpen(win), "F8 open2");
  type(win, fieldInput(win, "مبلغ (تومان)"), "۵۵٬۰۰۰");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "F8 closed");
  const post = requests.find((r) => r.method === "POST" && /\/prepaid\/amount$/.test(r.url));
  assert(!!post && jsonBody(post).amountToman === 55000 && intNum(jsonBody(post).amountToman), "M-38 amount number");
  const postIdx = requests.indexOf(post);
  await until(
    () => requests.some((r, i) => i > postIdx && r.method === "GET" && /\/prepaid$/.test(r.url)),
    "F8 refreshPrepaidStatus"
  );
  assert(
    requests.some((r, i) => i > postIdx && r.method === "GET" && /\/prepaid$/.test(r.url)),
    "M-38 refresh"
  );
}

/* Card/Wallet/C2C zero also */
for (const [id, label] of [
  ["addCardLineBtn", "مبلغ کارتخوان (تومان)"],
  ["addC2cLineBtn", "مبلغ کارت‌به‌کارت (تومان)"],
]) {
  const win = boot(billHandler());
  win.__set(`selectedSessionId = "sess-1"; lastBillCollectibleToman = 80000; paymentDraft = [];`);
  clickBtn(win, id);
  await until(() => layerOpen(win), id + " open");
  type(win, fieldInput(win, label), "0");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === MONEY_ZERO, "M-17 zero on " + id);
  assert(win.__eval(`paymentDraft.length`) === 0, "M-17 no push " + id);
  await closeByCancel(win);
}

console.log("s51-06-bill-flows-selftest: ok");
process.exit(0);
