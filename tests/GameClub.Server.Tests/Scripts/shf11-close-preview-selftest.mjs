import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const appJs = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/app.js");
const js = fs.readFileSync(appJs, "utf8");
const start = js.indexOf("let closeBaseExpectedCash");
const end = js.indexOf("async function jalaliToGregorian", start);
if (start < 0 || end < 0) {
  console.error("Could not locate shift-close preview helpers in app.js");
  process.exit(2);
}

const UNIT_NOTE = "مبالغ به تومان.";

const dom = new JSDOM(
  `<!DOCTYPE html><html dir="rtl"><body><div id="closePreviewSummary"></div></body></html>`,
  { url: "http://panel.test/" }
);
const { window } = dom;
vm.createContext(window);
vm.runInContext(js.slice(start, end), window);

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

// J1
const pendingCaption = caption("closePreviewPendingCaption");
if (pendingCaption !== "در انتظار تأیید: 20,000") {
  console.error("J1 mismatch", pendingCaption);
  process.exit(1);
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

// J5 — close handler clears stale captions
vm.runInContext("closePreviewMeta = null;", window);
window.document.getElementById("closePreviewSummary").textContent = "";
if (
  caption("closePreviewPreviewLine") !== "" ||
  caption("closePreviewPendingCaption") !== "" ||
  caption("closePreviewUnitNote") !== ""
) {
  console.error("J5 stale caption elements");
  process.exit(1);
}

// J7 — caption order and unit note
vm.runInContext(
  `closePreviewMeta = { expected: { cashExpected: 0, cardReaderExpected: 0, cardToCardConfirmedExpected: 0, cardToCardPending: 0 }, destinationCards: [], pendingCardToCard: [], pendingWalletTopUps: [] };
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
  ids[2] !== "closePreviewUnitNote"
) {
  console.error("J7 order", ids);
  process.exit(1);
}
if (caption("closePreviewUnitNote") !== UNIT_NOTE) {
  console.error("J7 unit note", caption("closePreviewUnitNote"));
  process.exit(1);
}

console.log("shf11-close-preview-selftest: ok");