import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const appJs = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/app.js");
const js = fs.readFileSync(appJs, "utf8");
const startMark = "// --- kiosk passwords UI ---";
const endMark = "// --- end kiosk passwords UI ---";
const start = js.indexOf(startMark);
const end = js.indexOf(endMark, start);
if (start < 0 || end < 0) {
  console.error("s51-17-kioskpw fail: missing kiosk passwords UI block markers in app.js");
  process.exit(2);
}
const block = js.slice(start, end + endMark.length);

function assert(cond, msg) {
  if (!cond) {
    console.error("s51-17-kioskpw fail: " + msg);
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

function boot(handler, opts = {}) {
  const html = `<!DOCTYPE html><html dir="rtl"><body>
  <div id="error" class="hidden"></div>
  <section id="managerPanel" class="panel"></section>
  <div id="cafeSettings"></div>
</body></html>`;
  const dom = new JSDOM(html, { pretendToBeVisual: true, url: "http://panel.test/operator/" });
  const win = dom.window;
  const doc = win.document;
  win.console = console;
  win.setInterval = () => 0;
  win.clearInterval = () => {};
  if (!win.performance?.now) {
    Object.defineProperty(win, "performance", { value: { now: () => Date.now() }, configurable: true });
  }

  const requests = [];
  win.__requests = requests;
  win.__errorEl = () => doc.getElementById("error");
  win.__nativeConfirm = [];
  win.confirm = (...a) => {
    win.__nativeConfirm.push(a);
    return false;
  };

  const storage = { local: {}, session: {} };
  const makeStore = (bag) => ({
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
  });
  Object.defineProperty(win, "localStorage", { value: makeStore(storage.local), configurable: true });
  Object.defineProperty(win, "sessionStorage", { value: makeStore(storage.session), configurable: true });
  win.__storage = storage;
  win.__consoleArgs = [];
  const realWarn = console.warn.bind(console);
  const realLog = console.log.bind(console);
  win.console = {
    ...console,
    log: (...a) => {
      win.__consoleArgs.push(["log", ...a]);
      if (opts.quiet) return;
      realLog(...a);
    },
    warn: (...a) => {
      win.__consoleArgs.push(["warn", ...a]);
      if (opts.quiet) return;
      realWarn(...a);
    },
    error: (...a) => {
      win.__consoleArgs.push(["error", ...a]);
    },
  };

  async function api(path, options = {}) {
    const entry = {
      path,
      method: (options.method || "GET").toUpperCase(),
      body: options.body || null,
      options: { ...options },
    };
    requests.push(entry);
    if (options.signal?.aborted) {
      const e = new win.DOMException("Aborted", "AbortError");
      throw e;
    }
    if (options.signal) {
      await new Promise((resolve, reject) => {
        if (options.signal.aborted) {
          reject(new win.DOMException("Aborted", "AbortError"));
          return;
        }
        const onAbort = () => {
          options.signal.removeEventListener("abort", onAbort);
          reject(new win.DOMException("Aborted", "AbortError"));
        };
        options.signal.addEventListener("abort", onAbort);
        // handler may be slow; resolve immediately to let handler decide
        queueMicrotask(() => {
          // keep abort listener; handler result awaited outside
          resolve();
        });
      }).catch((e) => {
        throw e;
      });
    }
    try {
      return await handler(entry, options);
    } catch (e) {
      if (e && e.__api) {
        const err = new Error(e.message || "");
        err.status = e.status;
        err.code = e.code;
        throw err;
      }
      throw e;
    }
  }

  win.api = api;
  win.showError = (msg) => {
    const el = doc.getElementById("error");
    if (el) {
      el.textContent = msg || "";
      el.classList.toggle("hidden", !msg);
    }
  };

  // Real api() semantics for suppressError when tests want full path — override with thin wrapper matching app.js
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

  vm.createContext(win);
  vm.runInContext(
    `var currentRole = ${JSON.stringify(opts.role || "Manager")};\nvar PENDING_ACTION_TIMEOUT_MS = 15000;\n` + block,
    win,
  );
  win.__doc = doc;
  win.__requests = requests;
  return win;
}

function apiErr(status, message, code) {
  const e = new Error(message);
  e.status = status;
  e.code = code;
  e.__api = true;
  return e;
}

function card(win, role) {
  return win.__doc.querySelector(`[data-kioskpw-role="${role}"]`);
}
function fill(win, role, neu, repeat) {
  const c = card(win, role);
  const n = c.querySelector('[data-kioskpw-field="new"]');
  const r = c.querySelector('[data-kioskpw-field="repeat"]');
  n.value = neu;
  n.dispatchEvent(new win.Event("input", { bubbles: true }));
  r.value = repeat;
  r.dispatchEvent(new win.Event("input", { bubbles: true }));
  return { n, r, c };
}

console.log("s51-17-kioskpw selftest start");

// --- M-01 Operator gating ---
{
  let gets = 0;
  const win = boot(async (e) => {
    if (e.path === "/api/operator/kiosk-credentials" && e.method === "GET") {
      gets++;
      return { managerSet: false, operatorSet: false };
    }
    throw apiErr(500, "unexpected");
  });
  await win.kioskpwRefreshForRole("Operator");
  await settle();
  assert(!win.__doc.getElementById("kioskPasswordsSection"), "M-01 Operator: no section");
  assert(gets === 0, "M-01 Operator: 0 GET");
}

// --- M-02 insert after pll ---
{
  const win = boot(
    async () => ({ managerSet: false, operatorSet: false }),
    { pll: true },
  );
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  const pll = win.__doc.getElementById("pllIpLocksSection");
  const sec = win.__doc.getElementById("kioskPasswordsSection");
  assert(pll.nextElementSibling === sec, "M-02 section after pll");
}

// --- N1/N2 no duplicate GET / no wipe on refresh ---
{
  let gets = 0;
  const win = boot(async (e) => {
    if (e.method === "GET") {
      gets++;
      return { managerSet: false, operatorSet: false };
    }
    throw apiErr(500, "no");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "mount");
  fill(win, "manager", "Abc123", "Abc123");
  const before = card(win, "manager").querySelector('[data-kioskpw-field="new"]').value;
  await win.kioskpwRefreshForRole("Manager");
  await settle(30);
  assert(gets === 1, "N1 only one GET on double refresh, got " + gets);
  assert(
    card(win, "manager").querySelector('[data-kioskpw-field="new"]').value === before,
    "N2 typed value preserved on same-role refresh",
  );
}

// --- M-05 loading state ---
{
  let resolveGet;
  const pending = new Promise((r) => {
    resolveGet = r;
  });
  const win = boot(async (e) => {
    if (e.method === "GET") {
      await pending;
      return { managerSet: false, operatorSet: false };
    }
    throw apiErr(500, "no");
  });
  const p = win.kioskpwRefreshForRole("Manager");
  await settle(20);
  const sec = win.__doc.getElementById("kioskPasswordsSection");
  assert(!!sec, "section while loading");
  assert(!!sec.querySelector("#kioskpwLoading:not(.hidden)"), "M-05 loading visible");
  assert(
    (sec.querySelector("#kioskpwLoading")?.textContent || "").includes("در حال خواندن…"),
    "M-05 loading copy",
  );
  assert(sec.querySelector("#kioskpwCards")?.classList.contains("hidden") !== false, "M-05 cards hidden");
  assert(!card(win, "manager"), "M-05 no cards yet");
  resolveGet();
  await p;
  await until(() => !!card(win, "manager"), "after load");
}

// --- M-06 offline TypeError ---
{
  const win = boot(async () => {
    throw new TypeError("Failed to fetch");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(
    () => (win.__doc.getElementById("kioskpwSectionError")?.textContent || "").includes("سرور در دسترس نیست"),
    "offline",
  );
  assert(
    (win.__doc.getElementById("kioskpwSectionError")?.textContent || "").includes(
      "سرور در دسترس نیست. اتصال را بررسی کنید.",
    ),
    "M-06 offlinePanel",
  );
  assert(!!win.__doc.querySelector(".kioskpw-retry"), "M-06 retry button");
}

// --- M-07 GET 500 readFail + suppressError ---
{
  const win = boot(async () => {
    throw apiErr(500, "Internal Server Error", "error");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(
    () => (win.__doc.getElementById("kioskpwSectionError")?.textContent || "").includes("وضعیت رمزها خوانده نشد"),
    "readFail",
  );
  assert((win.__errorEl().textContent || "") === "", "M-07 #error empty");
}

// --- M-08 retry ---
{
  let n = 0;
  const win = boot(async () => {
    n++;
    if (n === 1) throw new TypeError("Failed to fetch");
    return { managerSet: true, operatorSet: false };
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!win.__doc.querySelector(".kioskpw-retry"), "retry");
  win.__doc.querySelector(".kioskpw-retry").click();
  await until(() => !!card(win, "manager"), "retry success");
  assert(n === 2, "M-08 two GETs");
  assert(
    (card(win, "manager").querySelector("[data-kioskpw-badge]")?.textContent || "").includes("ساخته شده"),
    "M-08 badge",
  );
}

// --- M-09 badges ---
{
  const win = boot(async () => ({ managerSet: true, operatorSet: false }));
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "operator"), "cards");
  const mb = card(win, "manager").querySelector("[data-kioskpw-badge]")?.textContent || "";
  const ob = card(win, "operator").querySelector("[data-kioskpw-badge]")?.textContent || "";
  const mbtn = card(win, "manager").querySelector("[data-kioskpw-save]")?.textContent || "";
  const obtn = card(win, "operator").querySelector("[data-kioskpw-save]")?.textContent || "";
  assert(mb.includes("ساخته شده") && mbtn.includes("عوض کردن رمز"), "M-09 manager set");
  assert(ob.includes("هنوز ساخته نشده") && obtn.includes("ساختن رمز"), "M-09 operator unset");
}

// --- M-10 no timestamps ---
{
  const win = boot(async () => ({
    managerSet: true,
    operatorSet: true,
    managerUpdatedAtUtc: "2026-12-19T10:00:00Z",
    operatorUpdatedAtUtc: "2026-12-19T11:00:00Z",
  }));
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  const t = win.__doc.getElementById("kioskPasswordsSection")?.textContent || "";
  assert(!t.includes("2026-12-19"), "M-10 no timestamp");
  assert(!t.includes("T10:00"), "M-10 no iso");
}

// --- M-11 no current password / no confirm ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: true, operatorSet: false };
    if (e.method === "PUT") return null;
    throw apiErr(500, "x");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  const inputs = card(win, "manager").querySelectorAll("input");
  assert(inputs.length === 2, "M-11 exactly 2 inputs");
  fill(win, "manager", "Abc1234", "Abc1234");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await until(
    () => (card(win, "manager").querySelector("[data-kioskpw-result]")?.textContent || "").includes("ذخیره شد"),
    "saved",
  );
  assert(win.__nativeConfirm.length === 0, "M-11 no confirm");
}

// --- M-12 eye toggle ---
{
  const win = boot(async () => ({ managerSet: false, operatorSet: false }));
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  const input = card(win, "manager").querySelector('[data-kioskpw-field="new"]');
  const eye = card(win, "manager").querySelector('[data-kioskpw-eye="new"]');
  assert(input.type === "password", "eye start password");
  eye.click();
  assert(input.type === "text" && eye.getAttribute("aria-label") === "پنهان کردن رمز", "M-12 show");
  eye.click();
  assert(input.type === "password" && eye.getAttribute("aria-label") === "نمایش رمز", "M-12 hide");
}

// --- M-13 validation order ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: false, operatorSet: false };
    throw apiErr(500, "should not PUT");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "12!", "12!");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await settle();
  assert(
    (card(win, "manager").querySelector('[data-kioskpw-err="new"]')?.textContent || "") ===
      "رمز باید دست‌کم ۶ نویسه باشد.",
    "M-13 tooShort before charset",
  );
  fill(win, "manager", "abc12", "abc12");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await settle();
  assert(
    (card(win, "manager").querySelector('[data-kioskpw-err="new"]')?.textContent || "") ===
      "رمز باید دست‌کم ۶ نویسه باشد.",
    "M-13 five chars too short",
  );
  assert(!win.__requests.some((r) => r.method === "PUT"), "M-13 0 PUT");
}

// --- M-14 reject-only ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: false, operatorSet: false };
    throw apiErr(500, "no put");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", " Abc123 ", " Abc123 ");
  const v1 = card(win, "manager").querySelector('[data-kioskpw-field="new"]').value;
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await settle();
  assert(v1 === " Abc123 ", "M-14 spaces unchanged");
  assert(
    (card(win, "manager").querySelector('[data-kioskpw-err="new"]')?.textContent || "") ===
      "رمز فقط حرف لاتین و رقم می‌پذیرد.",
    "M-14 spaces charset",
  );
  fill(win, "manager", "۱۲۳۴۵۶", "۱۲۳۴۵۶");
  const v2 = card(win, "manager").querySelector('[data-kioskpw-field="new"]').value;
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await settle();
  assert(v2 === "۱۲۳۴۵۶", "M-14 persian digits unchanged");
  assert(
    (card(win, "manager").querySelector('[data-kioskpw-err="new"]')?.textContent || "") ===
      "رمز فقط حرف لاتین و رقم می‌پذیرد.",
    "M-14 persian charset",
  );
  assert(!win.__requests.some((r) => r.method === "PUT"), "M-14 0 PUT");
}

// --- M-15 repeat empty/mismatch ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: false, operatorSet: false };
    throw apiErr(500, "no");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "Abc123", "");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await settle();
  assert(
    (card(win, "manager").querySelector('[data-kioskpw-err="repeat"]')?.textContent || "") ===
      "رمز تازه را دوباره وارد کنید.",
    "M-15 empty repeat",
  );
  fill(win, "manager", "Abc123", "Abc124");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await settle();
  assert(
    (card(win, "manager").querySelector('[data-kioskpw-err="repeat"]')?.textContent || "") ===
      "دو رمز یکی نیستند.",
    "M-15 mismatch",
  );
  assert(!win.__requests.some((r) => r.method === "PUT"), "M-15 0 PUT");
}

