/**
 * FULL-gate jsdom selftest for Issue #24 / 052-station-tile-awaiting-bill.
 * Loads real index.html + app.js + cp-layer.js. Behavioural DOM asserts only.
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

const FSI = "\u2068";
const PDI = "\u2069";
const STATION = "PC-AB";
const WAIT_A = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
const WAIT_B = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const LIVE = "cccccccc-cccc-cccc-cccc-cccccccccccc";
const BILL_FAIL_MSG = "صورتحساب این جلسه در دسترس نیست.";

function assert(cond, msg) {
  if (!cond) {
    console.error("station-tile-awaiting-bill fail: " + msg);
    process.exit(1);
  }
}
const settle = (ms = 0) => new Promise((r) => setTimeout(r, ms));
async function until(fn, msg, ms = 4000) {
  const t0 = Date.now();
  while (Date.now() - t0 < ms) {
    if (fn()) return;
    await settle(10);
  }
  assert(false, "timeout: " + msg);
}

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

function tehranHm(iso) {
  return new Date(iso).toLocaleTimeString("fa-IR", {
    timeZone: "Asia/Tehran",
    hour: "2-digit",
    minute: "2-digit",
  });
}
function faDigits(n) {
  return String(n).replace(/[0-9]/g, (d) => "۰۱۲۳۴۵۶۷۸۹"[d]);
}
function faToman(n) {
  const digits = "۰۱۲۳۴۵۶۷۸۹";
  return String(n)
    .replace(/\B(?=(\d{3})+(?!\d))/g, "٬")
    .replace(/[0-9]/g, (d) => digits[d]);
}

function playingTile(awaitingBills) {
  return {
    id: STATION,
    name: STATION,
    status: "Playing",
    sessionId: LIVE,
    amountToman: 12000,
    groupKind: "Pc",
    groupId: "pc-normal",
    openSaleId: "dddddddd-dddd-dddd-dddd-dddddddddddd",
    awaitingBills,
  };
}
function pausedTile(awaitingBills) {
  return { ...playingTile(awaitingBills), status: "Paused" };
}
function billRow(sessionId, startedAtUtc, frozenAtUtc, collectibleToman) {
  return { sessionId, startedAtUtc, frozenAtUtc, collectibleToman };
}

let requests = [];
let gridTiles = [];
let billMode = "ok";

function defaultHandler(req) {
  if (req.method === "POST" && /\/api\/operator\/auth\/login$/.test(req.url)) {
    return jsonRes({ id: "u-1", username: "operator", role: "Operator" });
  }
  if (req.method === "GET" && /\/api\/operator\/grid$/.test(req.url)) return jsonRes(gridTiles);
  if (req.method === "GET" && /\/api\/operator\/sessions\/[^/]+\/bill$/.test(req.url)) {
    if (billMode === "fail") return errRes(409, BILL_FAIL_MSG, "no_bill");
    const id = req.url.split("/sessions/")[1].split("/")[0];
    return jsonRes({
      sessionId: id,
      collectibleToman: 80000,
      unroundedPayableToman: 80000,
      roundingToman: 0,
      timeGrossToman: 80000,
      buffetGrossToman: 0,
      servicesGrossToman: 0,
      segments: [],
      saleLines: [],
    });
  }
  if (req.method === "GET" && /\/destination-cards$/.test(req.url)) return jsonRes([]);
  if (req.method === "GET" && /\/prepaid/.test(req.url)) return jsonRes({});
  if (req.method === "GET" && /\/catalog/.test(req.url)) return jsonRes([]);
  if (req.method === "GET" && /\/manual-settle/.test(req.url)) return jsonRes([]);
  if (req.method === "GET" && /\/pending-card-to-card$/.test(req.url)) return jsonRes([]);
  if (req.method === "GET" && /\/wallet\/pending$/.test(req.url)) return jsonRes([]);
  if (req.method === "GET" && /\/shift\/state$/.test(req.url)) {
    return jsonRes({
      shiftsEnabled: false,
      multiOperatorEnabled: false,
      showErrorCode: false,
      kioskFreeUseIdleMinutes: 5,
      openShift: null,
    });
  }
  if (req.method === "GET" && /\/server-status$/.test(req.url)) {
    return jsonRes({ dbOk: true, startedAtUtc: "2026-01-01T00:00:00Z", lastBackupUtc: null });
  }
  if (req.method === "GET" && /\/api\/operator\/users$/.test(req.url)) return jsonRes([]);
  return jsonRes({});
}

function boot() {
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
  win.fetch = async (url, o = {}) => {
    const entry = { url: String(url), method: (o.method || "GET").toUpperCase(), body: o.body || null };
    requests.push(entry);
    return defaultHandler(entry);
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
  win.__eval = (code) => vm.runInContext(code, ctx);
  return win;
}

async function loginAs(win) {
  win.document.getElementById("username").value = "operator";
  win.document.getElementById("pin").value = "1111";
  const p = Promise.resolve(win.document.getElementById("loginBtn").onclick()).catch(() => {});
  await until(() => !win.document.getElementById("app").classList.contains("hidden"), "app shown");
  await p;
  await until(() => win.document.querySelector("#grid .tile"), "grid rendered");
  await settle(20);
}

function chip(win) {
  return win.document.querySelector(".tile-awaiting-bill-chip");
}
function billGets() {
  return requests.filter((r) => r.method === "GET" && /\/api\/operator\/sessions\/[^/]+\/bill$/.test(r.url));
}
function gridGets() {
  return requests.filter((r) => r.method === "GET" && /\/api\/operator\/grid$/.test(r.url));
}
function click(win, el) {
  el.dispatchEvent(new win.MouseEvent("click", { bubbles: true, cancelable: true }));
}
function key(win, el, k) {
  el.dispatchEvent(new win.KeyboardEvent("keydown", { key: k, bubbles: true, cancelable: true }));
}

function mediaChipMinHeight(win) {
  const sheets = [...win.document.styleSheets];
  for (const sheet of sheets) {
    let rules;
    try {
      rules = [...sheet.cssRules];
    } catch {
      continue;
    }
    for (const rule of rules) {
      if (rule.type === win.CSSRule.MEDIA_RULE || rule.constructor?.name === "CSSMediaRule") {
        const cond = String(rule.conditionText || rule.media?.mediaText || "");
        if (!cond.includes("max-width") || !cond.includes("767px")) continue;
        for (const inner of [...rule.cssRules]) {
          if (inner.selectorText === ".tile-awaiting-bill-chip") {
            return inner.style.minHeight || inner.style.getPropertyValue("min-height");
          }
        }
      }
    }
  }
  return "";
}

const START_OLD = "2026-06-03T10:30:00Z";
const FREEZE_OLD = "2026-06-03T11:30:00Z";
const START_NEW = "2026-06-03T12:00:00Z";
const FREEZE_NEW = "2026-06-03T12:30:00Z";

/* count 0: no chip */
{
  billMode = "ok";
  gridTiles = [playingTile([])];
  const win = boot();
  await loginAs(win);
  assert(!chip(win), "count 0 must not render .tile-awaiting-bill-chip");
}

