import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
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
const apiSlice = js.slice(js.indexOf("function showError(msg)"), js.indexOf("async function loadCatalog()"));
vm.runInContext(
  `${apiSlice}\n${sharedChunk}\n${tableChunk}\nwindow.api = api;\nwindow.showError = showError;`,
  window
);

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

const mainFixture = path.resolve(here, "../Fixtures/render-income-summary-main-9caeffe.js");
const mainDom = new JSDOM(`<!DOCTYPE html><html><body></body></html>`, { url: "http://main.test/" });
vm.createContext(mainDom.window);
vm.runInContext(fs.readFileSync(mainFixture, "utf8"), mainDom.window);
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
const operatorBreakdownBody = {
  ...emptyBreakdowns,
  playToman: 0,
  buffetToman: 0,
  servicesToman: 0,
  roundingToman: 0,
  surchargeToman: 0,
  giftIssuedToman: 0,
  walletTopUpToman: 0,
  receivedMoneyToman: 5_678_901,
  receivedCashToman: 0,
  receivedCardReaderToman: 0,
  receivedCardToCardToman: 0,
  byOperator: [{ operatorId: "op-a", receivedMoneyToman: 5_678_901 }],
};
const monthlyOperatorHtml = window.renderIncomeSummary(operatorBreakdownBody, window.im11aFmtToman);
if (!monthlyOperatorHtml.includes("5,678,901")) {
  throw new Error("J6/N1b: monthly summary must comma-format byOperator amounts");
}
if (monthlyOperatorHtml.match(/5678901/)) {
  throw new Error("J6/N1b: byOperator must not show unformatted operator amount");
}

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

for (const id of ["reportsOut", "error", "repJy", "repJm"]) {
  window.document.querySelectorAll(`#${id}`).forEach((el) => el.remove());
}
const f3Host = window.document.createElement("div");
f3Host.innerHTML = `
<div id="error"></div>
<input id="repJy" value="1405" />
<input id="repJm" value="9" />
<div id="reportsOut"></div>`;
window.document.body.appendChild(f3Host);

let releaseMonth9Late500;
const month9Late500 = new Promise((resolve) => {
  releaseMonth9Late500 = resolve;
});
const month10Payload = makeMonthPayload(10, 10_000);
const month9ErrMsg = "month 9 server fault";
window.fetch = async (input) => {
  const url = String(input);
  if (url.includes("monthly-days") && url.includes("month=9")) {
    await month9Late500;
    return {
      ok: false,
      status: 500,
      text: async () => JSON.stringify({ message: month9ErrMsg, code: "server_error" }),
    };
  }
  if (url.includes("monthly-days") && url.includes("month=10")) {
    return { ok: true, status: 200, text: async () => JSON.stringify(month10Payload) };
  }
  throw new Error(`F3/N6 unexpected fetch ${url}`);
};

window.document.getElementById("repJm").value = "9";
const f3Month9 = window.im11aLoadMonthlyIncomeReports();
window.document.getElementById("repJm").value = "10";
const f3Month10 = window.im11aLoadMonthlyIncomeReports();
await f3Month10;
releaseMonth9Late500();
await f3Month9.catch(() => {});

const errorBanner = window.document.getElementById("error");
if (errorBanner.textContent) {
  throw new Error(
    `F3/N6: stale month-9 HTTP 500 must not paint #error over month-10 table, got ${JSON.stringify(errorBanner.textContent)}`
  );
}
const reportsOutF3 = window.document.getElementById("reportsOut");
const firstBodyRow = reportsOutF3.querySelector(".im11a-income-month-wrap tbody tr");
const cashCell = firstBodyRow?.querySelectorAll("td")[9];
if (!cashCell || cashCell.textContent !== "10,000") {
  throw new Error(
    `F3/N6: stale response dropped; expected month 10 table cash 10,000 got ${cashCell?.textContent}`
  );
}
if (!reportsOutF3.innerHTML.includes("10,000")) {
  throw new Error("F3/N6: summary must reflect latest month-10 response, not month 9");
}

const n6ErrorEl = () => window.document.getElementById("error");

let releaseLateMonth9;
let lateMonth9Gate = Promise.resolve();
function resetLateMonth9Gate() {
  lateMonth9Gate = new Promise((resolve) => {
    releaseLateMonth9 = resolve;
  });
}
function installMonthlyFetch({ month9Late, month10FailMsg, month10OkPayload }) {
  window.fetch = async (input) => {
    const url = String(input);
    if (url.includes("monthly-days") && url.includes("month=9")) {
      if (month9Late) await lateMonth9Gate;
      return {
        ok: false,
        status: 500,
        text: async () => JSON.stringify({ message: month9ErrMsg, code: "server_error" }),
      };
    }
    if (url.includes("monthly-days") && url.includes("month=10")) {
      if (month10FailMsg) {
        return {
          ok: false,
          status: 500,
          text: async () => JSON.stringify({ message: month10FailMsg, code: "server_error" }),
        };
      }
      return { ok: true, status: 200, text: async () => JSON.stringify(month10OkPayload) };
    }
    throw new Error(`N6/r6c unexpected monthly fetch ${url}`);
  };
}