// --- M-16 blur mismatch ---
{
  const win = boot(async () => ({ managerSet: false, operatorSet: false }));
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "Abc123", "Abc999");
  card(win, "manager").querySelector('[data-kioskpw-field="repeat"]').dispatchEvent(new win.Event("blur", { bubbles: true }));
  await settle();
  assert(
    (card(win, "manager").querySelector('[data-kioskpw-err="repeat"]')?.textContent || "") ===
      "دو رمز یکی نیستند.",
    "M-16 blur mismatch",
  );
}

// --- M-17 cross-card warn non-blocking ---
{
  let puts = 0;
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: false, operatorSet: false };
    if (e.method === "PUT") {
      puts++;
      return null;
    }
    throw apiErr(500, "x");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "operator"), "cards");
  fill(win, "manager", "Abc123", "Abc123");
  fill(win, "operator", "Abc123", "Abc123");
  await settle();
  assert(
    (card(win, "operator").querySelector("[data-kioskpw-cross]")?.textContent || "").includes(
      "رمز مدیر کیوسک و رمز اپراتور کیوسک باید فرق داشته باشند.",
    ),
    "M-17 warn visible",
  );
  card(win, "operator").querySelector("[data-kioskpw-save]").click();
  await until(() => puts === 1, "put fired");
  assert(puts === 1, "M-17 PUT not blocked");
}

