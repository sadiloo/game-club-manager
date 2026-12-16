import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const appJs = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/app.js");
const js = fs.readFileSync(appJs, "utf8");

const APPROVED_NOT_PENDING = "این مورد قبلاً انجام شده است. صفحه را تازه کنید.";
const APPROVED_FORBIDDEN = "شما اجازهٔ این کار را ندارید.";

function assert(cond, msg) {
  if (!cond) {
    console.error("S51-02 assert fail: " + msg);
    process.exit(1);
  }
}

function settle() {
  return new Promise((r) => setTimeout(r, 0));
}

console.log("S51-02-MARKER body-ran selftest-start");

// --- T030: api() 409 not_pending paints approved sentence ---
const apiEnd = js.indexOf("\nasync function loadCatalog");
assert(apiEnd > 0, "missing loadCatalog marker for api() slice");
const apiSlice = js.slice(0, apiEnd);

const apiDom = new JSDOM(
  `<!DOCTYPE html><html dir="rtl"><body><div id="error" class="hidden"></div></body></html>`,
  { url: "http://panel.test/", pretendToBeVisual: true },
);
const apiWin = apiDom.window;
apiWin.fetch = async () => ({
  ok: false,
  status: 409,
  text: async () => JSON.stringify({ code: "not_pending", message: "server-msg", error: "not_pending" }),
});
vm.createContext(apiWin);
vm.runInContext(apiSlice, apiWin);

let threw = false;
try {
  await apiWin.api("/api/operator/pending/x");
} catch (e) {
  threw = true;
  assert(e && e.status === 409, "api() must throw with status 409");
  assert(e.code === "not_pending", "api() must preserve not_pending code");
  assert(
    e.message === APPROVED_NOT_PENDING,
    "api() Error.message must be approved not_pending, got: " + e.message,
  );
}
assert(threw, "api() must throw on 409 not_pending");
const painted = apiWin.document.getElementById("error")?.textContent || "";
assert(
  painted === APPROVED_NOT_PENDING,
  "operator-visible #error must be approved not_pending, got: " + painted,
);
console.log("S51-02-MARKER not_pending-ok");

// --- T031/T032: PLL 403 form path + pllShowForbidden ---
const startMark = "// --- panel login lock UI ---";
const endMark = "// --- end panel login lock UI ---";
const start = js.indexOf(startMark);
const end = js.indexOf(endMark, start);
assert(start >= 0 && end >= 0, "missing panel login lock UI block");

const pllHtml = `<!DOCTYPE html><html dir="rtl"><body>
  <div id="error" class="hidden"></div>
  <section id="managerPanel" class="panel"></section>
  <div id="pllLocksContent"></div>
  <button id="pllRefreshBtn" type="button">تازه‌سازی</button>
  <div id="pllSettingsFormErr" class="hidden" role="alert"></div>
  <input id="pllWrongLimit" value="20" />
  <span id="pllWrongLimitErr" class="hidden"></span>
  <input id="pllFailureWindowMinutes" value="15" />
  <span id="pllFailureWindowMinutesErr" class="hidden"></span>
  <input id="pllLockMinutes" value="15" />
  <span id="pllLockMinutesErr" class="hidden"></span>
  <button id="pllSettingsSaveBtn" type="button">ذخیره</button>
  <div id="pllSettingsSaved" class="hidden"></div>
  <p id="pllRuleLine"></p>
  <p id="pllSettingsSummary" hidden></p>
</body></html>`;

const pllDom = new JSDOM(pllHtml, { pretendToBeVisual: true, url: "http://panel.test/" });
const pllWin = pllDom.window;
const pllDoc = pllWin.document;
pllWin.console = console;
if (!pllWin.performance || typeof pllWin.performance.now !== "function") {
  Object.defineProperty(pllWin, "performance", {
    value: { now: () => Date.now() },
    configurable: true,
  });
}

pllWin.api = async () => {
  const err = new Error("ENGLISH_FORBIDDEN");
  err.status = 403;
  err.code = "forbidden";
  throw err;
};

vm.createContext(pllWin);
vm.runInContext(
  `var currentRole = "Manager";\nvar PENDING_ACTION_TIMEOUT_MS = 15000;\n` +
    js.slice(start, end + endMark.length),
  pllWin,
);

await pllWin.pllSaveSettings();
await settle();
const formErr = pllDoc.getElementById("pllSettingsFormErr");
assert(!!formErr, "pllSettingsFormErr must exist");
assert(
  formErr.textContent === APPROVED_FORBIDDEN,
  "403 form path must show approved forbidden, got: " + formErr.textContent,
);
assert(!formErr.classList.contains("hidden"), "403 form error must be visible");
console.log("S51-02-MARKER forb-3688-ok");

pllWin.pllShowForbidden();
await settle();
const alert = pllDoc.querySelector("#pllLocksContent [role='alert']");
assert(!!alert, "pllShowForbidden must render alert");
assert(
  alert.textContent === APPROVED_FORBIDDEN,
  "pllShowForbidden must show approved forbidden, got: " + alert.textContent,
);
console.log("S51-02-MARKER forb-3859-ok");

console.log("s51-02-operator-errors-selftest: ok");
