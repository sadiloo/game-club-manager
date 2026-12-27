import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, "../../..");
const appCode = fs.readFileSync(path.join(root, "src/GameClub.Server/wwwroot/operator/app.js"), "utf8");
const indexHtml = fs.readFileSync(path.join(root, "src/GameClub.Server/wwwroot/operator/index.html"), "utf8");
const bareHtml = indexHtml.replace(/<script[\s\S]*?<\/script>/gi, "");

function assert(cond, msg) {
  if (!cond) {
    console.error("first-run-setup fail: " + msg);
    process.exit(1);
  }
}

const settle = (ms = 0) => new Promise((r) => setTimeout(r, ms));
async function until(fn, msg, ms = 4000) {
  const t0 = Date.now();
  while (Date.now() - t0 < ms) {
    if (fn()) return;
    await settle(15);
  }
  assert(false, "timeout: " + msg);
}

async function boot(statusBody, setupHandler) {
  const calls = [];
  const dom = new JSDOM(bareHtml, {
    url: "http://127.0.0.1/operator/",
    runScripts: "dangerously",
    pretendToBeVisual: true,
    beforeParse(window) {
      window.fetch = async (url, opts = {}) => {
        const pathOnly = String(url);
        calls.push({ path: pathOnly, method: (opts.method || "GET").toUpperCase(), body: opts.body || "" });
        if (pathOnly.includes("/api/operator/setup/status")) {
          return { ok: true, status: 200, json: async () => statusBody, text: async () => JSON.stringify(statusBody) };
        }
        if (pathOnly.includes("/api/operator/setup") && (opts.method || "GET").toUpperCase() === "POST") {
          return setupHandler ? setupHandler(opts) : { ok: true, status: 200, json: async () => ({ created: 2 }), text: async () => "{\"created\":2}" };
        }
        return { ok: true, status: 200, json: async () => ({}), text: async () => "{}" };
      };
    },
  });
  dom.window.eval(appCode);
  if (typeof dom.window.setupBoot === "function") await dom.window.setupBoot();
  return { dom, calls };
}

{
  const { dom } = await boot({ needsSetup: true, canSetupHere: true });
  await until(() => {
    const setup = dom.window.document.getElementById("firstRunSetup");
    const login = dom.window.document.getElementById("login");
    return setup && !setup.classList.contains("hidden") && login && login.classList.contains("hidden");
  }, "setup form visible");
  const title = dom.window.document.getElementById("firstRunSetupTitle");
  assert(title && title.textContent === "تنظیمات اولیهٔ حساب‌ها و رمزها", "setup title");
  assert(!dom.window.document.getElementById("login").textContent.includes("راه‌اندازی اولیه فقط"), "login hidden");
}

{
  const { dom } = await boot({ needsSetup: true, canSetupHere: false });
  await until(() => {
    const lan = dom.window.document.getElementById("firstRunLanOnly");
    return lan && !lan.classList.contains("hidden") && lan.textContent.length > 0;
  }, "lan-only message");
  const lan = dom.window.document.getElementById("firstRunLanOnly");
  assert(lan.textContent === "راه‌اندازی اولیه فقط از خود رایانهٔ سرور قابل انجام است. پنل را روی رایانهٔ سرور باز کنید و حساب‌ها را بسازید.", "lan copy");
  assert(dom.window.document.getElementById("firstRunSetup").classList.contains("hidden"), "setup hidden on lan");
}

{
  const { dom, calls } = await boot({ needsSetup: true, canSetupHere: true });
  await until(() => dom.window.document.getElementById("setupSubmitBtn"), "submit button");
  const inputs = [...dom.window.document.querySelectorAll("#firstRunSetup input[data-setup-field]")];
  const by = (kind, index, field) => inputs.find((el) => el.getAttribute("data-setup-kind") === kind && el.getAttribute("data-setup-index") === String(index) && el.getAttribute("data-setup-field") === field);
  by("managers", 1, "username").value = "mgrone";
  by("managers", 1, "pin").value = "5678";
  by("managers", 1, "pinConfirm").value = "5678";
  by("operators", 1, "username").value = "oper1";
  by("operators", 1, "pin").value = "4321";
  by("operators", 1, "pinConfirm").value = "4321";
  dom.window.document.getElementById("setupSubmitBtn").click();
  await until(() => {
    const login = dom.window.document.getElementById("login");
    const banner = dom.window.document.getElementById("setupDoneBanner");
    return login && !login.classList.contains("hidden") && banner && !banner.classList.contains("hidden");
  }, "success returns to login");
  assert(dom.window.document.getElementById("setupDoneBanner").textContent === "حساب‌ها ساخته شد. با نام کاربری و رمز یکی از مدیرها وارد شوید.", "done banner");
  assert(dom.window.document.getElementById("username").value === "mgrone", "prefill manager");
  assert(dom.window.document.activeElement === dom.window.document.getElementById("pin"), "pin focused");
  assert(!calls.some((c) => c.path.includes("/api/operator/auth/login")), "no auto login");
}