/* count 1: copy, click, stopPropagation, ADJ-3, exact 1 bill GET */
{
  billMode = "ok";
  gridTiles = [playingTile([billRow(WAIT_A, START_OLD, FREEZE_OLD, 80000)])];
  const win = boot();
  await loginAs(win);
  const c = chip(win);
  assert(!!c, "count 1 must render .tile-awaiting-bill-chip");
  assert(c.tagName === "BUTTON", "chip must be a button");
  assert(c.getAttribute("type") === "button", "chip type=button");
  assert(c.textContent === "صورتحساب در انتظار پرداخت", "singular strip label");
  const aria = "باز کردن صورتحساب در انتظار پرداخت ایستگاه " + FSI + STATION + PDI;
  assert(c.getAttribute("aria-label") === aria, "singular aria-label");
  assert(c.getAttribute("title") === aria, "singular title");
  const style = win.getComputedStyle(c);
  assert(style.display === "block", "chip display block, got " + style.display);
  assert(style.width === "100%", "chip width 100%, got " + style.width);
  assert(parseFloat(style.minHeight) >= 40, "chip minHeight >= 40, got " + style.minHeight);
  const mediaH = mediaChipMinHeight(win);
  assert(parseFloat(mediaH) >= 44, "media max-width 767 chip min-height >= 44, got " + mediaH);

  const billsBefore = billGets().length;
  click(win, c);
  await until(() => billGets().length === billsBefore + 1, "count 1 click bill GET");
  assert(billGets().length === billsBefore + 1, "exactly 1 bill GET on open");
  assert(billGets().at(-1).url.includes(WAIT_A), "bill GET uses waiting session id");
  assert(
    win.document.getElementById("sessionActions").classList.contains("hidden"),
    "chip click must not open session actions",
  );
  const selected = win.__eval("selectedTile");
  assert(selected && selected.sessionId === WAIT_A, "ADJ-3 selectedTile.sessionId is waiting bill");
  assert(selected.openSaleId == null, "ADJ-3 selectedTile.openSaleId is null");
  assert(selected.id === STATION, "ADJ-3 selectedTile.id is station");
}

