import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const appJs = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/app.js");
const js = fs.readFileSync(appJs, "utf8");
const startMark = "// --- users admin UI ---";
const endMark = "// --- end users admin UI ---";
const start = js.indexOf(startMark);
const end = js.indexOf(endMark, start);
if (start < 0 || end < 0) {
  console.error("s51-16-users fail: missing users admin UI block markers in app.js");
  process.exit(2);
}
const block = js.slice(start, end + endMark.length);

function assert(cond, msg) {
  if (!cond) {
    console.error("s51-16-users fail: " + msg);
    process.exit(1);
  }
}
const settle = (ms = 0) => new Promise((r) => setTimeout(r, ms));
async function until(fn, msg, ms = 3000) {
  const t0 = Date.now();
  while (Date.now() - t0 < ms) {
    if (await fn()) return;
    await settle(15);
  }
  assert(false, "timeout: " + msg);
}

function pllFmtRemaining(sec) {
  const s = Math.max(0, Math.floor(sec));
  const h = Math.floor(s / 3600);
  const m = Math.floor((s % 3600) / 60);
  const r = s % 60;
  const mm = String(m).padStart(2, "0");
  const ss = String(r).padStart(2, "0");
  if (h > 0) return `${h}:${mm}:${ss}`;
  return `${mm}:${ss}`;
}

function boot(handler, opts = {}) {
  const html = `<!DOCTYPE html><html dir="rtl"><body>
  <div id="error" class="hidden"></div>
  <section id="managerPanel" class="panel"></section>
  <div id="cafeSettings"></div>
</body></html>`;
  const dom = new JSDOM(html, { pretendToBeVisual: true, url: "http://panel.test/operator/" });
  const win = dom.window;
  const doc = win.document;
  Object.defineProperty(doc, "hidden", {
    configurable: true,
    get: () => !!opts.documentHidden,
  });

  const intervals = new Set();
  const realSetInterval = win.setInterval.bind(win);
  const realClearInterval = win.clearInterval.bind(win);
  win.setInterval = (fn, ms) => {
    const id = realSetInterval(fn, ms);
    intervals.add(id);
    return id;
  };
  win.clearInterval = (id) => {
    intervals.delete(id);
    return realClearInterval(id);
  };
  win.__intervalCount = () => intervals.size;

  if (!win.performance?.now) {
    Object.defineProperty(win, "performance", { value: { now: () => Date.now() }, configurable: true });
  }

  const requests = [];
  win.__requests = requests;
  const storage = { local: {}, session: {} };
  const makeStore = (bag) => ({
    get length() {
      return Object.keys(bag).length;
    },
    getItem: (k) => (k in bag ? bag[k] : null),
    setItem: (k, v) => {
      bag[k] = String(v);
    },
    removeItem: (k) => {
      delete bag[k];
    },
    clear: () => {
      Object.keys(bag).forEach((k) => delete bag[k]);
    },
    key: (i) => Object.keys(bag)[i] ?? null,
  });
  Object.defineProperty(win, "localStorage", { value: makeStore(storage.local), configurable: true });
  Object.defineProperty(win, "sessionStorage", { value: makeStore(storage.session), configurable: true });
  win.__storage = storage;

  win.showError = (msg) => {
    const el = doc.getElementById("error");
    if (el) {
      el.textContent = msg || "";
      el.classList.toggle("hidden", !msg);
    }
  };

  win.api = async (path, options = {}) => {
    const { background, suppressError, ...fetchOptions } = options;
    const skipErrorPaint = suppressError === true;
    if (!background) win.showError("");
    const entry = {
      path,
      method: (fetchOptions.method || "GET").toUpperCase(),
      body: fetchOptions.body || null,
      options: { ...options },
    };
    requests.push(entry);
    const signal = fetchOptions.signal;
    const run = async () => handler(entry, options);
    let result;
    try {
      if (signal) {
        if (signal.aborted) throw new win.DOMException("Aborted", "AbortError");
        result = await Promise.race([
          run(),
          new Promise((_, reject) => {
            const onAbort = () => reject(new win.DOMException("Aborted", "AbortError"));
            signal.addEventListener("abort", onAbort, { once: true });
          }),
        ]);
      } else {
        result = await run();
      }
    } catch (e) {
      if (e && e.__api) {
        const msg = e.message || "";
        if (!skipErrorPaint) win.showError(msg);
        const err = new Error(msg);
        err.status = e.status;
        err.code = e.code;
        throw err;
      }
      throw e;
    }
    return result;
  };

  if (opts.pll) {
    const pll = doc.createElement("div");
    pll.id = "pllIpLocksSection";
    doc.getElementById("managerPanel").appendChild(pll);
  }
  if (opts.kioskpw) {
    const k = doc.createElement("section");
    k.id = "kioskPasswordsSection";
    doc.getElementById("managerPanel").appendChild(k);
  }

  const preamble = `
    var currentRole = ${JSON.stringify(opts.role || "Manager")};
    var currentUserId = ${JSON.stringify(opts.currentUserId ?? null)};
    var currentUsername = ${JSON.stringify(opts.currentUsername ?? null)};
    var PENDING_ACTION_TIMEOUT_MS = 15000;
    function pllFmtRemaining(sec) {
      var s = Math.max(0, Math.floor(sec));
      var h = Math.floor(s / 3600);
      var m = Math.floor((s % 3600) / 60);
      var r = s % 60;
      var mm = String(m).padStart(2, "0");
      var ss = String(r).padStart(2, "0");
      if (h > 0) return h + ":" + mm + ":" + ss;
      return mm + ":" + ss;
    }
  `;

  vm.createContext(win);
  vm.runInContext(preamble + "\n" + block, win);
  win.__doc = doc;
  win.__requests = requests;
  win.__pllFmtRemaining = pllFmtRemaining;
  return win;
}