// --- M-18 caps / persian / clear on input ---
{
  const win = boot(async () => ({ managerSet: false, operatorSet: false }));
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "", "");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await settle();
  assert(
    (card(win, "manager").querySelector('[data-kioskpw-err="new"]')?.textContent || "") ===
      "رمز تازه را وارد کنید.",
    "pre error",
  );
  const input = card(win, "manager").querySelector('[data-kioskpw-field="new"]');
  input.value = "a";
  input.dispatchEvent(new win.Event("input", { bubbles: true }));
  assert(
    card(win, "manager").querySelector('[data-kioskpw-err="new"]').classList.contains("hidden"),
    "M-18 clear error on input",
  );
  input.value = "سلام";
  input.dispatchEvent(new win.Event("input", { bubbles: true }));
  assert(
    (card(win, "manager").querySelector("[data-kioskpw-advisory]")?.textContent || "").includes(
      "زبان صفحه‌کلید فارسی است",
    ),
    "M-18 persian hint",
  );
  const kd = new win.KeyboardEvent("keydown", { key: "A", bubbles: true });
  Object.defineProperty(kd, "getModifierState", { value: (n) => n === "CapsLock" });
  input.focus();
  input.dispatchEvent(kd);
  // advisory may be persian still — clear persian chars first
  input.value = "Abc";
  input.dispatchEvent(new win.Event("input", { bubbles: true }));
  input.dispatchEvent(kd);
  assert(
    (card(win, "manager").querySelector("[data-kioskpw-advisory]")?.textContent || "").includes("Caps Lock"),
    "M-18 caps hint",
  );
}

