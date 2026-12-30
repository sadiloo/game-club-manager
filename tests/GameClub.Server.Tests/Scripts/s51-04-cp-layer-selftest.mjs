import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const cpPath = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/cp-layer.js");
const cpCode = fs.readFileSync(cpPath, "utf8");

function assert(cond, msg) {
  if (!cond) {
    console.error("s51-04-cp-layer fail: " + msg);
    process.exit(1);
  }
}
function settle(ms = 0) {
  return new Promise((r) => setTimeout(r, ms));
}

function loadLayer(win) {
  win.atob = (s) => Buffer.from(s, "base64").toString("binary");
  win.Buffer = Buffer;
  win.scrollTo = () => {};
  win.module = { exports: {} };
  win.exports = {};
  vm.createContext(win);
  vm.runInContext(cpCode, win);
  return win.module.exports;
}

const html = `<!DOCTYPE html><html dir="rtl"><body>
<button id="opener">open</button>
<div id="app"><p id="error"></p><div id="content">page</div></div>
<div id="cpLayerRoot"></div>
</body></html>`;

// --- XSS + confirm cancel/esc/scrim + danger focus + toast ---
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const hostile = '<img src=x onerror=window.__x=1>';
  win.__x = 0;
  const p = api.cpConfirm({
    title: hostile,
    body: '"><script>',
    confirmLabel: "تأیید",
    cancelLabel: "انصراف",
    tone: "danger",
  });
  await settle(10);
  assert(win.document.activeElement?.getAttribute("data-cp") === "cancel", "M-FOCUS-DANGER-PRIMARY");
  assert(!win.document.querySelector("img"), "M-XSS no img");
  assert(!win.document.querySelector("script"), "M-XSS no script");
  assert(win.document.querySelector(".cp-title")?.textContent === hostile, "M-XSS literal title");
  assert(win.__x === 0, "M-XSS no onerror");
  win.document.querySelector('[data-cp="cancel"]').click();
  const ok = await p;
  assert(ok === false, "cancel resolves false");
}

// Esc cancel
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  let requests = 0;
  const p = api.cpConfirm({
    title: "t",
    confirmLabel: "ok",
    tone: "danger",
    onConfirm: async () => {
      requests++;
    },
  });
  await settle(10);
  win.document.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Escape", bubbles: true }));
  await settle(10);
  const ok = await p;
  assert(ok === false && requests === 0, "M-ESC-NOOP");
}

// Enter on danger cancel focus → cancel
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  let requests = 0;
  const p = api.cpConfirm({
    title: "t",
    confirmLabel: "خروج اجباری",
    tone: "danger",
    onConfirm: async () => {
      requests++;
    },
  });
  await settle(10);
  const cancel = win.document.querySelector('[data-cp="cancel"]');
  cancel.focus();
  cancel.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Enter", bubbles: true }));
  // also click path via key handler on document
  win.document.dispatchEvent(
    new win.KeyboardEvent("keydown", { key: "Enter", bubbles: true, target: cancel })
  );
  // simulate Enter activating focused cancel
  cancel.click();
  await settle(10);
  const ok = await p;
  assert(ok === false && requests === 0, "M-ENTER-DANGER-CONFIRMS");
}

// Busy double + aria + timeout + busy close paths
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  win.__pendingActionTimeoutMs = 50;
  const api = loadLayer(win);
  let calls = 0;
  let release;
  const gate = new Promise((r) => {
    release = r;
  });
  const p = api.cpConfirm({
    title: "busy",
    confirmLabel: "go",
    tone: "default",
    onConfirm: async () => {
      calls++;
      await gate;
    },
  });
  await settle(10);
  const primary = win.document.querySelector('[data-cp="primary"]');
  primary.click();
  primary.click();
  await settle(10);
  assert(primary.getAttribute("aria-busy") === "true", "M-BUSY-ARIA");
  assert(calls === 1, "M-BUSY-DOUBLE");
  // cancel / Esc / scrim / close while busy ignored — layer must stay open AND stay busy
  const titleBefore = win.document.querySelector(".cp-title")?.textContent;
  win.document.querySelector('[data-cp="cancel"]').click();
  win.document.querySelector('[data-cp="close"]')?.click();
  win.document.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Escape", bubbles: true }));
  win.document.querySelector(".cp-scrim")?.click();
  assert(!!win.document.querySelector(".cp-panel:not(.hidden)"), "M-BUSY-CLOSE-PATHS open");
  assert(win.document.querySelector(".cp-title")?.textContent === titleBefore, "M-BUSY-CLOSE-PATHS same layer");
  assert(primary.getAttribute("aria-busy") === "true", "still busy after cancel attempts");
  assert(calls === 1, "no second submit while busy-close attempted");
  await settle(60);
  assert(
    win.document.querySelector('[data-cp="server-error"]')?.textContent ===
      "زمان درخواست تمام شد؛ دوباره تلاش کنید.",
    "M-BUSY-TIMEOUT msg"
  );
  assert(primary.getAttribute("aria-busy") !== "true", "M-BUSY-TIMEOUT ended");
  release();
  await settle(20);
}