function apiErr(status, message, code) {
  const e = new Error(message);
  e.status = status;
  e.code = code;
  e.__api = true;
  return e;
}

function gets(win) {
  return win.__requests.filter((r) => r.method === "GET" && r.path === "/api/operator/users");
}
function posts(win) {
  return win.__requests.filter((r) => r.method === "POST" && String(r.path).includes("/unlock"));
}
function section(win) {
  return win.__doc.getElementById("usersAdminSection");
}
function isoFuture(sec) {
  return new Date(Date.now() + sec * 1000).toISOString();
}
function isoPast(sec) {
  return new Date(Date.now() - sec * 1000).toISOString();
}

console.log("s51-16-users selftest start");

// --- M-01 Operator gating ---
{
  let n = 0;
  const win = boot(async () => {
    n++;
    return [];
  });
  await win.usersRefreshForRole("Operator");
  await settle();
  assert(!section(win), "M-01 Operator: no section");
  assert(n === 0 && gets(win).length === 0, "M-01 Operator: 0 GET");
}

// --- M-02 Owner mounts ---
{
  let n = 0;
  const win = boot(async () => {
    n++;
    return [];
  });
  await win.usersRefreshForRole("Owner");
  await until(() => !!section(win), "M-02 section");
  assert(n === 1, "M-02 Owner: 1 GET");
}

// --- M-03 insert after kioskpw ---
{
  const win = boot(async () => [], { pll: true, kioskpw: true });
  await win.usersRefreshForRole("Manager");
  await until(() => !!section(win), "M-03 section");
  const kiosk = win.__doc.getElementById("kioskPasswordsSection");
  assert(kiosk.nextElementSibling === section(win), "M-03 after kioskpw");
}

// --- M-04 duplicate GET guard ---
{
  let n = 0;
  const win = boot(async () => {
    n++;
    return [];
  });
  await win.usersRefreshForRole("Manager");
  await until(() => n === 1, "first get");
  await win.usersRefreshForRole("Manager");
  await settle(50);
  assert(n === 1 && gets(win).length === 1, "M-04 single GET");
}

// --- M-05 identity memory only ---
{
  const win = boot(async () => []);
  win.usersRememberLogin({ id: "AaBb-1111", username: "mgr" });
  assert(win.currentUserId === "AaBb-1111", "M-05 id set");
  assert(win.currentUsername === "mgr", "M-05 username set");
  assert(win.localStorage.length === 0 && win.sessionStorage.length === 0, "M-05 no storage");
  win.usersClearIdentity();
  assert(win.currentUserId == null && win.currentUsername == null, "M-05 clear");
}

