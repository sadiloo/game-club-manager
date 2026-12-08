import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const appJs = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/app.js");
const js = fs.readFileSync(appJs, "utf8");
const startMark = "// --- panel login lock UI ---";
const endMark = "// --- end panel login lock UI ---";
const start = js.indexOf(startMark);
const end = js.indexOf(endMark, start);
if (start < 0 || end < 0) {
  console.error("R7UI-MARKER body-ran missing panel login lock UI block in app.js");
  console.error("Could not locate panel login lock UI block in app.js");
  process.exit(2);
}

const html = `<!DOCTYPE html><html dir="rtl"><body>
  <section id="managerPanel" class="panel"></section>
  <div id="cafeSettings"></div>
  <div id="error" class="hidden"></div>
</body></html>`;
const dom = new JSDOM(html, { pretendToBeVisual: true, url: "http://panel.test/", resources: "usable" });
const { window } = dom;
const doc = window.document;
window.console = console;
window.performance = { now: () => Date.now() };
window.PENDING_ACTION_TIMEOUT_MS = 15000;

const calls = [];
window.__pllCalls = calls;
window.currentRole = "Manager";
window.api = async (path, options = {}) => {
  calls.push({ path, options: { ...options, body: options.body } });
  if (path === "/api/operator/panel-login-lock/client-ips" && (!options.method || options.method === "GET")) {
    return window.__pllListRows ?? [];
  }
  if (path === "/api/operator/panel-login-lock/ip-settings" && (!options.method || options.method === "GET")) {
    return window.__pllSettings ?? { wrongLimit: 20, failureWindowMinutes: 15, lockMinutes: 15 };
  }
  if (path === "/api/operator/panel-login-lock/client-ips/unlock" && options.method === "POST") {
    return null;
  }
  if (path === "/api/operator/panel-login-lock/ip-settings" && options.method === "PUT") {
    return JSON.parse(options.body);
  }
  throw new Error("unexpected api " + path);
};

const apiSliceStart = js.indexOf("async function api(path, options = {})");
const apiSliceEnd = js.indexOf("async function loadCatalog()", apiSliceStart);
if (apiSliceStart < 0 || apiSliceEnd < 0) {
  console.error("Could not locate api() helper in app.js");
  process.exit(2);
}

vm.createContext(window);
vm.runInContext(
  `var currentRole = "Manager";\nvar PENDING_ACTION_TIMEOUT_MS = 15000;\n` +
    js.slice(apiSliceStart, apiSliceEnd) +
    "\n" +
    js.slice(start, end + endMark.length) +
    "\nwindow.api = api;\nwindow.showError = showError;\nwindow.pllEnsureUi = pllEnsureUi;\nwindow.pllRefreshForRole = pllRefreshForRole;\n",
  window,
);

function assert(cond, msg) {
  if (!cond) {
    console.error("R7UI assert fail: " + msg);
    process.exit(1);
  }
}

console.log("R7UI-MARKER body-ran selftest-start");

window.__pllListRows = [];
window.__pllSettings = { wrongLimit: 20, failureWindowMinutes: 15, lockMinutes: 15 };
window.currentRole = "Manager";
window.pllRefreshForRole("Manager");
assert(!!doc.getElementById("pllIpLocksSection"), "Manager must see قفل‌های IP section");
assert(!!doc.getElementById("pllIpSettingsSection"), "Manager must see قفل IP ورود settings");
assert((doc.getElementById("pllIpLocksTitle")?.textContent || "") === "قفل‌های IP", "title text");
assert((doc.getElementById("pllEmptyTitle")?.textContent || "") === "هیچ IP قفل‌شده‌ای نیست.", "empty title");
assert(
  calls.some((c) => c.path === "/api/operator/panel-login-lock/client-ips"),
  "open must GET client-ips",
);
assert(
  calls.some((c) => c.path === "/api/operator/panel-login-lock/ip-settings" && (!c.options.method || c.options.method === "GET")),
  "open must GET ip-settings",
);

calls.length = 0;
window.currentRole = "Operator";
window.pllRefreshForRole("Operator");
assert(!doc.getElementById("pllIpLocksSection"), "Operator must not see IP locks section");
assert(!doc.getElementById("pllIpSettingsSection"), "Operator must not see IP settings section");
assert(
  !calls.some((c) => String(c.path).includes("panel-login-lock")),
  "Operator view must not call panel-login-lock endpoints",
);

calls.length = 0;
window.currentRole = "Owner";
window.__pllListRows = [
  {
    clientIp: "203.0.113.9",
    failureCount: 20,
    lockedUntilUtc: new Date(Date.now() + 7 * 60 * 1000).toISOString(),
    retryAfterSeconds: 420,
    isCurrentClient: false,
  },
  {
    clientIp: "::ffff:192.168.1.5",
    failureCount: 20,
    lockedUntilUtc: new Date(Date.now() + 5 * 60 * 1000).toISOString(),
    retryAfterSeconds: 300,
    isCurrentClient: true,
  },
];
window.pllRefreshForRole("Owner");
const rows = [...doc.querySelectorAll("[data-pll-client-ip]")];
assert(rows.length === 2, "list must render two locked rows");
assert(rows[0].getAttribute("data-pll-client-ip") === "203.0.113.9", "preserve server order / first ip");
assert(rows[1].getAttribute("data-pll-client-ip") === "::ffff:192.168.1.5", "listed clientIp unchanged incl IPv4-mapped form");
assert(
  (doc.body.textContent || "").includes("IP شما"),
  "isCurrentClient row must show IP شما badge",
);
assert(
  (doc.body.textContent || "").includes("پایان قفل"),
  "must show پایان قفل column/label",
);
assert(
  (doc.body.textContent || "").includes("تلاش اشتباه"),
  "must show تلاش اشتباه",
);

const unlockBtn = doc.querySelector('[data-pll-unlock="::ffff:192.168.1.5"]');
assert(!!unlockBtn, "unlock button for mapped IP");
assert(!(unlockBtn.disabled), "self IP unlock must stay enabled");
calls.length = 0;
unlockBtn.click();
await new Promise((r) => setTimeout(r, 0));
await new Promise((r) => setTimeout(r, 0));
const unlockCall = calls.find((c) => c.path === "/api/operator/panel-login-lock/client-ips/unlock");
assert(!!unlockCall, "unlock must POST");
assert(unlockCall.options.method === "POST", "unlock method POST");
const unlockBody = JSON.parse(unlockCall.options.body);
assert(
  unlockBody.clientIp === "::ffff:192.168.1.5",
  "unlock body must carry LISTED clientIp unchanged, got " + unlockBody.clientIp,
);

assert(typeof window.pllGetPollIntervalMs === "function", "poll interval helper");
assert(window.pllGetPollIntervalMs() === 30000, "auto-refresh every 30s");

const wrongLimit = doc.getElementById("pllWrongLimit");
const windowMin = doc.getElementById("pllFailureWindowMinutes");
const lockMin = doc.getElementById("pllLockMinutes");
assert(!!wrongLimit && wrongLimit.value === "20", "settings default wrongLimit 20");
assert(!!windowMin && windowMin.value === "15", "settings default window 15");
assert(!!lockMin && lockMin.value === "15", "settings default lock 15");
assert(
  (doc.getElementById("pllSettingsHelp")?.textContent || "").includes("فقط رمزهای اشتباهِ همین چند دقیقهٔ اخیر"),
  "rolling-window helper text from ui-spec",
);

console.log("R7UI-MARKER body-ran selftest-ok");
console.log("panel-login-lock-ui-selftest: ok");