// Toast lifetime / replace / a11y / no history / N6
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const len0 = win.history.length;
  api.cpToast({ tone: "success", text: "ok1" });
  assert(win.history.length === len0, "M-TOAST-HISTORY");
  const t1 = win.document.querySelector(".cp-toast");
  assert(t1.getAttribute("role") === "status" && t1.getAttribute("aria-live") === "polite", "toast a11y");
  await settle(4100);
  assert(!win.document.querySelector(".cp-toast"), "M-TOAST-LIFETIME success gone");
  api.cpToast({ tone: "error", text: '<img src=x onerror=window.__t=1>' });
  assert(win.document.querySelectorAll(".cp-toast").length === 1, "M-TOAST-REPLACE");
  assert(!win.document.querySelector(".cp-toast img"), "toast xss");
  await settle(100);
  assert(!!win.document.querySelector(".cp-toast"), "error sticky short");
  await settle(10000);
  assert(!!win.document.querySelector(".cp-toast"), "error sticky 10s");
  // N6: subsequent user action (opening a layer) dismisses sticky error
  const pDismiss = api.cpConfirm({ title: "x", confirmLabel: "y", cancelLabel: "انصراف" });
  await settle(10);
  assert(!win.document.querySelector(".cp-toast"), "N6 dismiss on user action");
  win.document.querySelector('[data-cp="cancel"]').click();
  await pDismiss;
}

// One layer queue
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const p1 = api.cpConfirm({ title: "first", confirmLabel: "a", cancelLabel: "انصراف" });
  await settle(5);
  const p2 = api.cpAlert({ title: "second", tone: "info" });
  await settle(5);
  assert(win.document.querySelectorAll('[role="dialog"], [role="alertdialog"]').length === 1, "M-ONE-LAYER-QUEUE one");
  assert(win.document.querySelector(".cp-title")?.textContent === "first", "first visible");
  win.document.querySelector('[data-cp="cancel"]').click();
  await p1;
  await settle(30);
  assert(win.document.querySelector(".cp-title")?.textContent === "second", "queued opens");
  win.document.querySelector('[data-cp="primary"]').click();
  await p2;
}

// Alert focus بستن
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const p = api.cpAlert({ title: "کد جفت‌سازی", body: "b", codeText: "1234", tone: "info" });
  await settle(10);
  assert(win.document.activeElement?.getAttribute("data-cp") === "primary", "M-FOCUS-ALERT-OK");
  assert(win.document.querySelector(".cp-code")?.getAttribute("dir") === "ltr", "code ltr");
  win.document.querySelector('[data-cp="primary"]').click();
  await p;
}

// normalizeLayerError / English
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  assert(api.normalizeLayerError("hello world") === "کار انجام نشد. دوباره تلاش کنید.", "M-ERR-ENGLISH");
  assert(api.normalizeLayerError("ایستگاه آزاد نیست (کد: x)") === "ایستگاه آزاد نیست (کد: x)", "M-ERR-PERSIAN-PASS");
}

// Server error stays open
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const p = api.cpConfirm({
    title: "err",
    confirmLabel: "go",
    onConfirm: async () => {
      const e = new Error("خطای آزمایشی");
      e.code = "x";
      throw e;
    },
  });
  await settle(10);
  win.document.querySelector('[data-cp="primary"]').click();
  await settle(20);
  assert(!!win.document.querySelector(".cp-panel:not(.hidden)"), "M-ERR-STAY-OPEN");
  assert(
    win.document.querySelector('[data-cp="server-error"]')?.textContent === "خطای آزمایشی",
    "M-ERR-IN-LAYER"
  );
  win.document.querySelector('[data-cp="cancel"]').click();
  await p;
}