// --- M-19 busy independence + double click ---
{
  let puts = 0;
  let release;
  const gate = new Promise((r) => {
    release = r;
  });
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: false, operatorSet: false };
    if (e.method === "PUT") {
      puts++;
      await gate;
      return null;
    }
    throw apiErr(500, "x");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "operator"), "cards");
  fill(win, "manager", "Abc123", "Abc123");
  const btn = card(win, "manager").querySelector("[data-kioskpw-save]");
  btn.click();
  btn.click();
  await settle(30);
  assert(puts === 1, "M-19 single PUT");
  assert(btn.getAttribute("aria-busy") === "true", "M-19 aria-busy");
  assert(card(win, "manager").querySelector('[data-kioskpw-field="new"]').disabled, "M-19 mgr disabled");
  assert(!card(win, "operator").querySelector('[data-kioskpw-field="new"]').disabled, "M-19 op enabled");
  assert(!card(win, "operator").querySelector("[data-kioskpw-save]").disabled, "M-19 op btn enabled");
  release();
  await until(() => btn.getAttribute("aria-busy") == null, "busy end");
}

// --- M-20 PUT timeout ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: false, operatorSet: false };
    if (e.method === "PUT") {
      await new Promise(() => {});
    }
    throw apiErr(500, "x");
  });
  win.__pendingActionTimeoutMs = 40;
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "Secret1", "Secret1");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await until(
    () =>
      (card(win, "manager").querySelector("[data-kioskpw-result]")?.textContent || "").includes(
        "زمان درخواست تمام شد",
      ),
    "timeout msg",
  );
  assert(
    card(win, "manager").querySelector('[data-kioskpw-field="new"]').value === "Secret1",
    "M-20 inputs kept",
  );
}