// --- M-06 destroy + tick clear ---
{
  const win = boot(async () => [
    {
      id: "u1",
      username: "op1",
      role: "Operator",
      isLocked: true,
      lockedUntilUtc: isoFuture(120),
    },
  ]);
  win.currentUserId = "mgr";
  await win.usersRefreshForRole("Manager");
  await until(() => win.usersHasTickTimer(), "tick on");
  await win.usersRefreshForRole("Operator");
  await settle();
  assert(!section(win), "M-06 section removed");
  assert(!win.usersHasTickTimer() && win.__intervalCount() === 0, "M-06 tick cleared");
}

// --- M-07 loading while pending ---
{
  let resolveGet;
  const pending = new Promise((r) => {
    resolveGet = r;
  });
  const win = boot(async () => {
    await pending;
    return [];
  });
  const p = win.usersRefreshForRole("Manager");
  await until(() => {
    const el = win.__doc.getElementById("usersLoading");
    return el && !el.classList.contains("hidden") && (el.textContent || "").includes("در حال خواندن…");
  }, "M-07 loading visible");
  resolveGet([]);
  await p;
}

// --- M-08 offline + retry ---
{
  const win = boot(async () => {
    throw new TypeError("Failed to fetch");
  });
  await win.usersRefreshForRole("Manager");
  await until(() => {
    const err = win.__doc.getElementById("usersSectionError");
    return err && !err.classList.contains("hidden");
  }, "M-08 error");
  const err = win.__doc.getElementById("usersSectionError");
  assert((err.textContent || "").includes("سرور در دسترس نیست. اتصال را بررسی کنید."), "M-08 offline copy");
  const retry = [...err.querySelectorAll("button")].find((b) => (b.textContent || "") === "تلاش دوباره");
  assert(!!retry, "M-08 retry button");
}

// --- M-09 readFail + suppressError ---
{
  const win = boot(async () => {
    throw apiErr(500, "Internal Server Error", "server");
  });
  await win.usersRefreshForRole("Manager");
  await until(() => {
    const err = win.__doc.getElementById("usersSectionError");
    return err && !err.classList.contains("hidden");
  }, "M-09 error");
  assert(
    (win.__doc.getElementById("usersSectionError").textContent || "").includes("فهرست کاربران خوانده نشد."),
    "M-09 readFail",
  );
  const ge = win.__doc.getElementById("error");
  assert(!ge.textContent || ge.classList.contains("hidden"), "M-09 #error empty");
  assert(gets(win).every((r) => r.options.suppressError === true), "M-09 suppressError");
}

// --- M-10 retry re-GET ---
{
  let n = 0;
  const win = boot(async () => {
    n++;
    if (n === 1) throw new TypeError("Failed to fetch");
    return [{ id: "u1", username: "a", role: "Operator", isLocked: false, lockedUntilUtc: null }];
  });
  await win.usersRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector(".users-retry"), "retry");
  win.__doc.querySelector(".users-retry").click();
  await until(() => !!win.__doc.querySelector('[data-users-id="u1"]'), "rows");
  assert(n === 2, "M-10 two GETs");
  assert(win.__doc.getElementById("usersSectionError").classList.contains("hidden"), "M-10 error hidden");
}

// --- M-11 forbidden ---
{
  const win = boot(async () => {
    throw apiErr(403, "Manager role required.", "forbidden");
  });
  await win.usersRefreshForRole("Manager");
  await until(() => {
    const err = win.__doc.getElementById("usersSectionError");
    return err && !err.classList.contains("hidden");
  }, "M-11 forbidden");
  const err = win.__doc.getElementById("usersSectionError");
  assert(err.getAttribute("role") === "alert", "M-11 role=alert");
  assert((err.textContent || "").includes("فقط مدیر می‌تواند این کار را انجام دهد."), "M-11 copy");
  assert(!err.querySelector("button"), "M-11 no retry");
  assert(win.__doc.getElementById("usersListHost").children.length === 0, "M-11 no rows");
}

// --- M-12 badges + roles ---
{
  const win = boot(async () => [
    { id: "1", username: "o", role: "Owner", isLocked: false, lockedUntilUtc: null },
    { id: "2", username: "m", role: "Manager", isLocked: false, lockedUntilUtc: null },
    { id: "3", username: "op", role: "Operator", isLocked: true, lockedUntilUtc: isoFuture(90) },
  ]);
  win.currentUserId = "self";
  await win.usersRefreshForRole("Manager");
  await until(() => win.__doc.querySelectorAll(".users-row").length === 3, "rows");
  const ownerRow = win.__doc.querySelector('[data-users-id="1"]');
  const managerRow = win.__doc.querySelector('[data-users-id="2"]');
  assert(ownerRow, "M-12 owner row");
  assert(managerRow, "M-12 manager row");
  assert((ownerRow.textContent || "").includes("مدیر"), "M-12 owner label مدیر");
  assert(!(ownerRow.textContent || "").includes("مالک"), "M-12 owner no مالک");
  assert((managerRow.textContent || "").includes("مدیر") && (managerRow.textContent || "").includes("فعال"), "M-12 manager active");
  const texts = [...win.__doc.querySelectorAll(".users-row")].map((r) => r.textContent);
  assert(texts.some((t) => t.includes("اپراتور") && t.includes("قفل‌شده")), "M-12 op locked");
}

