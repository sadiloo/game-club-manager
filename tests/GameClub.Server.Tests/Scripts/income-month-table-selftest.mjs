import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { execSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const appJs = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/app.js");
const js = fs.readFileSync(appJs, "utf8");
const sharedStartMark = "function renderReportsTable(title, headers, rows)";
const startMark = "// --- income month day table ---";
const endMark = "// --- end income month day table ---";
const aggregateMark = "function aggregateIncomeBreakdowns(body)";
const sharedStart = js.indexOf(aggregateMark);
const summaryEnd = js.indexOf("const historyTableHeaders", js.indexOf("function renderIncomeSummary(body)"));
const start = js.indexOf(startMark);
const end = js.indexOf(endMark, start);
if (sharedStart < 0 || summaryEnd < 0 || start < 0 || end < 0) {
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
const sharedChunk = js.slice(sharedStart, summaryEnd);
const tableChunk = js.slice(start, end + endMark.length);
vm.runInContext(`${sharedChunk}\n${tableChunk}`, window);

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
  if (headers[12] !== "کارت‌به‌کارت در انتظار") {
    throw new Error(`${label}: pending column header missing (X16)`);
  }
  const totalRow = bodyRows[bodyRows.length - 1];
  if (totalRow.querySelector("td")?.textContent !== "جمع") {
    throw new Error(`${label}: total row must be جمع, not last day row (X18)`);
  }
  const dayCell = bodyRows[15].querySelector("td");
  if (dayCell.textContent !== "1405/8/16") {
    throw new Error(`${label}: expected unpadded jalali date, got ${dayCell.textContent}`);
  }
  const amountCell = bodyRows[15].querySelectorAll("td")[8];
  if (amountCell.textContent !== "50,000") {
    throw new Error(`${label}: expected im11aLatNum formatting, got ${amountCell.textContent}`);
  }
  if (amountCell.querySelectorAll("img").length > 0) {
    throw new Error(`${label}: amount cells must not parse HTML (X17); use textContent only`);
  }
  if (dayCell.querySelectorAll("img").length > 0) {
    throw new Error(`${label}: day cells must not parse HTML (X20); use textContent only`);
  }
  const pendingCell = bodyRows[15].querySelectorAll("td")[12];
  if (pendingCell.textContent !== "1,000") {
    throw new Error(`${label}: pending cell missing (X16), got ${pendingCell?.textContent}`);
  }
  const totalPendingCell = totalRow.querySelectorAll("td")[12];
  if (totalPendingCell.textContent !== "1,000") {
    throw new Error(`${label}: total row must use total.pending not last day (X18), got ${totalPendingCell?.textContent}`);
  }
}

if (window.im11aLatNum(1234567) !== "1,234,567") {
  throw new Error("im11aLatNum failed latin thousands comma formatting");
}

const xssPayload = "<img src=x onerror=1>";
function assertTextCellNoHtmlInjection(tableHost, label) {
  const row = tableHost.querySelector(".im11a-income-month-wrap tbody tr");
  if (!row) throw new Error(`${label}: missing data row for XSS fixture`);
  const dayCell = row.querySelector("td");
  const amountCell = row.querySelectorAll("td")[2];
  if (dayCell.querySelectorAll("img").length !== 0) {
    throw new Error(`${label}: day cell must not create img nodes (X20 innerHTML)`);
  }
  if (amountCell.querySelectorAll("img").length !== 0) {
    throw new Error(`${label}: amount cell must not create img nodes (X17 innerHTML)`);
  }
  const expectedDay = `${xssPayload}/8/16`;
  if (dayCell.textContent !== expectedDay) {
    throw new Error(`${label}: day cell textContent must equal literal XSS string, got ${JSON.stringify(dayCell.textContent)}`);
  }
  if (amountCell.textContent !== xssPayload) {
    throw new Error(`${label}: amount cell textContent must equal literal XSS string, got ${JSON.stringify(amountCell.textContent)}`);
  }
}

host.textContent = "";
window.im11aAppendIncomeMonthDayTable(host, {
  daysInMonth: 1,
  rows: [
    {
      jalaliYear: xssPayload,
      jalaliMonth: 8,
      jalaliDay: 16,
      workingDay: { year: 2026, month: 11, day: 7 },
      playToman: 0,
      buffetToman: xssPayload,
      servicesToman: 0,
      roundingToman: 0,
      surchargeToman: 0,
      giftIssuedToman: 0,
      walletTopUpToman: 0,
      receivedMoneyToman: 0,
      receivedCashToman: 0,
      receivedCardReaderToman: 0,
      receivedCardToCardToman: 0,
      pendingCardToCardToman: 0,
    },
  ],
  total: {
    playToman: 0,
    buffetToman: 0,
    servicesToman: 0,
    roundingToman: 0,
    surchargeToman: 0,
    giftIssuedToman: 0,
    walletTopUpToman: 0,
    receivedMoneyToman: 0,
    receivedCashToman: 0,
    receivedCardReaderToman: 0,
    receivedCardToCardToman: 0,
    pendingCardToCardToman: 0,
  },
});
assertTextCellNoHtmlInjection(host, "xss");

const repoRoot = path.resolve(here, "../../..");
const mainApp = execSync("git show 9caeffe:src/GameClub.Server/wwwroot/operator/app.js", { cwd: repoRoot }).toString();
const mainAggMark = "function aggregateIncomeBreakdowns(body)";
const mainSumMark = "function renderIncomeSummary(body)";
const mainAggStart = mainApp.indexOf(mainAggMark);
const mainSumStart = mainApp.indexOf(mainSumMark);
const mainEnd = mainApp.indexOf("const historyTableHeaders", mainSumStart);
const mainDom = new JSDOM(`<!DOCTYPE html><html><body></body></html>`, { url: "http://main.test/" });
vm.createContext(mainDom.window);
vm.runInContext(mainApp.slice(mainAggStart, mainEnd), mainDom.window);
const mainRender = mainDom.window.renderIncomeSummary;
const emptyBreakdowns = { byStation: [], byOperator: [], destinationCards: [] };
for (const [label, body] of [
  [
    "null-play",
    {
      ...emptyBreakdowns,
      playToman: null,
      buffetToman: null,
      servicesToman: null,
      roundingToman: null,
      surchargeToman: null,
      giftIssuedToman: null,
      walletTopUpToman: null,
      receivedMoneyToman: null,
      receivedCashToman: null,
      receivedCardReaderToman: null,
      receivedCardToCardToman: null,
    },
  ],
  [
    "undefined-play",
    {
      ...emptyBreakdowns,
      playToman: undefined,
      buffetToman: undefined,
    },
  ],
  [
    "empty-string-play",
    {
      ...emptyBreakdowns,
      playToman: "",
      buffetToman: "",
    },
  ],
  [
    "station-null-money",
    {
      playToman: 100,
      buffetToman: 0,
      servicesToman: 0,
      roundingToman: 0,
      surchargeToman: 0,
      giftIssuedToman: 0,
      walletTopUpToman: 0,
      receivedMoneyToman: 100,
      receivedCashToman: 0,
      receivedCardReaderToman: 0,
      receivedCardToCardToman: 0,
      byStation: [{ stationId: "s1", receivedMoneyToman: null }],
      byOperator: [{ operatorId: "o1", receivedMoneyToman: undefined }],
      destinationCards: [{ destinationCardId: "c1", totalToman: "" }],
    },
  ],
]) {
  const current = window.renderIncomeSummary(body);
  const expected = mainRender(body);
  if (current !== expected) {
    throw new Error(
      `renderIncomeSummary default must match main for ${label}; lengths ${current.length} vs ${expected.length}`
    );
  }
}

let errShown = "";
window.showError = (msg) => {
  errShown = msg || "";
};

const reportsOutErr = window.document.createElement("div");
reportsOutErr.id = "reportsOut";
window.document.body.appendChild(reportsOutErr);
const errInputs = {
  repJy: { value: "1405" },
  repJm: { value: "0" },
};
await window.im11aLoadMonthlyIncomeReports({
  api: async (path) => {
    if (path.includes("monthly-days")) {
      throw new Error("ماه نامعتبر است");
    }
    return { monthlyIncome: { receivedMoneyToman: 0 } };
  },
  getElementById: (id) => {
    if (id === "repJy") return errInputs.repJy;
    if (id === "repJm") return errInputs.repJm;
    if (id === "reportsOut") return reportsOutErr;
    return window.document.getElementById(id);
  },
  renderIncomeSummary: window.renderIncomeSummary,
  im11aAppendIncomeMonthDayTable: window.im11aAppendIncomeMonthDayTable,
  showError: (msg) => {
    errShown = msg || "";
  },
});
if (errShown !== "ماه نامعتبر است") {
  throw new Error(`expected error from monthlyIncome handler, got ${JSON.stringify(errShown)}`);
}
if (reportsOutErr.querySelector(".im11a-income-month-wrap")) {
  throw new Error("error path must not leave stale day table");
}

let resolveMonth9Days;
const month9DaysP = new Promise((resolve) => {
  resolveMonth9Days = resolve;
});
function makeMonthMarker(month, amount) {
  const rows = [];
  for (let d = 1; d <= 30; d++) {
    rows.push({
      jalaliYear: 1405,
      jalaliMonth: month,
      jalaliDay: d,
      workingDay: { year: 2026, month: 11, day: 7 },
      playToman: 0,
      buffetToman: d === 1 ? amount : 0,
      servicesToman: 0,
      roundingToman: 0,
      surchargeToman: 0,
      giftIssuedToman: 0,
      walletTopUpToman: 0,
      receivedMoneyToman: d === 1 ? amount : 0,
      receivedCashToman: d === 1 ? amount : 0,
      receivedCardReaderToman: 0,
      receivedCardToCardToman: 0,
      pendingCardToCardToman: 0,
    });
  }
  return {
    daysInMonth: 30,
    rows,
    total: {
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
      pendingCardToCardToman: 0,
    },
  };
}

const dailySummaryFixture = {
  playToman: 0,
  buffetToman: 1_234_567,
  servicesToman: 0,
  roundingToman: 0,
  surchargeToman: 0,
  giftIssuedToman: 0,
  walletTopUpToman: 0,
  receivedMoneyToman: 1_234_567,
  receivedCashToman: 1_234_567,
  receivedCardReaderToman: 0,
  receivedCardToCardToman: 0,
  byStation: [],
  byOperator: [],
  destinationCards: [],
};
const dailyHtml = window.renderIncomeSummary(dailySummaryFixture);
if (dailyHtml.includes("1,234,567")) {
  throw new Error("renderIncomeSummary default must match main (no comma grouping in daily/yearly)");
}
if (!dailyHtml.includes("1234567")) {
  throw new Error("daily summary missing unformatted amount");
}
const monthlyHtml = window.renderIncomeSummary(dailySummaryFixture, window.im11aFmtToman);
if (!monthlyHtml.includes("1,234,567")) {
  throw new Error("monthly view must comma-format summary amounts");
}

const reportsOutStale = window.document.createElement("div");
reportsOutStale.id = "reportsOut";
window.document.body.appendChild(reportsOutStale);
const originalGet = window.document.getElementById.bind(window.document);
function makeMonthPayload(month, amount) {
  const body = makeMonthMarker(month, amount);
  return {
    ...body,
    monthlyIncome: {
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
    },
  };
}
const fakeApiStale = async (path) => {
  if (path.includes("monthly-days") && path.includes("month=9")) {
    return month9DaysP;
  }
  if (path.includes("monthly-days") && path.includes("month=10")) {
    return makeMonthPayload(10, 10_000);
  }
  throw new Error(`unexpected stale-test path ${path}`);
};
const loadMonth = (jm) =>
  window.im11aLoadMonthlyIncomeReports({
    api: fakeApiStale,
    getElementById: (id) => {
      if (id === "repJy") return { value: "1405" };
      if (id === "repJm") return { value: String(jm) };
      if (id === "reportsOut") return reportsOutStale;
      return originalGet(id);
    },
    renderIncomeSummary: window.renderIncomeSummary,
    im11aAppendIncomeMonthDayTable: window.im11aAppendIncomeMonthDayTable,
    showError: () => {},
  });
const p9 = loadMonth(9);
const p10 = loadMonth(10);
await p10;
resolveMonth9Days(makeMonthPayload(9, 9_000));
await p9;
const firstBodyRow = reportsOutStale.querySelector(".im11a-income-month-wrap tbody tr");
const cashCell = firstBodyRow?.querySelectorAll("td")[9];
if (!cashCell || cashCell.textContent !== "10,000") {
  throw new Error(
    `stale monthly-days response must be dropped; expected month 10 table cash 10,000 got ${cashCell?.textContent}`
  );
}
if (!reportsOutStale.innerHTML.includes("10,000")) {
  throw new Error("summary must reflect latest month-10 response, not month 9");
}

console.log("income-month-table-selftest: ok");