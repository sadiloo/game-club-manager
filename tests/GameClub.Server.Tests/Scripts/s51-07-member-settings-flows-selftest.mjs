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
    console.error("s51-07-flows fail: " + msg);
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
function errRes(status, message, code) {
  return {
    ok: false,
    status,
    text: async () => JSON.stringify({ message, code }),
  };
}

const LINKED = { id: "cust-1", name: "علی رضایی", mobile: "09120000000", membershipCode: "M1" };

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
  win.matchMedia = (q) => ({
    matches: String(q).includes("768") ? !!opts.wide : false,
    addListener: () => {},
    removeListener: () => {},
    addEventListener: () => {},
    removeEventListener: () => {},
  });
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
  if (opts.linked !== null) {
    win.__set(`displayedLinkedCustomer = ${JSON.stringify(opts.linked === undefined ? LINKED : opts.linked)};`);
  } else {
    win.__set(`displayedLinkedCustomer = null;`);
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
const layerDateInputs = (win) => {
  const panel = $(win, ".cp-panel:not(.hidden)");
  return panel ? [...panel.querySelectorAll(".cp-date-cell input")] : [];
};
const fieldInput = (win, label) => {
  const lab = $$(win, ".cp-field-label").find((l) => l.textContent === label);
  assert(!!lab, "field label present: " + label);
  return lab.parentElement.querySelector("input, textarea, select");
};
const mutating = () => requests.filter((r) => r.method !== "GET");
const click = (win, sel) => $(win, sel).click();
const clickBtn = (win, id) => {
  void Promise.resolve(win.document.getElementById(id).onclick()).catch(() => {});
};
function keydown(win, el, init) {
  el.dispatchEvent(
    new win.KeyboardEvent("keydown", { bubbles: true, cancelable: true, ...init })
  );
}
const intNum = (v) => typeof v === "number" && Number.isInteger(v);
const jsonBody = (r) => JSON.parse(r.body);
const noNative = (win, ctx) =>
  assert(win.__native.length === 0, "C1 native dialog in " + ctx + ": " + JSON.stringify(win.__native));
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
    if (req.method === "GET" && /\/settings\/birthday$/.test(req.url)) {
      return jsonRes({
        percent: 10,
        windowKind: "birth_month",
        windowDays: 5,
        anchor: "around",
      });
    }
    if (req.method === "GET" && /\/settings\/level-ladder$/.test(req.url)) {
      return jsonRes([{ name: "برنز", minimumLifetimeHours: 10, discountPercent: 5 }]);
    }
    if (req.method === "GET" && /\/settings\/debt-floor$/.test(req.url)) {
      return jsonRes({ floorToman: null });
    }
    if (req.method === "GET" && /\/shift\/state$/.test(req.url)) {
      return jsonRes({ shiftsEnabled: true, openShift: { openingFloatToman: 0 } });
    }
    if (req.method === "POST" || req.method === "PUT") return jsonRes(null, 204);
    return jsonRes({});
  };
}

