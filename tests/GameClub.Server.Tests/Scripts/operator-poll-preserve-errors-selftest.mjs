/**
 * FULL-gate selftest for Issue #25 / 048-operator-poll-preserve-errors.
 * Loads real index.html + app.js + cp-layer.js. Behavioural asserts only
 * (ADJ-1..ADJ-3). Zero source-regex proofs. Zero invented Persian / UI copy.
 * Drives real recorded setInterval / setTimeout / SignalR callbacks.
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

const SENTINEL = "OPPE-SENTINEL-ACTIVE-ERROR";
const CHIP_FAIL_MSG = "chip-status-http-500";
const GRID_FAULT = "grid-background-http-500";
const FG_FAIL_MSG = "foreground-invoice-http-500";
const PLL_FAIL_MSG = "pll-list-http-500";
const SESSION_ID = "sess-oppe-1";
const STATION_ID = "PC-OPPE-1";

function assert(cond, msg) {
  if (!cond) {
    console.error("operator-poll-preserve-errors fail: " + msg);
    process.exit(1);
  }
}
const settle = (ms = 0) => new Promise((r) => setTimeout(r, ms));
async function until(fn, msg, ms = 5000) {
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
let timeoutCallbacks = [];
let signalRHandlers = {};

function jsonRes(obj, status = 200) {
  return {
    ok: status >= 200 && status < 300,
    status,
    text: async () => (status === 204 ? "" : JSON.stringify(obj)),
  };
}
function errRes(message, status = 500, code = "server_error") {
  return jsonRes({ message, code }, status);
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

function playingTile() {
  return {
    id: STATION_ID,
    status: "Playing",
    sessionId: SESSION_ID,
    groupKind: "Pc",
    groupId: "pc-oppe",
    name: STATION_ID,
  };
}

function prepaidStatus() {
  return {
    prepaidKind: "duration",
    remainingActiveSeconds: 120,
    prepaidEndAlert: false,
  };
}

function defaultHandler(loginUser, opts = {}) {
  let chipN = 0;
  const chipPayloads = opts.chipPayloads || [
    { dbOk: true, startedAtUtc: "2026-01-01T08:00:00Z", lastBackupUtc: null },
    { dbOk: true, startedAtUtc: "2026-01-01T09:30:00Z", lastBackupUtc: null },
  ];
  return (req) => {
    if (opts.failUrls) {
      for (const [re, message] of opts.failUrls) {
        if (re.test(req.url) && (!req.method || req.method === "GET" || req.method === "POST")) {
          return errRes(message);
        }
      }
    }
    if (req.method === "POST" && /\/api\/operator\/auth\/login$/.test(req.url)) {
      return jsonRes({
        id: loginUser.id || "u-1",
        username: loginUser.username || "tester",
        role: loginUser.role,
      });
    }
    if (req.method === "GET" && /\/destination-cards$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/api\/operator\/grid$/.test(req.url)) {
      return jsonRes(opts.gridTiles != null ? opts.gridTiles : [playingTile()]);
    }
    if (req.method === "GET" && /\/sessions\/[^/]+\/prepaid$/.test(req.url)) {
      return jsonRes(prepaidStatus());
    }
    if (req.method === "GET" && /\/catalog\/low-stock$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/manual-settle/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/pending-card-to-card$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/wallet\/pending$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/shift\/state$/.test(req.url)) return jsonRes(shiftState());
    if (req.method === "GET" && /\/server-status$/.test(req.url)) {
      const payload = chipPayloads[Math.min(chipN, chipPayloads.length - 1)];
      chipN += 1;
      return jsonRes(payload);
    }
    if (req.method === "GET" && /\/api\/operator\/users$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/panel-login-lock\/client-ips$/.test(req.url)) {
      return jsonRes(
        opts.pllRows != null
          ? opts.pllRows
          : [
              {
                clientIp: "203.0.113.50",
                failureCount: 5,
                lockedUntilUtc: new Date(Date.now() + 60_000).toISOString(),
                retryAfterSeconds: opts.pllRetryAfterSeconds != null ? opts.pllRetryAfterSeconds : 120,
                isCurrentClient: false,
              },
            ],
      );
    }
    if (req.method === "GET" && /\/panel-login-lock\/ip-settings$/.test(req.url)) {
      return jsonRes({ wrongLimit: 5, failureWindowMinutes: 15, lockMinutes: 30 });
    }
    if (req.method === "GET" && /kiosk-credentials/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/api\/operator\/catalog$/.test(req.url)) return jsonRes([]);
    if (req.method === "GET" && /\/invoices\/\d+$/.test(req.url)) {
      if (opts.failInvoice) return errRes(FG_FAIL_MSG);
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
    if (req.method === "GET" && /\/game-rates|\/pc-rates|\/cafe-settings|\/members\/settings/.test(req.url)) {
      return jsonRes({});
    }
    return jsonRes({});
  };
}

function boot(loginUser, opts = {}) {
  requests = [];
  consoleErrors = [];
  jsdomErrors = [];
  intervalCallbacks = [];
  timeoutCallbacks = [];
  signalRHandlers = {};
  const dom = new JSDOM(bareHtml, {
    url: "http://panel.test/operator/",
    pretendToBeVisual: true,
    runScripts: "outside-only",
  });
  const win = dom.window;
  Object.defineProperty(win.document, "hidden", {
    configurable: true,
    get: () => false,
  });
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
  win.setInterval = (fn, ms) => {
    intervalCallbacks.push({ fn, ms: Number(ms) });
    return intervalCallbacks.length;
  };
  win.clearInterval = () => {};
  const origSetTimeout = win.setTimeout.bind(win);
  const origClearTimeout = win.clearTimeout.bind(win);
  win.setTimeout = (fn, ms, ...args) => {
    const n = Number(ms);
    const entry = { fn, ms: n, args };
    timeoutCallbacks.push(entry);
    // Defer only the pll expiry refresh (2000 ms) for explicit invoke (ADJ-2).
    if (n === 2000) {
      return timeoutCallbacks.length + 9000;
    }
    return origSetTimeout(fn, ms, ...args);
  };
  win.clearTimeout = (id) => origClearTimeout(id);
  win.scrollTo = () => {};
  win.atob = (s) => Buffer.from(s, "base64").toString("binary");
  win.Buffer = Buffer;
  if (opts.pollMs != null) win.__operatorPollIntervalMs = opts.pollMs;
  if (opts.prepaidMs != null) win.__prepaidRefreshIntervalMs = opts.prepaidMs;
  const handler = opts.handler || defaultHandler(loginUser || { role: "Operator" }, opts);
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
        return {
          start: async () => {},
          on: (name, cb) => {
            signalRHandlers[name] = cb;
          },
          stop: async () => {},
        };
      }
    },
  };
  const ctx = dom.getInternalVMContext();
  vm.runInContext(cpCode, ctx);
  vm.runInContext(appCode, ctx);
  win.__set = (code) => vm.runInContext(code, ctx);
  win.__eval = (code) => vm.runInContext(code, ctx);
  return win;
}

function errorEl(win) {
  return win.document.getElementById("error");
}
function errorText(win) {
  return String(errorEl(win)?.textContent || "");
}
function setError(win, msg) {
  errorEl(win).textContent = msg;
}
function chipEl(win) {
  return win.document.getElementById("serverStatusChip");
}
function chipText(win) {
  return String(chipEl(win)?.textContent || "");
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

async function loginAs(win, role, username = "u") {
  win.document.getElementById("username").value = username;
  win.document.getElementById("pin").value = "1111";
  const p = Promise.resolve(win.document.getElementById("loginBtn").onclick()).catch((e) => {
    consoleErrors.push("login threw: " + e);
  });
  await until(
    () => !win.document.getElementById("app").classList.contains("hidden"),
    "app shown after login as " + role,
  );
  await p;
  await settle(30);
}

function findIntervals(ms) {
  return intervalCallbacks.filter((c) => c.ms === ms && typeof c.fn === "function");
}
function findTimeouts(ms) {
  return timeoutCallbacks.filter((c) => c.ms === ms && typeof c.fn === "function");
}
async function invokeAll(list) {
  for (const c of list) {
    await Promise.resolve(c.fn(...(c.args || []))).catch(() => {});
  }
  await settle(40);
}
function urlsSince(n) {
  return requests.slice(n).map((r) => r.method + " " + r.url);
}
function hasUrl(since, re) {
  return requests.slice(since).some((r) => re.test(r.url));
}

/* ===================== AC-1 / AC-2: chip 60s success ===================== */
{
  const win = boot(
    { role: "Operator", username: "op" },
    {
      chipPayloads: [
        { dbOk: true, startedAtUtc: "2026-06-01T10:00:00Z", lastBackupUtc: null },
        { dbOk: true, startedAtUtc: "2026-06-01T11:45:00Z", lastBackupUtc: null },
      ],
    },
  );
  await loginAs(win, "Operator", "op");
  setError(win, SENTINEL);
  const beforeChip = chipText(win);
  const chips = findIntervals(60000);
  assert(chips.length >= 1, "AC-1/AC-2: 60000 ms chip setInterval must be captured");
  await invokeAll(chips);
  // Uniquely identifiable RED-on-base: chip is foreground today and clears #error.
  assert(
    errorText(win) === SENTINEL,
    "AC-2 chip success must leave #error exactly unchanged (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );
  assert(
    chipText(win) !== beforeChip && chipText(win).length > 0,
    "AC-2 chip success must update #serverStatusChip content (before=" +
      JSON.stringify(beforeChip) +
      " after=" +
      JSON.stringify(chipText(win)) +
      ")",
  );
  assertNoConsoleNoise("AC-2 chip success");
}

/* ===================== AC-3: chip failure with sentinel ===================== */
{
  const win = boot(
    { role: "Operator", username: "op" },
    {
      failUrls: [[/\/server-status$/, CHIP_FAIL_MSG]],
    },
  );
  await loginAs(win, "Operator", "op");
  // Reboot handler after login so next chip tick fails (login already called chip once).
  // Replace fetch for subsequent calls:
  const failHandler = defaultHandler(
    { role: "Operator" },
    { failUrls: [[/\/server-status$/, CHIP_FAIL_MSG]] },
  );
  win.fetch = async (url, o = {}) => {
    const entry = {
      url: String(url),
      method: (o.method || "GET").toUpperCase(),
      body: o.body || null,
    };
    requests.push(entry);
    return failHandler(entry);
  };
  setError(win, SENTINEL);
  const chips = findIntervals(60000);
  assert(chips.length >= 1, "AC-3: chip interval captured");
  await invokeAll(chips);
  assert(
    errorText(win) === SENTINEL,
    "AC-3 chip HTTP 500 with sentinel must leave #error unchanged (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );
  assert(
    chipText(win) === "",
    "AC-3 chip HTTP 500 must leave chip empty (got " + JSON.stringify(chipText(win)) + ")",
  );
  assertNoConsoleNoise("AC-3 chip failure sentinel");
}

/* ===================== AC-3 / ADJ-1: chip failure with empty #error ===================== */
{
  const win = boot(
    { role: "Operator", username: "op" },
    {},
  );
  await loginAs(win, "Operator", "op");
  const failHandler = defaultHandler(
    { role: "Operator" },
    { failUrls: [[/\/server-status$/, CHIP_FAIL_MSG]] },
  );
  win.fetch = async (url, o = {}) => {
    const entry = {
      url: String(url),
      method: (o.method || "GET").toUpperCase(),
      body: o.body || null,
    };
    requests.push(entry);
    return failHandler(entry);
  };
  setError(win, "");
  const chips = findIntervals(60000);
  assert(chips.length >= 1, "AC-3/ADJ-1: chip interval captured");
  await invokeAll(chips);
  assert(
    errorText(win) === "",
    "AC-3/ADJ-1 chip HTTP 500 with empty #error must stay empty (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );
  assert(chipText(win) === "", "AC-3/ADJ-1 chip must be empty after failure");
  assertNoConsoleNoise("AC-3/ADJ-1 empty chip failure");
}

/* ===================== AC-4 / ADJ-3: 10 s poll success ===================== */
{
  const win = boot(
    { role: "Operator", username: "op" },
    { gridTiles: [playingTile()] },
  );
  await loginAs(win, "Operator", "op");
  setError(win, SENTINEL);
  const polls = findIntervals(10000);
  assert(polls.length >= 1, "AC-4: 10000 ms poll setInterval must be captured");
  const before = requests.length;
  await invokeAll(polls);
  assert(
    errorText(win) === SENTINEL,
    "AC-4 10s poll success must leave #error unchanged (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );
  assert(hasUrl(before, /\/api\/operator\/grid$/), "AC-4: poll must GET /grid");
  assert(
    hasUrl(before, new RegExp("/api/operator/sessions/" + SESSION_ID + "/prepaid$")),
    "AC-4/ADJ-3: poll must GET /sessions/" + SESSION_ID + "/prepaid",
  );
  assert(hasUrl(before, /\/catalog\/low-stock$/), "AC-4: poll must GET low-stock");
  assert(hasUrl(before, /\/pending-card-to-card$/), "AC-4: poll must GET pending-card-to-card");
  assert(hasUrl(before, /\/wallet\/pending$/), "AC-4: poll must GET wallet/pending");
  assertNoConsoleNoise("AC-4 poll success");
}

/* ===================== AC-5: 5 s prepaid poll success ===================== */
{
  const win = boot(
    { role: "Operator", username: "op" },
    { gridTiles: [playingTile()] },
  );
  await loginAs(win, "Operator", "op");
  // Select the Playing tile so selectedSessionId is set (real onTileClick path).
  const tile = win.document.querySelector(".tile");
  assert(!!tile, "AC-5: grid tile must render");
  assert(typeof tile.onclick === "function", "AC-5: tile.onclick must be bound by refreshGrid");
  await Promise.resolve(tile.onclick()).catch(() => {});
  await settle(30);
  const sid = win.__eval("typeof selectedSessionId !== 'undefined' ? selectedSessionId : null");
  assert(
    sid === SESSION_ID,
    "AC-5: selectedSessionId must be " + SESSION_ID + " after tile click (got " + JSON.stringify(sid) + ")",
  );
  setError(win, SENTINEL);
  const prepaid = findIntervals(5000);
  assert(prepaid.length >= 1, "AC-5: 5000 ms prepaid setInterval must be captured");
  const before = requests.length;
  await invokeAll(prepaid);
  assert(
    errorText(win) === SENTINEL,
    "AC-5 5s prepaid poll success must leave #error unchanged (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );
  assert(
    hasUrl(before, /\/sessions\/[^/]+\/prepaid$/),
    "AC-5: prepaid poll must request /sessions/{id}/prepaid; urls=" +
      JSON.stringify(urlsSince(before)),
  );
  assertNoConsoleNoise("AC-5 prepaid success");
}

/* ===================== AC-6: SignalR gridRefresh success ===================== */
{
  const win = boot(
    { role: "Operator", username: "op" },
    { gridTiles: [playingTile()] },
  );
  await loginAs(win, "Operator", "op");
  assert(typeof signalRHandlers.gridRefresh === "function", "AC-6: gridRefresh handler must be captured");
  setError(win, SENTINEL);
  await Promise.resolve(signalRHandlers.gridRefresh()).catch(() => {});
  await settle(40);
  assert(
    errorText(win) === SENTINEL,
    "AC-6 SignalR gridRefresh success must leave #error unchanged (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );
  assertNoConsoleNoise("AC-6 signalr success");
}

/* ===================== AC-8 non-empty: P1/P3/P4 background HTTP 500 ===================== */
{
  const win = boot(
    { role: "Operator", username: "op" },
    { gridTiles: [playingTile()] },
  );
  await loginAs(win, "Operator", "op");
  const failHandler = defaultHandler(
    { role: "Operator" },
    {
      gridTiles: [playingTile()],
      failUrls: [
        [/\/api\/operator\/grid$/, GRID_FAULT],
        [/\/sessions\/[^/]+\/prepaid$/, GRID_FAULT],
      ],
    },
  );
  win.fetch = async (url, o = {}) => {
    const entry = {
      url: String(url),
      method: (o.method || "GET").toUpperCase(),
      body: o.body || null,
    };
    requests.push(entry);
    return failHandler(entry);
  };
  setError(win, SENTINEL);
  const polls = findIntervals(10000);
  await invokeAll(polls);
  assert(
    errorText(win) === SENTINEL,
    "AC-8 non-empty: 10s poll background HTTP 500 must not overwrite #error (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );

  setError(win, SENTINEL);
  win.__set("selectedSessionId = " + JSON.stringify(SESSION_ID));
  const prepaid = findIntervals(5000);
  await invokeAll(prepaid);
  assert(
    errorText(win) === SENTINEL,
    "AC-8 non-empty: 5s prepaid poll background HTTP 500 must not overwrite #error (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );

  setError(win, SENTINEL);
  await Promise.resolve(signalRHandlers.gridRefresh()).catch(() => {});
  await settle(40);
  assert(
    errorText(win) === SENTINEL,
    "AC-8 non-empty: SignalR gridRefresh background HTTP 500 must not overwrite #error (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );
  assertNoConsoleNoise("AC-8 non-empty");
}

/* ===================== AC-8 empty / IM11A: grid background 500 paints ===================== */
{
  const win = boot(
    { role: "Operator", username: "op" },
    { gridTiles: [] },
  );
  await loginAs(win, "Operator", "op");
  const failHandler = defaultHandler(
    { role: "Operator" },
    { failUrls: [[/\/api\/operator\/grid$/, GRID_FAULT]] },
  );
  win.fetch = async (url, o = {}) => {
    const entry = {
      url: String(url),
      method: (o.method || "GET").toUpperCase(),
      body: o.body || null,
    };
    requests.push(entry);
    return failHandler(entry);
  };
  setError(win, "");
  await Promise.resolve(win.__eval('api("/api/operator/grid", { background: true })')).catch(() => {});
  await settle(20);
  assert(
    errorText(win) === GRID_FAULT,
    "AC-8 empty: grid background HTTP 500 must paint #error (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );
  assertNoConsoleNoise("AC-8 empty");
}

/* ===================== AC-7: pll with sentinel + ADJ-2 empty ===================== */
{
  const win = boot(
    { role: "Manager", username: "mgr" },
    {
      pllRetryAfterSeconds: 0,
      gridTiles: [],
    },
  );
  await loginAs(win, "Manager", "mgr");
  assert(
    !!win.document.getElementById("pllIpLocksSection"),
    "AC-7: Manager must have pll IP locks section",
  );

  // Success with sentinel
  setError(win, SENTINEL);
  const pllPolls = findIntervals(30000);
  assert(pllPolls.length >= 1, "AC-7: 30000 ms pll poll must be captured");
  await invokeAll(pllPolls);
  assert(
    errorText(win) === SENTINEL,
    "AC-7 pll 30s success must leave #error unchanged (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );

  // Failure with sentinel
  const failHandler = defaultHandler(
    { role: "Manager" },
    {
      pllRetryAfterSeconds: 0,
      failUrls: [[/\/panel-login-lock\/client-ips$/, PLL_FAIL_MSG]],
    },
  );
  win.fetch = async (url, o = {}) => {
    const entry = {
      url: String(url),
      method: (o.method || "GET").toUpperCase(),
      body: o.body || null,
    };
    requests.push(entry);
    return failHandler(entry);
  };
  setError(win, SENTINEL);
  await invokeAll(findIntervals(30000));
  assert(
    errorText(win) === SENTINEL,
    "AC-7 pll 30s HTTP 500 with sentinel must leave #error unchanged (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );

  // ADJ-2: empty #error + 30s poll HTTP 500
  setError(win, "");
  await invokeAll(findIntervals(30000));
  assert(
    errorText(win) === "",
    "AC-7/ADJ-2 pll 30s HTTP 500 with empty #error must stay empty (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );

  // ADJ-2 expiry refresh: seed a successful list with retryAfterSeconds=0, then fail next load.
  // First restore a successful list so rows exist with rem<=0.
  const okThenFail = (() => {
    let n = 0;
    const base = defaultHandler(
      { role: "Manager" },
      { pllRetryAfterSeconds: 0, gridTiles: [] },
    );
    return (req) => {
      if (/\/panel-login-lock\/client-ips$/.test(req.url)) {
        n += 1;
        if (n === 1) {
          return jsonRes([
            {
              clientIp: "203.0.113.77",
              failureCount: 3,
              lockedUntilUtc: new Date(Date.now() - 1000).toISOString(),
              retryAfterSeconds: 0,
              isCurrentClient: false,
            },
          ]);
        }
        return errRes(PLL_FAIL_MSG);
      }
      return base(req);
    };
  })();
  win.fetch = async (url, o = {}) => {
    const entry = {
      url: String(url),
      method: (o.method || "GET").toUpperCase(),
      body: o.body || null,
    };
    requests.push(entry);
    return okThenFail(entry);
  };
  // Load list successfully so pllListRows has an expired row.
  await Promise.resolve(win.__eval("pllLoadList({ background: true })")).catch(() => {});
  await settle(30);
  setError(win, "");
  const beforeExp = requests.length;
  timeoutCallbacks.length = 0;
  // Invoke all 1000 ms ticks (may include users tick); pll tick schedules 2000 ms timeout.
  await invokeAll(findIntervals(1000));
  const exp = findTimeouts(2000);
  assert(
    exp.length >= 1,
    "AC-7/ADJ-2: pll expiry setTimeout(2000) must be scheduled after tick; timeouts=" +
      JSON.stringify(timeoutCallbacks.map((t) => t.ms)),
  );
  await invokeAll(exp);
  assert(
    errorText(win) === "",
    "AC-7/ADJ-2 pll expiry refresh HTTP 500 with empty #error must stay empty (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );
  assert(
    hasUrl(beforeExp, /\/panel-login-lock\/client-ips$/),
    "AC-7/ADJ-2 expiry refresh must GET client-ips",
  );
  assertNoConsoleNoise("AC-7/ADJ-2 pll");
}

/* ===================== AC-9 / AC-10: foreground clear + replace ===================== */
{
  const win = boot(
    { role: "Operator", username: "op" },
    { gridTiles: [] },
  );
  await loginAs(win, "Operator", "op");
  setError(win, SENTINEL);
  win.document.getElementById("invoiceNumber").value = "42";
  await Promise.resolve(win.document.getElementById("loadInvoiceBtn").onclick()).catch(() => {});
  await settle(20);
  assert(
    errorText(win) === "",
    "AC-9 foreground loadInvoice success must clear previous #error (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );

  setError(win, SENTINEL);
  const failHandler = defaultHandler(
    { role: "Operator" },
    { failInvoice: true, gridTiles: [] },
  );
  win.fetch = async (url, o = {}) => {
    const entry = {
      url: String(url),
      method: (o.method || "GET").toUpperCase(),
      body: o.body || null,
    };
    requests.push(entry);
    return failHandler(entry);
  };
  win.document.getElementById("invoiceNumber").value = "99";
  await Promise.resolve(win.document.getElementById("loadInvoiceBtn").onclick()).catch(() => {});
  await settle(20);
  assert(
    errorText(win) === FG_FAIL_MSG,
    "AC-10 foreground failure must replace #error with new message (got " +
      JSON.stringify(errorText(win)) +
      ")",
  );
  assertNoConsoleNoise("AC-9/AC-10 foreground");
}

/* ===================== AC-11: showError busy cpLayer routing unchanged ===================== */
{
  const win = boot({ role: "Operator", username: "op" }, { gridTiles: [] });
  await loginAs(win, "Operator", "op");
  let release;
  const gate = new Promise((r) => (release = r));
  const layerP = win.cpConfirm({
    title: "busy",
    confirmLabel: "go",
    onConfirm: async () => {
      await gate;
    },
  });
  await settle(20);
  win.document.querySelector('[data-cp="primary"]').click();
  await settle(20);
  assert(!!win.cpLayer.active && win.cpLayer.active.busy === true, "AC-11: cpLayer must be busy");
  setError(win, "");
  // Use existing Persian surface text (no invented copy); normalizeLayerError keeps Persian.
  win.showError("خطای پس‌زمینه");
  await settle(10);
  const layerErr = win.document.querySelector('[data-cp="server-error"]');
  assert(
    !!layerErr && layerErr.textContent === "خطای پس‌زمینه",
    "AC-11: showError must route to busy cpLayer server-error (got " +
      JSON.stringify(layerErr?.textContent) +
      ")",
  );
  assert(
    errorText(win) === "",
    "AC-11: busy showError must not write #error (got " + JSON.stringify(errorText(win)) + ")",
  );
  release();
  await layerP.catch(() => {});
  await settle(20);
  assertNoConsoleNoise("AC-11 cpLayer");
}

/* ===================== AC-12: no console noise / request baseline on poll ===================== */
{
  const win = boot(
    { role: "Operator", username: "op" },
    { gridTiles: [playingTile()] },
  );
  await loginAs(win, "Operator", "op");
  setError(win, SENTINEL);
  const before = requests.length;
  await invokeAll(findIntervals(10000));
  const n1 = requests.length - before;
  await invokeAll(findIntervals(10000));
  const n2 = requests.length - (before + n1);
  assert(
    n1 === n2 && n1 > 0,
    "AC-12: request count per poll tick must be stable (n1=" + n1 + " n2=" + n2 + ")",
  );
  assertNoConsoleNoise("AC-12");
}

console.log("operator-poll-preserve-errors-selftest: ok");