// Key listener stack: open/close 3x → exactly one keydown registration
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  let keydownAdds = 0;
  const origAdd = win.document.addEventListener.bind(win.document);
  win.document.addEventListener = function (type, listener, opts) {
    if (type === "keydown") keydownAdds++;
    return origAdd(type, listener, opts);
  };
  const api = loadLayer(win);
  for (let i = 0; i < 3; i++) {
    const p = api.cpForm({
      title: "f" + i,
      confirmLabel: "go",
      fields: [{ kind: "checkbox", name: "c", label: "c", value: false }],
    });
    await settle(5);
    win.document.querySelector('[data-cp="cancel"]').click();
    await p;
  }
  assert(keydownAdds === 1, "M-KEY-LISTENER-STACK adds=" + keydownAdds);
  let calls = 0;
  let release;
  const gate = new Promise((r) => (release = r));
  const p = api.cpConfirm({
    title: "once",
    confirmLabel: "go",
    tone: "danger",
    onConfirm: async () => {
      calls++;
      await gate;
    },
  });
  await settle(10);
  const primary = win.document.querySelector('[data-cp="primary"]');
  primary.focus();
  primary.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Enter", bubbles: true }));
  await settle(10);
  assert(calls === 1, "M-KEY-LISTENER-STACK one request");
  release();
  await p;
}


// Scrim on confirm is no-op (M-57)
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  let resolved = null;
  const p = api.cpConfirm({ title: "s", confirmLabel: "ok", cancelLabel: "انصراف" });
  p.then((v) => {
    resolved = v;
  });
  await settle(10);
  win.document.querySelector(".cp-scrim").click();
  await settle(20);
  assert(win.document.querySelector(".cp-panel:not(.hidden)"), "M-SCRIM-NOCLOSE stays open");
  assert(resolved === null, "M-SCRIM-NOCLOSE no resolve");
  win.document.querySelector('[data-cp="cancel"]').click();
  await settle(20);
  assert((await p) === false, "M-SCRIM-NOCLOSE cancel");
}

// Toast replace strong
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  api.cpToast({ tone: "info", text: "one" });
  api.cpToast({ tone: "info", text: "two" });
  assert(win.document.querySelectorAll(".cp-toast").length === 1, "toast one");
  assert(win.document.querySelector(".cp-toast").textContent === "two", "M-TOAST-REPLACE text");
}

// Alert focus
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const p = api.cpAlert({ title: "a", okLabel: "بستن", tone: "info" });
  await settle(10);
  assert(win.document.activeElement?.getAttribute("data-cp") === "primary", "M-FOCUS-ALERT-OK2");
  win.document.querySelector('[data-cp="primary"]').click();
  await p;
}

// Stubs no history
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const len0 = win.history.length;
  await api.cpPrompt();
  await api.cpPick();
  assert(win.history.length === len0, "M-N8 stubs no hist");
}

// Pair stays 10s
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const p = api.cpAlert({ title: "کد جفت‌سازی", tone: "info", okLabel: "بستن" });
  await settle(10050);
  assert(!!win.document.querySelector(".cp-panel:not(.hidden)"), "M-PAIR-STAYS");
  win.document.querySelector('[data-cp="primary"]').click();
  await p;
}

// Enter on F4 radio submits
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  let posts = 0;
  const p = api.cpForm({
    title: "f",
    confirmLabel: "go",
    fields: [{ kind: "radios", name: "t", items: [{ id: "1", title: "One", subtitle: "1" }] }],
    onSubmit: async () => {
      posts++;
    },
  });
  await settle(10);
  const radio = win.document.querySelector('input[type="radio"]');
  radio.checked = true;
  radio.dispatchEvent(new win.Event("change", { bubbles: true }));
  radio.focus();
  radio.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Enter", bubbles: true }));
  await settle(20);
  assert(posts === 1, "M-ENTER-FIELD-SUBMIT");
  await p.catch(() => {});
}

// Focus restore on cancel
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const opener = win.document.getElementById("opener");
  opener.focus();
  const p = api.cpConfirm({ title: "t", confirmLabel: "ok", cancelLabel: "انصراف" });
  await settle(10);
  win.document.querySelector('[data-cp="cancel"]').click();
  await p;
  await settle(10);
  assert(win.document.activeElement === opener, "M-FOCUS-RESTORE");
}