/* ===== F10 ===== */
{
  const win = boot(baseHandler(), { linked: null });
  clickBtn(win, "mgrOpeningBtn");
  await settle(40);
  assert(!layerOpen(win), "M-11 no sheet unlinked");
  assert($(win, "#error").textContent === "عضو پیوسته نیست.", "M-11 showError");
  assert(requests.length === 0, "M-11 zero HTTP");
  noNative(win, "F10 unlink");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrOpeningBtn");
  await until(() => layerOpen(win), "F10 open");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, '[data-cp="server-error"]')?.textContent === "دست‌کم یک خانه را پر کنید.", "M-12 all empty");
  assert(mutating().length === 0, "M-12 no POST");
  const debt = fieldInput(win, "بدهی (تومان)");
  type(win, debt, "0");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, '[data-cp="server-error"]')?.textContent === "دست‌کم یک خانه را پر کنید.", "M-12 sole debt 0");
  assert(mutating().length === 0, "M-12 sole debt 0 no POST");
  await closeByCancel(win);
  noNative(win, "F10 empty");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrOpeningBtn");
  await until(() => layerOpen(win), "open");
  type(win, fieldInput(win, "واقعی (تومان)"), "10000");
  type(win, fieldInput(win, "بدهی (تومان)"), "5000");
  click(win, '[data-cp="primary"]');
  await settle(20);
  const debtWrap = fieldInput(win, "بدهی (تومان)").closest(".cp-field");
  assert(
    debtWrap.querySelector(".cp-field-error")?.textContent === "مانده واقعی و بدهی را با هم وارد نکنید.",
    "M-13 real+debt"
  );
  assert(mutating().length === 0, "M-13 no POST");
  await closeByCancel(win);
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrOpeningBtn");
  await until(() => layerOpen(win), "open");
  type(win, fieldInput(win, "هدیه (تومان)"), "5000");
  type(win, fieldInput(win, "بدهی (تومان)"), "20000");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  await until(() => requests.some((r) => r.method === "POST" && r.url.includes("opening-balance")), "posted");
  const post = requests.find((r) => r.method === "POST" && r.url.includes("opening-balance"));
  const body = jsonBody(post);
  assert(body.giftToman === 5000 && body.debtToman === 20000, "M-14 gift+debt allowed: " + JSON.stringify(body));
  assert(intNum(body.giftToman) && intNum(body.debtToman), "M-14 ints");
  noNative(win, "F10 gift+debt");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrOpeningBtn");
  await until(() => layerOpen(win), "open");
  type(win, fieldInput(win, "بدهی (تومان)"), "25000");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const post = requests.find((r) => r.method === "POST" && r.url.includes("opening-balance"));
  const body = jsonBody(post);
  assert(body.debtToman === 25000 && intNum(body.debtToman), "M-15 positive debt: " + JSON.stringify(body));
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrOpeningBtn");
  await until(() => layerOpen(win), "open");
  type(win, fieldInput(win, "واقعی (تومان)"), "10000");
  type(win, fieldInput(win, "بدهی (تومان)"), "0");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const post = requests.find((r) => r.method === "POST" && r.url.includes("opening-balance"));
  const body = jsonBody(post);
  assert(body.realToman === 10000 && !("debtToman" in body), "M-15 omit debt 0: " + JSON.stringify(body));
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrOpeningBtn");
  await until(() => layerOpen(win), "open");
  const before = mutating().length;
  await closeByCancel(win);
  assert(mutating().length === before, "M-16 cancel 0 POST");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrOpeningBtn");
  await until(() => layerOpen(win), "open");
  type(win, fieldInput(win, "واقعی (تومان)"), "1000");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  await until(() => requests.some((r) => r.method === "GET" && /\/wallet$/.test(r.url)), "M-16 refresh wallet");
  assert(!$(win, ".cp-toast"), "M-16 no toast");
}

/* ===== F11 ===== */
{
  const win = boot((req) => {
    if (req.method === "GET" && /\/settings\/debt-floor$/.test(req.url)) {
      return jsonRes({ floorToman: -50000 });
    }
    return baseHandler()(req);
  });
  clickBtn(win, "mgrFloorBtn");
  await until(() => layerOpen(win), "F11 prefill open");
  await until(
    () => $(win, ".cp-panel input")?.value === "50000",
    "F11 debt-floor prefill from GET"
  );
  assert($(win, ".cp-panel input")?.value === "50000", "M-17 prefill magnitude");
  const beforePut = mutating().length;
  await closeByCancel(win);
  assert(mutating().length === beforePut, "M-17 prefill cancel 0 PUT");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrFloorBtn");
  await until(() => layerOpen(win), "F11 open");
  assert($(win, ".cp-panel input")?.value === "", "M-17 empty start when floor null");
  assert($(win, ".cp-neg-prefix")?.textContent === "\u2212", "M-17 prefix");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const put = requests.find((r) => r.method === "PUT" && r.url.includes("debt-floor"));
  assert(jsonBody(put).floorToman === null, "M-18 empty → null");
  assert($(win, ".cp-toast")?.textContent === "سقف نسیه ذخیره شد.", "M-20 toast");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrFloorBtn");
  await until(() => layerOpen(win), "open");
  type(win, $(win, ".cp-panel input"), "۰");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const put = requests.filter((r) => r.method === "PUT" && r.url.includes("debt-floor")).pop();
  assert(jsonBody(put).floorToman === 0, "M-18 zero → 0");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrFloorBtn");
  await until(() => layerOpen(win), "open");
  type(win, $(win, ".cp-panel input"), "۵۰٬۰۰۰");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const put = requests.filter((r) => r.method === "PUT" && r.url.includes("debt-floor")).pop();
  const body = jsonBody(put);
  assert(body.floorToman === -50000 && intNum(body.floorToman), "M-19 negative int: " + JSON.stringify(body));
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrFloorBtn");
  await until(() => layerOpen(win), "open");
  const before = mutating().length;
  await closeByCancel(win);
  assert(mutating().length === before, "M-20 cancel 0 PUT");
  noNative(win, "F11");
}