// --- M-13 no negative remaining ---
{
  const win = boot(async () => [
    { id: "1", username: "x", role: "Operator", isLocked: true, lockedUntilUtc: isoPast(30) },
  ]);
  win.currentUserId = "mgr";
  await win.usersRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector('[data-users-id="1"]'), "row");
  const pastRow = { isLocked: true, lockedUntilUtc: isoPast(30), _expiredUi: false };
  const sec = win.usersRemainingSec(pastRow, Date.now());
  assert(sec === 0, "M-13 clamp to 0 (got " + sec + ")");
  const rem = win.__doc.querySelector('[data-users-remaining="1"]')?.textContent || "";
  assert(!rem.includes("-"), "M-13 no minus");
  assert((win.__doc.querySelector('[data-users-badge="1"]')?.textContent || "") === "فعال", "M-13 unlocked ui");
  assert(!win.__doc.querySelector('[data-users-unlock="1"]'), "M-13 no unlock btn");
}

// --- M-14 pllFmtRemaining Latin ---
{
  const win = boot(async () => [
    { id: "1", username: "x", role: "Operator", isLocked: true, lockedUntilUtc: isoFuture(125) },
  ]);
  win.currentUserId = "mgr";
  await win.usersRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector('[data-users-remaining="1"]')?.textContent, "rem");
  const rem = win.__doc.querySelector('[data-users-remaining="1"]').textContent;
  assert(/^\d+:\d{2}$/.test(rem) || /^\d+:\d{2}:\d{2}$/.test(rem), "M-14 latin format " + rem);
  assert(!/[۰-۹]/.test(rem), "M-14 no persian digits");
  const expected = pllFmtRemaining(win.usersRemainingSec({ isLocked: true, lockedUntilUtc: isoFuture(125), _expiredUi: false }, Date.now()));
  // allow 1s skew
  assert(rem === expected || rem === pllFmtRemaining(124) || rem === pllFmtRemaining(125) || rem === pllFmtRemaining(126), "M-14 matches helper");
}

// --- M-15 tick expiry no forced GET ---
{
  let n = 0;
  const win = boot(async () => {
    n++;
    return [{ id: "1", username: "x", role: "Operator", isLocked: true, lockedUntilUtc: isoFuture(300) }];
  });
  win.currentUserId = "mgr";
  await win.usersRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector('[data-users-unlock="1"]'), "btn");
  assert(n === 1, "M-15 one get before");
  const row = win.usersGetListRows().get("1");
  assert(!!row, "M-15 row in map");
  row.lockedUntilUtc = isoPast(2);
  const before = n;
  win.usersTickCountdowns();
  await settle(20);
  assert(n === before, "M-15 no extra GET on tick");
  assert((win.__doc.querySelector('[data-users-badge="1"]')?.textContent || "") === "فعال", "M-15 badge active");
  assert(!win.__doc.querySelector('[data-users-unlock="1"]'), "M-15 unlock removed");
  assert((win.__doc.querySelector('[data-users-remaining="1"]')?.textContent || "") === "", "M-15 rem cleared");
}

// --- M-16 unlock button gating + label + case ---
{
  const selfUpper = "AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE";
  const selfLower = selfUpper.toLowerCase();
  const win = boot(async () => [
    { id: selfLower, username: "me", role: "Manager", isLocked: true, lockedUntilUtc: isoFuture(200) },
    { id: "other", username: "them", role: "Operator", isLocked: true, lockedUntilUtc: isoFuture(200) },
    { id: "free", username: "ok", role: "Operator", isLocked: false, lockedUntilUtc: null },
  ]);
  win.currentUserId = selfUpper;
  await win.usersRefreshForRole("Manager");
  await until(() => win.__doc.querySelectorAll(".users-row").length === 3, "rows");
  assert(!win.__doc.querySelector(`[data-users-unlock="${selfLower}"]`), "M-16 no self unlock");
  assert(!win.__doc.querySelector('[data-users-unlock="free"]'), "M-16 no free unlock");
  const btn = win.__doc.querySelector('[data-users-unlock="other"]');
  assert(btn && btn.textContent === "باز کردن قفل", "M-16 unlock label");
}

