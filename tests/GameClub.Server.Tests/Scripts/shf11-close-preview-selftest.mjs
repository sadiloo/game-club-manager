import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const appJs = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/app.js");
const js = fs.readFileSync(appJs, "utf8");

function extractBetween(markerStart, markerEndExclusive) {
  const start = js.indexOf(markerStart);
  const end = js.indexOf(markerEndExclusive, start);
  if (start < 0 || end < 0) return "";
  return js.slice(start, end);
}

const dom = new JSDOM(
  `<!DOCTYPE html><html dir="rtl"><body>
<div id="closePreviewSummary"></div>
<div id="closeSessionList"></div>
<div id="shiftState"></div>
<input id="closeJy" value="1405" />
<input id="closeJm" value="9" />
<input id="closeJd" value="13" />
<input id="closeCash" value="0" />
<input id="closeReader" value="0" />
<input id="closeExpl" value="" />
<button type="button" id="closeShiftBtn">close</button>
</body></html>`,
  { url: "http://panel.test/" }
);
const { window } = dom;
vm.createContext(window);

const harness = `
async function api(path, options = {}) {
  if (path === "/api/operator/shift/close") return {};
  if (path.startsWith("/api/operator/shift/jalali/")) return { year: 2026, month: 9, day: 13 };
  if (path === "/api/operator/shift/state") return { shiftsEnabled: true, openShift: null };
  throw new Error("unexpected api " + path);
}
function showError(msg) {}
const bindClick = (id, fn) => {
  const el = document.getElementById(id);
  if (el) el.onclick = fn;
};
`;

const sliceRefresh = extractBetween("async function refreshShiftState", 'bindClick("openShiftBtn"');
const slicePreview = extractBetween("let closeBaseExpectedCash", "async function jalaliToGregorian");
const sliceJalali = extractBetween("async function jalaliToGregorian", "async function gregorianToJalali").split("\n").slice(0, 3).join("\n");
const sliceClose = extractBetween("function renderCloseSessions", 'bindClick("closePreviewBtn"');
const sliceBindClose = extractBetween('bindClick("closeShiftBtn"', 'bindClick("saveCafeSettingsBtn"');

vm.runInContext([harness, sliceRefresh, slicePreview, sliceJalali, sliceClose, sliceBindClose].join("\n"), window);

function caption(id) {
  return window.document.getElementById(id)?.textContent ?? "";
}

// J2 — fixture E
vm.runInContext(
  `closePreviewMeta = ${JSON.stringify({
    expected: {
      cashExpected: 50_000,
      cardReaderExpected: 0,
      cardToCardConfirmedExpected: 40_000,
      cardToCardPending: 20_000,
    },
    destinationCards: [{ destinationCardId: "card-1", totalToman: 40_000 }],
    pendingCardToCard: [{ amountToman: 20_000, destinationCardId: "card-1" }],
    pendingWalletTopUps: [{ amountToman: 99_999, destinationCardId: "wallet-should-ignore" }],
  })};
closeBaseExpectedCash = 50000;
closeSettleExtraToman = 0;
refreshClosePreviewSummary();`,
  window
);

const j2Golden =
  "مورد انتظار: نقد 50,000 | کارت‌خوان 0 | کارت‌به‌کارت تأییدشده 40,000 | مقصد: card-1: 40,000";
const previewLine = caption("closePreviewPreviewLine");
if (previewLine !== j2Golden) {
  console.error("J2 golden mismatch", { previewLine, j2Golden });
  process.exit(1);
}
for (const bad of ["معلق", "C2C معلق", "60,000", "60000"]) {
  if (previewLine.includes(bad)) {
    console.error("J2 deny-list hit", bad);
    process.exit(1);
  }
}

// J-multi — F3 semicolon between destination cards
vm.runInContext(
  `closePreviewMeta = { expected: { cashExpected: 0, cardReaderExpected: 0, cardToCardConfirmedExpected: 3000, cardToCardPending: 0 }, destinationCards: [{ destinationCardId: "card-b", totalToman: 2000 }, { destinationCardId: "card-a", totalToman: 1000 }], pendingCardToCard: [], pendingWalletTopUps: [] };
closeBaseExpectedCash = 0;
refreshClosePreviewSummary();`,
  window
);
const jMulti = caption("closePreviewPreviewLine");
if (!jMulti.includes("مقصد: card-a: 1,000؛ card-b: 2,000")) {
  console.error("J-multi semicolon dest mismatch", jMulti);
  process.exit(1);
}