/* ===== F12 ===== */
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /\/settings\/birthday$/.test(req.url)) return errRes(500, "boom");
    })
  );
  clickBtn(win, "mgrBirthdayBtn");
  await settle(80);
  assert(!layerOpen(win), "M-21 no sheet on GET fail");
  assert($(win, "#error").textContent.length > 0, "M-21 page error");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrBirthdayBtn");
  await until(() => layerOpen(win), "F12 open");
  const pct = fieldInput(win, "درصد تخفیف تولد");
  type(win, pct, "150");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === "درصد باید بین ۰ و ۱۰۰ باشد.", "M-22 range");
  assert(mutating().length === 0, "M-22 no PUT");
  await closeByCancel(win);
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrBirthdayBtn");
  await until(() => layerOpen(win), "open");
  const dayRadio = $$(win, "input[type=radio]").find((r) => r.value === "day_window");
  dayRadio.click();
  dayRadio.dispatchEvent(new win.Event("change", { bubbles: true }));
  await settle(20);
  assert(!fieldInput(win, "تعداد روزها").closest(".cp-field").classList.contains("cp-field-hidden"), "M-23 visible");
  type(win, fieldInput(win, "تعداد روزها"), "0");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === "دست‌کم ۱ روز.", "M-23 min 1");
  assert(mutating().length === 0, "M-23 no PUT");
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /\/settings\/birthday$/.test(req.url)) {
        return jsonRes({ percent: 10, windowKind: "day_window", windowDays: 5, anchor: "around" });
      }
    })
  );
  clickBtn(win, "mgrBirthdayBtn");
  await until(() => layerOpen(win), "open");
  const birth = $$(win, "input[type=radio]").find((r) => r.value === "birth_month");
  birth.click();
  birth.dispatchEvent(new win.Event("change", { bubbles: true }));
  await settle(20);
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const put = requests.find((r) => r.method === "PUT" && r.url.includes("birthday"));
  const body = jsonBody(put);
  assert(body.windowDays === 5 && body.anchor === "around", "M-24 preserve: " + JSON.stringify(body));
  assert($(win, ".cp-toast")?.textContent === "تنظیم تولد ذخیره شد.", "M-25 toast");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrBirthdayBtn");
  await until(() => layerOpen(win), "open");
  const before = mutating().length;
  await closeByCancel(win);
  assert(mutating().length === before, "M-25 cancel 0");
  noNative(win, "F12");
}

/* ===== F13 ===== */
{
  const win = boot(baseHandler(), { linked: null });
  clickBtn(win, "mgrCustBirthdayBtn");
  await settle(40);
  assert(!layerOpen(win), "M-26 no sheet");
  assert($(win, "#error").textContent === "", "M-26 silent no error");
  assert(requests.length === 0, "M-26 zero HTTP");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrCustBirthdayBtn");
  await until(() => layerOpen(win), "F13 open");
  const cells = layerDateInputs(win);
  assert(cells.every((c) => c.value === ""), "M-27 empty start");
  await closeByCancel(win);
  assert(mutating().length === 0, "M-28 cancel 0");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "mgrCustBirthdayBtn");
  await until(() => layerOpen(win), "open");
  const cells = layerDateInputs(win);
  type(win, cells[0], "1380");
  type(win, cells[1], "۰۵");
  type(win, cells[2], "۰۷");
  click(win, '[data-cp="primary"]');
  await until(() => !layerOpen(win), "closed");
  const put = requests.find((r) => r.method === "PUT" && r.url.includes("birthday"));
  const body = jsonBody(put);
  assert(body.year === 1380 && body.month === 5 && body.day === 7, "M-28 body: " + JSON.stringify(body));
  assert(intNum(body.year) && intNum(body.month) && intNum(body.day), "M-28 ints");
  assert($(win, ".cp-toast")?.textContent === "تاریخ تولد ذخیره شد.", "M-29 toast");
  noNative(win, "F13");
}