// --- M-17 per-row busy ---
{
  let unlockResolve;
  const unlockGate = new Promise((r) => {
    unlockResolve = r;
  });
  let posts = 0;
  const win = boot(async (e) => {
    if (e.method === "GET") {
      return [
        { id: "a", username: "a", role: "Operator", isLocked: true, lockedUntilUtc: isoFuture(300) },
        { id: "b", username: "b", role: "Operator", isLocked: true, lockedUntilUtc: isoFuture(300) },
      ];
    }
    if (e.method === "POST" && String(e.path).includes("/a/unlock")) {
      posts++;
      await unlockGate;
      return null;
    }
    if (e.method === "POST") {
      posts++;
      return null;
    }
    throw apiErr(500, "x");
  });
  win.currentUserId = "mgr";
  await win.usersRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector('[data-users-unlock="a"]'), "btns");
  const btnA = win.__doc.querySelector('[data-users-unlock="a"]');
  const btnB = win.__doc.querySelector('[data-users-unlock="b"]');
  btnA.click();
  btnA.click();
  await until(() => btnA.disabled && btnA.getAttribute("aria-busy") === "true", "busy");
  assert(!btnB.disabled, "M-17 other enabled");
  assert(posts === 1, "M-17 one POST");
  unlockResolve(null);
  await settle(50);
}

// --- M-18 AbortController timeout ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") {
      return [{ id: "a", username: "a", role: "Operator", isLocked: true, lockedUntilUtc: isoFuture(300) }];
    }
    await new Promise(() => {});
  });
  win.__pendingActionTimeoutMs = 40;
  win.currentUserId = "mgr";
  await win.usersRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector('[data-users-unlock="a"]'), "btn");
  win.__doc.querySelector('[data-users-unlock="a"]').click();
  await until(() => {
    const t = win.__doc.querySelector('[data-users-row-error="a"]')?.textContent || "";
    return t.includes("زمان درخواست تمام شد؛ دوباره تلاش کنید.");
  }, "M-18 timeout");
  assert(!win.__doc.querySelector('[data-users-unlock="a"]').disabled, "M-18 re-enabled");
}

// --- M-19 silent 204 ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") {
      return [{ id: "a", username: "a", role: "Operator", isLocked: true, lockedUntilUtc: isoFuture(300) }];
    }
    return null;
  });
  win.currentUserId = "mgr";
  await win.usersRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector('[data-users-unlock="a"]'), "btn");
  win.__doc.querySelector('[data-users-unlock="a"]').click();
  await until(() => !win.__doc.querySelector('[data-users-unlock="a"]'), "gone");
  assert((win.__doc.querySelector('[data-users-badge="a"]')?.textContent || "") === "فعال", "M-19 active");
  assert((win.__doc.querySelector('[data-users-remaining="a"]')?.textContent || "") === "", "M-19 rem clear");
  assert((win.__doc.querySelector('[data-users-row-error="a"]')?.textContent || "") === "", "M-19 no success text");
  assert(win.__doc.querySelectorAll(".cp-toast").length === 0, "M-19 no toast");
  const ge = win.__doc.getElementById("error");
  assert(!ge.textContent || ge.classList.contains("hidden"), "M-19 #error empty");
}

// --- M-20 self_unlock_forbidden PC-4 ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") {
      return [{ id: "a", username: "a", role: "Operator", isLocked: true, lockedUntilUtc: isoFuture(300) }];
    }
    throw apiErr(403, "کار انجام نشد. دوباره تلاش کنید.", "self_unlock_forbidden");
  });
  win.currentUserId = "mgr";
  await win.usersRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector('[data-users-unlock="a"]'), "btn");
  // Bypass client self-guard by calling unlock API path with different id than currentUserId
  await win.usersUnlock("a");
  await until(() => {
    const t = win.__doc.querySelector('[data-users-row-error="a"]')?.textContent || "";
    return t.includes("قفل حساب خودتان را نمی‌توانید باز کنید.");
  }, "M-20 PC-4");
  const ge = win.__doc.getElementById("error");
  assert(!ge.textContent || ge.classList.contains("hidden"), "M-20 #error empty");
  assert(!(win.__doc.getElementById("usersSectionError")?.textContent || "").includes("Cannot unlock"), "M-20 no english");
}