/* count 1 Enter / Space: one action, no tile body */
{
  billMode = "ok";
  gridTiles = [playingTile([billRow(WAIT_A, START_OLD, FREEZE_OLD, 80000)])];
  const win = boot();
  await loginAs(win);
  const c = chip(win);
  let before = billGets().length;
  key(win, c, "Enter");
  await until(() => billGets().length === before + 1, "Enter bill GET");
  assert(billGets().length === before + 1, "Enter must open bill exactly once");
  assert(
    win.document.getElementById("sessionActions").classList.contains("hidden"),
    "Enter must not trigger tile body",
  );
}

{
  billMode = "ok";
  gridTiles = [playingTile([billRow(WAIT_A, START_OLD, FREEZE_OLD, 80000)])];
  const win = boot();
  await loginAs(win);
  const c = chip(win);
  const before = billGets().length;
  key(win, c, " ");
  await until(() => billGets().length === before + 1, "Space bill GET");
  assert(billGets().length === before + 1, "Space must open bill exactly once");
}

/* tile body click still opens session actions */
{
  billMode = "ok";
  gridTiles = [playingTile([billRow(WAIT_A, START_OLD, FREEZE_OLD, 80000)])];
  const win = boot();
  await loginAs(win);
  const tile = win.document.querySelector("#grid .tile");
  click(win, tile);
  await until(
    () => !win.document.getElementById("sessionActions").classList.contains("hidden"),
    "tile body opens session actions",
  );
  assert(billGets().length === 0, "tile body click must not open waiting bill");
}

/* Paused primary still shows chip (M28 / Q3=C) */
{
  billMode = "ok";
  gridTiles = [pausedTile([billRow(WAIT_A, START_OLD, FREEZE_OLD, 80000)])];
  const win = boot();
  await loginAs(win);
  assert(!!chip(win), "Paused primary with 1 waiting bill must render chip");
}

/* count 2: cpPick copy, order, select, cancel */
{
  billMode = "ok";
  gridTiles = [
    playingTile([
      billRow(WAIT_A, START_OLD, FREEZE_OLD, 80000),
      billRow(WAIT_B, START_NEW, FREEZE_NEW, 95000),
    ]),
  ];
  const win = boot();
  await loginAs(win);
  const c = chip(win);
  assert(!!c, "count 2 chip");
  assert(
    c.textContent === FSI + "۲" + PDI + " صورتحساب در انتظار پرداخت",
    "plural strip label, got " + c.textContent,
  );
  const aria = "نمایش " + FSI + "۲" + PDI + " صورتحساب در انتظار پرداخت ایستگاه " + FSI + STATION + PDI;
  assert(c.getAttribute("aria-label") === aria, "plural aria-label, got " + c.getAttribute("aria-label"));
  click(win, c);
  await until(() => win.document.querySelector(".cp-pick-row"), "cpPick rows");
  assert(billGets().length === 0, "count 2 click must not GET bill before row select");
  assert(
    win.document.querySelector(".cp-title").textContent ===
      "صورتحساب‌های در انتظار پرداخت — " + FSI + STATION + PDI,
    "cpPick title",
  );
  assert(
    win.document.querySelector(".cp-body").textContent ===
      "صورتحسابی را که می‌خواهید تسویه کنید انتخاب کنید.",
    "cpPick body",
  );
  const cancel = [...win.document.querySelectorAll("button")].find((b) => b.textContent === "انصراف");
  assert(!!cancel, "cancel انصراف");
  const titles = [...win.document.querySelectorAll(".cp-pick-title")].map((n) => n.textContent);
  const trails = [...win.document.querySelectorAll(".cp-pick-trail")].map((n) => n.textContent);
  assert(
    titles[0] === "جلسهٔ " + FSI + tehranHm(START_OLD) + PDI,
    "oldest row title, got " + titles[0],
  );
  assert(
    titles[1] === "جلسهٔ " + FSI + tehranHm(START_NEW) + PDI,
    "newer row title, got " + titles[1],
  );
  assert(trails[0] === faToman(80000) + " تومان", "oldest trailing, got " + trails[0]);
  assert(trails[1] === faToman(95000) + " تومان", "newer trailing, got " + trails[1]);
  click(win, win.document.querySelectorAll(".cp-pick-row")[0]);
  await until(() => billGets().length === 1, "select oldest bill");
  assert(billGets()[0].url.includes(WAIT_A), "select oldest opens WAIT_A");
}