/* ===== F14 ===== */
{
  let fails = 0;
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) {
        fails++;
        if (fails === 1) return errRes(500, "fail");
        return jsonRes([{ name: "برنز", minimumLifetimeHours: 10, discountPercent: 5 }]);
      }
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => layerOpen(win), "F14 open");
  await until(() => $$(win, "button").some((b) => b.textContent === "تلاش دوباره"), "M-30 retry");
  assert($(win, '[data-cp="primary"]')?.disabled === true, "M-30 primary disabled");
  assert($$(win, "*").some((el) => el.textContent === "جدول سطح‌ها بارگذاری نشد."), "M-30 error text");
  $$(win, "button").find((b) => b.textContent === "تلاش دوباره").click();
  await until(() => $(win, "[data-ladder-name]"), "retry loaded");
  assert($(win, '[data-cp="primary"]')?.disabled === false, "M-30 recovered");
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) return jsonRes([]);
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => layerOpen(win), "open");
  await until(() => $$(win, "button").some((b) => b.textContent === "افزودن سطح"), "add btn");
  $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
  await settle(20);
  assert($(win, "[data-ladder-hours]")?.value === "0", "M-31 empty add hours 0");
  assert($(win, "[data-ladder-pct]")?.value === "0", "M-31 empty add pct 0");
  type(win, $(win, "[data-ladder-name]"), "a");
  type(win, $(win, "[data-ladder-hours]"), "10");
  $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
  await settle(20);
  const hours = $$(win, "[data-ladder-hours]");
  assert(hours[1]?.value === "11", "M-31 next hours last+1: " + hours[1]?.value);
  assert($$(win, "[data-ladder-pct]")[1]?.value === "0", "M-31 next pct 0");
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) return jsonRes([]);
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $$(win, "button").some((b) => b.textContent === "افزودن سطح"), "ready");
  click(win, '[data-cp="primary"]');
  await settle(30);
  assert($$(win, "*").some((el) => el.textContent === "دست‌کم یک سطح لازم است."), "M-32 empty guard");
  assert(!requests.some((r) => r.method === "PUT"), "M-32 no PUT");
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) {
        return jsonRes([
          { name: "x", minimumLifetimeHours: 0, discountPercent: 0 },
          { name: "y", minimumLifetimeHours: 1, discountPercent: 0 },
        ]);
      }
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $$(win, "[data-ladder-name]").length >= 2, "rows");
  type(win, $$(win, "[data-ladder-name]")[0], "طلایی");
  type(win, $$(win, "[data-ladder-name]")[1], " طلایی ");
  type(win, $$(win, "[data-ladder-hours]")[0], "10");
  type(win, $$(win, "[data-ladder-hours]")[1], "20");
  type(win, $$(win, "[data-ladder-pct]")[0], "1");
  type(win, $$(win, "[data-ladder-pct]")[1], "2");
  click(win, '[data-cp="primary"]');
  await settle(40);
  assert(
    $$(win, ".cp-field-error").some((e) => e.textContent === "این نام برای سطح دیگری هم آمده است."),
    "M-33 duplicate trim"
  );
  assert(!requests.some((r) => r.method === "PUT"), "M-33 no PUT");
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) {
        return jsonRes([
          { name: "a", minimumLifetimeHours: 10, discountPercent: 1 },
          { name: "b", minimumLifetimeHours: 10, discountPercent: 2 },
        ]);
      }
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $$(win, "[data-ladder-hours]").length >= 2, "rows");
  click(win, '[data-cp="primary"]');
  await settle(40);
  assert(
    $$(win, ".cp-field-error").some((e) => e.textContent.includes("باید از سطح قبلی")),
    "M-34 equal hours"
  );
  assert(!requests.some((r) => r.method === "PUT"), "M-34 no PUT");
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) {
        return jsonRes([{ name: "", minimumLifetimeHours: 0, discountPercent: 101 }]);
      }
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $(win, "[data-ladder-name]"), "row");
  type(win, $(win, "[data-ladder-name]"), "");
  type(win, $(win, "[data-ladder-hours]"), "0");
  type(win, $(win, "[data-ladder-pct]"), "101");
  click(win, '[data-cp="primary"]');
  await settle(40);
  const errs = $$(win, ".cp-field-error").map((e) => e.textContent);
  assert(errs.includes("نام سطح را وارد کنید."), "M-35 name empty");
  assert(errs.includes("درصد باید بین ۰ و ۱۰۰ باشد."), "M-35 pct");
  assert(
    $$(win, "[data-ladder-summary], .cp-server-error").some((e) =>
      e.textContent.includes("خانه درست نیست")
    ),
    "M-35 summary"
  );
  assert(!requests.some((r) => r.method === "PUT"), "M-35 no PUT");
  await closeByCancel(win);
}
{
  const win = boot(baseHandler(), { wide: true });
  clickBtn(win, "mgrLadderBtn");
  await until(() => $(win, "[data-ladder-name]"), "row");
  const name = $(win, "[data-ladder-name]");
  name.focus();
  name.dispatchEvent(
    new win.KeyboardEvent("keydown", { key: "Enter", bubbles: true, cancelable: true })
  );
  await settle(20);
  assert(!requests.some((r) => r.method === "PUT"), "M-36 Enter no PUT");
  assert(win.document.activeElement === $(win, "[data-ladder-hours]"), "M-36 focus next");
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) {
        return jsonRes([{ name: "x", minimumLifetimeHours: 0, discountPercent: 0 }]);
      }
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $(win, "[data-ladder-name]"), "row");
  type(win, $(win, "[data-ladder-name]"), " برنز ");
  type(win, $(win, "[data-ladder-hours]"), "۱۰");
  type(win, $(win, "[data-ladder-pct]"), "۵");
  click(win, '[data-cp="primary"]');
  await until(() => requests.some((r) => r.method === "PUT"), "put");
  const put = requests.find((r) => r.method === "PUT" && r.url.includes("level-ladder"));
  const body = jsonBody(put);
  assert(Array.isArray(body) && body[0].name === "برنز", "M-37 trim name");
  assert(body[0].minimumLifetimeHours === 10 && intNum(body[0].minimumLifetimeHours), "M-37 hours int");
  assert(body[0].discountPercent === 5 && intNum(body[0].discountPercent), "M-37 pct int");
  await until(() => $(win, ".cp-toast")?.textContent === "جدول سطح‌ها ذخیره شد.", "M-38 toast");
}
{
  const win = boot(baseHandler(), { wide: true });
  clickBtn(win, "mgrLadderBtn");
  await until(() => $(win, "[data-ladder-name]"), "row");
  type(win, $(win, "[data-ladder-name]"), "changed");
  const before = requests.filter((r) => r.method === "PUT").length;
  await closeByCancel(win);
  assert(requests.filter((r) => r.method === "PUT").length === before, "M-38 cancel 0 PUT");
  noNative(win, "F14");
}

