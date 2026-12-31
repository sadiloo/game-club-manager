/**
 * FULL-gate selftest for Issue #27 / 046-operator-hide-void-button.
 * Loads real index.html + app.js + cp-layer.js. Behavioural DOM asserts only
 * (ADJ-1..ADJ-5). Zero source-regex proofs. Zero invented Persian.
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

function assert(cond, msg) {
  if (!cond) {
    console.error("void-role-visibility fail: " + msg);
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

let requests = [];
let consoleErrors = [];
let jsdomErrors = [];
let intervalCallbacks = [];

function jsonRes(obj, status = 200) {
  return {
    ok: status >= 200 && status < 300,
    status,
    text: async () => (status === 204 ? "" : JSON.stringify(obj)),
  };
}

function shiftState() {
  return {
    shiftsEnabled: false,
    multiOperatorEnabled: false,
    showErrorCode: false,
    kioskFreeUseIdleMinutes: 5,
    openShift: null,
  };
}

function defaultHandler(loginUser) {
  return (req) => {
    if (req.method === "POST" && /\/api\/operator\/auth\/login$/.test(req.url)) {
      return jsonRes({
        id: loginUser.id || "u-1",
        username: loginUser.username || "tester",
        role: loginUser.role,
      });
    }
    if (req.method === "GET" && /\/destination-cards$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/api\/operator\/grid$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/prepaid\/global-alerts/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/catalog\/low-stock$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/manual-settle/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/pending-card-to-card$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/wallet\/pending$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/shift\/state$/.test(req.url)) return jsonRes(shiftState());
    if (req.method === "GET" && /\/server-status$/.test(req.url)) {
      return jsonRes({ dbOk: true, startedAtUtc: "2026-01-01T00:00:00Z", lastBackupUtc: null });
    }
    if (req.method === "GET" && /\/api\/operator\/users$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /panel-login-lock/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /kiosk-credentials/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/api\/operator\/catalog$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/invoices\/\d+$/.test(req.url)) {
      return jsonRes({
        number: Number(req.url.split("/").pop()),
        timeGrossToman: 1000,
        buffetGrossToman: 0,
        servicesGrossToman: 0,
        unroundedPayableToman: 1000,
        roundingToman: 0,
        collectibleToman: 1000,
        writeOffToman: 0,
        readOnly: loginUser.role === "Operator",
      });
    }
    if (req.method === "POST" && /\/invoices\/\d+\/void$/.test(req.url)) return jsonRes({}, 204);
    return jsonRes({});
  };
}

function boot(loginUser, opts = {}) {
  requests = [];
  consoleErrors = [];
  jsdomErrors = [];
  intervalCallbacks = [];
  const dom = new JSDOM(bareHtml, {
    url: "http://panel.test/operator/",
    pretendToBeVisual: true,
    runScripts: "outside-only",
  });
  const win = dom.window;
  win.addEventListener("error", (e) => {
    jsdomErrors.push(String(e.message || e.error || e));
  });
  const realConsoleError = console.error.bind(console);
  win.console = {
    log: (...a) => console.log(...a),
    warn: (...a) => console.warn(...a),
    info: (...a) => console.info(...a),
    error: (...a) => {
      consoleErrors.push(a.map(String).join(" "));
      realConsoleError(...a);
    },
  };
  // Capture intervals; do not auto-fire (ADJ-5: invoke poll callback explicitly).
  win.setInterval = (fn, ms) => {
    intervalCallbacks.push({ fn, ms });
    return intervalCallbacks.length;
  };
  win.clearInterval = () => {};
  win.scrollTo = () => {};
  win.atob = (s) => Buffer.from(s, "base64").toString("binary");
  win.Buffer = Buffer;
  if (opts.pollMs != null) {
    win.__operatorPollIntervalMs = opts.pollMs;
  }
  const handler = opts.handler || defaultHandler(loginUser || { role: "Operator" });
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
  return win;
}

const $ = (win, sel) => win.document.querySelector(sel);
const voidBtn = (win) => win.document.getElementById("voidInvoiceBtn");
function voidDisplay(win) {
  return win.getComputedStyle(voidBtn(win)).display;
}
function assertHidden(win, label) {
  const btn = voidBtn(win);
  assert(!!btn, label + ": missing #voidInvoiceBtn");
  assert(
    btn.classList.contains("hidden"),
    label + ": expected class hidden (got classList=" + btn.className + ")",
  );
  assert(
    voidDisplay(win) === "none",
    label + ": expected getComputedStyle(btn).display===none (got " + voidDisplay(win) + ")",
  );
}
function assertVisible(win, label) {
  const btn = voidBtn(win);
  assert(!!btn, label + ": missing #voidInvoiceBtn");
  assert(
    !btn.classList.contains("hidden"),
    label + ": expected no hidden class (got classList=" + btn.className + ")",
  );
  assert(
    voidDisplay(win) !== "none",
    label + ": expected getComputedStyle(btn).display!==none (got " + voidDisplay(win) + ")",
  );
}
function assertNoConsoleNoise(label) {
  assert(
    consoleErrors.length === 0,
    label + ": unexpected console.error: " + JSON.stringify(consoleErrors),
  );
  assert(
    jsdomErrors.length === 0,
    label + ": unexpected jsdomError: " + JSON.stringify(jsdomErrors),
  );
}
function voidPosts() {
  return requests.filter((r) => r.method === "POST" && /\/void$/.test(r.url));
}
const layerOpen = (win) => !!$(win, ".cp-panel:not(.hidden)");
const fieldInput = (win, label) => {
  const lab = [...win.document.querySelectorAll(".cp-field-label")].find((l) => l.textContent === label);
  assert(!!lab, "field label: " + label);
  return lab.parentElement.querySelector("input, textarea, select");
};
function type(win, input, value) {
  input.value = value;
  input.dispatchEvent(new win.Event("input", { bubbles: true }));
}

async function loginAs(win, role, username = "u") {
  win.document.getElementById("username").value = username;
  win.document.getElementById("pin").value = "1111";
  const p = Promise.resolve(win.document.getElementById("loginBtn").onclick()).catch((e) => {
    consoleErrors.push("login threw: " + e);
  });
  await until(() => !win.document.getElementById("app").classList.contains("hidden"), "app shown after login as " + role);
  await p;
  await settle(20);
}

function findPollCallback() {
  // Login registers (among others): prepaid @5000, refreshServerStatusChip @60000,
  // then grid poll @pollMs (default 10000). ADJ-5 / M7b must hit the grid poll specifically.
  const byMs = intervalCallbacks.find((c) => c.ms === 10000 && typeof c.fn === "function");
  if (byMs) return byMs;
  const bySrc = intervalCallbacks.find(
    (c) => typeof c.fn === "function" && /refreshGrid/.test(String(c.fn)),
  );
  return bySrc || null;
}

/* ===================== AC-1: default hidden before auth (ADJ-1) ===================== */
{
  const win = boot({ role: "Operator" });
  // Uniquely identifiable for RED-on-base capture:
  assertHidden(win, "AC-1 pre-auth void must be default-hidden via own computed style");
  assert(
    voidBtn(win).textContent === "باطل (مدیر)",
    "AC-9 pre-auth label must be exactly باطل (مدیر)",
  );
  assertNoConsoleNoise("AC-1");
}

