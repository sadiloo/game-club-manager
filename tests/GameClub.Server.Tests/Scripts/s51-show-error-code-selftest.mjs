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

function okJson(obj) {
  const text = JSON.stringify(obj);
  return {
    ok: true,
    status: 200,
    text: async () => text,
  };
}

console.log("S51-SHOW-CODE-MARKER body-ran selftest-start");

// --- B1: rendered DOM label (M-LABEL-WRONG, X-LABEL-HELPER-TEXT-ADDED) ---
console.log("S51-SHOW-CODE-MARKER body-ran b1-label-dom");
{
  const labelDom = new JSDOM(indexHtml, { url: "http://panel.test/" });
  const doc = labelDom.window.document;
  const toggle = doc.getElementById("showErrorCodeToggle");
  assert(!!toggle, "showErrorCodeToggle must exist in rendered index.html");
  const label = toggle.closest("label");
  assert(!!label, "showErrorCodeToggle must sit inside a <label>");
  assert(
    label.textContent.trim() === SHOW_CODE_LABEL,
    "checkbox label textContent must be exactly «" + SHOW_CODE_LABEL + "», got: " + JSON.stringify(label.textContent.trim()),
  );
  const cafe = doc.getElementById("cafeSettings");
  assert(!!cafe && cafe.contains(label), "label must be inside #cafeSettings");
  const idleRow = doc.getElementById("mgrFreeIdleRow");
  assert(!!idleRow, "mgrFreeIdleRow must exist");
  assert(
    label.nextElementSibling === idleRow,
    "showErrorCode label must have no helper sibling before mgrFreeIdleRow; next was: " +
      (label.nextElementSibling ? label.nextElementSibling.outerHTML.slice(0, 120) : "null"),
  );
  for (const child of Array.from(label.childNodes)) {
    if (child.nodeType === 3) {
      assert(
        child.textContent.trim() === SHOW_CODE_LABEL || child.textContent.trim() === "",
        "label text node must be exactly SHOW_CODE_LABEL, got: " + JSON.stringify(child.textContent),
      );
    } else if (child.nodeType === 1) {
      assert(
        child === toggle,
        "label must contain only the checkbox element besides text, got: " + child.outerHTML.slice(0, 80),
      );
    }
  }
}
console.log("S51-SHOW-CODE-MARKER label-ok");

// --- api() slice with formatOperatorErrorDisplay (kept: C2/C3/C7 + prior format mutants) ---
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
  // Format-only cases (not B2): set the cache after init for C2/C3/C7 byte checks.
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