// (1b) Current month 10 fails; stale month 9 must not replace that banner.
n6ErrorEl().textContent = "";
resetLateMonth9Gate();
const month10CurrentFault = "month 10 current fault";
installMonthlyFetch({ month9Late: true, month10FailMsg: month10CurrentFault, month10OkPayload: month10Payload });
window.document.getElementById("repJm").value = "9";
const n6bMonth9 = window.im11aLoadMonthlyIncomeReports();
window.document.getElementById("repJm").value = "10";
const n6bMonth10 = window.im11aLoadMonthlyIncomeReports();
await n6bMonth10.catch(() => {});
if (n6ErrorEl().textContent !== month10CurrentFault) {
  throw new Error(
    `N6/r6c-1b: month 10 current failure must paint #error, got ${JSON.stringify(n6ErrorEl().textContent)}`
  );
}
releaseLateMonth9();
await n6bMonth9.catch(() => {});
if (n6ErrorEl().textContent !== month10CurrentFault) {
  throw new Error(
    `N6/r6c-1b: stale month-9 must leave month-10 error unchanged, got ${JSON.stringify(n6ErrorEl().textContent)}`
  );
}

// (1c) Grid error must survive a late stale month-9 load (month 9 was in flight, then superseded).
const gridFault = "grid background fault";
n6ErrorEl().textContent = "";
resetLateMonth9Gate();
window.fetch = async (input) => {
  const url = String(input);
  if (url.includes("/api/operator/grid")) {
    return {
      ok: false,
      status: 500,
      text: async () => JSON.stringify({ message: gridFault, code: "server_error" }),
    };
  }
  if (url.includes("monthly-days") && url.includes("month=9")) {
    await lateMonth9Gate;
    return {
      ok: false,
      status: 500,
      text: async () => JSON.stringify({ message: month9ErrMsg, code: "server_error" }),
    };
  }
  if (url.includes("monthly-days") && url.includes("month=10")) {
    return { ok: true, status: 200, text: async () => JSON.stringify(month10Payload) };
  }
  throw new Error(`N6/r6c-1c unexpected fetch ${url}`);
};
window.document.getElementById("repJm").value = "9";
const n6cMonth9 = window.im11aLoadMonthlyIncomeReports();
window.document.getElementById("repJm").value = "10";
const n6cMonth10 = window.im11aLoadMonthlyIncomeReports();
await n6cMonth10;
await window.api("/api/operator/grid", { background: true }).catch(() => {});
if (n6ErrorEl().textContent !== gridFault) {
  throw new Error(
    `N6/r6c-1c: grid HTTP 500 must paint #error, got ${JSON.stringify(n6ErrorEl().textContent)}`
  );
}
releaseLateMonth9();
await n6cMonth9.catch(() => {});
if (n6ErrorEl().textContent !== gridFault) {
  throw new Error(
    `N6/r6c-1c: stale month-9 must leave grid #error unchanged, got ${JSON.stringify(n6ErrorEl().textContent)}`
  );
}

// (2) Current monthly-days load (via im11aLoad) paints #error on failure.
const currentMonthlyFault = "current monthly-days im11a load fault";
window.fetch = async (input) => {
  const url = String(input);
  if (url.includes("/api/operator/reports/income/monthly-days") && url.includes("month=8")) {
    return {
      ok: false,
      status: 500,
      text: async () => JSON.stringify({ message: currentMonthlyFault, code: "server_error" }),
    };
  }
  throw new Error(`N6/r6c-2 unexpected fetch ${url}`);
};
n6ErrorEl().textContent = "";
window.document.getElementById("repJm").value = "8";
await window.im11aLoadMonthlyIncomeReports().catch(() => {});
if (n6ErrorEl().textContent !== currentMonthlyFault) {
  throw new Error(
    `N6/r6c-2: current monthly-days load must paint #error, got ${JSON.stringify(n6ErrorEl().textContent)}`
  );
}