// --- M-21 500 english → generic, stay locked ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") {
      return [{ id: "a", username: "a", role: "Operator", isLocked: true, lockedUntilUtc: isoFuture(300) }];
    }
    throw apiErr(500, "Internal Server Error", "error");
  });
  win.currentUserId = "mgr";
  await win.usersRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector('[data-users-unlock="a"]'), "btn");
  win.__doc.querySelector('[data-users-unlock="a"]').click();
  await until(() => {
    const t = win.__doc.querySelector('[data-users-row-error="a"]')?.textContent || "";
    return t.includes("کار انجام نشد. دوباره تلاش کنید.");
  }, "M-21 generic");
  assert(!(win.__doc.querySelector('[data-users-row-error="a"]').textContent || "").includes("Internal"), "M-21 no english");
  assert((win.__doc.querySelector('[data-users-badge="a"]')?.textContent || "") === "قفل‌شده", "M-21 still locked");
  assert(!win.__doc.querySelector('[data-users-unlock="a"]').disabled, "M-21 re-enabled");
  const ge = win.__doc.getElementById("error");
  assert(!ge.textContent || ge.classList.contains("hidden"), "M-21 #error empty");
}

// --- M-22 XSS textContent ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") {
      return [
        {
          id: "1",
          username: '<img src=x onerror=window.__x=1>',
          role: "Operator",
          isLocked: false,
          lockedUntilUtc: null,
        },
      ];
    }
    throw apiErr(500, '<img src=x onerror=window.__y=1>', "error");
  });
  win.currentUserId = "mgr";
  await win.usersRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector('[data-users-id="1"]'), "row");
  assert(win.__doc.querySelectorAll("#usersAdminSection img").length === 0, "M-22 no img from username");
  assert((win.__doc.querySelector(".users-username")?.textContent || "").includes("<img"), "M-22 literal username");
  // force unlock error with img message on a locked row
}

{
  const win = boot(async (e) => {
    if (e.method === "GET") {
      return [{ id: "a", username: "a", role: "Operator", isLocked: true, lockedUntilUtc: isoFuture(300) }];
    }
    throw apiErr(500, '<img src=x onerror=window.__y=1>', "error");
  });
  win.currentUserId = "mgr";
  await win.usersRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector('[data-users-unlock="a"]'), "btn");
  win.__doc.querySelector('[data-users-unlock="a"]').click();
  await until(() => !!(win.__doc.querySelector('[data-users-row-error="a"]')?.textContent), "err");
  assert(win.__doc.querySelectorAll("#usersAdminSection img").length === 0, "M-22 no img from error");
  assert(!win.__y, "M-22 no onerror");
}

// --- N3 refresh disabled while unlock in flight ---
{
  let unlockResolve;
  const gate = new Promise((r) => {
    unlockResolve = r;
  });
  const win = boot(async (e) => {
    if (e.method === "GET") {
      return [{ id: "a", username: "a", role: "Operator", isLocked: true, lockedUntilUtc: isoFuture(300) }];
    }
    await gate;
    return null;
  });
  win.currentUserId = "mgr";
  await win.usersRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector('[data-users-unlock="a"]'), "btn");
  win.__doc.querySelector('[data-users-unlock="a"]').click();
  await until(() => win.__doc.getElementById("usersRefreshBtn").disabled, "N3 refresh disabled");
  unlockResolve(null);
  await settle(40);
}

// title/body/refresh copy
{
  const win = boot(async () => []);
  await win.usersRefreshForRole("Manager");
  await until(() => !!section(win), "sec");
  assert(win.__doc.getElementById("usersAdminTitle").textContent === "کاربران", "title");
  assert(
    win.__doc.getElementById("usersAdminBody").textContent === "فهرست حساب‌های پنل و وضعیت قفل ورود آن‌ها.",
    "body",
  );
  assert(win.__doc.getElementById("usersRefreshBtn").textContent === "تازه‌سازی", "refresh");
}

console.log("s51-16-users-selftest: ok");
process.exit(0);