/* ===================== AC-2 / AC-3 / AC-9 / AC-14: Operator ===================== */
{
  const win = boot({ role: "Operator", username: "operator" });
  await loginAs(win, "Operator", "operator");
  assertHidden(win, "AC-2 Operator after login void must stay hidden");
  // ADJ-2: do NOT click in jsdom (handler fires even when display:none).
  assert(voidPosts().length === 0, "AC-3 Operator: 0 POST …/void after login");
  assert(
    voidBtn(win).textContent === "باطل (مدیر)",
    "AC-9 Operator label must be exactly باطل (مدیر)",
  );

  const reqAfterLogin = requests.length;
  const urlsAfterLogin = requests.map((r) => r.method + " " + r.url);

  // AC-2 after load invoice (M7a killer)
  win.document.getElementById("invoiceNumber").value = "42";
  await Promise.resolve(win.document.getElementById("loadInvoiceBtn").onclick());
  await settle(30);
  assertHidden(win, "AC-2 Operator after loadInvoice void must stay hidden");
  assert(voidPosts().length === 0, "AC-3 Operator after load: 0 POST …/void");
  const added = requests.slice(reqAfterLogin);
  assert(
    added.every((r) => !/\/void$/.test(r.url)),
    "AC-14 after load: no void requests; added=" + JSON.stringify(added),
  );
  assert(
    added.some((r) => r.method === "GET" && /\/invoices\/42$/.test(r.url)),
    "AC-14 after load: expected invoice GET",
  );

  // AC-2 after poll callback (M7b / ADJ-5)
  const poll = findPollCallback();
  assert(!!poll && typeof poll.fn === "function", "AC-2/M7b: poll setInterval callback must be captured");
  const reqBeforePoll = requests.length;
  await Promise.resolve(poll.fn());
  await settle(30);
  assertHidden(win, "AC-2 Operator after poll callback void must stay hidden");
  assert(voidPosts().length === 0, "AC-3 Operator after poll: 0 POST …/void");
  const pollAdded = requests.slice(reqBeforePoll);
  assert(
    pollAdded.every((r) => !/\/void$/.test(r.url)),
    "AC-14 poll: no void requests; added=" + JSON.stringify(pollAdded),
  );
  // Parity: visibility update itself adds 0 requests — poll only hits existing refresh endpoints.
  assert(
    !urlsAfterLogin.some((u) => /\/void$/.test(u)),
    "AC-14 login requests must not include void",
  );
  assertNoConsoleNoise("AC-2 Operator");
}

