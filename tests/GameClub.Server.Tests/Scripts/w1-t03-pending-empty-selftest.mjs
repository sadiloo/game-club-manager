import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const appJs = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/app.js");
const js = fs.readFileSync(appJs, "utf8");
const faStart = js.indexOf("function navFaCount");
const navClose = js.indexOf("function navCloseDrawer");
if (faStart < 0 || navClose < 0) {
  console.error("w1-t03 fail: missing pending nav block in app.js");
  process.exit(2);
}
const block = js.slice(faStart, navClose);

function assert(cond, msg) {
  if (!cond) {
    console.error("w1-t03 fail: " + msg);
    process.exit(1);
  }
}

const html = `<!DOCTYPE html><html dir="rtl"><body>
<ul id="manualSettleList"></ul>
<ul id="pendingC2cList"></ul>
<ul id="pendingWalletList"></ul>
<span id="navPendingBadge" class="hidden"></span>
</body></html>`;
const dom = new JSDOM(html, { pretendToBeVisual: true, url: "http://panel.test/operator/" });
const win = dom.window;
const ctx = {
  document: win.document,
  window: win,
  console: win.console,
  navigator: win.navigator,
  setTimeout: win.setTimeout,
  clearTimeout: win.clearTimeout,
};
vm.createContext(ctx);
vm.runInContext(block, ctx);

const { appendPendingEmpty, PENDING_EMPTY_COPY, navPendingCount, navPaintBadge } = ctx;

assert(PENDING_EMPTY_COPY.manual.includes("صف تسویه"), "manual copy");
assert(PENDING_EMPTY_COPY.c2c.includes("کارت‌به‌کارت"), "c2c copy");
assert(PENDING_EMPTY_COPY.wallet.includes("کیف پول"), "wallet copy");

["manualSettleList", "pendingC2cList", "pendingWalletList"].forEach((id, i) => {
  const keys = ["manual", "c2c", "wallet"];
  const ul = win.document.getElementById(id);
  appendPendingEmpty(ul, PENDING_EMPTY_COPY[keys[i]]);
  const li = ul.querySelector("li.pending-empty");
  assert(li, `${id} placeholder li`);
  assert(li.textContent === PENDING_EMPTY_COPY[keys[i]], `${id} text`);
});

assert(navPendingCount() === 0, "badge count excludes placeholders");
navPaintBadge();
const badge = win.document.getElementById("navPendingBadge");
assert(badge.classList.contains("hidden"), "badge hidden when zero");

const manual = win.document.getElementById("manualSettleList");
const real = win.document.createElement("li");
real.textContent = "row";
manual.appendChild(real);
assert(navPendingCount() === 1, "counts real row");

console.log("w1-t03-pending-empty-selftest: ok");