// Enter on close × cancels (does not activate primary) — C3/C5
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  let requests = 0;
  const p = api.cpConfirm({
    title: "close-enter",
    confirmLabel: "go",
    cancelLabel: "انصراف",
    tone: "default",
    onConfirm: async () => {
      requests++;
    },
  });
  await settle(10);
  const closeBtn = win.document.querySelector('[data-cp="close"]');
  assert(!!closeBtn, "close button present");
  closeBtn.focus();
  closeBtn.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Enter", bubbles: true }));
  await settle(20);
  const ok = await p;
  assert(ok === false && requests === 0, "Enter on close cancels, no primary");
  assert(!win.document.querySelector(".cp-panel:not(.hidden)"), "layer closed by Enter on ×");
}

// Enter on close × on danger confirm also cancels
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  let requests = 0;
  const p = api.cpConfirm({
    title: "danger-close",
    confirmLabel: "خطر",
    tone: "danger",
    onConfirm: async () => {
      requests++;
    },
  });
  await settle(10);
  const closeBtn = win.document.querySelector('[data-cp="close"]');
  closeBtn.focus();
  closeBtn.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Enter", bubbles: true }));
  await settle(20);
  const ok = await p;
  assert(ok === false && requests === 0, "Enter on × danger cancels");
}

// cpConfirm timeout must NOT resolve true while sheet stays open (C6)
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  win.__pendingActionTimeoutMs = 40;
  const api = loadLayer(win);
  let release;
  const gate = new Promise((r) => {
    release = r;
  });
  let settled = null;
  const p = api.cpConfirm({
    title: "timeout-resolve",
    confirmLabel: "go",
    onConfirm: async () => {
      await gate;
    },
  });
  p.then(
    (v) => {
      settled = v;
    },
    () => {
      settled = "rejected";
    }
  );
  await settle(10);
  win.document.querySelector('[data-cp="primary"]').click();
  await settle(80);
  assert(!!win.document.querySelector(".cp-panel:not(.hidden)"), "sheet open after timeout");
  assert(
    win.document.querySelector('[data-cp="server-error"]')?.textContent ===
      "زمان درخواست تمام شد؛ دوباره تلاش کنید.",
    "timeout msg in layer"
  );
  assert(settled === null, "cpConfirm must not resolve true on timeout while open");
  // late completion must still not resolve true
  release();
  await settle(30);
  assert(settled === null, "late success after timeout does not resolve true");
  assert(!!win.document.querySelector(".cp-panel:not(.hidden)"), "still open after late success");
  win.document.querySelector('[data-cp="cancel"]').click();
  await settle(20);
  const ok = await p;
  assert(ok === false && settled === false, "later cancel resolves false");
}

// M-FOCUS-TRAP: Tab / Shift+Tab cycle + setPageInert
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const p = api.cpConfirm({
    title: "trap",
    confirmLabel: "ok",
    cancelLabel: "انصراف",
    tone: "default",
  });
  await settle(10);
  const app = win.document.getElementById("app");
  assert(app.inert === true, "M-FOCUS-TRAP #app.inert while open");
  const closeBtn = win.document.querySelector('[data-cp="close"]');
  const primary = win.document.querySelector('[data-cp="primary"]');
  const cancel = win.document.querySelector('[data-cp="cancel"]');
  // Force offsetParent so trapFocus's visibility filter includes them
  for (const b of [closeBtn, primary, cancel]) {
    Object.defineProperty(b, "offsetParent", { configurable: true, get: () => win.document.body });
  }
  // Tab from last → first
  cancel.focus();
  cancel.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Tab", bubbles: true }));
  await settle(5);
  assert(win.document.activeElement === closeBtn, "M-FOCUS-TRAP Tab wraps to close");
  // Shift+Tab from first → last
  closeBtn.focus();
  closeBtn.dispatchEvent(
    new win.KeyboardEvent("keydown", { key: "Tab", bubbles: true, shiftKey: true })
  );
  await settle(5);
  assert(win.document.activeElement === cancel, "M-FOCUS-TRAP Shift+Tab wraps to cancel");
  cancel.click();
  await p;
  await settle(10);
  assert(app.inert === false, "M-FOCUS-TRAP #app.inert false on close");
}