// J-F7-ordinal — UI sort matches server StringComparer.Ordinal (not localeCompare)
const ordA = "\u212A"; // Kelvin sign K
const ordB = "K";
const ordLocale = [ordA, ordB].sort((x, y) => x.localeCompare(y, undefined, { sensitivity: "variant" }));
const ordCode = [ordA, ordB].sort((x, y) => {
  const len = Math.min(x.length, y.length);
  for (let i = 0; i < len; i++) {
    const d = x.charCodeAt(i) - y.charCodeAt(i);
    if (d !== 0) return d;
  }
  return x.length - y.length;
});
if (ordLocale.join() === ordCode.join()) {
  console.error("J-F7-ordinal setup: need localeCompare != code-unit order");
  process.exit(2);
}
vm.runInContext(
  `closePreviewMeta = { expected: { cashExpected: 0, cardReaderExpected: 0, cardToCardConfirmedExpected: 3, cardToCardPending: 0 }, destinationCards: [{ destinationCardId: ${JSON.stringify(ordA)}, totalToman: 2 }, { destinationCardId: ${JSON.stringify(ordB)}, totalToman: 1 }], pendingCardToCard: [], pendingWalletTopUps: [] };
closeBaseExpectedCash = 0;
refreshClosePreviewSummary();`,
  window
);
const jOrd = caption("closePreviewPreviewLine");
const expectedOrdSegment = `مقصد: ${ordB}: 1؛ ${ordA}: 2`;
if (!jOrd.includes(expectedOrdSegment)) {
  console.error("J-F7-ordinal mismatch (want code-unit K before \\u212A)", { jOrd, expectedOrdSegment, ordLocale, ordCode });
  process.exit(1);
}

// J1 — invoice pending only; wallet pending must not appear in any caption
vm.runInContext(
  `closePreviewMeta = ${JSON.stringify({
    expected: { cashExpected: 50_000, cardReaderExpected: 0, cardToCardConfirmedExpected: 40_000, cardToCardPending: 20_000 },
    destinationCards: [{ destinationCardId: "card-1", totalToman: 40_000 }],
    pendingCardToCard: [],
    pendingWalletTopUps: [{ amountToman: 99_999, destinationCardId: "wallet-should-ignore" }],
  })};
closeBaseExpectedCash = 50000;
refreshClosePreviewSummary();`,
  window
);
const pendingCaption = caption("closePreviewPendingCaption");
if (pendingCaption !== "در انتظار تأیید: 20,000") {
  console.error("J1 mismatch", pendingCaption);
  process.exit(1);
}
const j1Captions = ["closePreviewPreviewLine", "closePreviewPendingCaption", "closePreviewReceivedCaption"].map(caption);
for (const line of j1Captions) {
  if (line.includes("99,999") || line.includes("99999")) {
    console.error("J1 wallet pending must not appear in captions", line);
    process.exit(1);
  }
}

// J3
vm.runInContext(
  `closePreviewMeta = { expected: { cashExpected: 0, cardReaderExpected: 0, cardToCardConfirmedExpected: 0, cardToCardPending: 0 }, destinationCards: [], pendingCardToCard: [], pendingWalletTopUps: [] };
closeBaseExpectedCash = 0;
refreshClosePreviewSummary();`,
  window
);
if (caption("closePreviewPendingCaption") !== "در انتظار تأیید: 0") {
  console.error("J3 mismatch", caption("closePreviewPendingCaption"));
  process.exit(1);
}

// J13 — distinct non-zero received / gift / post-close fields (F1)
vm.runInContext(
  `closePreviewMeta = {
    expected: { cashExpected: 0, cardReaderExpected: 0, cardToCardConfirmedExpected: 0, cardToCardPending: 0 },
    destinationCards: [],
    pendingCardToCard: [],
    pendingWalletTopUps: [],
    received: { cashReceived: 111111, cardReaderReceived: 222222 },
    postCloseCorrections: { cash: 444444, card: 555555, c2c: 666666, gift: 777777 },
    giftIssuedToman: 333333
  };
closeBaseExpectedCash = 0;
refreshClosePreviewSummary();`,
  window
);
const j13Golden =
  "دریافتی: نقد 111,111 | کارتخوان 222,222 | هدیه داده‌شده 333,333 | تعدیل اصلاح شارژ (موقت): نقد 444,444 کارت 555,555 کارت‌به‌کارت 666,666 هدیه 777,777";