{
  const { dom } = await boot({ needsSetup: true, canSetupHere: true });
  await until(() => dom.window.document.getElementById("setupMoreManagers"), "more managers");
  const doc = dom.window.document;
  doc.getElementById("setupMoreManagers").checked = true;
  doc.getElementById("setupMoreManagers").dispatchEvent(new dom.window.Event("change"));
  const extraUser = doc.querySelector('[data-setup-kind="managers"][data-setup-index="2"][data-setup-field="username"]');
  assert(extraUser, "second manager card");
  extraUser.value = "mgrtwo";
  const title = doc.getElementById("setupCardTitle-managers-2");
  assert(title && title.textContent === "مدیر دوم", "persian ordinal title");
  const opt = doc.querySelector("#setupManagerCount option");
  assert(opt && opt.textContent === "۱", "persian count digit");
  doc.getElementById("setupManagerCount").value = "2";
  doc.getElementById("setupManagerCount").dispatchEvent(new dom.window.Event("change"));
  doc.getElementById("setupManagerCount").value = "1";
  doc.getElementById("setupManagerCount").dispatchEvent(new dom.window.Event("change"));
  const kept = doc.querySelector('[data-setup-kind="managers"][data-setup-index="2"][data-setup-field="username"]');
  assert(kept && kept.value === "mgrtwo", "sync preserves extra values");
  const eye = doc.querySelector("#firstRunSetup .kioskpw-eye");
  assert(eye && eye.getAttribute("aria-label") === "نمایش رمز", "eye button");
  assert(eye.classList.contains("pin-eye-btn"), "eye icon css");
  doc.getElementById("setupShowPins").checked = true;
  doc.getElementById("setupShowPins").dispatchEvent(new dom.window.Event("change"));
  doc.getElementById("setupManagerCount").value = "2";
  doc.getElementById("setupManagerCount").dispatchEvent(new dom.window.Event("change"));
  const newPin = doc.querySelector('[data-setup-kind="managers"][data-setup-index="3"][data-setup-field="pin"]');
  assert(newPin && newPin.type === "text", "new card respects show pins");
  const user = doc.querySelector('[data-setup-kind="managers"][data-setup-index="1"][data-setup-field="username"]');
  assert(user.getAttribute("maxlength") === "20" && user.getAttribute("autocomplete") === "off", "username a11y");
  const pin = doc.querySelector('[data-setup-kind="managers"][data-setup-index="1"][data-setup-field="pin"]');
  assert(!pin.getAttribute("inputmode") && pin.getAttribute("maxlength") === "32", "pin a11y");
}

{
  const { dom } = await boot({ needsSetup: true, canSetupHere: true });
  await until(() => dom.window.document.getElementById("setupSubmitBtn"), "submit");
  dom.window.document.getElementById("setupSubmitBtn").click();
  await until(() => {
    const err = dom.window.document.querySelector('[data-setup-error="managers-1-username"]');
    return err && err.textContent === "نام کاربری را وارد کنید.";
  }, "field error");
  const user = dom.window.document.querySelector('[data-setup-kind="managers"][data-setup-index="1"][data-setup-field="username"]');
  assert(user.getAttribute("aria-invalid") === "true", "aria-invalid");
  assert(dom.window.document.activeElement === user, "focus first bad field");
}