// AC-7 (ADJ-4 fixture a): #login + #app get inert while open; both cleared on close
{
  const withLogin = `<!DOCTYPE html><html dir="rtl"><body>
<button id="opener">open</button>
<div id="login">login</div>
<div id="app"><p id="error"></p><div id="content">page</div></div>
</body></html>`;
  const dom = new JSDOM(withLogin, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const p = api.cpConfirm({
    title: "ac7-login-app",
    confirmLabel: "ok",
    cancelLabel: "انصراف",
  });
  await settle(10);
  const login = win.document.getElementById("login");
  const app = win.document.getElementById("app");
  assert(login.inert === true, "AC-7a #login.inert while open");
  assert(login.getAttribute("aria-hidden") === "true", "AC-7a #login aria-hidden while open");
  assert(app.inert === true, "AC-7a #app.inert while open");
  assert(app.getAttribute("aria-hidden") === "true", "AC-7a #app aria-hidden while open");
  assert(win.document.body.inert !== true, "AC-7a body not inert");
  win.document.querySelector('[data-cp="cancel"]').click();
  await p;
  await settle(10);
  assert(login.inert === false, "AC-7a #login.inert cleared on close");
  assert(login.getAttribute("aria-hidden") == null, "AC-7a #login aria-hidden cleared");
  assert(app.inert === false, "AC-7a #app.inert cleared on close");
  assert(app.getAttribute("aria-hidden") == null, "AC-7a #app aria-hidden cleared");
}

// AC-7 (ADJ-4 fixture b): #app without #login → no throw, #app inert, cleared on close
{
  const appOnly = `<!DOCTYPE html><html dir="rtl"><body>
<button id="opener">open</button>
<div id="app"><div id="content">page</div></div>
</body></html>`;
  const dom = new JSDOM(appOnly, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  let threw = false;
  let p;
  try {
    p = api.cpConfirm({
      title: "ac7-app-only",
      confirmLabel: "ok",
      cancelLabel: "انصراف",
    });
  } catch (_) {
    threw = true;
  }
  assert(!threw, "AC-7b no throw without #login");
  await settle(10);
  const app = win.document.getElementById("app");
  assert(app.inert === true, "AC-7b #app.inert while open");
  assert(app.getAttribute("aria-hidden") === "true", "AC-7b #app aria-hidden while open");
  assert(win.document.body.inert !== true, "AC-7b body not inert");
  win.document.querySelector('[data-cp="cancel"]').click();
  await p;
  await settle(10);
  assert(app.inert === false, "AC-7b #app.inert cleared on close");
  assert(app.getAttribute("aria-hidden") == null, "AC-7b #app aria-hidden cleared");
}

// AC-7 (ADJ-4 fixture c): no #app → body and #cpLayerRoot never inert/aria-hidden (open + after close)
{
  const bare = `<!DOCTYPE html><html dir="rtl"><body>
<button id="opener">open</button>
</body></html>`;
  const dom = new JSDOM(bare, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const p = api.cpConfirm({
    title: "ac7-no-app",
    confirmLabel: "ok",
    cancelLabel: "انصراف",
  });
  await settle(10);
  const body = win.document.body;
  const root = win.document.getElementById("cpLayerRoot");
  assert(!!root, "AC-7 root created");
  assert(body.inert !== true, "AC-7 body not inert while open got inert=" + body.inert);
  assert(
    body.getAttribute("aria-hidden") !== "true",
    "AC-7 body not aria-hidden while open got " + body.getAttribute("aria-hidden")
  );
  assert(root.inert !== true, "AC-7 #cpLayerRoot not inert while open");
  assert(
    root.getAttribute("aria-hidden") !== "true",
    "AC-7 #cpLayerRoot not aria-hidden while open"
  );
  win.document.querySelector('[data-cp="cancel"]').click();
  await p;
  await settle(10);
  assert(body.inert !== true, "AC-7 body not inert after close");
  assert(
    body.getAttribute("aria-hidden") !== "true",
    "AC-7 body not aria-hidden after close"
  );
  assert(root.inert !== true, "AC-7 #cpLayerRoot not inert after close");
  assert(
    root.getAttribute("aria-hidden") !== "true",
    "AC-7 #cpLayerRoot not aria-hidden after close"
  );
}

// AC-3: cpConfirm without onConfirm — primary→true; cancel/Esc/scrim/×→false; once; focus; inert cleared
async function assertNoCbResolve(closeHow, expectTrue) {
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const opener = win.document.getElementById("opener");
  opener.focus();
  let resolveCount = 0;
  let lastVal = null;
  const p = api.cpConfirm({
    title: "nocb-" + closeHow,
    confirmLabel: "ok",
    cancelLabel: "انصراف",
  });
  p.then((v) => {
    resolveCount++;
    lastVal = v;
  });
  await settle(10);
  if (closeHow === "primary") {
    win.document.querySelector('[data-cp="primary"]').click();
  } else if (closeHow === "cancel") {
    win.document.querySelector('[data-cp="cancel"]').click();
  } else if (closeHow === "Escape") {
    win.document.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Escape", bubbles: true }));
  } else if (closeHow === "scrim") {
    win.document.querySelector(".cp-scrim").click();
  } else if (closeHow === "close") {
    win.document.querySelector('[data-cp="close"]').click();
  }
  const ok = await p;
  await settle(20);
  assert(ok === expectTrue, "AC-3 " + closeHow + " resolve got " + ok);
  assert(resolveCount === 1, "AC-3 " + closeHow + " resolves once got " + resolveCount);
  assert(lastVal === expectTrue, "AC-3 " + closeHow + " then-val");
  assert(win.document.activeElement === opener, "AC-3 " + closeHow + " focus restore");
  assert(win.document.getElementById("app").inert === false, "AC-3 " + closeHow + " inert cleared");
  assert(!win.document.querySelector(".cp-panel:not(.hidden)"), "AC-3 " + closeHow + " closed");
}
await assertNoCbResolve("primary", true);
await assertNoCbResolve("cancel", false);
await assertNoCbResolve("Escape", false);
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  let resolved = null;
  const p = api.cpConfirm({ title: "scrim-noop", confirmLabel: "go", cancelLabel: "انصراف" });
  p.then((v) => {
    resolved = v;
  });
  await settle(20);
  win.document.querySelector(".cp-scrim").click();
  await settle(20);
  assert(win.document.querySelector(".cp-panel:not(.hidden)"), "confirm scrim noop stays open");
  assert(resolved === null, "confirm scrim noop does not resolve");
  win.document.querySelector('[data-cp="cancel"]').click();
  await settle(20);
  assert((await p) === false, "confirm scrim noop cancel resolves false");
}
await assertNoCbResolve("close", false);

// AC-5 (ADJ-3): AbortError → exact TIMEOUT_MSG; plain Error shows distinct Persian raw
// (English raw would be rewritten by normalizeLayerError → FALLBACK_ERR; use Persian so
// the control asserts the pre-normalize message and still kills A-ABORT-MAP "always map".)
{
  const TIMEOUT_MSG = "زمان درخواست تمام شد؛ دوباره تلاش کنید.";
  const RAW_ABORT = "خطای خام آزمایش";
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  win.__pendingActionTimeoutMs = 5000;
  const api = loadLayer(win);
  let unhandled = 0;
  win.addEventListener("unhandledrejection", () => {
    unhandled++;
  });
  const p = api.cpConfirm({
    title: "ac5-abort",
    confirmLabel: "go",
    cancelLabel: "انصراف",
    onConfirm: async () => {
      const err = new Error(RAW_ABORT);
      err.name = "AbortError";
      throw err;
    },
  });
  await settle(10);
  win.document.querySelector('[data-cp="primary"]').click();
  await settle(40);
  assert(!!win.document.querySelector(".cp-panel:not(.hidden)"), "AC-5 stay open");
  assert(
    win.document.querySelector('[data-cp="server-error"]')?.textContent === TIMEOUT_MSG,
    "AC-5 AbortError maps to TIMEOUT_MSG got " +
      (win.document.querySelector('[data-cp="server-error"]')?.textContent || "")
  );
  assert(
    win.document.querySelector('[data-cp="primary"]')?.getAttribute("aria-busy") !== "true",
    "AC-5 busy cleared"
  );
  assert(unhandled === 0, "AC-5 no unhandled rejection");
  win.document.querySelector('[data-cp="cancel"]').click();
  await settle(20);
  const ok = await p;
  assert(ok === false, "AC-5 later cancel false");
}
{
  const RAW_ABORT = "خطای خام آزمایش";
  const TIMEOUT_MSG = "زمان درخواست تمام شد؛ دوباره تلاش کنید.";
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  win.__pendingActionTimeoutMs = 5000;
  const api = loadLayer(win);
  const p = api.cpConfirm({
    title: "ac5-plain",
    confirmLabel: "go",
    cancelLabel: "انصراف",
    onConfirm: async () => {
      const err = new Error(RAW_ABORT);
      err.name = "Error";
      throw err;
    },
  });
  await settle(10);
  win.document.querySelector('[data-cp="primary"]').click();
  await settle(40);
  const shown = win.document.querySelector('[data-cp="server-error"]')?.textContent || "";
  assert(shown === RAW_ABORT, "AC-5 control plain Error shows raw got " + shown);
  assert(shown !== TIMEOUT_MSG, "AC-5 control not TIMEOUT_MSG (kills always-map)");
  assert(!!win.document.querySelector(".cp-panel:not(.hidden)"), "AC-5 control stay open");
  win.document.querySelector('[data-cp="cancel"]').click();
  await p;
}

// M-SCROLL-LOCK: body overflow hidden + scrollY restore
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  win.scrollY = 240;
  const api = loadLayer(win);
  let scrolledTo = null;
  win.scrollTo = (x, y) => {
    scrolledTo = typeof x === "object" ? x.top : y;
    win.scrollY = scrolledTo;
  };
  const p = api.cpConfirm({ title: "scroll", confirmLabel: "ok", cancelLabel: "انصراف" });
  await settle(10);
  assert(win.document.body.style.overflow === "hidden", "M-SCROLL-LOCK body locked");
  assert(win.document.documentElement.style.overflow === "hidden", "M-SCROLL-LOCK html locked");
  win.document.querySelector('[data-cp="cancel"]').click();
  await p;
  await settle(20);
  assert(win.document.body.style.overflow === "", "M-SCROLL-LOCK unlocked");
  assert(scrolledTo === 240, "M-SCROLL-LOCK scrollY restored got " + scrolledTo);
}

// M-FOCUS-RESTORE on ALL close paths: success, Escape, scrim, close ×, (cancel covered above)
async function assertFocusRestore(closeHow) {
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const opener = win.document.getElementById("opener");
  opener.focus();
  const p = api.cpConfirm({
    title: "restore-" + closeHow,
    confirmLabel: "ok",
    cancelLabel: "انصراف",
    onConfirm: closeHow === "success" ? async () => {} : undefined,
  });
  await settle(10);
  if (closeHow === "success") {
    win.document.querySelector('[data-cp="primary"]').click();
  } else if (closeHow === "Escape") {
    win.document.dispatchEvent(new win.KeyboardEvent("keydown", { key: "Escape", bubbles: true }));
  } else if (closeHow === "scrim") {
    win.document.querySelector(".cp-scrim").click();
  } else if (closeHow === "close") {
    win.document.querySelector('[data-cp="close"]').click();
  }
  await p;
  await settle(30);
  assert(win.document.activeElement === opener, "M-FOCUS-RESTORE " + closeHow);
}
await assertFocusRestore("success");
await assertFocusRestore("Escape");
await assertFocusRestore("close");
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  const opener = win.document.getElementById("opener");
  opener.focus();
  const p = api.cpConfirm({
    title: "scrim-confirm-noop",
    confirmLabel: "ok",
    cancelLabel: "انصراف",
  });
  await settle(10);
  win.document.querySelector(".cp-scrim").click();
  await settle(20);
  assert(win.document.querySelector(".cp-panel:not(.hidden)"), "M-57 confirm scrim noop");
  win.document.querySelector('[data-cp="cancel"]').click();
  await p;
  await settle(30);
  assert(win.document.activeElement === opener, "M-FOCUS-RESTORE confirm-scrim+cancel");
}

// M-TOAST-LIFETIME: info 4s + tap-to-close on Success, Info, Error
{
  const dom = new JSDOM(html, { url: "http://panel.test/operator/", pretendToBeVisual: true });
  const win = dom.window;
  const api = loadLayer(win);
  api.cpToast({ tone: "info", text: "info-4s" });
  assert(!!win.document.querySelector(".cp-toast"), "info toast shown");
  await settle(4100);
  assert(!win.document.querySelector(".cp-toast"), "M-TOAST-LIFETIME info gone at 4s");

  for (const tone of ["success", "info", "error"]) {
    api.cpToast({ tone, text: "tap-" + tone });
    const t = win.document.querySelector(".cp-toast");
    assert(!!t, tone + " toast present");
    t.click();
    await settle(5);
    assert(!win.document.querySelector(".cp-toast"), "M-TOAST-LIFETIME tap closes " + tone);
  }
}

console.log("s51-04-cp-layer-selftest: ok");
