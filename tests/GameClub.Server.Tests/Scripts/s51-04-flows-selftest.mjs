import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, "../../..");
const cpCode = fs.readFileSync(path.join(root, "src/GameClub.Server/wwwroot/operator/cp-layer.js"), "utf8");
const appCode = fs.readFileSync(path.join(root, "src/GameClub.Server/wwwroot/operator/app.js"), "utf8");
const indexHtml = fs.readFileSync(path.join(root, "src/GameClub.Server/wwwroot/operator/index.html"), "utf8");
const bareHtml = indexHtml.replace(/<script[\s\S]*?<\/script>/gi, "");

function assert(cond, msg) {
  if (!cond) {
    console.error("s51-04-flows fail: " + msg);
    process.exit(1);
  }
}
const settle = (ms = 0) => new Promise((r) => setTimeout(r, ms));

const requests = [];
function mockFetchFactory(handler) {
  return async (url, opts = {}) => {
    const method = (opts.method || "GET").toUpperCase();
    const entry = {
      url: String(url),
      method,
      body: opts.body || null,
      signal: opts.signal || null,
    };
    requests.push(entry);
    return handler(entry, opts);
  };
}
function jsonRes(obj, status = 200) {
  return {
    ok: status >= 200 && status < 300,
    status,
    text: async () => (status === 204 ? "" : JSON.stringify(obj)),
  };
}

function boot(fetchImpl) {
  const dom = new JSDOM(bareHtml, {
    url: "http://panel.test/operator/",
    pretendToBeVisual: true,
    runScripts: "outside-only",
  });
  const win = dom.window;
  win.setInterval = () => 0;
  win.clearInterval = () => {};
  win.scrollTo = () => {};
  win.atob = (s) => Buffer.from(s, "base64").toString("binary");
  win.Buffer = Buffer;
  win.fetch = fetchImpl;
  win.console = console;
  win.signalR = {
    HubConnectionBuilder: class {
      withUrl() {
        return this;
      }
      withAutomaticReconnect() {
        return this;
      }
      configureLogging() {
        return this;
      }
      build() {
        return { start: async () => {}, on: () => {}, stop: async () => {} };
      }
    },
  };
  const ctx = dom.getInternalVMContext();
  vm.runInContext(cpCode, ctx);
  vm.runInContext(appCode, ctx);
  win.__set = (code) => vm.runInContext(code, ctx);
  win.__eval = (code) => vm.runInContext(code, ctx);
  return win;
}

function openLayer(onclickPromise) {
  // Fire-and-forget: cpForm/cpConfirm stay open until user closes.
  void Promise.resolve(onclickPromise).catch(() => {});
}

