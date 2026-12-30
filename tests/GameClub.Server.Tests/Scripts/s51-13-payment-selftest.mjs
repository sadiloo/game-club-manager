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
    console.error("s51-13-payment fail: " + msg);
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
function errRes(status, message, code, extras = {}) {
  return {
    ok: false,
    status,
    text: async () => JSON.stringify({ message, code, ...extras }),
  };
}

const LINKED = { id: "cust-1", name: "علی", mobile: "0912", membershipCode: "M1" };
const STALE_WARN = "تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.";
const F11_HELP = "خالی یا ۰ یعنی نسیه ممنوع. فقط برای کنسول و میز.";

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
  win.__set(`displayedLinkedCustomer = ${JSON.stringify(LINKED)};`);
  win.__set(`destinationCards = [];`);
  if (opts.sessionId) win.__set(`selectedSessionId = ${JSON.stringify(opts.sessionId)};`);
  if (opts.buffet) {
    win.__set(`buffetMode = "buffet-only"; buffetOpenSaleId = "sale-1"; billTarget = "buffet-only";`);
  }
  return win;
}

const $ = (win, sel) => win.document.querySelector(sel);
const $$ = (win, sel) => [...win.document.querySelectorAll(sel)];
const previewPosts = () => requests.filter((r) => r.method === "POST" && /\/bill\/preview$/.test(r.url));
const confirmPosts = () =>
  requests.filter(
    (r) =>
      r.method === "POST" &&
      (/\/bill\/confirm$/.test(r.url) || /\/buffet-only\/[^/]+\/confirm$/.test(r.url))
  );
const jsonBody = (r) => JSON.parse(r.body);

function billPayload(extra = {}) {
  return {
    collectibleToman: 50000,
    unroundedPayableToman: 49500,
    roundingToman: 500,
    timeGrossToman: 49500,
    buffetGrossToman: 0,
    servicesGrossToman: 0,
    saleLines: [],
    segments: [],
    linkedCustomer: LINKED,
    previewToken: "tok-1",
    shortRemainderToman: 300,
    allowWalletShortBalanceDebt: true,
    ...extra,
  };
}

function baseHandler(extra) {
  return (req) => {
    if (extra) {
      const r = extra(req);
      if (r) return r;
    }
    if (req.method === "GET" && /\/grid$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/catalog\/low-stock$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /pending-c2c|card-to-card/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/wallet$/.test(req.url)) {
      return jsonRes({ realToman: 49700, giftToman: 0, spendableToman: 49700 });
    }
    if (req.method === "POST" && /\/bill\/preview$/.test(req.url)) {
      return jsonRes(billPayload());
    }
    if (req.method === "GET" && /\/bill$/.test(req.url)) {
      // Keep short-remainder meta so confirm-path storeBillPreviewMeta does not wipe debt choice (N1).
      return jsonRes(billPayload());
    }
    if (req.method === "GET" && /buffet-only\//.test(req.url)) {
      return jsonRes({
        lines: [],
        linkedCustomer: LINKED,
        bill: billPayload({ shortRemainderToman: 0 }),
      });
    }
    if (req.method === "POST" && (/\/confirm$/.test(req.url) || /\/bill\/confirm$/.test(req.url))) {
      return jsonRes(null, 204);
    }
    return jsonRes({});
  };
}

async function renderWalletShort(win, opts = {}) {
  // Do not force settleShortRemainderAsDebt — product default must be cash/false (M-03).
  win.__set(`
    billTarget = ${opts.buffet ? '"buffet-only"' : '"session"'};
    selectedSessionId = ${opts.buffet ? "null" : '"sess-1"'};
    buffetOpenSaleId = ${opts.buffet ? '"sale-1"' : "null"};
    paymentDraft = [{ method: "Wallet", amountToman: 49700 }];
    lastPreviewToken = "tok-1";
    lastShortRemainderToman = ${opts.short ?? 300};
    lastAllowWalletShortBalanceDebt = ${opts.allowDebt === false ? "false" : "true"};
    lastBillCollectibleToman = 50000;
    billRenderFromPreview = true;
  `);
  win.__eval(`renderBill(${JSON.stringify(billPayload({
    shortRemainderToman: opts.short ?? 300,
    allowWalletShortBalanceDebt: opts.allowDebt !== false,
    previewToken: "tok-1",
  }))})`);
  win.__set(`billRenderFromPreview = false;`);
  await settle(20);
}

console.log("s51-13-payment selftest start");