// --- M-21 payload keys ---
{
  let body;
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: false, operatorSet: false };
    if (e.method === "PUT") {
      body = e.body;
      return null;
    }
    throw apiErr(500, "x");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "Abc123", "Abc123");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await until(() => !!body, "body");
  const keys = Object.keys(JSON.parse(body)).sort();
  assert(keys.length === 1 && keys[0] === "newPassword", "M-21 keys " + keys.join(","));
}

// --- M-22 success hygiene + B-2 focus after 204 + FU-1 cross-warn clear ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: false, operatorSet: false };
    if (e.method === "PUT") return null;
    throw apiErr(500, "x");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "Abc123", "Abc123");
  fill(win, "operator", "Abc123", "Abc123");
  assert(
    !(card(win, "manager").querySelector("[data-kioskpw-cross]")?.classList.contains("hidden")),
    "FU-1 cross warn visible before save",
  );
  const eye = card(win, "manager").querySelector('[data-kioskpw-eye="new"]');
  eye.click();
  const saveBtn = card(win, "manager").querySelector("[data-kioskpw-save]");
  saveBtn.click();
  await until(
    () => (card(win, "manager").querySelector("[data-kioskpw-result]")?.textContent || "").includes("ذخیره شد"),
    "saved",
  );
  const neu = card(win, "manager").querySelector('[data-kioskpw-field="new"]');
  assert(neu.value === "" && neu.type === "password", "M-22 clear+eye");
  assert(
    (card(win, "manager").querySelector("[data-kioskpw-badge]")?.textContent || "").includes("ساخته شده"),
    "M-22 badge",
  );
  assert(
    (card(win, "manager").querySelector("[data-kioskpw-save]")?.textContent || "").includes("عوض کردن رمز"),
    "M-22 btn",
  );
  assert(!win.__doc.querySelector(".cp-toast"), "M-22 no toast");
  assert(win.__doc.activeElement === saveBtn, "B-2 focus save btn after 204");
  assert(
    card(win, "manager").querySelector("[data-kioskpw-cross]")?.classList.contains("hidden"),
    "FU-1 cross warn cleared after 204",
  );
}

// --- M-23 no secret leak ---
{
  const win = boot(
    async (e) => {
      if (e.method === "GET") return { managerSet: false, operatorSet: false };
      if (e.method === "PUT") throw apiErr(500, "Internal Server Error");
      throw apiErr(500, "x");
    },
    { quiet: true },
  );
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "Secret99", "Secret99");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await until(
    () => (card(win, "manager").querySelector("[data-kioskpw-result]")?.textContent || "").includes("کار انجام نشد"),
    "err",
  );
  const blob =
    JSON.stringify(win.__storage) +
    JSON.stringify(win.__consoleArgs) +
    win.__requests.map((r) => r.path + (r.body || "")).join("|");
  // body intentionally contains password in JSON for PUT — exclude request body check for newPassword value presence in path/storage/console only
  const leakSurfaces =
    JSON.stringify(win.__storage) +
    win.__consoleArgs.map((a) => a.slice(1).join(" ")).join("|") +
    win.__requests.map((r) => r.path).join("|");
  assert(!leakSurfaces.includes("Secret99"), "M-23 no leak in storage/console/url");
}