const j13 = caption("closePreviewReceivedCaption");
if (j13 !== j13Golden) {
  console.error("J13 mismatch", { j13, j13Golden });
  process.exit(1);
}

// J4 — XSS literal via textContent
const evil = "<script>alert(1)</script>";
vm.runInContext(
  `closePreviewMeta = { expected: { cashExpected: 1, cardReaderExpected: 0, cardToCardConfirmedExpected: 0, cardToCardPending: 0 }, destinationCards: [{ destinationCardId: ${JSON.stringify(evil)}, totalToman: 1 }], pendingCardToCard: [], pendingWalletTopUps: [] };
closeBaseExpectedCash = 1;
refreshClosePreviewSummary();`,
  window
);
const j4 = caption("closePreviewPreviewLine");
if (!j4.includes(evil) || window.document.querySelector("script")) {
  console.error("J4 XSS guard failed", j4);
  process.exit(1);
}

// J5 — real closeShiftBtn handler after successful close (N1)
vm.runInContext(
  `closePreviewMeta = {
    expected: { cashExpected: 1, cardReaderExpected: 0, cardToCardConfirmedExpected: 0, cardToCardPending: 42_000 },
    destinationCards: [{ destinationCardId: "card-x", totalToman: 1 }],
    pendingCardToCard: [{ amountToman: 42_000 }],
    pendingWalletTopUps: [],
    received: { cashReceived: 0, cardReaderReceived: 0 },
    postCloseCorrections: { cash: 0, card: 0, c2c: 0, gift: 0 },
    giftIssuedToman: 0
  };
closeBaseExpectedCash = 1;
refreshClosePreviewSummary();`,
  window
);
if (window.document.getElementById("closePreviewSummary").children.length !== 3) {
  console.error("J5 setup expected 3 caption children");
  process.exit(1);
}
const stalePending = caption("closePreviewPendingCaption");
if (!stalePending.includes("42,000")) {
  console.error("J5 setup pending caption", stalePending);
  process.exit(1);
}
await window.document.getElementById("closeShiftBtn").onclick();
if (window.document.getElementById("closePreviewSummary").children.length !== 0) {
  console.error("J5 closeShiftBtn must clear preview children");
  process.exit(1);
}
if (vm.runInContext("closePreviewMeta === null ? 'ok' : 'bad'", window) !== "ok") {
  console.error("J5 closePreviewMeta must be null after closeShiftBtn");
  process.exit(1);
}
if (caption("closePreviewPendingCaption")) {
  console.error("J5 stale pending caption after close", caption("closePreviewPendingCaption"));
  process.exit(1);
}

// J7 — caption order (no unit note — F2)
vm.runInContext(
  `closePreviewMeta = { expected: { cashExpected: 0, cardReaderExpected: 0, cardToCardConfirmedExpected: 0, cardToCardPending: 0 }, destinationCards: [], pendingCardToCard: [], pendingWalletTopUps: [], received: { cashReceived: 0, cardReaderReceived: 0 }, postCloseCorrections: { cash: 0, card: 0, c2c: 0, gift: 0 }, giftIssuedToman: 0 };
closeBaseExpectedCash = 0;
refreshClosePreviewSummary();`,
  window
);
const host = window.document.getElementById("closePreviewSummary");
const ids = [...host.children].map((el) => el.id);
if (
  ids.length !== 3 ||
  ids[0] !== "closePreviewPreviewLine" ||
  ids[1] !== "closePreviewPendingCaption" ||
  ids[2] !== "closePreviewReceivedCaption"
) {
  console.error("J7 order", ids);
  process.exit(1);
}
if (window.document.getElementById("closePreviewUnitNote")) {
  console.error("J7 unit note must not exist (F2)");
  process.exit(1);
}

console.log("shf11-close-preview-selftest: ok");