/* ===== F14 follow-ups FU-1..FU-4 (Issue #105 / 036) ===== */
{
  const win = boot(baseHandler(), { wide: true });
  clickBtn(win, "mgrLadderBtn");
  await until(() => $(win, "[data-ladder-name]"), "AC-1 row");
  type(win, $(win, "[data-ladder-name]"), "برنز-edit");
  type(win, $(win, "[data-ladder-hours]"), "12");
  type(win, $(win, "[data-ladder-pct]"), "5");
  assert($(win, '[data-cp="primary"]')?.disabled === false, "AC-1 primary enabled");
  const beforePuts = requests.filter((r) => r.method === "PUT" && r.url.includes("level-ladder")).length;
  assert(beforePuts === 0, "AC-1 0 PUT before keydown");
  keydown(win, $(win, "[data-ladder-hours]"), { key: "Enter", ctrlKey: true });
  await until(
    () => requests.some((r) => r.method === "PUT" && r.url.includes("level-ladder")),
    "AC-1 put"
  );
  const puts = requests.filter((r) => r.method === "PUT" && r.url.includes("level-ladder"));
  assert(puts.length === 1, "AC-1 exactly one PUT: " + puts.length);
  const body = jsonBody(puts[0]);
  assert(
    Array.isArray(body) && body[0].name === "برنز-edit" && body[0].minimumLifetimeHours === 12,
    "AC-1 edited body: " + JSON.stringify(body)
  );
}
{
  const win = boot(baseHandler(), { wide: true });
  clickBtn(win, "mgrLadderBtn");
  await until(() => $(win, "[data-ladder-name]"), "AC-2 row");
  type(win, $(win, "[data-ladder-name]"), "برنز-meta");
  type(win, $(win, "[data-ladder-hours]"), "13");
  type(win, $(win, "[data-ladder-pct]"), "5");
  const beforePuts = requests.filter((r) => r.method === "PUT" && r.url.includes("level-ladder")).length;
  assert(beforePuts === 0, "AC-2 0 PUT before keydown");
  keydown(win, $(win, "[data-ladder-hours]"), { key: "Enter", metaKey: true });
  await until(
    () => requests.some((r) => r.method === "PUT" && r.url.includes("level-ladder")),
    "AC-2 put"
  );
  const puts = requests.filter((r) => r.method === "PUT" && r.url.includes("level-ladder"));
  assert(puts.length === 1, "AC-2 exactly one PUT: " + puts.length);
  const body = jsonBody(puts[0]);
  assert(
    Array.isArray(body) && body[0].name === "برنز-meta" && body[0].minimumLifetimeHours === 13,
    "AC-2 edited body: " + JSON.stringify(body)
  );
}
{
  const win = boot(baseHandler(), { wide: true });
  clickBtn(win, "mgrLadderBtn");
  await until(() => $(win, "[data-ladder-name]"), "AC-3 row");
  const name = $(win, "[data-ladder-name]");
  name.focus();
  const beforePlain = requests.filter((r) => r.method === "PUT" && r.url.includes("level-ladder")).length;
  keydown(win, name, { key: "Enter" });
  await settle(20);
  assert(
    requests.filter((r) => r.method === "PUT" && r.url.includes("level-ladder")).length === beforePlain,
    "AC-3 plain Enter 0 PUT"
  );
  assert(win.document.activeElement === $(win, "[data-ladder-hours]"), "AC-3 focus next");
  const primary = $(win, '[data-cp="primary"]');
  primary.disabled = true;
  const beforeDis = requests.filter((r) => r.method === "PUT" && r.url.includes("level-ladder")).length;
  keydown(win, $(win, "[data-ladder-hours]"), { key: "Enter", ctrlKey: true });
  await settle(40);
  assert(
    requests.filter((r) => r.method === "PUT" && r.url.includes("level-ladder")).length === beforeDis,
    "AC-3 disabled primary Ctrl+Enter 0 PUT"
  );
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) {
        return jsonRes([
          { name: "برنز", minimumLifetimeHours: 5, discountPercent: 0 },
          { name: "نقره", minimumLifetimeHours: 20, discountPercent: 5 },
        ]);
      }
    }),
    { wide: false }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $(win, ".cp-ladder-cards"), "AC-4 cards");
  assert($(win, ".cp-ladder-cards"), "AC-4 .cp-ladder-cards present");
  assert(!$(win, ".cp-ladder-table"), "AC-4 no .cp-ladder-table");
  const cards = $$(win, ".cp-ladder-card");
  assert(cards.length === 2, "AC-4 one .cp-ladder-card per row: " + cards.length);
  const helpers = $$(win, ".cp-ladder-card .cp-ladder-card-head .cp-field-helper").map((e) => e.textContent);
  assert(
    helpers.length === 2 && helpers[0] === "سطح ۱" && helpers[1] === "سطح ۲",
    "AC-4 ordinals: " + JSON.stringify(helpers)
  );
  assert(
    $$(win, ".cp-ladder-card [data-ladder-hours]").length === 2,
    "AC-4 hours inside cards"
  );
  assert($(win, ".cp-ladder-card [data-ladder-name]"), "AC-4 name in card");
  assert($(win, ".cp-ladder-card [data-ladder-pct]"), "AC-4 pct in card");
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) {
        return jsonRes([
          { name: "برنز", minimumLifetimeHours: 5, discountPercent: 0 },
          { name: "نقره", minimumLifetimeHours: 20, discountPercent: 5 },
        ]);
      }
    }),
    { wide: false }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $(win, ".cp-ladder-card [data-ladder-name]"), "AC-5 ready");
  const beforeCards = $$(win, ".cp-ladder-card").length;
  $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
  await settle(20);
  assert($$(win, ".cp-ladder-card").length === beforeCards + 1, "AC-5 add-level +1 card");
  assert($(win, ".cp-ladder-cards") && !$(win, ".cp-ladder-table"), "AC-5 still cards");
  await closeByCancel(win);
  clickBtn(win, "mgrLadderBtn");
  await until(() => $(win, ".cp-ladder-card [data-ladder-name]"), "AC-5 reopen");
  type(win, $(win, ".cp-ladder-card [data-ladder-name]"), "برنز۲");
  click(win, '[data-cp="primary"]');
  await until(
    () => requests.some((r) => r.method === "PUT" && r.url.includes("level-ladder")),
    "AC-5 put"
  );
  const puts = requests.filter((r) => r.method === "PUT" && r.url.includes("level-ladder"));
  assert(puts.length === 1, "AC-5 one PUT: " + puts.length);
  assert(jsonBody(puts[0])[0].name === "برنز۲", "AC-5 body reflects edit");
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) {
        return jsonRes([{ name: "برنز", minimumLifetimeHours: 10, discountPercent: 5 }]);
      }
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $(win, "[data-ladder-hours]"), "AC-6 row");
  type(win, $(win, "[data-ladder-hours]"), "۱۰۱x");
  click(win, '[data-cp="primary"]');
  await settle(40);
  const hoursInp = $(win, "[data-ladder-hours]");
  const cell = hoursInp.closest(".cp-ladder-cell") || hoursInp.parentElement;
  assert(cell.querySelector(".cp-field-error"), "AC-6 .cp-field-error present");
  assert(hoursInp.getAttribute("aria-invalid") === "true", "AC-6 aria-invalid true");
  assert($(win, "[data-ladder-summary]"), "AC-6 summary present");
  type(win, hoursInp, "10");
  await settle(20);
  assert(!cell.querySelector(".cp-field-error"), "AC-6 cell error cleared");
  assert(!hoursInp.hasAttribute("aria-invalid"), "AC-6 aria-invalid removed");
  assert(!$(win, "[data-ladder-summary]"), "AC-6 summary gone");
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) {
        return jsonRes([
          { name: "برنز", minimumLifetimeHours: 5, discountPercent: 0 },
          { name: "نقره", minimumLifetimeHours: 20, discountPercent: 5 },
        ]);
      }
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $$(win, "[data-ladder-hours]").length === 2, "AC-7 rows");
  const hourIns = $$(win, "[data-ladder-hours]");
  type(win, hourIns[0], "abc");
  type(win, hourIns[1], "xyz");
  click(win, '[data-cp="primary"]');
  await settle(40);
  const cell0 = hourIns[0].closest(".cp-ladder-cell") || hourIns[0].parentElement;
  const cell1 = hourIns[1].closest(".cp-ladder-cell") || hourIns[1].parentElement;
  assert(cell0.querySelector(".cp-field-error"), "AC-7 cell0 error");
  assert(cell1.querySelector(".cp-field-error"), "AC-7 cell1 error");
  assert(hourIns[0].getAttribute("aria-invalid") === "true", "AC-7 cell0 aria");
  assert(hourIns[1].getAttribute("aria-invalid") === "true", "AC-7 cell1 aria");
  type(win, hourIns[0], "5");
  await settle(20);
  assert(!cell0.querySelector(".cp-field-error"), "AC-7 cell0 cleared");
  assert(!hourIns[0].hasAttribute("aria-invalid"), "AC-7 cell0 aria cleared");
  assert(cell1.querySelector(".cp-field-error"), "AC-7 cell1 error kept");
  assert(hourIns[1].getAttribute("aria-invalid") === "true", "AC-7 cell1 aria kept");
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) return jsonRes([]);
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $$(win, "button").some((b) => b.textContent === "افزودن سطح"), "AC-8 add");
  $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
  await settle(20);
  type(win, $(win, "[data-ladder-name]"), "a");
  type(win, $(win, "[data-ladder-hours]"), "۱۰");
  $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
  await settle(20);
  const hours = $$(win, "[data-ladder-hours]");
  assert(hours[1]?.value === "11", "AC-8 Persian ۱۰ → 11: " + hours[1]?.value);
  await closeByCancel(win);
}
{
  const cases = [
    ["١٠", "AC-9 Arabic-Indic ١٠ → 11"],
    [" ۱۰ ", "AC-9 trimmed Persian ۱۰ → 11"],
  ];
  for (const [raw, msg] of cases) {
    const win = boot(
      baseHandler((req) => {
        if (req.method === "GET" && /level-ladder$/.test(req.url)) return jsonRes([]);
      }),
      { wide: true }
    );
    clickBtn(win, "mgrLadderBtn");
    await until(() => $$(win, "button").some((b) => b.textContent === "افزودن سطح"), msg + " add");
    $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
    await settle(20);
    type(win, $(win, "[data-ladder-name]"), "a");
    type(win, $(win, "[data-ladder-hours]"), raw);
    $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
    await settle(20);
    const hours = $$(win, "[data-ladder-hours]");
    assert(hours[1]?.value === "11", msg + ": " + hours[1]?.value);
    await closeByCancel(win);
  }
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) {
        return jsonRes([{ name: "x", minimumLifetimeHours: 20, discountPercent: 0 }]);
      }
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $(win, "[data-ladder-hours]"), "AC-10 numeric ready");
  $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
  await settle(20);
  const hours = $$(win, "[data-ladder-hours]");
  assert(hours[1]?.value === "21", "AC-10 numeric 20 → 21: " + hours[1]?.value);
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) return jsonRes([]);
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $$(win, "button").some((b) => b.textContent === "افزودن سطح"), "AC-10 zero add");
  $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
  await settle(20);
  type(win, $(win, "[data-ladder-name]"), "z");
  type(win, $(win, "[data-ladder-hours]"), "0");
  $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
  await settle(20);
  assert($$(win, "[data-ladder-hours]")[1]?.value === "1", "AC-10 hours 0 → 1");
  await closeByCancel(win);
}
{
  const win = boot(
    baseHandler((req) => {
      if (req.method === "GET" && /level-ladder$/.test(req.url)) {
        return jsonRes([
          { name: "a", minimumLifetimeHours: 5, discountPercent: 0 },
          { name: "b", minimumLifetimeHours: 20, discountPercent: 0 },
        ]);
      }
    }),
    { wide: true }
  );
  clickBtn(win, "mgrLadderBtn");
  await until(() => $$(win, "[data-ladder-hours]").length === 2, "AC-10 last-row ready");
  $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
  await settle(20);
  assert($$(win, "[data-ladder-hours]")[2]?.value === "21", "AC-10 last row 20 → 21 (not first 5)");
  await closeByCancel(win);
}
{
  const bad = [
    ["abc", "AC-11 abc → 1"],
    ["-5", "AC-11 -5 → 1"],
    ["1.5", "AC-11 1.5 → 1"],
    ["", "AC-11 empty → 1"],
  ];
  for (const [raw, msg] of bad) {
    const win = boot(
      baseHandler((req) => {
        if (req.method === "GET" && /level-ladder$/.test(req.url)) return jsonRes([]);
      }),
      { wide: true }
    );
    clickBtn(win, "mgrLadderBtn");
    await until(() => $$(win, "button").some((b) => b.textContent === "افزودن سطح"), msg + " add");
    $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
    await settle(20);
    type(win, $(win, "[data-ladder-name]"), "a");
    type(win, $(win, "[data-ladder-hours]"), raw);
    $$(win, "button").find((b) => b.textContent === "افزودن سطح").click();
    await settle(20);
    assert(layerOpen(win), msg + " editor open");
    assert($$(win, "[data-ladder-hours]")[1]?.value === "1", msg + ": " + $$(win, "[data-ladder-hours]")[1]?.value);
    await closeByCancel(win);
  }
}