{
  let release;
  const gate = new Promise((r) => { release = r; });
  const { dom } = await boot({ needsSetup: true, canSetupHere: true }, async () => {
    await gate;
    return { ok: true, status: 200, json: async () => ({ created: 2 }), text: async () => "{\"created\":2}" };
  });
  await until(() => dom.window.document.getElementById("setupSubmitBtn"), "submit");
  const doc = dom.window.document;
  const by = (kind, index, field) => doc.querySelector('[data-setup-kind="' + kind + '"][data-setup-index="' + index + '"][data-setup-field="' + field + '"]');
  by("managers", 1, "username").value = "mgrone";
  by("managers", 1, "pin").value = "5678";
  by("managers", 1, "pinConfirm").value = "5678";
  by("operators", 1, "username").value = "oper1";
  by("operators", 1, "pin").value = "4321";
  by("operators", 1, "pinConfirm").value = "4321";
  doc.getElementById("setupSubmitBtn").click();
  await until(() => by("managers", 1, "pin").readOnly === true, "readonly in flight");
  release();
  await until(() => doc.getElementById("setupDoneBanner") && !doc.getElementById("setupDoneBanner").classList.contains("hidden"), "done");
  assert(by("managers", 1, "pin").value === "", "passwords cleared after success");
}

{
  const { dom } = await boot({ needsSetup: true, canSetupHere: true }, async () => ({
    ok: false, status: 409, json: async () => ({ code: "setup_already_done" }), text: async () => "{\"code\":\"setup_already_done\"}"
  }));
  await until(() => dom.window.document.getElementById("setupSubmitBtn"), "submit");
  const doc = dom.window.document;
  const by = (kind, index, field) => doc.querySelector('[data-setup-kind="' + kind + '"][data-setup-index="' + index + '"][data-setup-field="' + field + '"]');
  by("managers", 1, "username").value = "mgrone";
  by("managers", 1, "pin").value = "5678";
  by("managers", 1, "pinConfirm").value = "5678";
  by("operators", 1, "username").value = "oper1";
  by("operators", 1, "pin").value = "4321";
  by("operators", 1, "pinConfirm").value = "4321";
  doc.getElementById("setupSubmitBtn").click();
  await until(() => doc.getElementById("setupAlreadyBanner") && !doc.getElementById("setupAlreadyBanner").classList.contains("hidden"), "409 banner");
  assert(by("managers", 1, "pin").value === "", "passwords cleared after 409");
}

{
  const { dom } = await boot({ needsSetup: true, canSetupHere: true }, async () => ({
    ok: false, status: 400, json: async () => ({ index: 0, field: "username" }), text: async () => "{\"index\":0,\"field\":\"username\"}"
  }));
  await until(() => dom.window.document.getElementById("setupSubmitBtn"), "submit");
  const doc = dom.window.document;
  const by = (kind, index, field) => doc.querySelector('[data-setup-kind="' + kind + '"][data-setup-index="' + index + '"][data-setup-field="' + field + '"]');
  by("managers", 1, "username").value = "mgrone";
  by("managers", 1, "pin").value = "5678";
  by("managers", 1, "pinConfirm").value = "5678";
  by("operators", 1, "username").value = "oper1";
  by("operators", 1, "pin").value = "4321";
  by("operators", 1, "pinConfirm").value = "4321";
  doc.getElementById("setupSubmitBtn").click();
  await until(() => doc.getElementById("setupServerError").textContent === "کار انجام نشد. دوباره تلاش کنید.", "generic fallback");
  assert(by("managers", 1, "username").getAttribute("aria-invalid") === "true", "server field error");
}

{
  const calls = [];
  const dom = new JSDOM(bareHtml, {
    url: "http://127.0.0.1/operator/",
    runScripts: "dangerously",
    pretendToBeVisual: true,
    beforeParse(window) {
      window.fetch = async (url) => {
        calls.push(String(url));
        if (String(url).includes("/api/operator/setup/status")) {
          return { ok: false, status: 500, json: async () => ({}), text: async () => "" };
        }
        return { ok: true, status: 200, json: async () => ({}), text: async () => "{}" };
      };
    },
  });
  dom.window.eval(appCode);
  await dom.window.setupBoot();
  const fail = dom.window.document.getElementById("setupStatusFail");
  const retry = dom.window.document.getElementById("setupStatusRetry");
  const loginBtn = dom.window.document.getElementById("loginBtn");
  assert(fail && fail.textContent === "وضعیت راه‌اندازی خوانده نشد. صفحه را تازه کنید.", "status fail copy");
  assert(retry && loginBtn && (loginBtn.compareDocumentPosition(fail) & dom.window.Node.DOCUMENT_POSITION_FOLLOWING), "fail below login");
  assert(retry.compareDocumentPosition(fail) & dom.window.Node.DOCUMENT_POSITION_PRECEDING, "retry after fail");
}

console.log("first-run-setup-selftest: ok");