/* ===================== AC-4: Manager visible + working ===================== */
{
  const win = boot({ role: "Manager", username: "manager" });
  await loginAs(win, "Manager", "manager");
  assertVisible(win, "AC-4 Manager void must be visible");
  assert(
    voidBtn(win).textContent === "باطل (مدیر)",
    "AC-9 Manager label must be exactly باطل (مدیر)",
  );
  win.document.getElementById("invoiceNumber").value = "123";
  await win.document.getElementById("loadInvoiceBtn").onclick();
  const clickP = Promise.resolve(voidBtn(win).onclick()).catch(() => {});
  await until(() => layerOpen(win), "AC-4 Manager void sheet open");
  type(win, fieldInput(win, "دلیل باطل"), "  اشتباه  ");
  $(win, '[data-cp="primary"]').click();
  await until(() => !layerOpen(win), "AC-4 Manager void sheet closed");
  await clickP;
  await settle(30);
  const post = voidPosts().find((r) => /\/invoices\/123\/void$/.test(r.url));
  assert(!!post, "AC-4 Manager: one POST …/void");
  assert(JSON.parse(post.body).reason === "اشتباه", "AC-4 Manager: trimmed reason");
  assert($(win, "#invoiceDetail").textContent === "باطل شد.", "AC-4 Manager: باطل شد.");
  assert(voidPosts().length === 1, "AC-4 Manager: exactly one void POST");
  assertNoConsoleNoise("AC-4 Manager");
}

/* ===================== AC-5: Owner visible + working ===================== */
{
  const win = boot({ role: "Owner", username: "owner" });
  await loginAs(win, "Owner", "owner");
  assertVisible(win, "AC-5 Owner void must be visible");
  assert(
    voidBtn(win).textContent === "باطل (مدیر)",
    "AC-9 Owner label must be exactly باطل (مدیر)",
  );
  win.document.getElementById("invoiceNumber").value = "99";
  await win.document.getElementById("loadInvoiceBtn").onclick();
  const clickP = Promise.resolve(voidBtn(win).onclick()).catch(() => {});
  await until(() => layerOpen(win), "AC-5 Owner void sheet open");
  type(win, fieldInput(win, "دلیل باطل"), "دلیل");
  $(win, '[data-cp="primary"]').click();
  await until(() => !layerOpen(win), "AC-5 Owner void sheet closed");
  await clickP;
  await settle(30);
  assert(voidPosts().some((r) => /\/invoices\/99\/void$/.test(r.url)), "AC-5 Owner: POST …/void");
  assert($(win, "#invoiceDetail").textContent === "باطل شد.", "AC-5 Owner: باطل شد.");
  assertNoConsoleNoise("AC-5 Owner");
}

/* ===================== AC-6 / AC-7 / AC-8: separate boots (OC-1 = A) ===================== */
{
  const winMgr = boot({ role: "Manager" });
  await loginAs(winMgr, "Manager");
  assertVisible(winMgr, "AC-6 Manager boot visible");

  const winOp = boot({ role: "Operator" });
  // Fresh boot = unauthenticated (AC-7 / AC-8)
  assertHidden(winOp, "AC-7/AC-8 fresh boot unauthenticated void hidden");
  await loginAs(winOp, "Operator");
  assertHidden(winOp, "AC-6 Operator after Manager session (separate boot) hidden");

  const winOwn = boot({ role: "Owner" });
  await loginAs(winOwn, "Owner");
  assertVisible(winOwn, "AC-6 Owner after Operator (separate boot) visible");
  assertNoConsoleNoise("AC-6/7/8");
}

/* ===================== AC-10: unknown roles via real #loginBtn (ADJ-3) ===================== */
{
  const win = boot({ role: "Admin", username: "admin" });
  await loginAs(win, "Admin", "admin");
  assertHidden(win, "AC-10 role Admin via #loginBtn must hide void");
  assertNoConsoleNoise("AC-10 Admin");
}
{
  const win = boot({ role: "", username: "empty" });
  await loginAs(win, "", "empty");
  assertHidden(win, "AC-10 role empty-string via #loginBtn must hide void");
  assertNoConsoleNoise("AC-10 empty");
}

/* ===================== AC-15 spot: managerPanel gating still works ===================== */
{
  const winOp = boot({ role: "Operator" });
  await loginAs(winOp, "Operator");
  assert(
    winOp.document.getElementById("managerPanel").classList.contains("hidden"),
    "AC-15 Operator: managerPanel stays hidden",
  );
  const winMgr = boot({ role: "Manager" });
  await loginAs(winMgr, "Manager");
  assert(
    !winMgr.document.getElementById("managerPanel").classList.contains("hidden"),
    "AC-15 Manager: managerPanel shown",
  );
}

console.log("void-role-visibility-selftest: ok");