/* ===== F17 ===== */
{
  const win = boot(baseHandler());
  let selectCalls = 0;
  clickBtn(win, "openShiftBtn");
  await until(() => layerOpen(win), "F17 open");
  const inp = $(win, ".cp-panel input");
  assert(inp.value === "0", "M-39 prefill 0");
  const origSelect = inp.select.bind(inp);
  inp.select = (...a) => {
    selectCalls++;
    return origSelect(...a);
  };
  // reopen focus path — selectOnFocus already ran; assert value and that selectOnFocus option path exists via disabled empty reject
  type(win, inp, "");
  click(win, '[data-cp="primary"]');
  await settle(20);
  assert($(win, ".cp-field-error")?.textContent === "مبلغ را وارد کنید.", "M-40 required empty");
  assert(!requests.some((r) => r.method === "POST" && r.url.includes("/shift/open")), "M-40 no POST");
  await closeByCancel(win);
}
{
  const win = boot(baseHandler());
  clickBtn(win, "openShiftBtn");
  await until(() => layerOpen(win), "open");
  const before = mutating().length;
  await closeByCancel(win);
  assert(mutating().length === before, "M-41 cancel 0 POST");
}
{
  const win = boot(baseHandler());
  clickBtn(win, "openShiftBtn");
  await until(() => layerOpen(win), "open");
  type(win, $(win, ".cp-panel input"), "۵۰٬۰۰۰");
  click(win, '[data-cp="primary"]');
  await until(() => requests.some((r) => r.method === "POST" && r.url.includes("/shift/open")), "posted");
  const post = requests.find((r) => r.method === "POST" && r.url.includes("/shift/open"));
  const body = jsonBody(post);
  assert(body.openingFloatToman === 50000 && intNum(body.openingFloatToman), "M-41 int body");
  await until(() => requests.some((r) => r.method === "GET" && r.url.includes("/shift/state")), "M-42 refresh");
  assert(!$(win, ".cp-toast"), "M-42 no toast");
  noNative(win, "F17");
}

/* button label Q13 */
{
  const win = boot(baseHandler());
  assert($(win, "#mgrLadderBtn")?.textContent === "جدول سطح‌ها", "Q13 label");
}

console.log("s51-07-member-settings-flows-selftest: ok");
process.exit(0);