// (3) Grid background failure paints #error via default api().
window.fetch = async (input) => {
  const url = String(input);
  if (url.includes("/api/operator/grid")) {
    return {
      ok: false,
      status: 500,
      text: async () => JSON.stringify({ message: gridFault, code: "server_error" }),
    };
  }
  throw new Error(`N6/r6c-3 unexpected fetch ${url}`);
};
n6ErrorEl().textContent = "";
await window.api("/api/operator/grid", { background: true }).catch(() => {});
if (n6ErrorEl().textContent !== gridFault) {
  throw new Error(`N6/r6c-3: grid background HTTP 500 must paint #error, got ${JSON.stringify(n6ErrorEl().textContent)}`);
}

// --- F4 / r7: clear #error on current monthly success only ---
const invalidMonthMsg = "ماه نامعتبر است";
const f4Month10Fault = "month 10 current fault F4-3";
const f4ReportsOut = window.document.getElementById("reportsOut");

// (1) Invalid month 13 error, then valid month 10: table + empty #error.
window.fetch = async (input) => {
  const url = String(input);
  if (url.includes("monthly-days") && url.includes("month=13")) {
    return {
      ok: false,
      status: 400,
      text: async () => JSON.stringify({ message: invalidMonthMsg }),
    };
  }
  if (url.includes("monthly-days") && url.includes("month=10")) {
    return { ok: true, status: 200, text: async () => JSON.stringify(month10Payload) };
  }
  throw new Error(`F4/r7-1 unexpected fetch ${url}`);
};
n6ErrorEl().textContent = "";
window.document.getElementById("repJm").value = "13";
await window.im11aLoadMonthlyIncomeReports().catch(() => {});
if (n6ErrorEl().textContent !== invalidMonthMsg) {
  throw new Error(
    `F4/r7-1: month 13 must paint error first, got ${JSON.stringify(n6ErrorEl().textContent)}`
  );
}
window.document.getElementById("repJm").value = "10";
await window.im11aLoadMonthlyIncomeReports();
if (n6ErrorEl().textContent) {
  throw new Error(
    `F4/r7-1: successful month 10 must clear prior error, got ${JSON.stringify(n6ErrorEl().textContent)}`
  );
}
if (!f4ReportsOut.querySelector(".im11a-income-month-wrap")) {
  throw new Error("F4/r7-1: month 10 success must render income month-day table");
}

// (2) Daily-report error, then successful monthly load clears #error.
const dailyReportFault = "daily report fault F4-2";
window.fetch = async (input) => {
  const url = String(input);
  if (url.includes("/income/daily")) {
    return {
      ok: false,
      status: 500,
      text: async () => JSON.stringify({ message: dailyReportFault }),
    };
  }
  if (url.includes("monthly-days") && url.includes("month=10")) {
    return { ok: true, status: 200, text: async () => JSON.stringify(month10Payload) };
  }
  throw new Error(`F4/r7-2 unexpected fetch ${url}`);
};
n6ErrorEl().textContent = "";
await window
  .api("/api/operator/reports/income/daily?year=2026&month=11&day=7")
  .catch(() => {});
if (n6ErrorEl().textContent !== dailyReportFault) {
  throw new Error(
    `F4/r7-2: daily report failure must paint #error, got ${JSON.stringify(n6ErrorEl().textContent)}`
  );
}
window.document.getElementById("repJm").value = "10";
await window.im11aLoadMonthlyIncomeReports();
if (n6ErrorEl().textContent) {
  throw new Error(
    `F4/r7-2: successful monthly load must clear daily error, got ${JSON.stringify(n6ErrorEl().textContent)}`
  );
}

// (3) Stale month-9 success must not clear a current month-10 error banner.
n6ErrorEl().textContent = "";
resetLateMonth9Gate();
const month9OkPayload = makeMonthPayload(9, 3_000);
window.fetch = async (input) => {
  const url = String(input);
  if (url.includes("monthly-days") && url.includes("month=9")) {
    await lateMonth9Gate;
    return { ok: true, status: 200, text: async () => JSON.stringify(month9OkPayload) };
  }
  if (url.includes("monthly-days") && url.includes("month=10")) {
    return {
      ok: false,
      status: 500,
      text: async () => JSON.stringify({ message: f4Month10Fault }),
    };
  }
  throw new Error(`F4/r7-3 unexpected fetch ${url}`);
};
window.document.getElementById("repJm").value = "9";
const f4Stale9 = window.im11aLoadMonthlyIncomeReports();
window.document.getElementById("repJm").value = "10";
const f4Month10Fail = window.im11aLoadMonthlyIncomeReports();
await f4Month10Fail.catch(() => {});
if (n6ErrorEl().textContent !== f4Month10Fault) {
  throw new Error(
    `F4/r7-3: month 10 failure must paint #error, got ${JSON.stringify(n6ErrorEl().textContent)}`
  );
}
releaseLateMonth9();
await f4Stale9;
if (n6ErrorEl().textContent !== f4Month10Fault) {
  throw new Error(
    `F4/r7-3: stale month-9 success must not clear month-10 error, got ${JSON.stringify(n6ErrorEl().textContent)}`
  );
}