/* T1.1 / M-03 cash default */
{
  const win = boot(baseHandler(), { sessionId: "sess-1" });
  await renderWalletShort(win);
  const group = $(win, "[data-short-remainder]");
  assert(!!group, "T1.1 remainder group visible");
  assert(group.textContent.includes("باقی‌مانده:"), "T1.1 remainder label");
  assert(group.textContent.includes("تومان"), "T1.1 toman suffix");
  const cash = $(win, "#shortRemCash");
  const debt = $(win, "#shortRemDebt");
  assert(!!cash && cash.checked, "T1.1 / M-03 پرداخت نقد checked");
  assert(!!debt && !debt.checked, "T1.1 نسیه unchecked");
  assert(win.__eval("settleShortRemainderAsDebt") === false, "T1.1 flag false");
  const labels = $$(win, ".short-remainder-radios label").map((l) => l.textContent.trim());
  assert(labels.some((t) => t.includes("پرداخت نقد")), "T1.1 cash label");
  assert(labels.some((t) => t.includes("نسیه")), "T1.1 debt label");
}

/* T1.2 / M-02 debt disabled + f11.help */
{
  const win = boot(baseHandler(), { sessionId: "sess-1" });
  await renderWalletShort(win, { allowDebt: false });
  const debt = $(win, "#shortRemDebt");
  assert(debt.disabled, "T1.2 debt disabled");
  assert(debt.getAttribute("aria-disabled") === "true", "T1.2 aria-disabled");
  assert($(win, "#shortRemCash").checked, "T1.2 cash selected");
  assert(win.__eval("settleShortRemainderAsDebt") === false, "T1.2 flag false");
  assert($$(win, ".short-remainder-help").some((p) => p.textContent === F11_HELP), "T1.2 f11.help");
}

/* T1.3 remainder hidden + flag reset */
{
  const win = boot(baseHandler(), { sessionId: "sess-1" });
  await renderWalletShort(win);
  win.__set(`settleShortRemainderAsDebt = true;`);
  $(win, "#shortRemDebt").checked = true;
  $(win, "#shortRemDebt").dispatchEvent(new win.Event("change", { bubbles: true }));
  assert(win.__eval("settleShortRemainderAsDebt") === true, "debt selected");
  win.__set(`
    paymentDraft = [{ method: "Cash", amountToman: 50000 }];
    lastShortRemainderToman = 0;
  `);
  win.__eval(`renderPaymentLines({ preview: false })`);
  assert(!$(win, "[data-short-remainder]"), "T1.3 group hidden");
  assert(win.__eval("settleShortRemainderAsDebt") === false, "T1.3 flag reset");
}