// --- B2: real-path saved setting → visible #error (no hand-set showErrorCodeOn) ---
console.log("S51-SHOW-CODE-MARKER body-ran b2-real-path");
{
  const dom = new JSDOM(indexHtml, { url: "http://panel.test/", pretendToBeVisual: true });
  const win = dom.window;
  const intervals = [];
  const origSetInterval = win.setInterval.bind(win);
  win.setInterval = (fn, ms, ...args) => {
    const id = origSetInterval(fn, ms, ...args);
    intervals.push(id);
    return id;
  };
  win.__prepaidRefreshIntervalMs = 24 * 60 * 60 * 1000;

  let stateShowErrorCode = false;
  const putBodies = [];
  let nextError = null;

  win.fetch = async (url, opts = {}) => {
    const u = String(url);
    const method = (opts.method || "GET").toUpperCase();
    if (method === "GET" && u.includes("/api/operator/shift/state")) {
      return okJson({
        showErrorCode: stateShowErrorCode,
        shiftsEnabled: false,
        multiOperatorEnabled: false,
        kioskFreeUseIdleMinutes: 5,
      });
    }
    if (method === "PUT" && u.includes("/api/operator/shift/settings")) {
      putBodies.push(String(opts.body || ""));
      let parsed = {};
      try {
        parsed = JSON.parse(opts.body || "{}");
      } catch (_) {
        parsed = {};
      }
      if (typeof parsed.showErrorCode === "boolean") {
        stateShowErrorCode = parsed.showErrorCode;
      }
      return okJson({
        showErrorCode: stateShowErrorCode,
        shiftsEnabled: !!parsed.shiftsEnabled,
        multiOperatorEnabled: !!parsed.multiOperatorEnabled,
        kioskFreeUseIdleMinutes: 5,
      });
    }
    if (nextError) {
      const err = nextError;
      return {
        ok: false,
        status: 400,
        text: async () =>
          JSON.stringify({ error: err.code, code: err.code, message: err.message }),
      };
    }
    return okJson({});
  };

  win.console = console;
  vm.createContext(win);
  vm.runInContext(js, win);
  // `let currentRole` is a vm context binding, not a window data property.
  vm.runInContext('currentRole = "Manager"', win);

  async function paintError() {
    nextError = { code: APPROVED_CODE, message: APPROVED_MESSAGE };
    let threw = false;
    try {
      await win.api("/api/operator/pending/probe");
    } catch (_) {
      threw = true;
    }
    nextError = null;
    assert(threw, "api() must throw on probe error");
    return win.document.getElementById("error")?.textContent || "";
  }

  // Default OFF before any state load (X-JS-DEFAULT-ON).
  const beforeState = await paintError();
  assert(
    beforeState === APPROVED_MESSAGE,
    "before state load, #error must be message-only (default OFF), got: " + beforeState,
  );

  // Hydrate from state=true (X-STATE-READ-DROPPED, X-TOGGLE-HYDRATE-DROPPED).
  stateShowErrorCode = true;
  await win.refreshCafeSettingsUi();
  const toggle = win.document.getElementById("showErrorCodeToggle");
  assert(!!toggle, "showErrorCodeToggle missing after panel load");
  assert(toggle.checked === true, "toggle must hydrate checked=true from state.showErrorCode");
  const afterOn = await paintError();
  assert(
    afterOn === APPROVED_ON,
    "after state true, #error must be ON format, got: " + afterOn,
  );

  // State false → OFF paint.
  stateShowErrorCode = false;
  await win.refreshCafeSettingsUi();
  assert(toggle.checked === false, "toggle must hydrate checked=false from state.showErrorCode");
  const afterOff = await paintError();
  assert(
    afterOff === APPROVED_MESSAGE,
    "after state false, #error must be message-only, got: " + afterOff,
  );

  // Save click: PUT body + cache update (X-PUT-BODY-DROPPED, X-SAVE-CACHE-DROPPED).
  toggle.checked = true;
  putBodies.length = 0;
  const saveBtn = win.document.getElementById("saveCafeSettingsBtn");
  assert(!!saveBtn, "saveCafeSettingsBtn missing");
  assert(typeof saveBtn.onclick === "function", "saveCafeSettingsBtn must have bindClick handler");
  await saveBtn.onclick();
  assert(putBodies.length === 1, "save must PUT shift/settings once, got " + putBodies.length);
  let putParsed = {};
  try {
    putParsed = JSON.parse(putBodies[0]);
  } catch (_) {
    putParsed = {};
  }
  assert(
    typeof putParsed.showErrorCode === "boolean",
    "PUT body showErrorCode must be boolean, got: " + JSON.stringify(putParsed),
  );
  assert(
    putParsed.showErrorCode === true,
    "PUT body showErrorCode must equal checkbox (true), got: " + putParsed.showErrorCode,
  );

  const afterSave = await paintError();
  assert(
    afterSave === APPROVED_ON,
    "after save true, cache must update so next #error uses ON format, got: " + afterSave,
  );

  for (const id of intervals) {
    win.clearInterval(id);
  }
}
console.log("S51-SHOW-CODE-MARKER b2-real-path-ok");

console.log("s51-show-error-code-selftest: ok");