// (4) Stale month-9 failure must not paint over current month-10 success (also N6/F3).
// Re-assert after prior tests disturbed fetch: covered by F3 block above when run in order.

const summaryMarker = 9_876_543;
const incomeBody = {
  playToman: 0,
  buffetToman: summaryMarker,
  servicesToman: 0,
  roundingToman: 0,
  surchargeToman: 0,
  giftIssuedToman: 0,
  walletTopUpToman: 0,
  receivedMoneyToman: summaryMarker,
  receivedCashToman: summaryMarker,
  receivedCardReaderToman: 0,
  receivedCardToCardToman: 0,
  byStation: [],
  byOperator: [],
  destinationCards: [],
};
const btnDomHtml = `<!DOCTYPE html><html><body>
<div id="error"></div>
<input id="repJy" value="1405" />
<input id="repJm" value="8" />
<input id="repJd" value="16" />
<div id="reportsOut"></div>
<button id="dailyIncomeBtn" type="button"></button>
<button id="monthlyIncomeBtn" type="button"></button>
<button id="yearlyIncomeBtn" type="button"></button>
</body></html>`;
const btnDom = new JSDOM(btnDomHtml, { url: "http://buttons.test/" });
const btnWindow = btnDom.window;
btnWindow.console = console;
vm.createContext(btnWindow);
vm.runInContext(
  `${apiSlice}\n${sharedChunk}\n${tableChunk}\nwindow.api = api;\nwindow.showError = showError;`,
  btnWindow
);
const sliceBind = (mark) => {
  const i = js.indexOf(`bindClick("${mark}"`);
  if (i < 0) throw new Error(`T-B: missing bindClick(${mark}) in app.js`);
  const end = js.indexOf("});", i);
  if (end < 0) throw new Error(`T-B: unterminated bindClick(${mark})`);
  return `${js.slice(i, end + 3)}\n`;
};
const incomeButtonBinds =
  sliceBind("dailyIncomeBtn") + sliceBind("monthlyIncomeBtn") + sliceBind("yearlyIncomeBtn");
vm.runInContext(
  `const bindClick = (id, fn) => { document.getElementById(id).onclick = fn; };\n${incomeButtonBinds}`,
  btnWindow
);
btnWindow.jalaliToGregorian = async () => ({ year: 2026, month: 11, day: 7 });
const monthBtnPayload = {
  ...makeMonthPayload(8, 50_000),
  monthlyIncome: incomeBody,
};
btnWindow.fetch = async (input) => {
  const url = String(input);
  if (url.includes("/income/daily") || url.includes("/income/yearly")) {
    return { ok: true, status: 200, text: async () => JSON.stringify(incomeBody) };
  }
  if (url.includes("monthly-days")) {
    return { ok: true, status: 200, text: async () => JSON.stringify(monthBtnPayload) };
  }
  throw new Error(`T-B unexpected fetch ${url}`);
};
await btnWindow.document.getElementById("dailyIncomeBtn").onclick();
const dailyOut = btnWindow.document.getElementById("reportsOut").innerHTML;
if (dailyOut.includes("9,876,543")) {
  throw new Error("dailyIncomeBtn must keep default renderIncomeSummary without commas (S4)");
}
await btnWindow.document.getElementById("yearlyIncomeBtn").onclick();
const yearlyOut = btnWindow.document.getElementById("reportsOut").innerHTML;
if (yearlyOut.includes("9,876,543")) {
  throw new Error("yearlyIncomeBtn must keep default renderIncomeSummary without commas (S5)");
}
await btnWindow.document.getElementById("monthlyIncomeBtn").onclick();
const reportsOutBtn = btnWindow.document.getElementById("reportsOut");
const monthWrap = reportsOutBtn.querySelector(".im11a-income-month-wrap");
const monthOut = reportsOutBtn.innerHTML;
const summaryHtml = monthWrap
  ? monthOut.slice(0, monthOut.indexOf(monthWrap.outerHTML))
  : monthOut;
if (!summaryHtml.includes("9,876,543")) {
  throw new Error("monthlyIncomeBtn must comma-format month summary (S6)");
}
if (summaryHtml.includes("9876543")) {
  throw new Error("monthlyIncomeBtn summary must not show raw unformatted S6 marker");
}
const monthTableCash = monthWrap?.querySelector("tbody tr td:nth-child(10)")?.textContent;
if (monthTableCash !== "50,000") {
  throw new Error(`monthlyIncomeBtn table must use im11aLatNum, got ${monthTableCash}`);
}

console.log("income-month-table-selftest: ok");
process.exit(0);