function assertForbiddenBannerVisible(win, label) {
  const errHost = win.__doc.getElementById("kioskpwSectionError");
  assert(!!errHost, label + ": errHost present");
  assert(!errHost.classList.contains("hidden"), label + ": errHost not hidden");
  assert(errHost.getAttribute("role") === "alert", label + ": errHost role=alert");
  assert(
    (errHost.textContent || "").includes(win.KIOSKPW_COPY.role),
    label + ": role copy visible",
  );
}

// --- B-1 / M-03 PUT 403 wipe & visible forbidden banner ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: false, operatorSet: false };
    if (e.method === "PUT") throw apiErr(403, "فقط مدیر یا مالک مجاز است.", "forbidden");
    throw apiErr(500, "x");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "Secret99", "Secret99");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await until(
    () =>
      (win.__doc.getElementById("kioskPasswordsSection")?.textContent || "").includes(
        "فقط مدیر یا مالک می‌تواند رمزهای کیوسک را بسازد یا عوض کند.",
      ),
    "403 role",
  );
  assert(!card(win, "manager"), "M-03 cards removed");
  assert(!win.__doc.querySelector(".kioskpw-retry"), "M-03 no retry");
  assert(!win.__doc.querySelector('input[data-kioskpw-field="new"]'), "M-03 inputs gone");
  assertForbiddenBannerVisible(win, "B-1 PUT 403");
}

// --- B-1 GET 403 visible forbidden banner ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") throw apiErr(403, "فقط مدیر یا مالک مجاز است.", "forbidden");
    throw apiErr(500, "x");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(
    () =>
      (win.__doc.getElementById("kioskpwSectionError")?.textContent || "").includes(
        "فقط مدیر یا مالک می‌تواند رمزهای کیوسک را بسازد یا عوض کند.",
      ),
    "GET 403 role",
  );
  assertForbiddenBannerVisible(win, "B-1 GET 403");
  assert(!win.__doc.querySelector(".kioskpw-retry"), "B-1 GET 403 no retry");
}

{
  const win = boot(async () => ({ managerSet: false, operatorSet: false }));
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "Secret99", "Secret99");
  await win.kioskpwRefreshForRole("Operator");
  await settle();
  assert(!win.__doc.getElementById("kioskPasswordsSection"), "M-04 section removed");
}

// --- M-24 must_differ under new + B-2 focus after 400 ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: true, operatorSet: true };
    if (e.method === "PUT") {
      throw apiErr(400, "رمز مدیر کیوسک و رمز اپراتور کیوسک باید فرق داشته باشند.", "kiosk_passwords_must_differ");
    }
    throw apiErr(500, "x");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "operator"), "cards");
  fill(win, "operator", "SamePw1", "SamePw1");
  card(win, "operator").querySelector("[data-kioskpw-save]").click();
  await until(
    () =>
      (card(win, "operator").querySelector('[data-kioskpw-err="new"]')?.textContent || "").includes(
        "باید فرق داشته باشند",
      ),
    "must differ",
  );
  const newInput = card(win, "operator").querySelector('[data-kioskpw-field="new"]');
  assert(newInput.value === "SamePw1", "M-24 keep input");
  assert(win.__doc.activeElement === newInput, "B-2 focus new input after must_differ");
}

// --- M-25 english 400 ---
{
  const win = boot(
    async (e) => {
      if (e.method === "GET") return { managerSet: false, operatorSet: false };
      if (e.method === "PUT") throw apiErr(400, "bad format", "invalid_password");
      throw apiErr(500, "x");
    },
    { quiet: true },
  );
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "Abc123", "Abc123");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await until(() => {
    const t = card(win, "manager").querySelector('[data-kioskpw-err="new"]')?.textContent || "";
    return t.length > 0;
  }, "format err");
  const t = card(win, "manager").querySelector('[data-kioskpw-err="new"]')?.textContent || "";
  assert(!t.includes("bad format"), "M-25 no english");
  assert(t.includes("کار انجام نشد") || t.includes("رمز"), "M-25 persian fallback");
}

