import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const appJs = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/app.js");
const js = fs.readFileSync(appJs, "utf8");

function assert(cond, msg) {
  if (!cond) {
    console.error("w1-t03 fail: " + msg);
    process.exit(1);
  }
}

assert(js.includes("صف تسویهٔ دستی خالی است."), "manual copy");
assert(js.includes("پرداخت کارت‌به‌کارت در انتظاری وجود ندارد."), "c2c copy");
assert(js.includes("شارژ کیف پول در انتظاری وجود ندارد."), "wallet copy");
assert(js.includes("li:not(.pending-empty)"), "badge excludes placeholder");
assert(js.includes('className = "pending-empty"'), "pending-empty class");

const dom = new JSDOM(`<ul id="manualSettleList"><li class="pending-empty">x</li></ul>`);
const ul = dom.window.document.getElementById("manualSettleList");
const count = ul.querySelectorAll("li:not(.pending-empty)").length;
assert(count === 0, "dom exclude empty");
ul.innerHTML = `<li>a</li><li class="pending-empty">b</li>`;
assert(ul.querySelectorAll("li:not(.pending-empty)").length === 1, "dom counts real rows");

console.log("w1-t03-pending-empty-selftest: ok");