{
  billMode = "ok";
  gridTiles = [
    playingTile([
      billRow(WAIT_A, START_OLD, FREEZE_OLD, 80000),
      billRow(WAIT_B, START_NEW, FREEZE_NEW, 95000),
    ]),
  ];
  const win = boot();
  await loginAs(win);
  click(win, chip(win));
  await until(() => win.document.querySelector(".cp-pick-row"), "cpPick for cancel");
  const cancel = [...win.document.querySelectorAll("button")].find((b) => b.textContent === "انصراف");
  click(win, cancel);
  await settle(30);
  assert(billGets().length === 0, "cancel must not open a bill");
}

/* M19: usable startedAt wins over frozenAt */
{
  billMode = "ok";
  gridTiles = [
    playingTile([
      billRow(WAIT_A, START_OLD, FREEZE_NEW, 80000),
      billRow(WAIT_B, START_NEW, FREEZE_OLD, 90000),
    ]),
  ];
  const win = boot();
  await loginAs(win);
  click(win, chip(win));
  await until(() => win.document.querySelector(".cp-pick-title"), "rows for M19");
  const title = win.document.querySelector(".cp-pick-title").textContent;
  assert(title.includes(tehranHm(START_OLD)), "M19 title uses startedAtUtc");
  assert(!title.includes(tehranHm(FREEZE_NEW)), "M19 title must not use frozenAtUtc when start usable");
}

/* ADJ-2 / M26: unusable start + usable freeze */
{
  billMode = "ok";
  gridTiles = [
    playingTile([
      billRow(WAIT_A, "0001-01-01T00:00:00Z", FREEZE_OLD, 80000),
      billRow(WAIT_B, START_NEW, FREEZE_NEW, 90000),
    ]),
  ];
  const win = boot();
  await loginAs(win);
  click(win, chip(win));
  await until(() => win.document.querySelector(".cp-pick-title"), "rows for M26");
  const title = win.document.querySelector(".cp-pick-title").textContent;
  assert(
    title === "جلسهٔ " + FSI + tehranHm(FREEZE_OLD) + PDI,
    "M26 frozenAt fallback, got " + title,
  );
}

/* M20: both clocks unusable → 1-based fallback */
{
  billMode = "ok";
  gridTiles = [
    playingTile([
      billRow(WAIT_A, "0001-01-01T00:00:00Z", "invalid", 80000),
      billRow(WAIT_B, "", "0001-01-01T00:00:00Z", 90000),
    ]),
  ];
  const win = boot();
  await loginAs(win);
  click(win, chip(win));
  await until(() => win.document.querySelectorAll(".cp-pick-title").length === 2, "fallback rows");
  const titles = [...win.document.querySelectorAll(".cp-pick-title")].map((n) => n.textContent);
  assert(titles[0] === "صورتحساب " + FSI + "۱" + PDI, "1-based oldest fallback, got " + titles[0]);
  assert(titles[1] === "صورتحساب " + FSI + "۲" + PDI, "1-based second fallback, got " + titles[1]);
}

/* Q8=A: failed bill GET keeps API message and refreshes grid exactly once */
{
  billMode = "fail";
  gridTiles = [playingTile([billRow(WAIT_A, START_OLD, FREEZE_OLD, 80000)])];
  const win = boot();
  await loginAs(win);
  const gridBefore = gridGets().length;
  const billBefore = billGets().length;
  click(win, chip(win));
  await until(() => billGets().length === billBefore + 1, "failed bill GET");
  await until(() => gridGets().length === gridBefore + 1, "Q8 refreshGrid once");
  await settle(40);
  assert(billGets().length === billBefore + 1, "Q8 exactly 1 bill GET");
  assert(gridGets().length === gridBefore + 1, "Q8 exactly 1 extra grid GET, no loop");
  assert(
    win.document.getElementById("error").textContent === BILL_FAIL_MSG,
    "Q8 #error keeps API message, got " + win.document.getElementById("error").textContent,
  );
}

console.log("station-tile-awaiting-bill-selftest: ok");
