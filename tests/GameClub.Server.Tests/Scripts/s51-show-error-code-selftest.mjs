import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const appJsPath = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/app.js");
const indexHtmlPath = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/index.html");
const js = fs.readFileSync(appJsPath, "utf8");
const indexHtml = fs.readFileSync(indexHtmlPath, "utf8");

const APPROVED_MESSAGE = "این ایستگاه الان نمی‌تواند جلسه بگیرد.";
const APPROVED_CODE = "station_busy";
const APPROVED_ON = "این ایستگاه الان نمی‌تواند جلسه بگیرد. (کد: station_busy)";
const SHOW_CODE_LABEL = "نمایش کد خطا";

function assert(cond, msg) {
  if (!cond) {
    console.error("S51-SHOW-CODE assert fail: " + msg);
    process.exit(1);
  }
}

console.log("S51-SHOW-CODE-MARKER body-ran selftest-start");

// --- Label in index.html (M-LABEL-WRONG) ---
assert(indexHtml.includes(SHOW_CODE_LABEL), "index.html must contain SHOW_CODE_LABEL verbatim");
assert(
  !/نمایش کد خطا[\s\S]{0,120}<p[^>]*helper|نمایش کد خطا[\s\S]{0,120}id="showErrorCodeHelp"/i.test(indexHtml),
  "no helper text for show-error-code checkbox",
);
const labelIdx = indexHtml.indexOf(SHOW_CODE_LABEL);
assert(labelIdx > 0, "label present");
const cafeSlice = indexHtml.slice(indexHtml.indexOf('id="cafeSettings"'), indexHtml.indexOf('id="saveCafeSettingsBtn"'));
assert(cafeSlice.includes('id="showErrorCodeToggle"'), "checkbox id showErrorCodeToggle in #cafeSettings");
assert(cafeSlice.includes(SHOW_CODE_LABEL), "label inside #cafeSettings");
console.log("S51-SHOW-CODE-MARKER label-ok");

// --- api() slice with formatOperatorErrorDisplay ---
const apiEnd = js.indexOf("\nasync function loadCatalog");
assert(apiEnd > 0, "missing loadCatalog marker for api() slice");
const formatStart = js.indexOf("function formatOperatorErrorDisplay");
assert(formatStart >= 0 && formatStart < apiEnd, "formatOperatorErrorDisplay must exist before api()");
const apiSlice = js.slice(0, apiEnd);

async function runApiCase({ settingOn, code, message, expectText }) {
  const dom = new JSDOM(
    `<!DOCTYPE html><html dir="rtl"><body><div id="error" class="hidden"></div></body></html>`,
    { url: "http://panel.test/", pretendToBeVisual: true },
  );
  const win = dom.window;
  const payload = { error: code || "x", code, message };
  win.fetch = async () => ({
    ok: false,
    status: 400,
    text: async () => JSON.stringify(payload),
  });
  vm.createContext(win);
  vm.runInContext(apiSlice, win);
  // After script init (`var showErrorCodeOn = false`), apply the case under test.
  win.showErrorCodeOn = settingOn;
  let threw = false;
  try {
    await win.api("/api/operator/x");
  } catch (e) {
    threw = true;
    assert(e.message === expectText, "Error.message expected " + expectText + " got " + e.message);
  }
  assert(threw, "api() must throw on error");
  const painted = win.document.getElementById("error")?.textContent || "";
  assert(painted === expectText, "#error expected " + expectText + " got " + painted);
}

// BT-C2-OFF-BYTE-IDENTICAL
await runApiCase({
  settingOn: false,
  code: APPROVED_CODE,
  message: APPROVED_MESSAGE,
  expectText: APPROVED_MESSAGE,
});
console.log("S51-SHOW-CODE-MARKER bt-c2-ok");

// BT-C3-ON-BYTE-EXACT
await runApiCase({
  settingOn: true,
  code: APPROVED_CODE,
  message: APPROVED_MESSAGE,
  expectText: APPROVED_ON,
});
console.log("S51-SHOW-CODE-MARKER bt-c3-ok");

// BT-C7-NO-CODE
await runApiCase({
  settingOn: true,
  code: "",
  message: APPROVED_MESSAGE,
  expectText: APPROVED_MESSAGE,
});
await runApiCase({
  settingOn: true,
  code: null,
  message: APPROVED_MESSAGE,
  expectText: APPROVED_MESSAGE,
});
console.log("S51-SHOW-CODE-MARKER bt-c7-ok");

// --- M-FREEIDLE-TOUCHED: free-idle helpers ignore showErrorCodeOn ---
const kopStart = js.indexOf("// --- K-OP (MVP installer B) ---");
const kopSave = js.indexOf("async function kioskOpSaveFreeIdleMinutes", kopStart);
assert(kopStart >= 0 && kopSave > kopStart, "K-OP free-idle helpers missing");
const freeDom = new JSDOM(
  `<!DOCTYPE html><html dir="rtl"><body>
    <input id="mgrFreeIdleMinutes" value="۱۰" />
    <p id="mgrFreeIdleErr" class="hidden"></p>
  </body></html>`,
  { url: "http://panel.test/" },
);
const freeWin = freeDom.window;
freeWin.showErrorCodeOn = true;
vm.createContext(freeWin);
vm.runInContext(js.slice(kopStart, kopSave), freeWin);
// Use a non-mapped code so the message path is exercised (not early forbidden/invalid returns).
const freeMsg = freeWin.kioskOpFreeIdleErrorMessage("station_busy", APPROVED_MESSAGE);
assert(
  freeMsg === APPROVED_MESSAGE,
  "free-idle must return server message unchanged, got: " + freeMsg,
);
assert(
  !String(freeMsg).includes("(کد:"),
  "free-idle error message must not append (کد: when showErrorCodeOn",
);
freeWin.kioskOpShowMgrFreeIdleErr(freeMsg);
const freePainted = freeWin.document.getElementById("mgrFreeIdleErr").textContent;
assert(!freePainted.includes("(کد:"), "free-idle #mgrFreeIdleErr must not show code");
assert(
  !js.slice(kopSave, kopSave + 800).includes("formatOperatorErrorDisplay"),
  "kioskOpSaveFreeIdleMinutes must not call formatOperatorErrorDisplay",
);
console.log("S51-SHOW-CODE-MARKER freeidle-ok");

console.log("s51-show-error-code-selftest: ok");
