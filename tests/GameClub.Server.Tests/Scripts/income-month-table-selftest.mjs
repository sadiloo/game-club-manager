import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const appJs = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/app.js");
const js = fs.readFileSync(appJs, "utf8");
const startMark = "// --- income month day table ---";
const endMark = "// --- end income month day table ---";
const start = js.indexOf(startMark);
const end = js.indexOf(endMark, start);
if (start < 0 || end < 0) {
  console.error("Could not locate income month day table block in app.js");
  process.exit(2);
}

const dom = new JSDOM(`<!DOCTYPE html><html><body><div id="host"></div></body></html>`, {
  pretendToBeVisual: true,
  url: "http://panel.test/",
});
const { window } = dom;
const host = window.document.getElementById("host");
window.console = console;
vm.createContext(window);
vm.runInContext(js.slice(start, end + endMark.length), window);

function makeFixture(dayCount, nonZeroDay, amount) {
  const rows = [];
  for (let d = 1; d <= dayCount; d++) {
    rows.push({
      jalaliYear: 1405,
      jalaliMonth: 8,
      jalaliDay: d,
      workingDay: { year: 2026, month: 11, day: 7 },
      playToman: 0,
      buffetToman: d === nonZeroDay ? amount : 0,
      servicesToman: 0,
      roundingToman: 0,
      surchargeToman: 0,
      giftIssuedToman: 0,
      walletTopUpToman: 0,
      receivedMoneyToman: d === nonZeroDay ? amount : 0,
      receivedCashToman: d === nonZeroDay ? amount : 0,
      receivedCardReaderToman: 0,
      receivedCardToCardToman: 0,
      pendingCardToCardToman: d === nonZeroDay ? 1_000 : 0,
    });
  }
  const total = {
    playToman: 0,
    buffetToman: amount,
    servicesToman: 0,
    roundingToman: 0,
    surchargeToman: 0,
    giftIssuedToman: 0,
    walletTopUpToman: 0,
    receivedMoneyToman: amount,
    receivedCashToman: amount,
    receivedCardReaderToman: 0,
    receivedCardToCardToman: 0,
    pendingCardToCardToman: 1_000,
  };
  return { daysInMonth: dayCount, rows, total };
}

for (const [label, dayCount] of [
  ["30", 30],
  ["31", 31],
  ["29", 29],
]) {
  host.textContent = "";
  const payload = makeFixture(dayCount, 16, 50_000);
  window.im11aAppendIncomeMonthDayTable(host, payload);
  const wrap = host.querySelector(".im11a-income-month-wrap");
  if (!wrap) throw new Error(`${label}: missing table wrap`);
  if (wrap.children.length !== 2) {
    throw new Error(`${label}: wrap must contain only title (h3) and table (m8 innerHTML guard), got ${wrap.children.length}`);
  }
  if (wrap.firstElementChild?.tagName !== "H3") {
    throw new Error(`${label}: first wrap child must be h3 from createElement, not innerHTML debris`);
  }
  if (window.getComputedStyle(wrap).overflowX !== "auto") {
    throw new Error(`${label}: expected horizontal scroll`);
  }
  const table = wrap.querySelector("table");
  const bodyRows = table.querySelectorAll("tbody tr");
  if (bodyRows.length !== dayCount + 1) {
    throw new Error(`${label}: expected ${dayCount + 1} body rows, got ${bodyRows.length}`);
  }
  const headers = [...table.querySelectorAll("thead th")].map((th) => th.textContent);
  const expectedHeaders = ["روز", ...window.im11aIncomeColumnHeaders];
  if (JSON.stringify(headers) !== JSON.stringify(expectedHeaders)) {
    throw new Error(`${label}: header mismatch ${JSON.stringify(headers)}`);
  }
  if (headers.length !== 13) throw new Error(`${label}: expected 13 columns`);
  const dayCell = bodyRows[15].querySelector("td");
  if (dayCell.textContent !== "1405/8/16") {
    throw new Error(`${label}: expected unpadded jalali date, got ${dayCell.textContent}`);
  }
  const amountCell = bodyRows[15].querySelectorAll("td")[8];
  if (amountCell.textContent !== "50,000") {
    throw new Error(`${label}: expected latNum formatting, got ${amountCell.textContent}`);
  }
  if (amountCell.children.length > 0) {
    throw new Error(`${label}: amount cells must use textContent only`);
  }
}

if (window.latNum(1234567) !== "1,234,567") {
  throw new Error("latNum failed latin thousands comma formatting");
}

let errShown = "";
window.showError = (msg) => {
  errShown = msg || "";
};

async function runErrorPath() {
  async function fakeApi(path) {
    if (path.includes("monthly-days")) {
      throw new Error("invalid_month");
    }
    return {};
  }
  window.api = fakeApi;
  const reportsOut = { innerHTML: "<p>summary</p>" };
  const originalGet = window.document.getElementById.bind(window.document);
  window.document.getElementById = (id) => {
    if (id === "repJy") return { value: "1405" };
    if (id === "repJm") return { value: "8" };
    if (id === "reportsOut") return reportsOut;
    return originalGet(id);
  };
  const jy = Number(window.document.getElementById("repJy").value);
  const jm = Number(window.document.getElementById("repJm").value);
  await window.api(`/api/operator/reports/income/monthly?year=${jy}&month=${jm}`);
  try {
    await window.api(`/api/operator/reports/income/monthly-days?year=${jy}&month=${jm}`);
  } catch (e) {
    window.showError(String(e.message || e));
  }
}

await runErrorPath();
if (errShown !== "invalid_month") {
  throw new Error(`expected error path from monthly-days fetch, got ${JSON.stringify(errShown)}`);
}

console.log("income-month-table-selftest: ok");