// --- M-26 500 english + #error ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: false, operatorSet: false };
    if (e.method === "PUT") throw apiErr(500, "Internal Server Error");
    throw apiErr(500, "x");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "Abc123", "Abc123");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await until(
    () =>
      (card(win, "manager").querySelector("[data-kioskpw-result]")?.textContent || "").includes(
        "کار انجام نشد. دوباره تلاش کنید.",
      ),
    "generic",
  );
  assert((win.__errorEl().textContent || "") === "", "M-26 #error empty");
  assert(
    !(card(win, "manager").querySelector("[data-kioskpw-result]")?.textContent || "").includes("Internal"),
    "M-26 no english",
  );
}

// --- M-27 badge/inputs on fail ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: false, operatorSet: false };
    if (e.method === "PUT") throw apiErr(500, "Internal Server Error");
    throw apiErr(500, "x");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "operator"), "cards");
  fill(win, "operator", "Abc123", "Abc123");
  card(win, "operator").querySelector("[data-kioskpw-save]").click();
  await until(
    () => (card(win, "operator").querySelector("[data-kioskpw-result]")?.textContent || "").length > 0,
    "err",
  );
  assert(
    (card(win, "operator").querySelector("[data-kioskpw-badge]")?.textContent || "").includes("هنوز ساخته نشده"),
    "M-27 badge unchanged",
  );
  assert(card(win, "operator").querySelector('[data-kioskpw-field="new"]').value === "Abc123", "M-27 inputs kept");
}

// --- M-28 XSS textContent ---
{
  const win = boot(async (e) => {
    if (e.method === "GET") return { managerSet: false, operatorSet: false };
    if (e.method === "PUT") {
      throw apiErr(400, 'خطا <img src=x onerror="window.__x=1">', "invalid_password");
    }
    throw apiErr(500, "x");
  });
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  fill(win, "manager", "Abc123", "Abc123");
  card(win, "manager").querySelector("[data-kioskpw-save]").click();
  await until(() => {
    const t = card(win, "manager").querySelector('[data-kioskpw-err="new"]')?.textContent || "";
    return t.includes("خطا");
  }, "xss text");
  assert(!card(win, "manager").querySelector("img"), "M-28 no img");
  assert(win.__x !== 1, "M-28 no onerror");
}

// --- N3 GET AbortError → offlinePanel ---
{
  const win = boot(async () => {
    await new Promise(() => {});
  });
  win.__pendingActionTimeoutMs = 40;
  await win.kioskpwRefreshForRole("Manager");
  await until(
    () =>
      (win.__doc.getElementById("kioskpwSectionError")?.textContent || "").includes(
        "سرور در دسترس نیست. اتصال را بررسی کنید.",
      ),
    "N3 get abort offline",
  );
  assert(!!win.__doc.querySelector(".kioskpw-retry"), "N3 retry on get abort");
}

// --- chip row absent / no current password labels ---
{
  const win = boot(async () => ({ managerSet: false, operatorSet: false }));
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  const t = win.__doc.getElementById("kioskPasswordsSection")?.textContent || "";
  assert(!t.includes("کاربران") || t.indexOf("رمزهای کیوسک") >= 0, "section title present");
  // Q4: no chip row — «کاربران» as nav chip absent; title section ok
  assert(!win.__doc.querySelector(".kioskpw-chip, [data-kioskpw-chip]"), "Q4 no chip");
  assert(!t.includes("رمز فعلی"), "no current password label");
}

// --- FU-2 aria-describedby ids resolve ---
{
  const win = boot(async () => ({ managerSet: false, operatorSet: false }));
  await win.kioskpwRefreshForRole("Manager");
  await until(() => !!card(win, "manager"), "cards");
  const inputs = win.__doc.querySelectorAll("#kioskPasswordsSection input[data-kioskpw-field]");
  assert(inputs.length === 4, "FU-2 four password inputs");
  inputs.forEach((inp) => {
    const ids = (inp.getAttribute("aria-describedby") || "").trim().split(/\s+/).filter(Boolean);
    assert(ids.length > 0, "FU-2 aria-describedby present on " + inp.id);
    ids.forEach((id) => {
      assert(!!win.__doc.getElementById(id), "FU-2 describedby id resolves: " + id);
    });
  });
}

console.log("s51-17-kioskpw-selftest: ok");
