/**
 * FULL-gate jsdom/CSSOM selftest for Issue #9 / 054-operator-security-logout-expiry.
 * Loads real index.html + app.js + cp-layer.js. Behavioural DOM/CSSOM asserts only.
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

const BANNER = "نشست شما منقضی شد. دوباره وارد شوید.";

function assert(cond, msg) {
  if (!cond) {
    console.error("operator-security-logout-expiry fail: " + msg);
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

let requests = [];
let mode = "ok";
let intervalStarts = 0;
let intervalClears = 0;
let hubStops = 0;
const liveIntervals = new Set();
let lastWin = null;

function defaultHandler(req) {
  if (req.method === "POST" && /\/api\/operator\/auth\/login$/.test(req.url)) {
    if (mode === "login401") return errRes(401, "Invalid username or PIN.", "invalid_login");
    return jsonRes({ id: "u-1", username: "operator", role: "Operator" });
  }
  if (req.method === "POST" && /\/api\/operator\/auth\/logout$/.test(req.url)) {
    return jsonRes(null, 204);
  }
  if (mode === "grid401" && /\/api\/operator\//.test(req.url) && !/\/auth\/login$/.test(req.url)) {
    return errRes(401, "Operator login required.", "auth");
  }
  if (mode === "users403" && /\/api\/operator\/users$/.test(req.url)) {
    return errRes(403, "Manager role required.", "forbidden");
  }
  if (req.method === "GET" && /\/api\/operator\/grid$/.test(req.url)) {
    return jsonRes([
      {
        id: "PC-1",
        name: "PC-1",
        status: "Playing",
        sessionId: "cccccccc-cccc-cccc-cccc-cccccccccccc",
        amountToman: 1000,
        groupKind: "Pc",
        groupId: "pc-normal",
      },
    ]);
  }
  if (req.method === "GET" && /\/destination-cards$/.test(req.url)) return jsonRes([]);
  if (req.method === "GET" && /\/prepaid/.test(req.url)) return jsonRes({ remainingActiveSeconds: 0 });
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
  if (lastWin) {
    for (const id of [...liveIntervals]) {
      try { lastWin.clearInterval(id); } catch (_) {}
    }
    try { lastWin.close(); } catch (_) {}
  }
  requests = [];
  intervalStarts = 0;
  intervalClears = 0;
  hubStops = 0;
  liveIntervals.clear();
  const dom = new JSDOM(bareHtml, {
    url: "http://panel.test/operator/",
    pretendToBeVisual: true,
    runScripts: "outside-only",
  });
  const win = dom.window;
  win.__prepaidRefreshIntervalMs = 40;
  win.__operatorPollIntervalMs = 40;
  const realSetInterval = win.setInterval.bind(win);
  const realClearInterval = win.clearInterval.bind(win);
  win.setInterval = (fn, ms) => {
    intervalStarts += 1;
    const id = realSetInterval(fn, ms);
    liveIntervals.add(id);
    return id;
  };
  win.clearInterval = (id) => {
    intervalClears += 1;
    liveIntervals.delete(id);
    return realClearInterval(id);
  };
  win.scrollTo = () => {};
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
        return {
          start: async () => {},
          on: () => {},
          stop: async () => {
            hubStops += 1;
          },
        };
      }
    },
  };
  const ctx = dom.getInternalVMContext();
  vm.runInContext(cpCode, ctx);
  vm.runInContext(appCode, ctx);
  win.__eval = (code) => vm.runInContext(code, ctx);
  lastWin = win;
  return win;
}

async function loginAs(win) {
  win.document.getElementById("username").value = "operator";
  win.document.getElementById("pin").value = "1111";
  const p = Promise.resolve(win.document.getElementById("loginBtn").onclick()).catch(() => {});
  await until(() => !win.document.getElementById("app").classList.contains("hidden"), "app shown");
  await p;
  await settle(20);
}

function banner(win) {
  return win.document.getElementById("sessionExpiryBanner");
}

function mediaLogoutMinHeight(win) {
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
          if (inner.selectorText === "#logoutBtn") {
            return inner.style.minHeight || inner.style.getPropertyValue("min-height");
          }
        }
      }
    }
  }
  return "";
}

function isDangerColor(value) {
  const v = String(value || "").replace(/\s+/g, "").toLowerCase();
  return v.includes("c62828") || v.includes("rgb(198,40,40)") || v.includes("#b00020") || v.includes("rgb(176,0,32)");
}

// M29 banner hidden on load; login inputs empty
{
  mode = "ok";
  const win = boot();
  const b = banner(win);
  assert(b, "missing #sessionExpiryBanner");
  assert(b.classList.contains("hidden"), "M29 banner must be hidden on load");
  assert(win.document.getElementById("username").value === "", "username prefilled");
  assert(win.document.getElementById("pin").value === "", "pin prefilled");
}

// M22 M23 M38 logout button copy, non-danger, touch target
{
  mode = "ok";
  const win = boot();
  await loginAs(win);
  const btn = win.document.getElementById("logoutBtn");
  assert(btn, "M22 missing #logoutBtn");
  assert(btn.textContent.trim() === "خروج", "M22 logout label");
  assert(btn.getAttribute("aria-label") == null, "M22 no aria-label override");
  assert(!btn.classList.contains("cp-btn-danger"), "M23 danger class");
  const style = win.getComputedStyle(btn);
  assert(!isDangerColor(style.backgroundColor) && !isDangerColor(style.color), "M23 danger color");
  assert(parseFloat(style.minHeight) >= 40, "M38 desktop min-height " + style.minHeight);
  const mobile = mediaLogoutMinHeight(win);
  assert(parseFloat(mobile) >= 44, "M38 mobile min-height " + mobile);
}

// M24 M25 M32 M35 M37 manual logout
{
  mode = "ok";
  const win = boot();
  await loginAs(win);
  win.document.getElementById("logoutBtn").click();
  await until(() => !win.document.getElementById("login").classList.contains("hidden"), "login after logout");
  await settle(30);
  assert(requests.some((r) => r.method === "POST" && /\/auth\/logout$/.test(r.url)), "M24 logout POST");
  assert(!win.document.querySelector(".cp-panel:not(.hidden)"), "M24 confirm dialog");
  assert(banner(win).classList.contains("hidden"), "M25 banner after manual logout");
  assert(win.document.getElementById("app").classList.contains("hidden"), "app hidden after logout");
  assert(win.document.getElementById("pin").value === "", "M37 pin cleared");
  assert(win.document.activeElement === win.document.getElementById("username"), "M37 username focused");
  assert(hubStops >= 1, "M35 hub.stop on logout");
}

// M26 M27 M28 M35 M36 M37 401 expiry
{
  mode = "ok";
  const win = boot();
  await loginAs(win);
  const confirmP = win.cpConfirm({ title: "t", body: "b" });
  await until(() => win.document.querySelector(".cp-panel:not(.hidden)"), "dialog open");
  mode = "grid401";
  win.__eval('api("/api/operator/grid")').catch(() => {});
  await until(() => !win.document.getElementById("login").classList.contains("hidden"), "login after 401");
  await settle(40);
  await confirmP.catch(() => {});
  assert(win.document.getElementById("app").classList.contains("hidden"), "M26 app hidden");
  const b = banner(win);
  assert(!b.classList.contains("hidden"), "M27 banner visible");
  assert(b.getAttribute("role") === "alert", "M28 role=alert");
  assert(b.textContent.trim() === BANNER, "M28 banner text");
  const loginError = win.document.getElementById("loginError");
  assert(loginError.classList.contains("hidden") || !String(loginError.textContent || "").includes(BANNER), "M27 loginError");
  assert(!win.document.querySelector(".cp-panel:not(.hidden)"), "M36 dialog closed");
  assert(win.document.getElementById("pin").value === "", "M37 pin after 401");
  assert(win.document.activeElement === win.document.getElementById("username"), "M37 focus after 401");
  assert(hubStops >= 1, "M35 hub.stop on 401");
}

// M30 banner hidden on next login submit/success
{
  mode = "ok";
  const win = boot();
  await loginAs(win);
  mode = "grid401";
  win.__eval('api("/api/operator/grid")').catch(() => {});
  await until(() => !banner(win).classList.contains("hidden"), "banner shown");
  let releaseLogin;
  const loginGate = new Promise((resolve) => { releaseLogin = resolve; });
  const origFetch = win.fetch;
  win.fetch = async (url, o = {}) => {
    if (String(url).includes("/api/operator/auth/login")) await loginGate;
    return origFetch(url, o);
  };
  win.document.getElementById("username").value = "operator";
  win.document.getElementById("pin").value = "1111";
  const p = Promise.resolve(win.document.getElementById("loginBtn").onclick()).catch(() => {});
  await until(() => banner(win).classList.contains("hidden"), "M30 banner hidden on login submit");
  releaseLogin();
  await p;
}

// M31 concurrent 401s
{
  mode = "ok";
  const win = boot();
  await loginAs(win);
  mode = "grid401";
  let closeAllCalls = 0;
  const origCloseAll = win.cpLayer.closeAll.bind(win.cpLayer);
  win.cpLayer.closeAll = () => {
    closeAllCalls += 1;
    return origCloseAll();
  };
  win.__eval('api("/api/operator/grid")').catch(() => {});
  win.__eval('api("/api/operator/catalog")').catch(() => {});
  await until(() => !win.document.getElementById("login").classList.contains("hidden"), "login after concurrent 401");
  await settle(30);
  const banners = [...win.document.querySelectorAll("#sessionExpiryBanner")];
  assert(banners.length === 1, "M31 duplicate banner nodes");
  assert(!banner(win).classList.contains("hidden"), "M31 banner visible once");
  assert(closeAllCalls === 1, "M31 teardown ran once, got " + closeAllCalls);
}

// M32 login 401 is not expiry
{
  mode = "login401";
  const win = boot();
  win.document.getElementById("username").value = "operator";
  win.document.getElementById("pin").value = "bad";
  await Promise.resolve(win.document.getElementById("loginBtn").onclick()).catch(() => {});
  await settle(20);
  assert(banner(win).classList.contains("hidden"), "M32 banner stays hidden");
  assert(!win.document.getElementById("loginError").classList.contains("hidden"), "M32 loginError shown");
}

// M33 403 stays in app
{
  mode = "ok";
  const win = boot();
  await loginAs(win);
  mode = "users403";
  await win.__eval('api("/api/operator/users")').catch(() => {});
  await settle(20);
  assert(!win.document.getElementById("app").classList.contains("hidden"), "M33 app stays");
  assert(banner(win).classList.contains("hidden"), "M33 banner hidden");
}

// M34 no polls after logout; re-login does not stack intervals
{
  mode = "ok";
  const win = boot();
  await loginAs(win);
  const startsAfterLogin = intervalStarts;
  win.document.getElementById("logoutBtn").click();
  await until(() => !win.document.getElementById("login").classList.contains("hidden"), "login after logout leak test");
  await settle(80);
  const afterLogout = requests.length;
  await settle(120);
  const leaked = requests.slice(afterLogout).filter((r) => /\/api\/operator\//.test(r.url) && !/\/auth\/logout$/.test(r.url));
  assert(leaked.length === 0, "M34 polls after logout: " + JSON.stringify(leaked));
  assert(liveIntervals.size === 0, "M34 intervals still live after logout: " + liveIntervals.size);
  await loginAs(win);
  const startsAfterRelogin = intervalStarts - startsAfterLogin;
  assert(startsAfterRelogin <= startsAfterLogin + 1, "M34 stacked intervals " + startsAfterRelogin);
}

// M36 queue emptied: open confirm, queue another, logout
{
  mode = "ok";
  const win = boot();
  await loginAs(win);
  win.cpConfirm({ title: "one" });
  win.cpConfirm({ title: "two" });
  await until(() => win.document.querySelector(".cp-panel:not(.hidden)"), "queued dialog");
  win.document.getElementById("logoutBtn").click();
  await until(() => !win.document.getElementById("login").classList.contains("hidden"), "login after queued close");
  await settle(40);
  assert(!win.document.querySelector(".cp-panel:not(.hidden)"), "M36 queue/dialog closed");
}

if (lastWin) {
  for (const id of [...liveIntervals]) {
    try { lastWin.clearInterval(id); } catch (_) {}
  }
  try { lastWin.close(); } catch (_) {}
}
console.log("operator-security-logout-expiry-selftest: ok");
process.exit(0);