async function main() {
  // --- F4 list + warning + filters + empty + fault sync ---
  {
    requests.length = 0;
    const tiles = [
      { id: "A", name: "Alpha", status: "Playing", groupKind: "Console", sessionId: "s1", rowVersion: 3, currentGameTitleId: 9 },
      { id: "B", name: "Beta", status: "Free", groupKind: "Console" },
      { id: "C", name: "", status: "Free", groupKind: "Console" },
      { id: "D", name: "Delta", status: "Free", groupKind: "Pc" },
      { id: "E", name: "Busy", status: "Playing", groupKind: "Console", sessionId: "s2" },
      { id: "N", name: "Nullish", status: "Free", groupKind: null },
    ];
    const previewOk = {
      sourceLeg: { groupDisplayName: "Console", hourlyToman: 50_000 },
      targetLeg: { groupDisplayName: "Console", hourlyToman: 60_000 },
      explanationText: "preview ok",
    };
    const win = boot(
      mockFetchFactory((req) => {
        if (req.url.includes("transfer-preview")) return jsonRes(previewOk);
        if (req.url.includes("/transfer") && req.method === "POST") return jsonRes({ ok: true });
        if (req.url.includes("/grid")) return jsonRes(tiles);
        return jsonRes({});
      })
    );
    win.__set(`lastGridTiles = ${JSON.stringify(tiles)}; selectedSessionId = "s1";`);
    win.document.getElementById("sessionActions").classList.remove("hidden");
    win.document.getElementById("transferBtn").classList.remove("hidden");
    win.document.getElementById("transferFaultWrap").classList.remove("hidden");
    win.document.getElementById("transferFaultChk").checked = true;
    openLayer(win.document.getElementById("transferBtn").onclick());
    await settle(120);
    assert(win.document.querySelector(".cp-title")?.textContent === "انتقال جلسه", "F4 title");
    assert(!!win.document.querySelector(".cp-warning"), "M-F4-WARNING with game");
    const ids = [...win.document.querySelectorAll(".cp-radio-id")].map((n) => n.textContent);
    assert(ids.length === 0, "M-F4-HIDE-ID got " + ids);
    assert(win.document.querySelector('input[type="radio"]:checked')?.value === "B", "M-F4-PRESELECT first");
    assert(!win.document.querySelector('[data-cp="primary"]')?.disabled, "primary enabled after auto preview");
    assert(win.document.querySelector(".cp-check input")?.checked === true, "M-F4-FAULT-SYNC in");
    // M-F4-ORDER-ROW: name + id on each row
    const names = [...win.document.querySelectorAll(".cp-radio-name")].map((n) => n.textContent);
    assert(names.join(",") === "Beta,C", "M-F4-ORDER-ROW names got " + names);
    assert(win.document.querySelectorAll(".cp-radio-id").length === 0, "M-F4-ORDER-ROW hideId");
    // toggle fault inside sheet then cancel → sync back to #transferFaultChk
    const sheetFault = win.document.querySelector(".cp-check input");
    sheetFault.checked = false;
    sheetFault.dispatchEvent(new win.Event("change", { bubbles: true }));
    win.document.querySelector('[data-cp="cancel"]').click();
    await settle(40);
    assert(win.document.getElementById("transferFaultChk").checked === false, "M-F4-FAULT-SYNC out");
    assert(!requests.some((r) => r.url.includes("/transfer") && r.method === "POST"), "M-CANCEL-SENDS F4");
  }

  // QA-M-01-F4-FAULT-HIDDEN: no checkbox when #transferFaultWrap is hidden
  {
    const tiles = [
      { id: "A", name: "Alpha", status: "Playing", groupKind: "Console", sessionId: "s1", rowVersion: 1 },
      { id: "B", name: "Beta", status: "Free", groupKind: "Console" },
    ];
    const win = boot(mockFetchFactory(() => jsonRes(tiles)));
    win.__set(`lastGridTiles = ${JSON.stringify(tiles)}; selectedSessionId = "s1";`);
    win.document.getElementById("transferBtn").classList.remove("hidden");
    win.document.getElementById("transferFaultWrap").classList.add("hidden");
    openLayer(win.document.getElementById("transferBtn").onclick());
    await settle(40);
    assert(!win.document.querySelector(".cp-check"), "QA-M-01-F4-FAULT-HIDDEN no checkbox");
    win.document.querySelector('[data-cp="cancel"]').click();
    await settle(20);
  }

  // F4 empty state (null groupKind source) + nullkind filter
  {
    const tiles = [
      { id: "A", name: "A", status: "Playing", groupKind: null, sessionId: "s1" },
      { id: "B", name: "B", status: "Free", groupKind: null },
      { id: "C", name: "C", status: "Free", groupKind: "Console" },
    ];
    const win = boot(mockFetchFactory(() => jsonRes(tiles)));
    win.__set(`lastGridTiles = ${JSON.stringify(tiles)}; selectedSessionId = "s1";`);
    win.document.getElementById("transferBtn").classList.remove("hidden");
    openLayer(win.document.getElementById("transferBtn").onclick());
    await settle(40);
    assert(
      (win.document.querySelector(".cp-empty")?.textContent || "").includes("ایستگاه آزادی از همین نوع نیست."),
      "M-F4-EMPTY-STATE text"
    );
    const footerBtns = [...win.document.querySelectorAll(".cp-footer button")];
    assert(footerBtns.length === 1 && footerBtns[0].textContent === "انصراف", "M-F4-EMPTY-STATE only cancel");
    assert(!win.document.querySelector('[data-cp="primary"]'), "no primary on empty");
    assert(!win.document.querySelector(".cp-radio-id"), "M-F4-FILTER-NULLKIND no radios");
  }

  // F4 no warning without game + payload + success
  {
    requests.length = 0;
    const tiles = [
      { id: "A", name: "Alpha", status: "Playing", groupKind: "Console", sessionId: "s1", rowVersion: 7 },
      { id: "B", name: "Beta", status: "Free", groupKind: "Console" },
    ];
    const win = boot(
      mockFetchFactory((req) => {
        if (req.url.includes("/transfer") && req.method === "POST") return jsonRes({ ok: true });
        if (req.url.includes("/grid")) return jsonRes(tiles);
        return jsonRes({});
      })
    );
    win.__set(`lastGridTiles = ${JSON.stringify(tiles)}; selectedSessionId = "s1";`);
    win.document.getElementById("sessionActions").classList.remove("hidden");
    win.document.getElementById("transferBtn").classList.remove("hidden");
    win.document.getElementById("transferFaultWrap").classList.remove("hidden");
    win.document.getElementById("transferFaultChk").checked = false;
    openLayer(win.document.getElementById("transferBtn").onclick());
    await settle(40);
    assert(!win.document.querySelector(".cp-warning"), "M-F4-WARNING absent");
    const radio = win.document.querySelector('input[type="radio"][value="B"]');
    radio.checked = true;
    radio.dispatchEvent(new win.Event("change", { bubbles: true }));
    await settle(10);
    const chk = win.document.querySelector(".cp-check input");
    if (chk) {
      chk.checked = true;
      chk.dispatchEvent(new win.Event("change", { bubbles: true }));
    }
    const gridsBeforeSuccess = requests.filter((r) => r.url.includes("/grid") && r.method === "GET").length;
    win.document.querySelector('[data-cp="primary"]').click();
    await settle(60);
    const post = requests.find((r) => r.url.includes("/transfer") && r.method === "POST");
    assert(!!post, "M-F4-PAYLOAD post");
    assert(post.url.includes("/sessions/s1/transfer"), "session id");
    const body = JSON.parse(post.body);
    assert(body.targetStationId === "B", "target id");
    assert(body.markSourceBroken === true, "fault");
    assert(body.expectedVersion === 7, "rowVersion");
    assert(typeof body.commandId === "string" && body.commandId.length > 0, "commandId");
    assert(win.document.getElementById("sessionActions").classList.contains("hidden"), "M-F4-SUCCESS hide");
    assert(requests.some((r) => r.url.includes("/grid") && r.method === "GET"), "M-F4-SUCCESS grid");
    const gridsAfterSuccess = requests.filter((r) => r.url.includes("/grid") && r.method === "GET").length;
    const successDelta = gridsAfterSuccess - gridsBeforeSuccess;
    assert(successDelta === 1, "AC-1 success grid GET count === 1 got " + successDelta);
  }

  // F4 target error rebuild
  {
    requests.length = 0;
    let transferred = false;
    const tiles1 = [
      { id: "A", name: "Alpha", status: "Playing", groupKind: "Console", sessionId: "s1", rowVersion: 1 },
      { id: "B", name: "Beta", status: "Free", groupKind: "Console" },
      { id: "C", name: "Cee", status: "Free", groupKind: "Console" },
    ];
    const tiles2 = [
      { id: "A", name: "Alpha", status: "Playing", groupKind: "Console", sessionId: "s1", rowVersion: 2 },
      { id: "C", name: "Cee", status: "Free", groupKind: "Console" },
    ];
    const win = boot(
      mockFetchFactory((req) => {
        if (req.url.includes("/transfer") && req.method === "POST") {
          transferred = true;
          return {
            ok: false,
            status: 409,
            text: async () => JSON.stringify({ code: "station_busy", message: "ایستگاه مشغول است" }),
          };
        }
        if (req.url.includes("/grid")) {
          return jsonRes(transferred ? tiles2 : tiles1);
        }
        return jsonRes({});
      })
    );
    win.__set(`lastGridTiles = ${JSON.stringify(tiles1)}; selectedSessionId = "s1";`);
    win.document.getElementById("transferBtn").classList.remove("hidden");
    openLayer(win.document.getElementById("transferBtn").onclick());
    await settle(40);
    win.document.querySelector('input[type="radio"][value="B"]').checked = true;
    win.document.querySelector('input[type="radio"][value="B"]').dispatchEvent(new win.Event("change", { bubbles: true }));
    const gridsBeforeTarget = requests.filter((r) => r.url.includes("/grid") && r.method === "GET").length;
    win.document.querySelector('[data-cp="primary"]').click();
    await settle(80);
    assert(!!win.document.querySelector(".cp-panel:not(.hidden)"), "M-F4-TARGET-ERROR open");
    const ids = [...win.document.querySelectorAll(".cp-radio-id")].map((n) => n.textContent);
    assert(ids.length === 0, "M-F4-TARGET-ERROR hideId " + ids);
    assert(
      (win.document.querySelector('[data-cp="server-error"]')?.textContent || "").includes("ایستگاه"),
      "error in layer"
    );
    const gridsAfterTarget = requests.filter((r) => r.url.includes("/grid") && r.method === "GET").length;
    const targetDelta = gridsAfterTarget - gridsBeforeTarget;
    assert(
      targetDelta === 1,
      "AC-1 target-error grid GET count === 1 got " + targetDelta
    );
  }

  // M-F4-SESSION-ERROR: non-target session error → refreshGrid + in-layer error
  {
    requests.length = 0;
    const tiles = [
      { id: "A", name: "Alpha", status: "Playing", groupKind: "Console", sessionId: "s1", rowVersion: 1 },
      { id: "B", name: "Beta", status: "Free", groupKind: "Console" },
    ];
    const win = boot(
      mockFetchFactory((req) => {
        if (req.url.includes("/transfer") && req.method === "POST") {
          return {
            ok: false,
            status: 409,
            text: async () =>
              JSON.stringify({ code: "not_transferable", message: "این جلسه قابل پرش نیست" }),
          };
        }
        if (req.url.includes("/grid")) return jsonRes(tiles);
        return jsonRes({});
      })
    );
    win.__set(`lastGridTiles = ${JSON.stringify(tiles)}; selectedSessionId = "s1";`);
    win.document.getElementById("transferBtn").classList.remove("hidden");
    openLayer(win.document.getElementById("transferBtn").onclick());
    await settle(40);
    win.document.querySelector('input[type="radio"][value="B"]').checked = true;
    win.document.querySelector('input[type="radio"][value="B"]').dispatchEvent(new win.Event("change", { bubbles: true }));
    const gridsBefore = requests.filter((r) => r.url.includes("/grid") && r.method === "GET").length;
    win.document.querySelector('[data-cp="primary"]').click();
    await settle(80);
    assert(!!win.document.querySelector(".cp-panel:not(.hidden)"), "M-F4-SESSION-ERROR open");
    assert(
      (win.document.querySelector('[data-cp="server-error"]')?.textContent || "").includes("قابل پرش"),
      "M-F4-SESSION-ERROR in-layer"
    );
    const gridsAfter = requests.filter((r) => r.url.includes("/grid") && r.method === "GET").length;
    const sessionDelta = gridsAfter - gridsBefore;
    assert(sessionDelta === 1, "AC-1 session-error grid GET count === 1 got " + sessionDelta);
    assert(sessionDelta > 0, "M-F4-SESSION-ERROR refreshGrid");
    // list not rebuilt for non-target codes — still B present
    assert(!!win.document.querySelector('input[type="radio"][value="B"]'), "radios kept");
  }

  // --- Confirms: cancel bill ---
  {
    requests.length = 0;
    const win = boot(
      mockFetchFactory((req) => {
        if (req.url.includes("/bill/cancel")) return jsonRes({});
        if (req.url.includes("/grid")) return jsonRes([]);
        return jsonRes({});
      })
    );
    win.__set(`selectedSessionId = "s1";`);
    win.document.getElementById("bill").classList.remove("hidden");
    openLayer(win.document.getElementById("cancelBillBtn").onclick());
    await settle(30);
    assert(win.document.querySelector('[role="alertdialog"]'), "M-CONF-MISSING cancelBill");
    assert(win.document.querySelector(".cp-title")?.textContent === "لغو صورتحساب؟", "M-CONF-COPY cancel title");
    assert(win.document.querySelector(".cp-body")?.textContent === "این صورتحساب باز لغو می‌شود.", "M-CONF-COPY cancel body");
    assert(win.document.querySelector('[data-cp="primary"]')?.textContent === "لغو صورتحساب", "M-CONF-COPY cancelLabel");
    // cancel → zero requests
    win.document.querySelector('[data-cp="cancel"]').click();
    await settle(30);
    assert(!requests.some((r) => r.url.includes("/bill/cancel")), "cancel no request");
    assert(!win.document.getElementById("bill").classList.contains("hidden"), "M-CONF-CANCEL-STATE bill");

    // primary confirm submit: POST bill/cancel, no body, #bill hidden, refreshGrid
    requests.length = 0;
    win.document.getElementById("bill").classList.remove("hidden");
    win.__set(`selectedSessionId = "s1";`);
    openLayer(win.document.getElementById("cancelBillBtn").onclick());
    await settle(30);
    win.document.querySelector('[data-cp="primary"]').click();
    await settle(60);
    const cancelPost = requests.find((r) => r.url.includes("/bill/cancel") && r.method === "POST");
    assert(!!cancelPost, "M-CONF-ROUTE cancelBill");
    assert(cancelPost.body == null || cancelPost.body === "" || cancelPost.body === "{}", "cancelBill no body");
    assert(win.document.getElementById("bill").classList.contains("hidden"), "M-CONF-SUCCESS-REFRESH bill hidden");
    assert(requests.some((r) => r.url.includes("/grid") && r.method === "GET"), "M-CONF-SUCCESS-REFRESH cancelBill grid");
  }

  // force logout confirm + name/id + M-CONF-COPY + cancel sends nothing
  {
    requests.length = 0;
    const tiles = [{ id: "PC1", name: "اتاق یک", status: "Playing", sessionId: "s1", groupKind: "Pc" }];
    const win = boot(
      mockFetchFactory((req) => {
        if (req.url.includes("/force-logout")) return jsonRes({});
        if (req.url.includes("/grid")) return jsonRes(tiles);
        return jsonRes({});
      })
    );
    win.__set(`lastGridTiles = ${JSON.stringify(tiles)}; selectedSessionId = "s1"; selectedTile = ${JSON.stringify(tiles[0])};`);
    openLayer(win.document.getElementById("forceLogoutBtn").onclick());
    await settle(30);
    const title = win.document.querySelector(".cp-title")?.textContent || "";
    assert(title.includes("\u2068") && title.includes("اتاق یک") && title.includes("\u2069"), "M-CONF-NAME FSI");
    assert(
      win.document.querySelector(".cp-body")?.textContent === "جلسهٔ این ایستگاه همین حالا متوقف می‌شود.",
      "M-CONF-COPY force body"
    );
    assert(win.document.querySelector('[data-cp="primary"]')?.textContent === "خروج اجباری", "M-CONF-COPY force confirmLabel");
    assert(win.document.activeElement?.getAttribute("data-cp") === "cancel", "danger focus cancel");
    // M-CANCEL-SENDS: force logout cancel → zero requests
    const reqCount = requests.length;
    win.document.querySelector('[data-cp="cancel"]').click();
    await settle(30);
    assert(requests.length === reqCount, "M-CANCEL-SENDS forceLogout zero requests");

    openLayer(win.document.getElementById("forceLogoutBtn").onclick());
    await settle(30);
    win.document.getElementById("sessionActions").classList.remove("hidden");
    win.document.querySelector('[data-cp="primary"]').click();
    await settle(50);
    assert(requests.some((r) => r.url.includes("/force-logout") && r.method === "POST"), "M-CONF-ROUTE force");
    assert(win.document.getElementById("sessionActions").classList.contains("hidden"), "M-CONF-SUCCESS-REFRESH hide");
    assert(requests.some((r) => r.url.includes("/grid") && r.method === "GET"), "M-CONF-SUCCESS-REFRESH grid");
  }

  // force logout empty name → id
  {
    const tiles = [{ id: "PC9", name: "", status: "Playing", sessionId: "s1", groupKind: "Pc" }];
    const win = boot(mockFetchFactory(() => jsonRes({})));
    win.__set(`lastGridTiles = ${JSON.stringify(tiles)}; selectedSessionId = "s1"; selectedTile = ${JSON.stringify(tiles[0])};`);
    openLayer(win.document.getElementById("forceLogoutBtn").onclick());
    await settle(30);
    assert((win.document.querySelector(".cp-title")?.textContent || "").includes("PC9"), "M-CONF-NAME id fallback");
  }

  // delete game — capture id at click (N5)
  {
    requests.length = 0;
    const win = boot(
      mockFetchFactory((req) => {
        if (req.method === "DELETE") return jsonRes({}, 204);
        if (req.url.includes("/game-titles")) return jsonRes([{ id: 1, name: "G1" }, { id: 2, name: "بازی دوم" }]);
        return jsonRes({});
      })
    );
    win.__eval(`ss14EnsureManagerPanel(); ss14MgrTitles = [{id:1,name:"G1"},{id:2,name:"بازی دوم"}]; ss14MgrSelectedId = 2; ss14RenderManagerForm(ss14MgrTitles[1]);`);
    const delBtn = win.document.getElementById("ss14GameDeleteBtn");
    assert(!!delBtn, "delete btn present");
    openLayer(delBtn.onclick());
    await settle(40);
    win.__set(`ss14MgrSelectedId = 1;`);
    const title = win.document.querySelector(".cp-title")?.textContent || "";
    assert(title.includes("\u2068") && title.includes("بازی دوم"), "M-CONF-COPY delete FSI name");
    assert(
      win.document.querySelector(".cp-body")?.textContent === "این بازی از فهرست بازی‌ها حذف می‌شود.",
      "M-CONF-COPY delete body"
    );
    assert(win.document.querySelector('[data-cp="primary"]')?.textContent === "حذف بازی", "M-CONF-COPY delete confirmLabel");
    win.document.querySelector('[data-cp="primary"]').click();
    await settle(50);
    const del = requests.find((r) => r.method === "DELETE");
    assert(!!del && del.url.endsWith("/game-titles/2"), "M-DEL-ID got " + del?.url);
  }

  // delete fallback title
  {
    const win = boot(mockFetchFactory(() => jsonRes([])));
    win.__eval(`ss14EnsureManagerPanel(); ss14MgrTitles = []; ss14MgrSelectedId = 9; ss14RenderManagerForm(null);`);
    // Direct call with id set
    win.__set(`ss14MgrSelectedId = 9; ss14MgrTitles = [];`);
    openLayer(win.ss14DeleteManagerTitle());
    await settle(40);
    assert(win.document.querySelector(".cp-title")?.textContent === "حذف این بازی؟", "delete fallback");
  }

  // reject confirm-first (c2c) + M-CONF-COPY + primary reject route + list refresh
  {
    requests.length = 0;
    const win = boot(
      mockFetchFactory((req) => {
        if (req.url.includes("/pending-card-to-card")) {
          return jsonRes([{ id: "p1", invoiceNumber: 1, amountToman: 1000 }]);
        }
        if (req.url.includes("/reject")) return jsonRes({});
        return jsonRes([]);
      })
    );
    await win.refreshPendingC2c();
    await settle(20);
    const rejectBtn = [...win.document.querySelectorAll("#pendingC2cList button")].find(
      (b) => b.textContent === "رد"
    );
    assert(!!rejectBtn, "reject btn");
    openLayer(rejectBtn.onclick());
    await settle(30);
    assert(win.document.querySelector(".cp-title")?.textContent === "رد پرداخت کارت‌به‌کارت؟", "M-CONF-COPY c2c title");
    assert(
      win.document.querySelector(".cp-body")?.textContent === "این پرداخت در انتظار رد می‌شود.",
      "M-CONF-COPY c2c body"
    );
    assert(win.document.querySelector('[data-cp="primary"]')?.textContent === "رد پرداخت", "M-CONF-COPY c2c confirmLabel");
    // cancel — row still enabled, no reject
    win.document.querySelector('[data-cp="cancel"]').click();
    await settle(30);
    assert(!requests.some((r) => r.url.includes("/reject")), "M-REJ-CONFIRM-FIRST");
    assert(!rejectBtn.disabled, "row enabled after cancel");

    // primary confirm → POST .../reject + list refreshed
    openLayer(
      [...win.document.querySelectorAll("#pendingC2cList button")].find((b) => b.textContent === "رد").onclick()
    );
    await settle(30);
    const listsBefore = requests.filter((r) => r.url.includes("/pending-card-to-card")).length;
    win.document.querySelector('[data-cp="primary"]').click();
    await settle(60);
    assert(
      requests.some((r) => r.url.includes("/payments/p1/reject") && r.method === "POST"),
      "M-CONF-ROUTE c2c reject"
    );
    assert(
      requests.filter((r) => r.url.includes("/pending-card-to-card")).length > listsBefore,
      "M-CONF-SUCCESS-REFRESH c2c list"
    );
  }

  // reject timeout layer ownership (B4) + M-REJ-GUARD-KEPT + AbortSignal → TIMEOUT_MSG
  {
    requests.length = 0;
    const win = boot(
      mockFetchFactory((req, opts) => {
        if (req.url.includes("/pending-card-to-card")) {
          return jsonRes([{ id: "p2", invoiceNumber: 2, amountToman: 2000 }]);
        }
        if (req.url.includes("/reject")) {
          const signal = opts.signal || req.signal;
          return new Promise((resolve, reject) => {
            if (signal) {
              signal.addEventListener("abort", () => {
                const err = new Error("aborted");
                err.name = "AbortError";
                reject(err);
              });
            }
          });
        }
        return jsonRes([]);
      })
    );
    win.__pendingActionTimeoutMs = 40;
    await win.refreshPendingC2c();
    await settle(20);
    const rejectBtn = [...win.document.querySelectorAll("#pendingC2cList button")].find(
      (b) => b.textContent === "رد"
    );
    const confirmBtn = [...win.document.querySelectorAll("#pendingC2cList button")].find(
      (b) => b.textContent === "تأیید"
    );
    openLayer(rejectBtn.onclick());
    await settle(20);
    win.document.querySelector('[data-cp="primary"]').click();
    await settle(15);
    // during in-flight: all row buttons disabled + signal passed
    assert(rejectBtn.disabled === true, "M-REJ-GUARD-KEPT reject disabled");
    assert(confirmBtn.disabled === true, "M-REJ-GUARD-KEPT confirm disabled");
    const rejReq = requests.find((r) => r.url.includes("/reject"));
    assert(!!rejReq?.signal, "M-REJ-GUARD-KEPT AbortSignal passed to fetch");
    await settle(80);
    assert(!!win.document.querySelector(".cp-panel:not(.hidden)"), "layer open after timeout");
    assert(
      win.document.querySelector('[data-cp="server-error"]')?.textContent ===
        "زمان درخواست تمام شد؛ دوباره تلاش کنید.",
      "M-REJ-TIMEOUT-LAYER"
    );
    assert(win.document.querySelector('[data-cp="primary"]')?.getAttribute("aria-busy") !== "true", "busy cleared");
  }

  // pairing alert
  {
    requests.length = 0;
    const win = boot(
      mockFetchFactory((req) => {
        if (req.url.includes("/pairing")) {
          return jsonRes({ code: "998877", stationId: "ST-1" });
        }
        return jsonRes({});
      })
    );
    win.document.getElementById("mgrPairStationId").value = "ST-1";
    openLayer(win.document.getElementById("mgrPairingCodeBtn").onclick());
    await settle(50);
    assert(!(win.document.getElementById("error").textContent || "").includes("998877"), "M-PAIR-ERROR-LINE");
    assert(win.document.querySelector(".cp-title")?.textContent === "کد جفت‌سازی", "pair title");
    assert(win.document.querySelector(".cp-code")?.textContent === "998877", "code");
    assert(win.document.querySelector(".cp-code")?.getAttribute("dir") === "ltr", "ltr");
    const body = win.document.querySelector(".cp-body")?.textContent || "";
    assert(body.includes("\u2068") && body.includes("ST-1"), "FSI station");
  }

  // pairing fail → #error
  {
    const win = boot(
      mockFetchFactory(() => ({
        ok: false,
        status: 400,
        text: async () => JSON.stringify({ message: "ایستگاه پیدا نشد" }),
      }))
    );
    win.document.getElementById("mgrPairStationId").value = "X";
    openLayer(win.document.getElementById("mgrPairingCodeBtn").onclick());
    await settle(50);
    assert(!win.document.querySelector(".cp-panel:not(.hidden)"), "M-PAIR-FAIL no alert");
    assert((win.document.getElementById("error").textContent || "").length > 0, "M-PAIR-FAIL error painted");
  }

  // Pause — no confirm
  {
    requests.length = 0;
    const win = boot(
      mockFetchFactory((req) => {
        if (req.url.includes("/pause")) return jsonRes({});
        if (req.url.includes("/grid")) return jsonRes([]);
        return jsonRes({});
      })
    );
    win.__set(`selectedSessionId = "s1";`);
    openLayer(win.document.getElementById("pauseBtn").onclick());
    await settle(40);
    assert(requests.some((r) => r.url.includes("/pause")), "M-CONF-NOT-ADDED");
    assert(!win.document.querySelector(".cp-panel:not(.hidden)"), "no layer on pause");
  }

  // showError routes to busy layer (N9)
  {
    const win = boot(mockFetchFactory(() => jsonRes({})));
    let release;
    const gate = new Promise((r) => (release = r));
    openLayer(
      win.cpConfirm({
        title: "busy",
        confirmLabel: "go",
        onConfirm: async () => {
          await gate;
        },
      })
    );
    await settle(20);
    win.document.querySelector('[data-cp="primary"]').click();
    await settle(10);
    win.showError("خطای پس‌زمینه");
    assert(
      win.document.querySelector('[data-cp="server-error"]')?.textContent === "خطای پس‌زمینه",
      "N9 showError to layer"
    );
    assert(!(win.document.getElementById("error").textContent || "").includes("پس‌زمینه"), "not #error");
    release();
    await settle(20);
  }

  
  // F4 self + nullkind + preselect + payload names
  {
    const tiles = [
      { id: "A", name: "Alpha", status: "Free", groupKind: "Console", sessionId: "s1" },
      { id: "B", name: "Beta", status: "Free", groupKind: "Console" },
    ];
    const win = boot(mockFetchFactory(() => jsonRes(tiles)));
    win.__set(`lastGridTiles = ${JSON.stringify(tiles)}; selectedSessionId = "s1";`);
    // source Free with session — still exclude self
    win.document.getElementById("transferBtn").classList.remove("hidden");
    openLayer(win.document.getElementById("transferBtn").onclick());
    await settle(40);
    const ids = [...win.document.querySelectorAll(".cp-radio-id")].map((n) => n.textContent);
    assert(!ids.includes("A"), "M-F4-FILTER-SELF-EXTRA");
  }

  // wallet reject confirm exists + M-CONF-COPY + primary route + refresh
  {
    requests.length = 0;
    const win = boot(
      mockFetchFactory((req) => {
        if (req.url.includes("/wallet/pending") && req.method === "GET") {
          return jsonRes([{ id: "w1", amountToman: 500 }]);
        }
        if (req.url.includes("/reject")) return jsonRes({});
        return jsonRes([]);
      })
    );
    await win.refreshPendingWalletTopups();
    await settle(20);
    const rejectBtn = [...win.document.querySelectorAll("#pendingWalletList button")].find((b) => b.textContent === "رد");
    assert(!!rejectBtn, "wallet reject");
    openLayer(rejectBtn.onclick());
    await settle(30);
    assert(win.document.querySelector(".cp-title")?.textContent === "رد شارژ کیف پول؟", "M-CONF-MISSING wallet");
    assert(
      win.document.querySelector(".cp-body")?.textContent === "این شارژ در انتظار رد می‌شود.",
      "M-CONF-COPY wallet body"
    );
    assert(win.document.querySelector('[data-cp="primary"]')?.textContent === "رد شارژ", "M-CONF-COPY wallet confirmLabel");
    win.document.querySelector('[data-cp="cancel"]').click();
    await settle(20);
    assert(!requests.some((r) => r.url.includes("/reject")), "wallet cancel no reject");

    openLayer(
      [...win.document.querySelectorAll("#pendingWalletList button")].find((b) => b.textContent === "رد").onclick()
    );
    await settle(30);
    const listsBefore = requests.filter((r) => r.url.includes("/wallet/pending") && r.method === "GET").length;
    win.document.querySelector('[data-cp="primary"]').click();
    await settle(60);
    const wRej = requests.find(
      (r) => r.url.includes("/members/wallet/pending/w1/reject") && r.method === "POST"
    );
    assert(!!wRej, "M-CONF-ROUTE wallet reject");
    assert(wRej.body == null || wRej.body === "" || wRej.body === "{}", "wallet reject no body");
    assert(
      requests.filter((r) => r.url.includes("/wallet/pending") && r.method === "GET").length > listsBefore,
      "M-CONF-SUCCESS-REFRESH wallet list"
    );
  }

  // wallet reject in-flight guard + AbortError → TIMEOUT_MSG
  {
    requests.length = 0;
    const win = boot(
      mockFetchFactory((req, opts) => {
        if (req.url.includes("/wallet/pending") && req.method === "GET") {
          return jsonRes([{ id: "w2", amountToman: 700 }]);
        }
        if (req.url.includes("/reject")) {
          const signal = opts.signal || req.signal;
          return new Promise((resolve, reject) => {
            if (signal) {
              signal.addEventListener("abort", () => {
                const err = new Error("aborted");
                err.name = "AbortError";
                reject(err);
              });
            }
          });
        }
        return jsonRes([]);
      })
    );
    win.__pendingActionTimeoutMs = 40;
    await win.refreshPendingWalletTopups();
    await settle(20);
    const rejectBtn = [...win.document.querySelectorAll("#pendingWalletList button")].find((b) => b.textContent === "رد");
    const okBtn = [...win.document.querySelectorAll("#pendingWalletList button")].find((b) => b.textContent === "تأیید");
    openLayer(rejectBtn.onclick());
    await settle(20);
    win.document.querySelector('[data-cp="primary"]').click();
    await settle(15);
    assert(rejectBtn.disabled === true && okBtn.disabled === true, "M-REJ-GUARD-KEPT wallet rows disabled");
    assert(!!requests.find((r) => r.url.includes("/reject"))?.signal, "wallet AbortSignal");
    await settle(80);
    assert(
      win.document.querySelector('[data-cp="server-error"]')?.textContent ===
        "زمان درخواست تمام شد؛ دوباره تلاش کنید.",
      "M-REJ-TIMEOUT-LAYER wallet AbortError"
    );
  }

  // M58 start overlay double-submit guard (cp-layer busy blocks second POST)
  {
    requests.length = 0;
    const win = boot(
      mockFetchFactory((req) => {
        if (req.url.includes("/stations/PC-M58/start") && req.method === "POST") {
          return new Promise((resolve) => {
            setTimeout(() => resolve(jsonRes({ id: "s1" })), 120);
          });
        }
        return jsonRes({});
      })
    );
    win.__set(`
      lastGridTiles = [{ id: "PC-M58", name: "M58", status: "Free", groupKind: "Pc", groupId: "pc-normal" }];
      void w2OpenStartSession(lastGridTiles[0]);
    `);
    await settle(80);
    const primary = win.document.querySelector('[data-cp="primary"]');
    assert(primary && !primary.disabled, "M58 primary enabled");
    primary.click();
    await settle(5);
    const busy = primary.disabled || primary.getAttribute("aria-busy") === "true";
    assert(busy, "M58 primary busy after first click");
    primary.click();
    await settle(160);
    const starts = requests.filter((r) => r.url.includes("/start") && r.method === "POST");
    assert(starts.length === 1, "M58 single POST got " + starts.length);
  }

  console.log("s51-04-flows-selftest: ok");
  process.exit(0);
}

main().catch((e) => {
  console.error(e);
  process.exit(1);
});