/* T1.4 session confirm body */
{
  const win = boot(baseHandler(), { sessionId: "sess-1" });
  await renderWalletShort(win);
  win.__set(`settleShortRemainderAsDebt = true; lastAllowWalletShortBalanceDebt = true;`);
  await win.document.getElementById("confirmBtn").onclick();
  await settle(40);
  const conf = confirmPosts().filter((r) => /\/sessions\//.test(r.url));
  assert(conf.length === 1, "T1.4 one session confirm");
  const body = jsonBody(conf[0]);
  assert(body.previewToken === "tok-1", "T1.4 / M-04 previewToken");
  assert(body.settleShortRemainderAsDebt === true, "T1.4 / M-05 settle flag");
  assert(Array.isArray(body.payments), "T1.4 payments array");
}

/* T1.5 buffet-only confirm body */
{
  const win = boot(baseHandler(), { buffet: true });
  await renderWalletShort(win, { buffet: true });
  win.__set(`settleShortRemainderAsDebt = false;`);
  await win.document.getElementById("confirmBtn").onclick();
  await settle(40);
  const conf = confirmPosts().filter((r) => /\/buffet-only\//.test(r.url));
  assert(conf.length === 1, "T1.5 one buffet confirm");
  const body = jsonBody(conf[0]);
  assert(body.previewToken === "tok-1", "T1.5 previewToken");
  assert(body.settleShortRemainderAsDebt === false, "T1.5 settle false");
}

/* T1.6 / M-06 / M-07 409 stale_preview */
{
  let confirmCount = 0;
  const win = boot(
    baseHandler((req) => {
      if (req.method === "POST" && /\/bill\/confirm$/.test(req.url)) {
        confirmCount += 1;
        if (confirmCount === 1) {
          return errRes(409, STALE_WARN, "stale_preview", {
            previewToken: "tok-2",
            collectibleToman: 55000,
            roundingToman: 500,
            unroundedPayableToman: 54500,
          });
        }
        return jsonRes(null, 204);
      }
      if (req.method === "POST" && /\/bill\/preview$/.test(req.url)) {
        return jsonRes(billPayload({ previewToken: "tok-2", collectibleToman: 55000 }));
      }
    }),
    { sessionId: "sess-1" }
  );
  await renderWalletShort(win);
  const beforePrev = previewPosts().length;
  await win.document.getElementById("confirmBtn").onclick();
  await settle(80);
  assert(confirmPosts().length === 1, "T1.6 / M-06 no auto-confirm");
  const warn = $(win, "#billStalePreviewWarn");
  assert(warn && !warn.classList.contains("hidden"), "T1.6 warn visible");
  assert(warn.textContent === STALE_WARN, "T1.6 exact PC-3 text");
  assert(previewPosts().length === beforePrev + 1, "T1.6 / M-07 exactly one preview");
  assert(win.__eval("lastPreviewToken") === "tok-2", "T1.6 token updated");
  assert(!$(win, "#bill").classList.contains("hidden"), "T1.6 bill stays open");
}

/* T1.7 / M-08 busy-lock */
{
  let resolveConfirm;
  const confirmPromise = new Promise((r) => {
    resolveConfirm = r;
  });
  const win = boot(
    baseHandler((req) => {
      if (req.method === "POST" && /\/bill\/confirm$/.test(req.url)) {
        return confirmPromise.then(() => jsonRes(null, 204));
      }
    }),
    { sessionId: "sess-1" }
  );
  await renderWalletShort(win);
  const p1 = win.document.getElementById("confirmBtn").onclick();
  await settle(20);
  assert($(win, "#confirmBtn").disabled, "T1.7 button disabled");
  const p2 = win.document.getElementById("confirmBtn").onclick();
  await settle(20);
  resolveConfirm();
  await Promise.all([p1, p2]);
  await settle(40);
  assert(confirmPosts().length === 1, "T1.7 / M-08 single confirm");
}

/* T1.8 / M-01 U9 anti-loop */
{
  const win = boot(baseHandler(), { sessionId: "sess-1" });
  win.__set(`
    selectedSessionId = "sess-1";
    billTarget = "session";
    paymentDraft = [];
    lastBillCollectibleToman = 50000;
    lastPreviewToken = null;
    lastShortRemainderToman = 0;
  `);
  win.__set(`paymentDraft.push({ method: "Cash", amountToman: 50000 });`);
  win.__eval(`renderPaymentLines({ preview: true })`);
  await settle(60);
  assert(previewPosts().length === 1, "T1.8 / M-01 one preview on add");
  const nAfter = previewPosts().length;
  win.__eval(`renderPaymentLines({ preview: false })`);
  await settle(40);
  assert(previewPosts().length === nAfter, "T1.8 render-from-preview = 0");
  await renderWalletShort(win);
  const beforeRadio = previewPosts().length;
  const debt = $(win, "#shortRemDebt");
  debt.checked = true;
  debt.dispatchEvent(new win.Event("change", { bubbles: true }));
  await settle(40);
  assert(previewPosts().length === beforeRadio, "T1.8 radio flip no preview");
}

/* T1.9 buffet pass-through */
{
  const win = boot(baseHandler(), { buffet: true });
  win.__set(`billTarget = "buffet-only"; buffetOpenSaleId = "sale-1"; paymentDraft = [];`);
  win.__eval(`
    billRenderFromPreview = true;
    renderBuffetOnlyCheckoutBill({
      previewToken: "tok-buffet",
      shortRemainderToman: 300,
      allowWalletShortBalanceDebt: true,
      collectibleToman: 50000,
      unroundedPayableToman: 49500,
      roundingToman: 500,
      lines: [],
      linkedCustomer: ${JSON.stringify(LINKED)},
    });
    billRenderFromPreview = false;
  `);
  await settle(20);
  assert(win.__eval("lastPreviewToken") === "tok-buffet", "T1.9 previewToken");
  assert(win.__eval("lastShortRemainderToman") === 300, "T1.9 shortRemainder");
  assert(win.__eval("lastAllowWalletShortBalanceDebt") === true, "T1.9 allowDebt");
}

/* T1.10 / M-15 XSS textContent only */
{
  const win = boot(baseHandler(), { sessionId: "sess-1" });
  win.__eval(`showBillStalePreviewWarn('<img src=x onerror=window.__xss=1>payload')`);
  assert($$(win, "#billStalePreviewWarn img").length === 0, "T1.10 no img via textContent");
  assert(
    $(win, "#billStalePreviewWarn").textContent.includes("<img"),
    "T1.10 literal angle brackets preserved"
  );
  assert(win.__xss !== 1, "T1.10 no onerror from warn helper");
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "POST" && /\/bill\/confirm$/.test(req.url)) {
        return errRes(409, '<img src=x onerror=window.__x=1>', "stale_preview", {
          previewToken: "tok-x",
          collectibleToman: 1,
          roundingToman: 0,
          unroundedPayableToman: 1,
        });
      }
    }),
    { sessionId: "sess-1" }
  );
  await renderWalletShort(win);
  await win.document.getElementById("confirmBtn").onclick();
  await settle(60);
  assert($$(win, "#billStalePreviewWarn img").length === 0, "T1.10 no img injected");
  assert($(win, "#billStalePreviewWarn").textContent === STALE_WARN, "T1.10 catalog warn not raw HTML");
  assert(win.__x !== 1, "T1.10 no onerror");
}

console.log("s51-13-payment-selftest: ok");
