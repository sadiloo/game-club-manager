let selectedSessionId = null;
let selectedTile = null;
let currentRole = "Operator";
let currentUserId = null;
let currentUsername = null;
let paymentDraft = [];
let destinationCards = [];
let catalog = [];
let buffetOpenSaleId = null;
let buffetMode = "session";
let billTarget = null;
/** Last bill.collectibleToman from renderBill — F5 remaining prefill (Q8 A). */
let lastBillCollectibleToman = 0;
/** S51-13: latest preview token + short-remainder controls. */
let lastPreviewToken = null;
let settleShortRemainderAsDebt = false;
let lastShortRemainderToman = 0;
let lastAllowWalletShortBalanceDebt = false;
let confirmBillInFlight = false;
/** When true, renderPaymentLines must not POST /bill/preview (anti-U9). */
let billRenderFromPreview = false;
let customerSearchTimer = null;
let displayedLinkedCustomer = null;
let walletTopUpCommandId = null;
let walletC2cCommandId = null;
let walletCorrectCommandId = null;
let walletTopUpInFlight = false;
let walletTopUpDraftKey = null;
let walletCorrectDraftKey = null;

const PENDING_ACTION_TIMEOUT_MS = 15000;
const pendingRowInFlight = new Set();

function pendingRowKey(kind, id) {
  return `${kind}:${id}`;
}

function isPendingRowInFlight(kind, id) {
  return pendingRowInFlight.has(pendingRowKey(kind, id));
}

function newCommandId() {
  if (typeof crypto !== "undefined" && crypto.randomUUID) return crypto.randomUUID();
  const part = () => Math.floor((1 + Math.random()) * 0x10000).toString(16).slice(1);
  return `${part()}${part()}-${part()}-4${part().slice(0, 3)}-a${part().slice(0, 3)}-${part()}${part()}${part()}`;
}

function buildWalletTopUpDraftKey(linkedId, method, amountToman, giftToman, destinationCardId) {
  return JSON.stringify({
    customerId: linkedId,
    method,
    amountToman,
    giftToman,
    destinationCardId: destinationCardId ?? null,
  });
}

function resetWalletTopUpForm() {
  walletTopUpCommandId = null;
  walletC2cCommandId = null;
  walletTopUpDraftKey = null;
}

function resetWalletCorrectForm() {
  walletCorrectCommandId = null;
  walletCorrectDraftKey = null;
}

function ensureWalletTopUpCommandIdForDraft(draftKey) {
  if (!walletTopUpCommandId || walletTopUpDraftKey !== draftKey) {
    walletTopUpCommandId = newCommandId();
    walletC2cCommandId = null;
  }
  walletTopUpDraftKey = draftKey;
}

function ensureWalletCorrectCommandIdForDraft(draftKey) {
  if (!walletCorrectCommandId || walletCorrectDraftKey !== draftKey) {
    walletCorrectCommandId = newCommandId();
  }
  walletCorrectDraftKey = draftKey;
}

function resetBuffetOnlyContext() {
  buffetMode = "session";
  buffetOpenSaleId = null;
  // N1: never leak a prior debt choice into a new bill.
  settleShortRemainderAsDebt = false;
  lastPreviewToken = null;
  lastShortRemainderToman = 0;
  lastAllowWalletShortBalanceDebt = false;
}

const STALE_PREVIEW_WARN = "تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.";
const F11_HELP_SHORT = "خالی یا ۰ یعنی نسیه ممنوع. فقط برای کنسول و میز.";

const F20_COPY = {
  title: "رند کردن مبلغ",
  enabled: "رند کردن مبلغ فاکتور",
  enabledHelp: "فقط روی پرداخت‌های پیشخوان اعمال می‌شود؛ شامل کیف پول و فروش فقط بوفه نمی‌شود.",
  step: "گام رند کردن (تومان)",
  stepHelp: "مبلغ به مضرب این عدد رند می‌شود، مثلاً ۵٬۰۰۰.",
  direction: "جهت رند کردن",
  directionHelp: "رو به بالا مبلغ را بیشتر می‌کند و رو به پایین کمتر.",
  up: "رو به بالا",
  down: "رو به پایین",
  saved: "تنظیم رند کردن ذخیره شد.",
};

const PC_WRITEOFF_COPY = {
  title: "بخشش اضافه‌زمان PC",
  enabled: "فعال بودن بخشش اضافه‌زمان",
  enabledHelp: "اگر خاموش باشد، کل هزینهٔ اضافه‌زمان PC در فاکتور حساب می‌شود.",
  cap: "سقف بخشش (تومان)",
  capHelp: "مقدار ۰ به‌معنای خاموش بودن نیست؛ یعنی ۰ تومان بخشیده می‌شود و کل اضافه‌زمان حساب می‌شود. اگر مثلاً ۵٬۰۰۰ باشد و اضافه‌زمان ۷٬۰۰۰ تومان شود، ۵٬۰۰۰ بخشیده و فقط ۲٬۰۰۰ تومان در فاکتور می‌آید.",
  saved: "تنظیم بخشش اضافه‌زمان PC ذخیره شد.",
  errRequired: "مبلغ را وارد کنید.",
  errFormat: "مبلغ درست نیست؛ فقط رقم بنویسید.",
  errLeadingZero: "مبلغ نباید با صفر شروع شود.",
  errTooLong: "مبلغ نباید بیشتر از ۱۵ رقم باشد.",
  errGeneric: "کار انجام نشد. دوباره تلاش کنید.",
};

const CAP_COPY = {
  title: "سقف مجموع تخفیف",
  label: "حداکثر درصد تخفیف",
  helper: "سقف جمع تخفیف سطح و تولد؛ عددی از ۰ تا ۱۰۰.",
  empty: "درصد را وارد کنید.",
  format: "عدد درست نیست؛ فقط رقم بنویسید.",
  tooLong: "عدد نباید بیشتر از ۱۵ رقم باشد.",
  range: "درصد باید بین ۰ و ۱۰۰ باشد.",
  saved: "سقف مجموع تخفیف ذخیره شد.",
};

function clearBillStalePreviewWarn() {
  const el = document.getElementById("billStalePreviewWarn");
  if (!el) return;
  el.textContent = "";
  el.classList.add("hidden");
}

function showBillStalePreviewWarn(text) {
  const el = document.getElementById("billStalePreviewWarn");
  if (!el) return;
  el.textContent = text || STALE_PREVIEW_WARN;
  el.classList.remove("hidden");
}

function storeBillPreviewMeta(bill) {
  if (!bill || typeof bill !== "object") return;
  if (bill.previewToken != null && String(bill.previewToken) !== "") {
    lastPreviewToken = String(bill.previewToken);
  }
  const shortRem = Number(bill.shortRemainderToman);
  lastShortRemainderToman = Number.isFinite(shortRem) ? shortRem : 0;
  lastAllowWalletShortBalanceDebt = bill.allowWalletShortBalanceDebt === true;
  // N1: reset debt choice when remainder gone or debt not allowed.
  if (lastShortRemainderToman <= 0 || !lastAllowWalletShortBalanceDebt) {
    settleShortRemainderAsDebt = false;
  }
  if (bill.collectibleToman != null) {
    lastBillCollectibleToman = Number(bill.collectibleToman) || 0;
  }
}

function isBuffetBillVisible() {
  return (
    billTarget === "buffet-only"
    && buffetOpenSaleId
    && !document.getElementById("bill").classList.contains("hidden")
  );
}

function isBuffetOnlyPanelActive() {
  return buffetMode === "buffet-only" && buffetOpenSaleId;
}

function showError(msg) {
  const text = normalizeOperatorDisplayMessage(msg);
  if (typeof cpLayer !== "undefined" && cpLayer.active && cpLayer.active.busy) {
    cpLayer.active.setServerError(text);
    return;
  }
  const el = document.getElementById("error");
  el.textContent = text || "";
}

function stationDisplayName(tile) {
  if (tile && tile.id === "buffet-only") return "بوفه";
  if (tile && tile.name != null && String(tile.name).trim() !== "") return String(tile.name);
  return tile && tile.id != null ? String(tile.id) : "";
}

function stationNameById(stationId) {
  const t = (lastGridTiles || []).find((x) => x && x.id === stationId);
  return t ? stationDisplayName(t) : stationId;
}

const TILE_STATUS_FA = {
  Free: "آزاد",
  Playing: "در حال بازی",
  Paused: "متوقف",
  "Waiting for payment": "در انتظار پرداخت",
  "Manual settle": "تسویهٔ دستی",
  "Buffet only": "فروش بوفه",
  Broken: "خراب",
  Reserved: "رزرو شده",
  Open: "در حال بازی",
};

function tileStatusLabel(tile) {
  const status = tile && tile.status != null ? String(tile.status) : "";
  const isPc =
    tile &&
    ((tile.groupKind === "Pc" || tile.groupKind === "1" || (tile.groupId || "").startsWith("pc")));
  if (isPc && status === "Playing" && tile.kioskConnected === false) return "قطع از سرور";
  return TILE_STATUS_FA[status] || "نامشخص";
}

function sessionStatusFa(status) {
  const s = status != null ? String(status) : "";
  return TILE_STATUS_FA[s] || s || "نامشخص";
}

const PAY_METHOD_FA = {
  Cash: "نقد",
  CardReader: "کارتخوان",
  CardToCard: "کارت‌به‌کارت",
  Wallet: "کیف پول",
  PcBalance: "موجودی ایستگاه",
};

function payMethodFa(method) {
  const m = method != null ? String(method) : "";
  return PAY_METHOD_FA[m] || m;
}

const INVOICE_STATUS_FA = {
  confirmed: "تأییدشده",
  void: "باطل‌شده",
  pending: "در انتظار",
};

function invoiceStatusFa(status) {
  const s = status != null ? String(status) : "";
  return INVOICE_STATUS_FA[s] || s || "—";
}

const PAY_ENTRY_STATUS_FA = {
  confirmed: "تأییدشده",
  pending: "در انتظار",
  rejected: "رد شده",
};

const SALE_KIND_FA = {
  Service: "خدمات",
  Buffet: "بوفه",
  Game: "بازی",
  Pc: "ایستگاه",
};

function saleKindFa(kind) {
  const k = kind != null ? String(kind) : "";
  return SALE_KIND_FA[k] || k;
}

const PLAY_MODE_FA = { Offline: "آفلاین", Online: "آنلاین" };

function playModeFa(mode) {
  const m = mode != null ? String(mode) : "";
  return PLAY_MODE_FA[m] || m;
}

const PREPAID_KIND_FA = { Duration: "زمان", Amount: "مبلغ" };

function prepaidKindFa(kind) {
  const k = kind != null ? String(kind) : "";
  return PREPAID_KIND_FA[k] || k;
}

function segmentLabelFa(_key, index) {
  return `بازه ${Number(index) + 1}`;
}

function manualSettleReasonFa(reason) {
  if (reason === "rejected_checkpoint") return "چک‌پوینت رد شد";
  if (reason === "powered_offline_after_autoclose") return "سیستم بعد از بسته شدن خودکار خاموش شد";
  return "تسویهٔ دستی";
}

function formatPaymentsFa(payments) {
  return (payments || [])
    .map((p) => {
      const status = p.status != null ? PAY_ENTRY_STATUS_FA[p.status] || p.status : "—";
      return `${payMethodFa(p.method)} ${p.amountToman} (${status})`;
    })
    .join("، ");
}

function backupPathBdi(path) {
  const p = String(path ?? "");
  if (!p) return "";
  return `<bdi dir="ltr">${p.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/"/g, "&quot;")}</bdi>`;
}

function wrapFsi(s) {
  return "\u2068" + String(s ?? "") + "\u2069";
}

const F4_TARGET_ERROR_CODES = new Set([
  "same_station",
  "transfer_type",
  "inactive",
  "target_unavailable",
  "no_group",
  "station_busy",
]);

function f4AllowedTargets(sourceTile) {
  const srcKind = sourceTile?.groupKind;
  if (srcKind == null) return [];
  return (lastGridTiles || []).filter(
    (t) =>
      t &&
      t.status === "Free" &&
      t.groupKind != null &&
      t.groupKind === srcKind &&
      t.id !== sourceTile.id
  );
}

function f4RadioItems(targets) {
  return targets.map((t) => ({
    id: t.id,
    title: stationDisplayName(t),
    subtitle: String(t.id),
  }));
}

/** Cached from GET /api/operator/shift/state; Manager may toggle via #showErrorCodeToggle. */
var showErrorCodeOn = false;

/** Strip server «مالک» from user-visible copy (spec 00 §13.5, Wave 1 display layer). */
function normalizeOperatorDisplayMessage(msg) {
  if (msg == null) return "";
  var s = String(msg);
  s = s.replace(/نقش‌های مالک، مدیر یا اپراتور/g, "نقش‌های مدیر یا اپراتور");
  s = s.replace(/مدیر یا مالک/g, "مدیر");
  if (/مالک/.test(s)) {
    if (/403|Forbidden|ممنوع|نقش|دسترسی|نمی‌تواند/.test(s)) {
      s = s.replace(/مالک/g, "");
      s = s.replace(/نقش‌های\s*مدیر یا اپراتور/g, "نقش‌های مدیر یا اپراتور");
      if (!/می‌تواند/.test(s)) s = "فقط مدیر می‌تواند این کار را انجام دهد.";
    } else {
      s = s.replace(/مالک/g, "");
    }
  }
  return s.replace(/\s{2,}/g, " ").trim();
}

/** SHOW_CODE_FORMAT: message + " (کد: " + code + ")"; C7: missing/empty code → message only. */
function formatOperatorErrorDisplay(message, code, settingOn) {
  var msg = normalizeOperatorDisplayMessage(message);
  if (!settingOn) return msg;
  if (code == null || String(code).trim() === "") return msg;
  return msg + " (کد: " + code + ")";
}

function fmtTehran(iso) {
  if (!iso) return "—";
  return new Date(iso).toLocaleString("fa-IR", {
    timeZone: "Asia/Tehran",
    hour: "2-digit",
    minute: "2-digit",
    hour12: false,
  });
}

function cashTendered() {
  return paymentDraft.filter((l) => l.method === "Cash").reduce((s, l) => s + l.amountToman, 0);
}

function paymentDraftRemaining() {
  const sum = paymentDraft.reduce((s, l) => s + (Number(l.amountToman) || 0), 0);
  return Math.max(0, lastBillCollectibleToman - sum);
}

function formatFaTomanDisplay(n) {
  const num = Number(n);
  if (!Number.isFinite(num)) return String(n ?? "");
  if (typeof ss14FmtToman === "function") return ss14FmtToman(num);
  return num.toLocaleString("fa-IR");
}

function f5MoneyFieldOpts(label) {
  const remaining = paymentDraftRemaining();
  const field = {
    kind: "money",
    name: "amountToman",
    label,
    positive: true,
  };
  if (remaining > 0) {
    field.value = String(remaining);
    field.selectOnFocus = true;
    field.helper = `باقی‌مانده: ${formatFaTomanDisplay(remaining)} تومان`;
  }
  return field;
}

function f5C2cCardItems() {
  const blank = { id: "", label: "بدون انتخاب" };
  const cards = (destinationCards || []).map((c) => ({ id: c.id }));
  return [blank, ...cards];
}

function invoiceTitleDigits(n) {
  const t = String(n ?? "").trim();
  if (/^\d+$/.test(t)) {
    try {
      return Number(t).toLocaleString("fa-IR");
    } catch (_) {
      return t;
    }
  }
  return t;
}

async function api(path, options = {}) {
  const { background, suppressError, ...fetchOptions } = options;
  const isBackground = background === true;
  const skipErrorPaint = suppressError === true;
  if (!isBackground) {
    showError("");
  }
  const res = await fetch(path, {
    credentials: "include",
    headers: { "Content-Type": "application/json", ...(fetchOptions.headers || {}) },
    ...fetchOptions,
  });
  const text = await res.text();
  if (!res.ok) {
    const pathOnly = String(path).split("?")[0];
    const isLoginPath = /\/api\/operator\/auth\/login$/.test(pathOnly);
    if (res.status === 401 && !isLoginPath && (isOperatorAppVisible() || sessionExpiryHandling)) {
      handleOperatorSessionExpired();
      const expired = new Error("session_expired");
      expired.status = 401;
      throw expired;
    }
    let msg = text;
    let code;
    let body = null;
    try {
      body = JSON.parse(text);
      code = body.code;
      msg = body.message || body.code || text;
    } catch (_) {}
    if (res.status === 409 && code === "not_pending") {
      msg = "این مورد قبلاً انجام شده است. صفحه را تازه کنید.";
    }
    msg = formatOperatorErrorDisplay(msg, code, showErrorCodeOn);
    if (!skipErrorPaint) {
      if (isBackground) {
        const errEl = document.getElementById("error");
        if (errEl && String(errEl.textContent || "") !== "") {
          // OC-2 = A: do not overwrite an already-visible operator error.
        } else {
          showError(msg);
        }
      } else {
        showError(msg);
      }
    }
    const err = new Error(msg);
    err.status = res.status;
    err.code = code;
    err.body = body;
    if (body && typeof body === "object") {
      if (body.previewToken != null) err.previewToken = body.previewToken;
      if (body.collectibleToman != null) err.collectibleToman = body.collectibleToman;
      if (body.roundingToman != null) err.roundingToman = body.roundingToman;
      if (body.unroundedPayableToman != null) err.unroundedPayableToman = body.unroundedPayableToman;
    }
    throw err;
  }
  if (res.status === 204 || !text) return null;
  return JSON.parse(text);
}

async function loadCatalog() {
  catalog = (await api("/api/operator/catalog")) || [];
}

async function refreshLowStock() {
  const rows = (await api("/api/operator/catalog/low-stock", { background: true })) || [];
  const el = document.getElementById("lowStockList");
  if (!rows.length) {
    el.textContent = "";
    return;
  }
  el.textContent = "هشدار موجودی: " + rows.map((r) => `${r.name} (${r.stockQuantity})`).join(" · ");
}

function renderBuffetCategories() {
  const box = document.getElementById("buffetCategories");
  box.replaceChildren();
  for (const cat of catalog) {
    const wrap = document.createElement("div");
    wrap.className = "cat";
    const title = document.createElement("strong");
    title.textContent = cat.name;
    wrap.appendChild(title);
    const items = document.createElement("div");
    items.className = "cat-items";
    for (const item of cat.items || []) {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "cat-item";
      btn.textContent = `${item.name} — ${item.unitPriceToman || "دلخواه"}`;
      btn.onclick = async (ev) => {
        ev.stopPropagation();
        await addCatalogLine(item);
      };
      items.appendChild(btn);
    }
    wrap.onclick = () => wrap.classList.toggle("cat-open");
    wrap.appendChild(items);
    box.appendChild(wrap);
  }
}

async function addCatalogLine(item) {
  let body = { catalogItemId: item.id };
  if (item.kind === "ServiceCustom") {
    const title =
      item.name != null && String(item.name).trim() !== "" ? String(item.name) : "خدمت دلخواه";
    const amount = await cpPrompt({
      title,
      field: { kind: "money", name: "customAmountToman", label: "مبلغ (تومان)", positive: true },
      confirmLabel: "افزودن",
      cancelLabel: "انصراف",
      onSubmit: async (customAmountToman) => {
        body = { catalogItemId: item.id, customAmountToman };
        if (buffetMode === "buffet-only") {
          await api(`/api/operator/buffet-only/${buffetOpenSaleId}/lines`, {
            method: "POST",
            body: JSON.stringify(body),
          });
        } else {
          await api(`/api/operator/sessions/${selectedSessionId}/sale/lines`, {
            method: "POST",
            body: JSON.stringify(body),
          });
        }
      },
    });
    if (amount == null) return;
    await renderBuffetSale();
    if (
      buffetMode !== "buffet-only" &&
      selectedSessionId &&
      !document.getElementById("bill").classList.contains("hidden")
    ) {
      const bill = await api(`/api/operator/sessions/${selectedSessionId}/bill`);
      renderBill(bill);
    }
    return;
  }
  if (buffetMode === "buffet-only") {
    await api(`/api/operator/buffet-only/${buffetOpenSaleId}/lines`, { method: "POST", body: JSON.stringify(body) });
    await renderBuffetSale();
    return;
  }
  await api(`/api/operator/sessions/${selectedSessionId}/sale/lines`, { method: "POST", body: JSON.stringify(body) });
  await renderBuffetSale();
  if (selectedSessionId && !document.getElementById("bill").classList.contains("hidden")) {
    const bill = await api(`/api/operator/sessions/${selectedSessionId}/bill`);
    renderBill(bill);
  }
}

function renderBuffetOnlyCheckoutBill(sale) {
  // Preview POST for buffet-only may return the bill fields on the root or under .bill.
  const b = sale?.bill && typeof sale.bill === "object" ? { ...sale.bill } : sale && typeof sale === "object" ? { ...sale } : null;
  if (!b) {
    return;
  }
  billTarget = "buffet-only";
  // Prefer root-level preview meta when present (POST …/bill/preview shape).
  if (sale && sale.previewToken != null && b.previewToken == null) b.previewToken = sale.previewToken;
  if (sale && sale.shortRemainderToman != null && b.shortRemainderToman == null) {
    b.shortRemainderToman = sale.shortRemainderToman;
  }
  if (sale && sale.allowWalletShortBalanceDebt != null && b.allowWalletShortBalanceDebt == null) {
    b.allowWalletShortBalanceDebt = sale.allowWalletShortBalanceDebt;
  }
  renderBill({
    collectibleToman: b.collectibleToman ?? 0,
    unroundedPayableToman: b.unroundedPayableToman ?? 0,
    roundingToman: b.roundingToman ?? 0,
    timeGrossToman: b.timeGrossToman ?? 0,
    buffetGrossToman: b.buffetGrossToman ?? 0,
    servicesGrossToman: b.servicesGrossToman ?? 0,
    previewToken: b.previewToken,
    shortRemainderToman: b.shortRemainderToman,
    allowWalletShortBalanceDebt: b.allowWalletShortBalanceDebt,
    saleLines: sale.lines ?? b.saleLines ?? [],
    segments: [],
    linkedCustomer: sale.linkedCustomer ?? b.linkedCustomer,
  });
}

async function renderBuffetSale() {
  const linesBox = document.getElementById("buffetSaleLines");
  linesBox.replaceChildren();
  let sale;
  if (buffetMode === "buffet-only") {
    sale = await api(`/api/operator/buffet-only/${buffetOpenSaleId}`);
  } else if (selectedSessionId) {
    sale = await api(`/api/operator/sessions/${selectedSessionId}/sale`);
  } else {
    return;
  }
  renderCustomerChip(sale.linkedCustomer);
  const lines = sale.lines || [];
  for (const line of lines) {
    const row = document.createElement("div");
    row.className = "sale-line";
    row.textContent = `${line.name} ×${line.quantity} = ${line.lineTotalToman}`;
    const del = document.createElement("button");
    del.type = "button";
    del.textContent = "حذف";
    del.onclick = async () => {
      if (buffetMode === "buffet-only") {
        await api(`/api/operator/buffet-only/${buffetOpenSaleId}/lines/${line.id}`, { method: "DELETE" });
      } else {
        await api(`/api/operator/sessions/${selectedSessionId}/sale/lines/${line.id}`, { method: "DELETE" });
      }
      await renderBuffetSale();
      await refreshLowStock();
      await refreshVisibleBillAfterSaleLineChange();
    };
    row.appendChild(del);
    linesBox.appendChild(row);
  }
  const checkoutBtn = document.getElementById("buffetCheckoutBtn");
  checkoutBtn.classList.toggle("hidden", buffetMode !== "buffet-only" || !lines.length);
  const billEl = document.getElementById("bill");
  if (
    buffetMode === "buffet-only"
    && billTarget === "buffet-only"
    && buffetOpenSaleId
    && sale?.bill
    && !billEl.classList.contains("hidden")
  ) {
    renderBuffetOnlyCheckoutBill(sale);
  }
}

async function openBuffetPanel(tile) {
  buffetMode = tile?.id === "buffet-only" || tile?.status === "Buffet only" ? "buffet-only" : "session";
  document.getElementById("buffetPanel").classList.remove("hidden");
  if (buffetMode === "buffet-only") {
    selectedSessionId = null;
    document.getElementById("sessionActions").classList.add("hidden");
    const start = await api("/api/operator/buffet-only/start", { method: "POST" });
    buffetOpenSaleId = start.openSaleId;
    document.getElementById("buffetContext").textContent = "فروش بوفه (بدون بازی)";
  } else {
    buffetOpenSaleId = tile?.openSaleId || null;
    selectedSessionId = tile.sessionId;
    document.getElementById("buffetContext").textContent = `${stationDisplayName(tile)} — جلسه فعال`;
  }
  await loadCatalog();
  renderBuffetCategories();
  await renderBuffetSale();
}

function customerLinkContext() {
  if (isBuffetBillVisible() || isBuffetOnlyPanelActive()) {
    return { openSaleId: buffetOpenSaleId };
  }
  if (selectedSessionId) {
    return { sessionId: selectedSessionId };
  }
  return null;
}

function renderCustomerChip(linked) {
  displayedLinkedCustomer = linked || null;
  const chip = document.getElementById("customerChip");
  const walletBox = document.getElementById("walletActions");
  const balanceEl = document.getElementById("walletBalance");
  if (!linked) {
    chip.classList.add("hidden");
    chip.textContent = "";
    walletBox.classList.add("hidden");
    if (balanceEl) balanceEl.textContent = "";
    return;
  }
  const code = linked.membershipCode ? ` · کارت ${linked.membershipCode}` : "";
  chip.textContent = `پیوسته: ${linked.name} — ${linked.mobile}${code}`;
  chip.classList.remove("hidden");
  walletBox.classList.remove("hidden");
  refreshWalletBalance().catch(() => {});
}

async function refreshWalletBalance() {
  const linked = displayedLinkedCustomer;
  const el = document.getElementById("walletBalance");
  if (!linked || !el) return;
  const w = await api(`/api/operator/members/customers/${linked.id}/wallet`);
  el.textContent = `کیف پول: واقعی ${w.realToman} · هدیه ${w.giftToman} · کل ${w.spendableToman}`;
}

async function resolveLinkedCustomerForWallet() {
  if (displayedLinkedCustomer) return displayedLinkedCustomer;
  if (billTarget === "buffet-only" && buffetOpenSaleId) {
    const sale = await api(`/api/operator/buffet-only/${buffetOpenSaleId}`);
    return sale.linkedCustomer || null;
  }
  if (selectedSessionId) {
    const sale = await api(`/api/operator/sessions/${selectedSessionId}/sale`);
    return sale.linkedCustomer || null;
  }
  return null;
}

async function refreshBillPreview() {
  if (!paymentDraft.length) return;
  const payments = paymentDraft.map((line) => ({
    method: line.method,
    amountToman: line.amountToman,
    destinationCardId: line.destinationCardId,
    reference: line.reference,
  }));
  try {
    if (billTarget === "buffet-only" && buffetOpenSaleId) {
      const res = await api(`/api/operator/buffet-only/${buffetOpenSaleId}/bill/preview`, {
        method: "POST",
        body: JSON.stringify({ payments }),
      });
      billRenderFromPreview = true;
      try {
        renderBuffetOnlyCheckoutBill(res);
      } finally {
        billRenderFromPreview = false;
      }
      return;
    }
    if (selectedSessionId) {
      const bill = await api(`/api/operator/sessions/${selectedSessionId}/bill/preview`, {
        method: "POST",
        body: JSON.stringify({ payments }),
      });
      billRenderFromPreview = true;
      try {
        renderBill(bill);
      } finally {
        billRenderFromPreview = false;
      }
    }
  } catch (_) {}
}

const WALLET_TOPUP_BUTTON_IDS = {
  Cash: "walletTopUpCash",
  CardReader: "walletTopUpCard",
  CardToCard: "walletTopUpC2c",
};

async function walletTopUp(method) {
  const linked = await resolveLinkedCustomerForWallet();
  if (!linked) {
    showError("عضوی پیوسته نیست.");
    return;
  }
  if (walletTopUpInFlight) {
    return;
  }
  const opener = document.getElementById(WALLET_TOPUP_BUTTON_IDS[method]);
  const fields = [
    { kind: "money", name: "amount", label: "مبلغ شارژ (تومان)", positive: true },
    { kind: "money", name: "gift", label: "اعتبار هدیه (تومان)", required: false, helper: "خالی = ۰" },
  ];
  if (method === "CardToCard") {
    fields.push({
      kind: "select",
      name: "destinationCardId",
      label: "کارت مقصد",
      items: (destinationCards || []).map((c) => ({ id: c.id })),
      emptyText: "کارت مقصدی تعریف نشده است.",
    });
    fields.push({ kind: "text", name: "reference", label: "ارجاع", required: false });
  }
  const done = await cpForm({
    title: opener ? opener.textContent.trim() : "",
    body: linked.name,
    confirmLabel: "ثبت شارژ",
    cancelLabel: "انصراف",
    fields,
    onSubmit: async (values) => {
      if (walletTopUpInFlight) {
        throw new Error("");
      }
      const amountToman = values.amount;
      const giftToman = values.gift ?? 0;
      const destinationCardId = method === "CardToCard" ? values.destinationCardId : undefined;
      const draftKey = buildWalletTopUpDraftKey(linked.id, method, amountToman, giftToman, destinationCardId);
      ensureWalletTopUpCommandIdForDraft(draftKey);
      const commandId = method === "CardToCard"
        ? (walletC2cCommandId ||= walletTopUpCommandId)
        : walletTopUpCommandId;
      const body = {
        method,
        amountToman,
        giftToman,
        commandId,
      };
      if (method === "CardToCard") {
        body.destinationCardId = destinationCardId;
        if (values.reference) body.reference = values.reference;
      }
      walletTopUpInFlight = true;
      setWalletTopUpButtonsDisabled(true);
      try {
        await api(`/api/operator/members/customers/${linked.id}/wallet/top-up`, {
          method: "POST",
          body: JSON.stringify(body),
        });
        renderCustomerChip(linked);
        resetWalletTopUpForm();
      } finally {
        walletTopUpInFlight = false;
        setWalletTopUpButtonsDisabled(false);
      }
    },
  });
  if (!done) {
    resetWalletTopUpForm();
  }
}

function setWalletTopUpButtonsDisabled(disabled) {
  for (const id of ["walletTopUpCash", "walletTopUpCard", "walletTopUpC2c"]) {
    const el = document.getElementById(id);
    if (el) {
      el.disabled = disabled;
    }
  }
}

const walletTopUpCashBtn = document.getElementById("walletTopUpCash");
if (walletTopUpCashBtn) {
  walletTopUpCashBtn.onclick = () => {
    walletTopUp("Cash").catch(() => {});
  };
}
const walletTopUpCardBtn = document.getElementById("walletTopUpCard");
if (walletTopUpCardBtn) {
  walletTopUpCardBtn.onclick = () => {
    walletTopUp("CardReader").catch(() => {});
  };
}
const walletTopUpC2cBtn = document.getElementById("walletTopUpC2c");
if (walletTopUpC2cBtn) {
  walletTopUpC2cBtn.onclick = () => {
    walletTopUp("CardToCard").catch(() => {});
  };
}

const WALLET_METHOD_FA = { Cash: "نقد", CardReader: "کارتخوان", CardToCard: "کارت‌به‌کارت" };

function walletMethodLabel(method) {
  return WALLET_METHOD_FA[method] ?? String(method ?? "");
}

function fmtWalletTopUpWhen(iso) {
  try {
    return new Intl.DateTimeFormat("fa-IR", {
      timeZone: "Asia/Tehran",
      dateStyle: "short",
      timeStyle: "short",
    }).format(new Date(iso));
  } catch (_) {
    return "—";
  }
}

async function walletCorrectTopUp() {
  const linked = await resolveLinkedCustomerForWallet();
  if (!linked) {
    showError("عضوی پیوسته نیست.");
    return;
  }
  const list = await api(`/api/operator/members/customers/${linked.id}/wallet/top-ups`);
  if (!list?.length) {
    cpToast({ tone: "info", text: "شارژ قابل اصلاحی نیست." });
    return;
  }
  const atMs = (t) => {
    const n = Date.parse(t.atUtc);
    return Number.isFinite(n) ? n : 0;
  };
  const rows = [...list]
    .sort((x, y) => atMs(y) - atMs(x))
    .map((t, i) => ({
      id: i,
      title: walletMethodLabel(t.method),
      subtitle: `${fmtWalletTopUpWhen(t.atUtc)} · هدیه ${t.currentGiftToman ?? 0} تومان`,
      trailing: `${t.currentAmountToman} تومان`,
      data: t,
    }));
  const picked = await cpPick({
    title: "اصلاح شارژ کیف‌پول",
    prompt: "شارژی را که می‌خواهید اصلاح کنید انتخاب کنید.",
    rows,
    cancelLabel: "انصراف",
    formForRow: (row) => {
      const t = row.data;
      return {
        title: "اصلاح شارژ کیف‌پول",
        body: `${walletMethodLabel(t.method)} · ${t.currentAmountToman} تومان + هدیه ${t.currentGiftToman ?? 0} تومان`,
        confirmLabel: "ثبت اصلاح",
        cancelLabel: "انصراف",
        fields: [
          { kind: "money", name: "newAmountToman", label: "مبلغ پرداختی درست (تومان)", value: t.currentAmountToman },
          { kind: "money", name: "newGiftToman", label: "هدیه درست (تومان)", value: t.currentGiftToman ?? 0 },
          {
            kind: "textarea",
            name: "description",
            label: "توضیح",
            errorMessages: { empty: "توضیح الزامی است." },
          },
        ],
        onSubmit: async (values) => {
          const { newAmountToman, newGiftToman, description } = values;
          const draftKey = JSON.stringify({
            topUpGroupId: t.topUpGroupId,
            newAmountToman,
            newGiftToman,
            description,
          });
          ensureWalletCorrectCommandIdForDraft(draftKey);
          const correctBtn = document.getElementById("walletCorrectBtn");
          if (correctBtn) {
            correctBtn.disabled = true;
          }
          try {
            await api(`/api/operator/members/wallet/top-ups/${t.topUpGroupId}/correct`, {
              method: "POST",
              body: JSON.stringify({
                newAmountToman,
                newGiftToman,
                description,
                commandId: walletCorrectCommandId,
              }),
            });
            renderCustomerChip(linked);
            cpToast({ tone: "success", text: "اصلاح ثبت شد." });
            resetWalletCorrectForm();
          } finally {
            if (correctBtn) {
              correctBtn.disabled = false;
            }
          }
        },
      };
    },
  });
  if (!picked) {
    resetWalletCorrectForm();
  }
}

const walletCorrectBtn = document.getElementById("walletCorrectBtn");
if (walletCorrectBtn) {
  walletCorrectBtn.onclick = () => {
    walletCorrectTopUp().catch(() => {});
  };
}

async function linkCustomer(customerId) {
  const ctx = customerLinkContext();
  if (!ctx) {
    showError("ابتدا یک جلسه یا فروش بوفه را انتخاب کنید.");
    return;
  }
  if (ctx.sessionId) {
    const linked = await api(`/api/operator/sessions/${ctx.sessionId}/customer`, {
      method: "PUT",
      body: JSON.stringify({ customerId }),
    });
    renderCustomerChip(linked);
  } else if (ctx.openSaleId) {
    const linked = await api(`/api/operator/buffet-only/${ctx.openSaleId}/customer`, {
      method: "PUT",
      body: JSON.stringify({ customerId }),
    });
    renderCustomerChip(linked);
  }
  await refreshGrid();
}

async function clearCustomerLink() {
  const ctx = customerLinkContext();
  if (!ctx) {
    return;
  }
  if (ctx.sessionId) {
    await api(`/api/operator/sessions/${ctx.sessionId}/customer`, {
      method: "PUT",
      body: JSON.stringify({ customerId: null }),
    });
  } else if (ctx.openSaleId) {
    await api(`/api/operator/buffet-only/${ctx.openSaleId}/customer`, {
      method: "PUT",
      body: JSON.stringify({ customerId: null }),
    });
  }
  renderCustomerChip(null);
  await refreshGrid();
}

async function runCustomerSearch(q) {
  const box = document.getElementById("customerSearchResults");
  box.replaceChildren();
  const trimmed = (q || "").trim();
  if (!trimmed) {
    return;
  }
  const rows = (await api(`/api/operator/customers/search?q=${encodeURIComponent(trimmed)}`)) || [];
  for (const row of rows) {
    const btn = document.createElement("button");
    btn.type = "button";
    btn.className = "customer-hit";
    const code = row.membershipCode ? ` · ${row.membershipCode}` : "";
    btn.textContent = `${row.name} — ${row.mobile}${code}`;
    btn.onclick = () => linkCustomer(row.id);
    box.appendChild(btn);
  }
}

document.getElementById("customerSearch").oninput = () => {
  clearTimeout(customerSearchTimer);
  customerSearchTimer = setTimeout(() => {
    runCustomerSearch(document.getElementById("customerSearch").value).catch(() => {});
  }, 250);
};

document.getElementById("customerCreateBtn").onclick = async () => {
  const ctx = customerLinkContext();
  if (!ctx) {
    showError("ابتدا یک جلسه یا فروش بوفه را انتخاب کنید.");
    return;
  }
  const name = document.getElementById("customerName").value;
  const mobile = document.getElementById("customerMobile").value;
  const membershipCode = document.getElementById("customerCode").value || null;
  const body = {
    name,
    mobile,
    membershipCode,
    linkSessionId: ctx.sessionId || null,
    linkOpenSaleId: ctx.openSaleId || null,
  };
  const created = await api("/api/operator/customers", { method: "POST", body: JSON.stringify(body) });
  renderCustomerChip(created);
  document.getElementById("customerName").value = "";
  document.getElementById("customerMobile").value = "";
  document.getElementById("customerCode").value = "";
  await refreshGrid();
  if (ctx.sessionId && !document.getElementById("bill").classList.contains("hidden")) {
    const bill = await api(`/api/operator/sessions/${ctx.sessionId}/bill`);
    renderBill(bill);
  }
};

document.getElementById("customerClearBtn").onclick = () => clearCustomerLink().catch(() => {});

function formatTehranHmFromUtc(iso) {
  if (!iso) return "";
  try {
    return new Date(iso).toLocaleTimeString("fa-IR", {
      timeZone: "Asia/Tehran",
      hour: "2-digit",
      minute: "2-digit",
    });
  } catch {
    return "";
  }
}

function formatTehranDateFromUtc(iso) {
  if (!iso) return "";
  try {
    return new Date(iso).toLocaleDateString("fa-IR", { timeZone: "Asia/Tehran" });
  } catch {
    return "";
  }
}

function formatBackupLabel(iso) {
  if (!iso) return { text: "آخرین پشتیبان: هنوز ثبت نشده", warn: false };
  const d = new Date(iso);
  const now = new Date();
  const ageHours = (now.getTime() - d.getTime()) / 3600000;
  const warn = ageHours >= 48;
  const hm = formatTehranHmFromUtc(iso);
  const tehranToday = new Date(now.toLocaleString("en-US", { timeZone: "Asia/Tehran" })).toDateString();
  const tehranDay = new Date(d.toLocaleString("en-US", { timeZone: "Asia/Tehran" })).toDateString();
  const y = new Date(now.toLocaleString("en-US", { timeZone: "Asia/Tehran" }));
  y.setDate(y.getDate() - 1);
  const tehranYesterday = y.toDateString();
  let when = hm;
  if (tehranDay === tehranYesterday) when = `دیروز ${hm}`;
  else if (tehranDay !== tehranToday) when = `${formatTehranDateFromUtc(iso)} ${hm}`;
  return { text: `آخرین پشتیبان: ${when}`, warn };
}

async function refreshServerStatusChip() {
  const chip = document.getElementById("serverStatusChip");
  if (!chip) return;
  try {
    const st = await api("/api/operator/server-status", { background: true, suppressError: true });
    const badgeClass = st.dbOk === false ? "status-badge danger" : "status-badge";
    const badgeText = st.dbOk === false
      ? "سرور پاسخ نمی‌دهد"
      : st.startedAtUtc
        ? `سرور روشن از ${formatTehranHmFromUtc(st.startedAtUtc)}`
        : "سرور روشن";
  const backup = formatBackupLabel(st.lastBackupUtc);
    chip.innerHTML = `<span class="${badgeClass}">${badgeText}</span><span class="backup-line${backup.warn ? " warn" : ""}">${backup.text}</span>`;
  } catch {
    chip.textContent = "";
  }
}

let operatorStatusInterval = null;
let operatorPollInterval = null;
let operatorHub = null;
let prepaidInterval = null;
let sessionExpiryHandling = false;

function isOperatorAppVisible() {
  const app = document.getElementById("app");
  return !!(app && !app.classList.contains("hidden"));
}

function hideSessionExpiryBanner() {
  const banner = document.getElementById("sessionExpiryBanner");
  if (banner) banner.classList.add("hidden");
}

function showSessionExpiryBanner() {
  const banner = document.getElementById("sessionExpiryBanner");
  if (banner) banner.classList.remove("hidden");
}

function startPrepaidPolling() {
  if (prepaidInterval) return;
  prepaidInterval = setInterval(() => {
    if (!isOperatorAppVisible()) return;
    refreshPrepaidStatus().catch(() => {});
    refreshPrepaidGlobalAlerts().catch(() => {});
  }, prepaidRefreshMs);
  if (typeof prepaidInterval?.unref === "function") prepaidInterval.unref();
}

function stopOperatorSessionActivity() {
  if (operatorStatusInterval) {
    clearInterval(operatorStatusInterval);
    operatorStatusInterval = null;
  }
  if (operatorPollInterval) {
    clearInterval(operatorPollInterval);
    operatorPollInterval = null;
  }
  if (prepaidInterval) {
    clearInterval(prepaidInterval);
    prepaidInterval = null;
  }
  if (typeof pllStopTimers === "function") pllStopTimers();
  if (typeof usersStopTick === "function") usersStopTick();
  if (operatorHub) {
    try {
      operatorHub.stop();
    } catch (_) {}
    operatorHub = null;
  }
  if (typeof cpLayer !== "undefined" && cpLayer && typeof cpLayer.closeAll === "function") {
    cpLayer.closeAll();
  }
  lastGridTiles = [];
  selectedSessionId = null;
  selectedTile = null;
}

function showLoginAfterSessionEnd(showExpiryBanner) {
  stopOperatorSessionActivity();
  if (typeof navTeardown === "function") navTeardown();
  document.getElementById("app").classList.add("hidden");
  document.getElementById("login").classList.remove("hidden");
  document.body.classList.add("pre-auth");
  var pre = document.getElementById("preAuthTopBar");
  if (pre) pre.classList.remove("hidden");
  cpThemeInit();
  if (showExpiryBanner) showSessionExpiryBanner();
  else hideSessionExpiryBanner();
  const pin = document.getElementById("pin");
  if (pin) pin.value = "";
  const username = document.getElementById("username");
  if (username) username.focus();
}

async function handleOperatorSessionExpired() {
  if (sessionExpiryHandling) return;
  sessionExpiryHandling = true;
  await Promise.resolve();
  showLoginAfterSessionEnd(true);
}

document.getElementById("loginBtn").onclick = async () => {
  hideSessionExpiryBanner();
  sessionExpiryHandling = false;
  try {
    const user = await api("/api/operator/auth/login", {
      method: "POST",
      body: JSON.stringify({
        username: document.getElementById("username").value,
        pin: document.getElementById("pin").value,
      }),
    });
    currentRole = user.role;
    if (typeof usersRememberLogin === "function") usersRememberLogin(user);
    else {
      currentUserId = user && user.id != null ? String(user.id) : null;
      currentUsername = user && user.username != null ? String(user.username) : null;
    }
    stopOperatorSessionActivity();
    hideSessionExpiryBanner();
    document.getElementById("login").classList.add("hidden");
    document.body.classList.remove("pre-auth");
    document.getElementById("app").classList.remove("hidden");
    if (typeof navInit === "function") navInit(currentRole);
    const mgr = document.getElementById("managerPanel");
    if (mgr) mgr.classList.toggle("hidden", currentRole !== "Manager" && currentRole !== "Owner");
    refreshVoidForRole();
    destinationCards = (await api("/api/operator/destination-cards")) || [];
    await refreshGrid();
    await refreshLowStock();
    await refreshManualSettle();
    await refreshPendingC2c();
    await refreshPendingWalletTopups();
    await refreshShiftState();
    await refreshCafeSettingsUi();
    if (typeof pllRefreshForRole === "function") pllRefreshForRole(currentRole);
    if (typeof kioskpwRefreshForRole === "function") kioskpwRefreshForRole(currentRole);
    if (typeof usersRefreshForRole === "function") usersRefreshForRole(currentRole);
    if (typeof backupRefreshForRole === "function") backupRefreshForRole(currentRole);
    var doneBanner = document.getElementById("setupDoneBanner");
    if (doneBanner) doneBanner.classList.add("hidden");
    await refreshServerStatusChip();
    operatorStatusInterval = setInterval(() => {
      if (!isOperatorAppVisible()) return;
      refreshServerStatusChip();
    }, 60000);
    const pollMs =
      typeof window !== "undefined" && window.__operatorPollIntervalMs != null
        ? window.__operatorPollIntervalMs
        : 10000;
    operatorPollInterval = setInterval(() => {
      if (!isOperatorAppVisible()) return;
      refreshGrid().catch(() => {});
      refreshLowStock().catch(() => {});
      refreshPendingC2c().catch(() => {});
      refreshPendingWalletTopups().catch(() => {});
    }, pollMs);
    startPrepaidPolling();
    if (typeof signalR !== "undefined") {
      operatorHub = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/operator", { withCredentials: true })
        .withAutomaticReconnect()
        .build();
      operatorHub.on("gridRefresh", () => refreshGrid().catch(() => {}));
      operatorHub.start().catch(() => {});
    }
  } catch (e) {
    document.getElementById("loginError").textContent = String(e.message);
    document.getElementById("loginError").classList.remove("hidden");
  }
};

async function logoutUser() {
  sessionExpiryHandling = false;
  if (typeof backupDestroyUi === "function") backupDestroyUi();
  var doneBanner = document.getElementById("setupDoneBanner");
  if (doneBanner) doneBanner.classList.add("hidden");
  showLoginAfterSessionEnd(false);
  try {
    await api("/api/operator/auth/logout", { method: "POST", suppressError: true });
  } catch (_) {}
}

function wireLogout() {
  var btn = document.getElementById("logoutBtn");
  if (btn && !btn.dataset.logoutWired) {
    btn.dataset.logoutWired = "1";
    btn.onclick = function () {
      void logoutUser();
    };
  }
  if (!document.body.dataset.logoutDelegate) {
    document.body.dataset.logoutDelegate = "1";
    document.body.addEventListener("click", function (ev) {
      var hit = ev.target && ev.target.closest ? ev.target.closest('[data-action="logout"]') : null;
      if (hit) {
        ev.preventDefault();
        void logoutUser();
      }
    });
  }
}

document.getElementById("buffetCloseBtn").onclick = () => {
  document.getElementById("buffetPanel").classList.add("hidden");
  if (billTarget !== "buffet-only") {
    resetBuffetOnlyContext();
  }
};

document.getElementById("buffetCheckoutBtn").onclick = async () => {
  const bill = await api(`/api/operator/buffet-only/${buffetOpenSaleId}/checkout`, { method: "POST" });
  billTarget = "buffet-only";
  selectedSessionId = null;
  document.getElementById("bill").classList.remove("hidden");
  renderBill({
    collectibleToman: bill.collectibleToman,
    unroundedPayableToman: bill.unroundedPayableToman,
    roundingToman: bill.roundingToman,
    timeGrossToman: bill.timeGrossToman,
    buffetGrossToman: bill.buffetGrossToman,
    servicesGrossToman: bill.servicesGrossToman,
    saleLines: [],
    segments: [],
    linkedCustomer: null,
  });
  paymentDraft = [];
  renderPaymentLines();
  try {
    const sale = await api(`/api/operator/buffet-only/${buffetOpenSaleId}`);
    renderBill({
      collectibleToman: bill.collectibleToman,
      unroundedPayableToman: bill.unroundedPayableToman,
      roundingToman: bill.roundingToman,
      timeGrossToman: bill.timeGrossToman,
      buffetGrossToman: bill.buffetGrossToman,
      servicesGrossToman: bill.servicesGrossToman,
      saleLines: sale?.lines ?? [],
      segments: [],
      linkedCustomer: sale?.linkedCustomer,
    });
  } catch (_) {}
};

document.getElementById("openBuffetFromBillBtn").onclick = async () => {
  if (!selectedSessionId) return;
  await openBuffetPanel({ id: selectedTile?.id || "", sessionId: selectedSessionId, openSaleId: selectedTile?.openSaleId });
};

let lastGridTiles = [];

async function refreshPrepaidGlobalAlerts() {
  if (!isOperatorAppVisible()) return;
  const banner = document.getElementById("prepaidGlobalAlert");
  if (!banner) return;
  const alertStations = [];
  for (const t of lastGridTiles) {
    if (!t.sessionId) continue;
    try {
      const st = await api(`/api/operator/sessions/${t.sessionId}/prepaid`, { background: true });
      if (st.prepaidEndAlert) alertStations.push(t.id);
    } catch (_) {}
  }
  if (alertStations.length > 0) {
    banner.textContent =
      "پایان زمان: " +
      alertStations.map((id) => stationNameById(id)).join("، ");
    banner.classList.remove("hidden");
    banner.classList.add("alert");
  } else {
    banner.textContent = "";
    banner.classList.add("hidden");
    banner.classList.remove("alert");
  }
}

async function refreshGrid() {
  const tiles = await api("/api/operator/grid", { background: true });
  lastGridTiles = tiles;
  if (typeof globalThis !== "undefined") globalThis.lastGridTiles = tiles;
  await refreshPrepaidGlobalAlerts();
  const grid = document.getElementById("grid");
  grid.replaceChildren();
  for (const t of tiles) {
    const el = document.createElement("div");
    el.className = "tile";
    el.dataset.status = t.status;
    el.dataset.stationId = t.id;
    const title = document.createElement("strong");
    title.textContent = stationDisplayName(t);
    el.appendChild(title);
    el.appendChild(document.createElement("br"));
    if (t.status === "FreeUse" && t.freeUse) {
      const fu = t.freeUse;
      if (fu.noContact) {
        el.appendChild(document.createTextNode("بی‌ارتباط"));
        el.title =
          "سرور بیش از ۳ دقیقه است از این سیستم خبر ندارد. زمان تا آخرین ارتباط حساب شده است.";
        if (fu.startedAtUtc && fu.lastContactUtc) {
          el.appendChild(document.createElement("br"));
          el.appendChild(
            document.createTextNode(kioskOpFormatElapsedBetween(fu.startedAtUtc, fu.lastContactUtc))
          );
        }
      } else {
        el.appendChild(document.createTextNode("رایگان"));
        if (fu.startedAtUtc) {
          el.appendChild(document.createElement("br"));
          el.appendChild(document.createTextNode(kioskOpFormatElapsed(fu.startedAtUtc)));
        }
      }
    } else if (t.status === "FreeUse") {
      el.appendChild(document.createTextNode("رایگان"));
    } else {
      const statusBadge = document.createElement("span");
      statusBadge.className = "tile-status-badge";
      statusBadge.textContent = tileStatusLabel(t);
      el.appendChild(statusBadge);
    }
    if (t.amountToman != null) {
      el.appendChild(document.createElement("br"));
      el.appendChild(document.createTextNode(String(t.amountToman)));
    }
    if (typeof ss14RenderTileGameBadge === "function") {
      ss14RenderTileGameBadge(el, t);
    }
    if (typeof pcInternetRenderTileChips === "function") {
      pcInternetRenderTileChips(el, t);
    }
    if (t.sessionId && (t.status === "Playing" || t.status === "Paused")) {
      const icon = document.createElement("button");
      icon.type = "button";
      icon.className = "buffet-icon";
      icon.title = "بوفه";
      icon.textContent = "🍽";
      icon.onclick = async (ev) => {
        ev.stopPropagation();
        await openBuffetPanel(t);
      };
      el.appendChild(icon);
    }
    const awaitingBills = Array.isArray(t.awaitingBills) ? t.awaitingBills : [];
    if (awaitingBills.length >= 1) {
      el.appendChild(buildAwaitingBillChip(t, awaitingBills));
    }
    el.onclick = () => onTileClick(t);
    grid.appendChild(el);
  }
}

function awaitingBillFaDigits(n) {
  return String(n).replace(/[0-9]/g, (d) => "۰۱۲۳۴۵۶۷۸۹"[d]);
}

function awaitingBillUsableIso(iso) {
  if (iso == null || iso === "") return false;
  const d = new Date(iso);
  return !Number.isNaN(d.getTime()) && d.getUTCFullYear() >= 2000;
}

function awaitingBillRowTitle(bill, index1) {
  const iso = awaitingBillUsableIso(bill.startedAtUtc)
    ? bill.startedAtUtc
    : awaitingBillUsableIso(bill.frozenAtUtc)
      ? bill.frozenAtUtc
      : null;
  if (!iso) {
    return "صورتحساب " + wrapFsi(awaitingBillFaDigits(index1));
  }
  return "جلسهٔ " + wrapFsi(formatTehranHmFromUtc(iso));
}

async function openAwaitingBillFromTile(t, sessionId) {
  document.getElementById("sessionActions").classList.add("hidden");
  selectedTile = { id: t.id, name: t.name, sessionId, openSaleId: null };
  try {
    await openBillScreen(sessionId);
  } catch (_) {
    await refreshGrid();
  }
}

async function activateAwaitingBillChip(t, bills) {
  if (bills.length === 1) {
    await openAwaitingBillFromTile(t, bills[0].sessionId);
    return;
  }
  const rows = bills.map((b, i) => ({
    id: i,
    title: awaitingBillRowTitle(b, i + 1),
    trailing: pcInternetFormatToman(b.collectibleToman) + " تومان",
    data: b,
  }));
  const picked = await cpPick({
    title: "صورتحساب‌های در انتظار پرداخت — " + wrapFsi(t.id),
    prompt: "صورتحسابی را که می‌خواهید تسویه کنید انتخاب کنید.",
    cancelLabel: "انصراف",
    rows,
  });
  if (picked && picked.data && picked.data.sessionId) {
    await openAwaitingBillFromTile(t, picked.data.sessionId);
  }
}

function buildAwaitingBillChip(t, bills) {
  const chip = document.createElement("button");
  chip.type = "button";
  chip.className = "tile-awaiting-bill-chip";
  const nFa = awaitingBillFaDigits(bills.length);
  if (bills.length === 1) {
    chip.textContent = "صورتحساب در انتظار پرداخت";
    const aria = "باز کردن صورتحساب در انتظار پرداخت ایستگاه " + wrapFsi(t.id);
    chip.title = aria;
    chip.setAttribute("aria-label", aria);
  } else {
    chip.textContent = wrapFsi(nFa) + " صورتحساب در انتظار پرداخت";
    const aria = "نمایش " + wrapFsi(nFa) + " صورتحساب در انتظار پرداخت ایستگاه " + wrapFsi(t.id);
    chip.title = aria;
    chip.setAttribute("aria-label", aria);
  }
  chip.onclick = async (ev) => {
    ev.stopPropagation();
    await activateAwaitingBillChip(t, bills);
  };
  chip.onkeydown = async (ev) => {
    if (ev.key === "Enter" || ev.key === " ") {
      ev.preventDefault();
      ev.stopPropagation();
      await activateAwaitingBillChip(t, bills);
    }
  };
  return chip;
}

async function runPendingListAction(button, kind, rowId, run, refreshList, opts) {
  opts = opts || {};
  if (button.disabled) return;
  const key = pendingRowKey(kind, rowId);
  if (pendingRowInFlight.has(key)) return;
  pendingRowInFlight.add(key);
  const li = button.closest("li");
  if (li) {
    for (const b of li.querySelectorAll("button")) {
      b.disabled = true;
    }
  } else {
    button.disabled = true;
  }
  const timeoutMs =
    typeof window !== "undefined" && window.__pendingActionTimeoutMs != null
      ? window.__pendingActionTimeoutMs
      : PENDING_ACTION_TIMEOUT_MS;
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), timeoutMs);
  try {
    await run(controller.signal);
  } catch (e) {
    if (e && e.status === 409 && e.code === "not_pending") {
      await refreshList();
      // S51-04: when called from cpConfirm (rethrow), surface via layer busy error path
      if (opts.rethrow) throw e;
    } else {
      if (opts.rethrow) throw e;
      if (e.name === "AbortError") {
        showError("زمان درخواست تمام شد؛ دوباره تلاش کنید.");
      } else if (e instanceof TypeError) {
        showError("خطای شبکه؛ دوباره تلاش کنید.");
      } else {
        showError(String(e.message || e) || "خطا در انجام عملیات.");
      }
      if (li && li.isConnected) {
        for (const b of li.querySelectorAll("button")) {
          b.disabled = false;
        }
      }
    }
  } finally {
    clearTimeout(timer);
    pendingRowInFlight.delete(key);
    if (opts.rethrow && li && li.isConnected) {
      for (const b of li.querySelectorAll("button")) {
        b.disabled = false;
      }
    }
  }
}

function bindPendingListAction(button, kind, rowId, run, refreshList) {
  button.onclick = async () => {
    await runPendingListAction(button, kind, rowId, run, refreshList);
  };
}

async function refreshPendingC2c() {
  const ul = document.getElementById("pendingC2cList");
  if (!ul) return;
  let list;
  try {
    list = await api("/api/operator/payments/pending-card-to-card", { background: true });
  } catch (_) {
    return;
  }
  ul.replaceChildren();
  if (!list || list.length === 0) {
    appendPendingEmpty(ul, PENDING_EMPTY_COPY.c2c);
    navPaintBadge();
    return;
  }
  for (const row of list || []) {
    const li = document.createElement("li");
    li.textContent = `فاکتور ${row.invoiceNumber} — ${row.amountToman} تومان`;
    if (row.destinationCardId) li.textContent += ` · کارت ${row.destinationCardId}`;
    const inFlight = isPendingRowInFlight("c2c", row.id);
    const confirmBtn = document.createElement("button");
    confirmBtn.type = "button";
    confirmBtn.textContent = "تأیید";
    confirmBtn.disabled = inFlight;
    const rejectBtn = document.createElement("button");
    rejectBtn.type = "button";
    rejectBtn.textContent = "رد";
    rejectBtn.disabled = inFlight;
    bindPendingListAction(confirmBtn, "c2c", row.id, async (signal) => {
      await api(`/api/operator/payments/${row.id}/confirm`, { method: "POST", signal });
      await refreshPendingC2c();
    }, refreshPendingC2c);
    rejectBtn.onclick = async () => {
      await cpConfirm({
        title: "رد پرداخت کارت‌به‌کارت؟",
        body: "این پرداخت در انتظار رد می‌شود.",
        confirmLabel: "رد پرداخت",
        cancelLabel: "انصراف",
        tone: "danger",
        onConfirm: async () => {
          await runPendingListAction(
            rejectBtn,
            "c2c",
            row.id,
            async (signal) => {
              await api(`/api/operator/payments/${row.id}/reject`, { method: "POST", signal });
              await refreshPendingC2c();
            },
            refreshPendingC2c,
            { rethrow: true }
          );
        },
      });
    };
    li.appendChild(confirmBtn);
    li.appendChild(rejectBtn);
    ul.appendChild(li);
  }
  navPaintBadge();
}

async function refreshManualSettle() {
  const ul = document.getElementById("manualSettleList");
  if (!ul) return;
  let list;
  try {
    list = await api("/api/operator/manual-settle-queue");
  } catch (_) {
    return;
  }
  ul.replaceChildren();
  if (!list || list.length === 0) {
    appendPendingEmpty(ul, PENDING_EMPTY_COPY.manual);
    navPaintBadge();
    return;
  }
  for (const row of list) {
    const li = document.createElement("li");
    li.textContent = `${stationNameById(row.stationId)} — ${manualSettleReasonFa(row.reason)}`;
    const btnA = document.createElement("button");
    btnA.type = "button";
    btnA.textContent = "صورتحساب تا چک‌پوینت";
    btnA.onclick = async () => {
      await api(`/api/operator/sessions/${row.sessionId}/manual-settle`, { method: "POST", body: "{}" });
      await openBillScreen(row.sessionId);
      await refreshManualSettle();
      await refreshGrid();
    };
    const endInput = document.createElement("input");
    endInput.type = "datetime-local";
    endInput.dataset.sessionId = row.sessionId;
    const btnB = document.createElement("button");
    btnB.type = "button";
    btnB.textContent = "صورتحساب تا زمان پایان دلخواه";
    btnB.onclick = async () => {
      const raw = endInput.value;
      if (!raw) {
        showError("زمان پایان را وارد کنید.");
        return;
      }
      const endAt = `${raw}:00+03:30`;
      await api(`/api/operator/sessions/${row.sessionId}/manual-settle`, {
        method: "POST",
        body: JSON.stringify({ endAt }),
      });
      await openBillScreen(row.sessionId);
      await refreshManualSettle();
      await refreshGrid();
    };
    li.appendChild(btnA);
    li.appendChild(endInput);
    li.appendChild(btnB);
    ul.appendChild(li);
  }
  navPaintBadge();
}

async function refreshVisibleBillAfterSaleLineChange() {
  const billEl = document.getElementById("bill");
  if (billEl.classList.contains("hidden")) {
    return;
  }
  if ((billTarget === "buffet-only" || buffetMode === "buffet-only") && buffetOpenSaleId) {
    const detail = await api(`/api/operator/buffet-only/${buffetOpenSaleId}`);
    renderBuffetOnlyCheckoutBill(detail);
    return;
  }
  if (selectedSessionId) {
    const bill = await api(`/api/operator/sessions/${selectedSessionId}/bill`);
    renderBill(bill);
  }
}

function renderBillSaleLines(lines) {
  const box = document.getElementById("billSaleLines");
  if (!box) return;
  box.replaceChildren();
  for (const line of lines || []) {
    const row = document.createElement("div");
    row.className = "sale-line";
    row.textContent = `${line.name} ×${line.quantity} = ${line.lineTotalToman} (${saleKindFa(line.kind)})`;
    box.appendChild(row);
  }
}

function renderBill(bill) {
  if (billTarget !== "buffet-only") {
    billTarget = "session";
  }
  storeBillPreviewMeta(bill);
  document.getElementById("bill").classList.remove("hidden");
  if (typeof navGo === "function" && navResolveMode() === "single") navGo("hall");
  const d = document.getElementById("billDetail");
  const segText = (bill.segments || [])
    .map((s, i) => {
      if (s.displayLine) {
        return `${segmentLabelFa(s.segmentKey, i)}: ${s.displayLine}`;
      }
      const rate = typeof ss14FmtToman === "function" ? ss14FmtToman(s.hourlyToman) : s.hourlyToman ?? "?";
      return (
        `${segmentLabelFa(s.segmentKey, i)}: ${s.playerCount} نفر ${playModeFa(s.mode)} · ${rate} تومان/ساعت · ` +
        `${fmtTehran(s.startUtc)}–${fmtTehran(s.endUtc)}`
      );
    })
    .join("\n");
  const levelDisc = bill.levelDiscountToman ?? 0;
  const bdayDisc = bill.birthdayDiscountToman ?? 0;
  const discLine =
    levelDisc || bdayDisc
      ? `\nتخفیف سطح ${levelDisc} · تولد ${bdayDisc}`
      : "";
  const writeOff = bill.writeOffToman ?? 0;
  const burnLine = writeOff > 0 ? `\nسوخت‌شده ${writeOff}` : "";
  d.textContent =
    `زمان ${bill.timeGrossToman ?? 0} · بوفه ${bill.buffetGrossToman ?? 0} · خدمات ${bill.servicesGrossToman ?? 0}\n` +
    `جمع ${bill.unroundedPayableToman} + رند ${bill.roundingToman} = ${bill.collectibleToman}` +
    discLine +
    burnLine +
    (segText ? `\nبخش‌ها:\n${segText}` : "");
  renderBillSaleLines(bill.saleLines);
  renderCustomerChip(bill.linkedCustomer);
  const changeEl = document.getElementById("cashChange");
  if (changeEl) {
    const cash = cashTendered();
    const collect = bill.collectibleToman ?? 0;
    changeEl.textContent =
      collect > 0 && cash > 0 ? `نقد ${cash}؛ باقی‌مانده ${Math.max(0, cash - collect)}` : "";
  }
  // C4 / U9: never call refreshBillPreview from renderBill. Rebuild remainder radios only.
  renderPaymentLines({ preview: false });
}

function renderShortRemainderGroup(host) {
  const wrap = document.createElement("div");
  wrap.className = "short-remainder";
  wrap.setAttribute("data-short-remainder", "1");
  const label = document.createElement("p");
  label.className = "short-remainder-label";
  label.textContent = `باقی‌مانده: ${formatFaTomanDisplay(lastShortRemainderToman)} تومان`;
  wrap.appendChild(label);
  const radios = document.createElement("div");
  radios.className = "short-remainder-radios";
  radios.setAttribute("role", "radiogroup");
  const cashId = "shortRemCash";
  const debtId = "shortRemDebt";
  const mk = (id, title, value, checked, disabled) => {
    const lab = document.createElement("label");
    const inp = document.createElement("input");
    inp.type = "radio";
    inp.name = "shortRemainderChoice";
    inp.id = id;
    inp.value = value;
    inp.checked = checked;
    if (disabled) {
      inp.disabled = true;
      inp.setAttribute("aria-disabled", "true");
      lab.setAttribute("aria-disabled", "true");
    }
    inp.addEventListener("change", () => {
      if (!inp.checked) return;
      settleShortRemainderAsDebt = value === "debt";
      // Radio flip must not loop preview (C4); local state only.
    });
    lab.appendChild(inp);
    lab.appendChild(document.createTextNode(title));
    return lab;
  };
  const debtDisabled = !lastAllowWalletShortBalanceDebt;
  const cashChecked = !settleShortRemainderAsDebt || debtDisabled;
  if (debtDisabled) settleShortRemainderAsDebt = false;
  radios.appendChild(mk(cashId, "پرداخت نقد", "cash", cashChecked, false));
  radios.appendChild(mk(debtId, "نسیه", "debt", !cashChecked && !debtDisabled, debtDisabled));
  wrap.appendChild(radios);
  if (debtDisabled) {
    const help = document.createElement("p");
    help.className = "short-remainder-help";
    help.textContent = F11_HELP_SHORT;
    wrap.appendChild(help);
  }
  host.appendChild(wrap);
}

function renderPaymentLines(opts) {
  const doPreview = !opts || opts.preview !== false;
  const box = document.getElementById("paymentLines");
  box.replaceChildren();
  let hasWallet = false;
  paymentDraft.forEach((line, idx) => {
    const row = document.createElement("div");
    row.className = "pay-line";
    const main = document.createElement("div");
    main.className = "pay-line-main";
    main.appendChild(document.createTextNode(`${payMethodFa(line.method)} ${line.amountToman}`));
    const del = document.createElement("button");
    del.type = "button";
    del.textContent = "حذف";
    del.onclick = () => {
      paymentDraft.splice(idx, 1);
      if (line.method === "Wallet") settleShortRemainderAsDebt = false;
      renderPaymentLines({ preview: true });
    };
    main.appendChild(del);
    row.appendChild(main);
    if (line.method === "Wallet") {
      hasWallet = true;
      if (lastShortRemainderToman > 0) {
        renderShortRemainderGroup(row);
      }
    }
    box.appendChild(row);
  });
  if (!hasWallet || lastShortRemainderToman <= 0) {
    settleShortRemainderAsDebt = false;
  }
  if (doPreview && !billRenderFromPreview && paymentDraft.length > 0) {
    refreshBillPreview().catch(() => {});
  }
}

async function openBillScreen(sessionId) {
  selectedSessionId = sessionId;
  resetBuffetOnlyContext();
  billTarget = "session";
  paymentDraft = [];
  settleShortRemainderAsDebt = false;
  clearBillStalePreviewWarn();
  const bill = await api(`/api/operator/sessions/${sessionId}/bill`);
  billRenderFromPreview = true;
  try {
    renderBill(bill);
  } finally {
    billRenderFromPreview = false;
  }
}

async function onTileClick(t) {
  selectedTile = t;
  document.getElementById("sessionActions").classList.add("hidden");
  if (t.status === "Buffet only") {
    await openBuffetPanel(t);
    return;
  }
  if (t.status === "Broken" || t.status === "Reserved") {
    return;
  }
  if (t.status === "Free") {
    if (t.id === "buffet-only") {
      await openBuffetPanel(t);
      return;
    }
    if (typeof w2OpenStartSession === "function") {
      await w2OpenStartSession(t);
    } else if (typeof ss14StartConsoleStation === "function") {
      await ss14StartConsoleStation(t);
    } else {
      await api(`/api/operator/stations/${encodeURIComponent(t.id)}/start`, { method: "POST" });
    }
    await refreshGrid();
    return;
  }
  if (!t.sessionId) return;
  selectedSessionId = t.sessionId;
  if (t.status === "Waiting for payment") {
    await openBillScreen(t.sessionId);
    return;
  }
  if (t.status === "Manual settle") {
    await refreshManualSettle();
    if (typeof navGo === "function") navGo("pending");
    return;
  }
  if (!isBuffetBillVisible()) {
    document.getElementById("buffetPanel").classList.add("hidden");
    if (billTarget !== "buffet-only") {
      resetBuffetOnlyContext();
    }
  }
  document.getElementById("sessionActions").classList.remove("hidden");
  if (typeof navGo === "function" && navResolveMode() === "single") navGo("hall");
  document.getElementById("sessionLabel").textContent =
    "ایستگاه " + stationDisplayName(t) + " — " + tileStatusLabel(t);
  await refreshPrepaidStatus();
  if (isBuffetBillVisible()) {
    const detail = await api(`/api/operator/buffet-only/${buffetOpenSaleId}`);
    renderCustomerChip(detail.linkedCustomer);
  } else {
    renderCustomerChip(t.linkedCustomer);
  }
  const groupKind = t.groupKind ?? "";
  const isPcStation =
    groupKind === "Pc" ||
    groupKind === "1" ||
    (t.groupId || "").startsWith("pc");
  const isPlayingPc = isPcStation && (t.status === "Playing" || t.status === "Open");
  document.getElementById("pauseBtn").classList.toggle("hidden", !(!isPcStation && t.status === "Playing"));
  document.getElementById("resumeBtn").classList.toggle("hidden", !(!isPcStation && t.status === "Paused"));
  document.getElementById("prepaidDurationBtn").classList.toggle("hidden", isPlayingPc || isPcStation);
  document.getElementById("prepaidAmountBtn").classList.toggle("hidden", isPlayingPc || isPcStation);
  document.getElementById("playerCountBtn").classList.toggle("hidden", isPcStation);
  document.getElementById("playerCountSelect").parentElement.classList.toggle("hidden", isPcStation);
  document.getElementById("forceLogoutBtn").classList.toggle("hidden", !isPlayingPc);
  document.getElementById("openBillBtn").classList.toggle("hidden", isPcStation);
  const transferVisible = t.status === "Playing" || t.status === "Paused";
  document.getElementById("transferBtn").classList.toggle("hidden", !transferVisible);
  document.getElementById("transferFaultWrap").classList.toggle("hidden", !transferVisible);
  document.getElementById("transferFaultChk").checked = false;
  if (typeof ss14RefreshSessionGameUi === "function") {
    ss14RefreshSessionGameUi(t, isPcStation);
  }
  if (typeof ss14FilterPlayerCountSelect === "function") {
    ss14FilterPlayerCountSelect(t);
  }
  if (typeof pcInternetRefreshSessionUi === "function") {
    pcInternetRefreshSessionUi(t);
  }
}

document.getElementById("transferBtn").onclick = async () => {
  const tile = (lastGridTiles || []).find((x) => x.sessionId === selectedSessionId);
  if (!tile || typeof cpForm !== "function") return;
  const faultWrap = document.getElementById("transferFaultWrap");
  const faultChk = document.getElementById("transferFaultChk");
  const showFault = faultWrap && !faultWrap.classList.contains("hidden");
  let sheetApi = null;
  const buildFields = () => {
    const fields = [
      {
        kind: "radios",
        name: "targetStationId",
        hideId: true,
        items: f4RadioItems(f4AllowedTargets(tile)),
        emptyText: "ایستگاه آزادی از همین نوع نیست.",
      },
    ];
    if (showFault) {
      fields.push({
        kind: "checkbox",
        name: "markSourceBroken",
        label: "ایستگاه مبدأ خراب",
        value: !!faultChk?.checked,
      });
    }
    return fields;
  };
  const fields0 = buildFields();
  if (fields0[0].items && fields0[0].items.length > 0) {
    fields0[0].value = fields0[0].items[0].id;
  }
  const empty = !fields0[0].items || fields0[0].items.length === 0;
  let transferPreviewGen = 0;
  let transferPreviewEl = null;
  await cpForm({
    title: "انتقال جلسه",
    warning: tile.currentGameTitleId ? "بازی برداشته می‌شود" : undefined,
    confirmLabel: "انتقال جلسه",
    cancelLabel: "انصراف",
    fields: fields0,
    attachApi: (apiObj) => {
      sheetApi = apiObj;
      const host = document.querySelector(".cp-fields");
      if (host && !transferPreviewEl) {
        transferPreviewEl = document.createElement("div");
        transferPreviewEl.className = "cp-transfer-preview muted";
        transferPreviewEl.setAttribute("data-transfer-preview", "");
        host.appendChild(transferPreviewEl);
      }
      if (apiObj?.getValues) {
        const v0 = apiObj.getValues();
        if (v0?.targetStationId) {
          void (async () => {
            const tid = v0.targetStationId;
            if (!tid || !transferPreviewEl || !selectedSessionId) return;
            const gen = ++transferPreviewGen;
            try {
              const prev = await api(
                `/api/operator/sessions/${selectedSessionId}/transfer-preview?targetStationId=${encodeURIComponent(String(tid))}`
              );
              if (gen !== transferPreviewGen) return;
              const s = prev?.sourceLeg;
              const t = prev?.targetLeg;
              transferPreviewEl.textContent =
                s && t
                  ? `نرخ تا این لحظه (${s.groupDisplayName}): ${s.hourlyToman} · نرخ از این لحظه (${t.groupDisplayName}): ${t.hourlyToman}\n${prev.explanationText || ""}`
                  : "";
            } catch (e) {
              if (gen !== transferPreviewGen) return;
              transferPreviewEl.textContent = "";
              if (sheetApi?.setServerError) sheetApi.setServerError(e?.message || "");
              const pbtn = document.querySelector("#cpLayerRoot .cp-btn-primary");
              if (pbtn) {
                pbtn.disabled = true;
                pbtn.setAttribute("data-cp-keep-disabled", "1");
              }
            }
          })();
        }
      }
    },
    onValuesChange: async (values) => {
      const tid = values?.targetStationId;
      if (!tid || !transferPreviewEl || !selectedSessionId) return;
      const gen = ++transferPreviewGen;
      try {
        const prev = await api(
          `/api/operator/sessions/${selectedSessionId}/transfer-preview?targetStationId=${encodeURIComponent(String(tid))}`
        );
        if (gen !== transferPreviewGen) return;
        const s = prev?.sourceLeg;
        const t = prev?.targetLeg;
        transferPreviewEl.textContent =
          s && t
            ? `نرخ تا این لحظه (${s.groupDisplayName}): ${s.hourlyToman} · نرخ از این لحظه (${t.groupDisplayName}): ${t.hourlyToman}\n${prev.explanationText || ""}`
            : "";
      } catch (e) {
        if (gen !== transferPreviewGen) return;
        transferPreviewEl.textContent = "";
        if (sheetApi?.setServerError) sheetApi.setServerError(e?.message || "");
        const pbtn = document.querySelector("#cpLayerRoot .cp-btn-primary");
        if (pbtn) {
          pbtn.disabled = true;
          pbtn.setAttribute("data-cp-keep-disabled", "1");
        }
        return;
      }
      const pbtnOk = document.querySelector("#cpLayerRoot .cp-btn-primary");
      if (pbtnOk) {
        pbtnOk.disabled = false;
        pbtnOk.removeAttribute("data-cp-keep-disabled");
      }
    },
    onCloseValues: (values) => {
      if (showFault && faultChk && values && typeof values.markSourceBroken === "boolean") {
        faultChk.checked = values.markSourceBroken;
      }
    },
    onSubmit: empty
      ? undefined
      : async (values) => {
          const targetStationId = values.targetStationId;
          if (!targetStationId) throw new Error("ایستگاه آزادی از همین نوع نیست.");
          const markSourceBroken = showFault ? !!values.markSourceBroken : !!faultChk?.checked;
          const commandId = newCommandId();
          try {
            await api(`/api/operator/sessions/${selectedSessionId}/transfer`, {
              method: "POST",
              body: JSON.stringify({
                targetStationId: String(targetStationId),
                markSourceBroken,
                expectedVersion: tile?.rowVersion ?? null,
                commandId,
              }),
            });
            document.getElementById("sessionActions").classList.add("hidden");
            if (showFault && faultChk) faultChk.checked = markSourceBroken;
          } catch (e) {
            await refreshGrid();
            if (e && F4_TARGET_ERROR_CODES.has(e.code) && sheetApi) {
              const fresh = (lastGridTiles || []).find((x) => x.id === tile.id) || tile;
              sheetApi.rebuildRadios({
                kind: "radios",
                name: "targetStationId",
                hideId: true,
                items: f4RadioItems(f4AllowedTargets(fresh)),
                emptyText: "ایستگاه آزادی از همین نوع نیست.",
              });
            }
            throw e;
          }
          await refreshGrid();
        },
  });
};

document.getElementById("pauseBtn").onclick = async () => {
  await api(`/api/operator/sessions/${selectedSessionId}/pause`, { method: "POST" });
  await refreshGrid();
};

document.getElementById("forceLogoutBtn").onclick = async () => {
  if (!selectedSessionId) return;
  const tile =
    selectedTile || (lastGridTiles || []).find((x) => x.sessionId === selectedSessionId);
  const name = stationDisplayName(tile);
  const ok = await cpConfirm({
    title: `خروج اجباری ${wrapFsi(name)}؟`,
    body: "جلسهٔ این ایستگاه همین حالا متوقف می‌شود.",
    confirmLabel: "خروج اجباری",
    cancelLabel: "انصراف",
    tone: "danger",
    onConfirm: async () => {
      await api(`/api/operator/sessions/${selectedSessionId}/force-logout`, { method: "POST" });
      document.getElementById("sessionActions").classList.add("hidden");
      await refreshGrid();
    },
  });
  if (!ok) return;
};

document.getElementById("resumeBtn").onclick = async () => {
  await api(`/api/operator/sessions/${selectedSessionId}/resume`, { method: "POST" });
  await refreshGrid();
};

document.getElementById("playerCountBtn").onclick = async () => {
  const playerCount = Number(document.getElementById("playerCountSelect").value);
  await api(`/api/operator/sessions/${selectedSessionId}/player-count`, {
    method: "PATCH",
    body: JSON.stringify({ playerCount }),
  });
  await refreshGrid();
};

document.getElementById("openBillBtn").onclick = async () => {
  resetBuffetOnlyContext();
  billTarget = "session";
  settleShortRemainderAsDebt = false;
  clearBillStalePreviewWarn();
  const bill = await api(`/api/operator/sessions/${selectedSessionId}/bill/open`, { method: "POST" });
  paymentDraft = [];
  billRenderFromPreview = true;
  try {
    renderBill(bill);
  } finally {
    billRenderFromPreview = false;
  }
  await refreshGrid();
};

document.getElementById("addCashLineBtn").onclick = async () => {
  const amountToman = await cpPrompt({
    title: "پرداخت نقد",
    field: f5MoneyFieldOpts("مبلغ نقد (تومان)"),
    confirmLabel: "افزودن",
    cancelLabel: "انصراف",
  });
  if (amountToman == null) return;
  paymentDraft.push({ method: "Cash", amountToman });
  renderPaymentLines();
};

document.getElementById("addCardLineBtn").onclick = async () => {
  const amountToman = await cpPrompt({
    title: "پرداخت کارتخوان",
    field: f5MoneyFieldOpts("مبلغ کارتخوان (تومان)"),
    confirmLabel: "افزودن",
    cancelLabel: "انصراف",
  });
  if (amountToman == null) return;
  paymentDraft.push({ method: "CardReader", amountToman });
  renderPaymentLines();
};

document.getElementById("addC2cLineBtn").onclick = async () => {
  const values = await cpForm({
    title: "پرداخت کارت‌به‌کارت",
    confirmLabel: "افزودن",
    cancelLabel: "انصراف",
    fields: [
      f5MoneyFieldOpts("مبلغ کارت‌به‌کارت (تومان)"),
      {
        kind: "select",
        name: "destinationCardId",
        label: "کارت مقصد",
        required: false,
        items: f5C2cCardItems(),
        value: "",
      },
      { kind: "text", name: "reference", label: "ارجاع", required: false },
    ],
  });
  if (values == null) return;
  const line = { method: "CardToCard", amountToman: values.amountToman };
  if (values.destinationCardId != null && String(values.destinationCardId) !== "") {
    line.destinationCardId = String(values.destinationCardId);
  }
  if (values.reference != null && String(values.reference).trim() !== "") {
    line.reference = String(values.reference).trim();
  }
  paymentDraft.push(line);
  renderPaymentLines();
};

document.getElementById("addWalletLineBtn").onclick = async () => {
  const linked = await resolveLinkedCustomerForWallet();
  if (!linked) {
    showError("برای پرداخت کیف پول، عضو را پیوند دهید.");
    return;
  }
  renderCustomerChip(linked);
  let wallet;
  try {
    wallet = await api(`/api/operator/members/customers/${linked.id}/wallet`);
  } catch (_) {
    return;
  }
  const spendable = wallet?.spendableToman ?? 0;
  const amountToman = await cpPrompt({
    title: "پرداخت کیف پول",
    body: `موجودی کیف پول: ${formatFaTomanDisplay(spendable)} تومان`,
    field: f5MoneyFieldOpts("مبلغ کیف پول (تومان)"),
    confirmLabel: "افزودن",
    cancelLabel: "انصراف",
  });
  if (amountToman == null) return;
  paymentDraft.push({ method: "Wallet", amountToman });
  renderPaymentLines();
};

document.getElementById("surchargeBtn").onclick = async () => {
  const bill = await api(`/api/operator/sessions/${selectedSessionId}/bill/surcharge`, {
    method: "POST",
    body: JSON.stringify({ reason: null }),
  });
  renderBill(bill);
};

async function handleStalePreview409(err) {
  showBillStalePreviewWarn(STALE_PREVIEW_WARN);
  if (err && err.collectibleToman != null) {
    lastBillCollectibleToman = Number(err.collectibleToman) || 0;
  }
  if (err && err.previewToken != null && String(err.previewToken) !== "") {
    lastPreviewToken = String(err.previewToken);
  }
  const d = document.getElementById("billDetail");
  if (d && err && (err.collectibleToman != null || err.unroundedPayableToman != null)) {
    const prev = d.textContent || "";
    const lines = prev.split("\n");
    const moneyLine = `جمع ${err.unroundedPayableToman ?? "?"} + رند ${err.roundingToman ?? "?"} = ${err.collectibleToman ?? "?"}`;
    if (lines.length) {
      // Replace the "جمع …" line if present; otherwise append.
      let replaced = false;
      for (let i = 0; i < lines.length; i++) {
        if (lines[i].startsWith("جمع ")) {
          lines[i] = moneyLine;
          replaced = true;
          break;
        }
      }
      if (!replaced) lines.push(moneyLine);
      d.textContent = lines.join("\n");
    } else {
      d.textContent = moneyLine;
    }
  }
  // T5 A: exactly one preview refresh to restore short-remainder controls; keep warn visible (N2).
  if (paymentDraft.length > 0) {
    await refreshBillPreview();
  }
}

async function confirmBillPayments() {
  if (confirmBillInFlight) return;
  confirmBillInFlight = true;
  const btn = document.getElementById("confirmBtn");
  if (btn) btn.disabled = true;
  try {
    let collectible;
    let payments = paymentDraft.slice();
    const bodyBase = () => ({
      payments,
      previewToken: lastPreviewToken,
      settleShortRemainderAsDebt: !!settleShortRemainderAsDebt,
    });
    if (billTarget === "buffet-only" && buffetOpenSaleId) {
      // B-1: when lastPreviewToken is already set from open/preview, do not refresh
      // via GET (live rounding would overwrite token/collectible and silent-confirm).
      collectible = lastBillCollectibleToman ?? 0;
      if (lastPreviewToken == null) {
        try {
          const detail = await api(`/api/operator/buffet-only/${buffetOpenSaleId}`, { suppressError: true });
          collectible = detail.bill?.collectibleToman ?? lastBillCollectibleToman ?? 0;
          if (detail?.bill?.collectibleToman != null) {
            lastBillCollectibleToman = Number(detail.bill.collectibleToman) || 0;
          }
          if (detail?.bill?.previewToken != null && String(detail.bill.previewToken) !== "") {
            lastPreviewToken = String(detail.bill.previewToken);
          }
        } catch (_) {
          collectible = lastBillCollectibleToman ?? 0;
        }
      }
      if (collectible === 0 && !payments.length) payments = [];
      else if (payments.length === 0) payments = [{ method: "Cash", amountToman: collectible }];
      try {
        await api(`/api/operator/buffet-only/${buffetOpenSaleId}/confirm`, {
          method: "POST",
          suppressError: true,
          body: JSON.stringify(bodyBase()),
        });
      } catch (e) {
        if (e && e.status === 409 && e.code === "stale_preview") {
          await handleStalePreview409(e);
          return;
        }
        showError(String(e && e.message ? e.message : e) || "کار انجام نشد. دوباره تلاش کنید.");
        return;
      }
      buffetOpenSaleId = null;
      billTarget = null;
      document.getElementById("buffetPanel").classList.add("hidden");
    } else {
      collectible = lastBillCollectibleToman;
      // B-1: only fall back to GET /bill when no previewed token yet. A live GET
      // recomputes under current rounding and would overwrite lastPreviewToken,
      // silently confirming after a mid-open Manager rounding change (no 409).
      if (lastPreviewToken == null) {
        try {
          const bill = await api(`/api/operator/sessions/${selectedSessionId}/bill`, { suppressError: true });
          if (bill && bill.collectibleToman != null) {
            collectible = bill.collectibleToman;
            lastBillCollectibleToman = Number(bill.collectibleToman) || 0;
          }
          // Do not storeBillPreviewMeta here — GET /bill has no payment draft, so
          // shortRemainderToman is often 0 and would wipe settleShortRemainderAsDebt (N1).
          if (bill && bill.previewToken != null && String(bill.previewToken) !== "") {
            lastPreviewToken = String(bill.previewToken);
          }
        } catch (_) {}
      }
      if (collectible === 0) payments = [];
      else if (payments.length === 0) payments = [{ method: "Cash", amountToman: collectible }];
      try {
        await api(`/api/operator/sessions/${selectedSessionId}/bill/confirm`, {
          method: "POST",
          suppressError: true,
          body: JSON.stringify(bodyBase()),
        });
      } catch (e) {
        if (e && e.status === 409 && e.code === "stale_preview") {
          await handleStalePreview409(e);
          return;
        }
        showError(String(e && e.message ? e.message : e) || "کار انجام نشد. دوباره تلاش کنید.");
        return;
      }
    }
    selectedSessionId = null;
    billTarget = null;
    settleShortRemainderAsDebt = false;
    lastPreviewToken = null;
    clearBillStalePreviewWarn();
    document.getElementById("bill").classList.add("hidden");
    await refreshGrid();
    await refreshLowStock();
    await refreshPendingC2c();
  } finally {
    confirmBillInFlight = false;
    if (btn) btn.disabled = false;
  }
}

document.getElementById("confirmBtn").onclick = async () => {
  await confirmBillPayments();
};

document.getElementById("cancelBillBtn").onclick = async () => {
  const ok = await cpConfirm({
    title: "لغو صورتحساب؟",
    body: "این صورتحساب باز لغو می‌شود.",
    confirmLabel: "لغو صورتحساب",
    cancelLabel: "انصراف",
    tone: "danger",
    onConfirm: async () => {
      await api(`/api/operator/sessions/${selectedSessionId}/bill/cancel`, { method: "POST" });
      selectedSessionId = null;
      document.getElementById("bill").classList.add("hidden");
      await refreshGrid();
    },
  });
  if (!ok) return;
};

document.getElementById("loadInvoiceBtn").onclick = async () => {
  const n = document.getElementById("invoiceNumber").value;
  const inv = await api(`/api/operator/invoices/${n}`);
  const writeOff = inv.writeOffToman ?? 0;
  const burnLine = writeOff > 0 ? `\nسوخت‌شده ${writeOff}` : "";
  document.getElementById("invoiceDetail").textContent =
    `زمان ${inv.timeGrossToman ?? 0} · بوفه ${inv.buffetGrossToman ?? 0} · خدمات ${inv.servicesGrossToman ?? 0}\n` +
    `جمع ${inv.unroundedPayableToman ?? 0} + رند ${inv.roundingToman ?? 0} = ${inv.collectibleToman ?? 0}` +
    burnLine;
};

document.getElementById("voidInvoiceBtn").onclick = async () => {
  const n = String(document.getElementById("invoiceNumber").value ?? "").trim();
  if (!n) {
    showError("شمارهٔ فاکتور را وارد کنید.");
    return;
  }
  const values = await cpForm({
    title: `باطل کردن فاکتور ${invoiceTitleDigits(n)}؟`,
    body: "این فاکتور باطل می‌شود.",
    tone: "danger",
    confirmLabel: "باطل کن",
    cancelLabel: "انصراف",
    fields: [
      {
        kind: "textarea",
        name: "reason",
        label: "دلیل باطل",
        required: true,
        errorMessages: { empty: "دلیل باطل را وارد کنید." },
      },
    ],
    onSubmit: async (vals) => {
      const reason = String(vals.reason ?? "").trim();
      await api(`/api/operator/invoices/${n}/void`, { method: "POST", body: JSON.stringify({ reason }) });
    },
  });
  if (values == null) return;
  document.getElementById("invoiceDetail").textContent = "باطل شد.";
};

async function refreshPendingWalletTopups() {
  const ul = document.getElementById("pendingWalletList");
  if (!ul) return;
  let list;
  try {
    list = (await api("/api/operator/members/wallet/pending", { background: true })) || [];
  } catch (_) {
    return;
  }
  ul.replaceChildren();
  if (!list.length) {
    appendPendingEmpty(ul, PENDING_EMPTY_COPY.wallet);
    navPaintBadge();
    return;
  }
  for (const row of list) {
    const li = document.createElement("li");
    li.textContent = `درخواست ${row.id} — ${row.amountToman} تومان`;
    const inFlight = isPendingRowInFlight("topup", row.id);
    const ok = document.createElement("button");
    ok.type = "button";
    ok.textContent = "تأیید";
    ok.disabled = inFlight;
    bindPendingListAction(ok, "topup", row.id, async (signal) => {
      await api(`/api/operator/members/wallet/pending/${row.id}/confirm`, { method: "POST", signal });
      await refreshPendingWalletTopups();
    }, refreshPendingWalletTopups);
    const no = document.createElement("button");
    no.type = "button";
    no.textContent = "رد";
    no.disabled = inFlight;
    no.onclick = async () => {
      await cpConfirm({
        title: "رد شارژ کیف پول؟",
        body: "این شارژ در انتظار رد می‌شود.",
        confirmLabel: "رد شارژ",
        cancelLabel: "انصراف",
        tone: "danger",
        onConfirm: async () => {
          await runPendingListAction(
            no,
            "topup",
            row.id,
            async (signal) => {
              await api(`/api/operator/members/wallet/pending/${row.id}/reject`, {
                method: "POST",
                signal,
              });
              await refreshPendingWalletTopups();
            },
            refreshPendingWalletTopups,
            { rethrow: true }
          );
        },
      });
    };
    li.append(ok, no);
    ul.appendChild(li);
  }
  navPaintBadge();
}

const bindClick = (id, fn) => {
  const el = document.getElementById(id);
  if (el) el.onclick = fn;
};

async function refreshPrepaidStatus() {
  if (!selectedSessionId) return;
  const el = document.getElementById("prepaidStatus");
  if (!el) return;
  try {
    const st = await api(`/api/operator/sessions/${selectedSessionId}/prepaid`, { background: true });
    const mins = Math.floor((st.remainingActiveSeconds ?? 0) / 60);
    const secs = (st.remainingActiveSeconds ?? 0) % 60;
    el.textContent =
      `رزرو ${prepaidKindFa(st.prepaidKind)} · باقی ${mins}:${String(secs).padStart(2, "0")}` +
      (st.prepaidEndAlert ? " · پایان زمان" : "");
    if (st.prepaidEndAlert) {
      el.classList.add("alert");
    } else {
      el.classList.remove("alert");
    }
  } catch (_) {
    el.textContent = "";
  }
}

const prepaidRefreshMs =
  typeof window !== "undefined" && window.__prepaidRefreshIntervalMs != null
    ? window.__prepaidRefreshIntervalMs
    : 5000;

bindClick("prepaidDurationBtn", async () => {
  if (!selectedSessionId) return;
  const minutes = await cpPrompt({
    title: "رزرو زمان",
    field: {
      kind: "number",
      name: "minutes",
      label: "دقیقه",
      suffix: "دقیقه",
      min: 1,
      errorMessages: {
        empty: "دقیقه را وارد کنید.",
        format: "عدد درست نیست؛ فقط رقم بنویسید.",
        tooLong: "عدد نباید بیشتر از ۱۵ رقم باشد.",
        range: "دقیقه باید بیشتر از صفر باشد.",
        zero: "دقیقه باید بیشتر از صفر باشد.",
      },
    },
    confirmLabel: "ثبت رزرو",
    cancelLabel: "انصراف",
    onSubmit: async (mins) => {
      await api(`/api/operator/sessions/${selectedSessionId}/prepaid/duration`, {
        method: "POST",
        body: JSON.stringify({ minutes: mins }),
      });
    },
  });
  if (minutes == null) return;
  await refreshPrepaidStatus();
});

bindClick("prepaidAmountBtn", async () => {
  if (!selectedSessionId) return;
  const amountToman = await cpPrompt({
    title: "رزرو مبلغ",
    field: { kind: "money", name: "amountToman", label: "مبلغ (تومان)", positive: true },
    confirmLabel: "ثبت رزرو",
    cancelLabel: "انصراف",
    onSubmit: async (amt) => {
      await api(`/api/operator/sessions/${selectedSessionId}/prepaid/amount`, {
        method: "POST",
        body: JSON.stringify({ amountToman: amt }),
      });
    },
  });
  if (amountToman == null) return;
  await refreshPrepaidStatus();
});

bindClick("mgrGiftBtn", async () => {
  const linked = await resolveLinkedCustomerForWallet();
  if (!linked) return showError("عضو پیوسته نیست.");
  const gift = await cpPrompt({
    title: "اعتبار هدیه",
    field: { kind: "money", name: "giftToman", label: "هدیه (تومان)", positive: true },
    confirmLabel: "ثبت هدیه",
    cancelLabel: "انصراف",
    onSubmit: async (giftToman) => {
      await api(`/api/operator/members/customers/${linked.id}/wallet/gift`, {
        method: "POST",
        body: JSON.stringify({ giftToman }),
      });
    },
  });
  if (gift == null) return;
  await refreshWalletBalance();
});

bindClick("mgrPairingCodeBtn", async () => {
  const stationId = document.getElementById("mgrPairStationId").value.trim();
  if (!stationId) return showError("شناسه ایستگاه را وارد کنید.");
  try {
    const res = await api(`/api/operator/stations/${stationId}/pairing-code`, { method: "POST" });
    await cpAlert({
      title: "کد جفت‌سازی",
      body: `این کد را روی ایستگاه ${wrapFsi(stationId)} وارد کنید.`,
      tone: "info",
      codeText: String(res.code ?? ""),
      okLabel: "بستن",
    });
  } catch (_) {
    /* api() already paints #error */
  }
});

function populateCatalogEditor(entry) {
  document.getElementById("catalogEditId").value = entry ? String(entry.id) : "";
  document.getElementById("catalogName").value = entry?.name ?? "";
  document.getElementById("catalogCategoryId").value = String(entry?.categoryId ?? 1);
  document.getElementById("catalogExecutable").value = entry?.executableOrUri ?? "";
  document.getElementById("catalogArgs").value = entry?.arguments ?? "";
  document.getElementById("catalogIcon").value = entry?.iconUrl ?? "";
  document.getElementById("catalogOrder").value = String(entry?.sortOrder ?? 0);
  document.getElementById("catalogEnabled").checked = entry?.enabled !== false;
  document.getElementById("catalogGroups").value = (entry?.groupRestrictions ?? []).join(",");
  document.getElementById("catalogAllowlist").value = (entry?.allowedProcessNames ?? []).join(",");
}

async function refreshCatalogAdminPanel() {
  const box = document.getElementById("catalogAdminPanel");
  if (!box) return;
  const summary = document.getElementById("catalogAdminSummary");
  const list = document.getElementById("catalogAdminEntries");
  const catalog = await api("/api/operator/games");
  const entries = catalog.entries || [];
  box.dataset.catalogVersion = String(catalog.catalogVersion ?? 0);
  if (summary) {
    summary.textContent = `نسخه ${catalog.catalogVersion ?? 0} · ${entries.length} مورد`;
  }
  if (!list) return;
  list.innerHTML = "";
  entries.forEach((entry) => {
    const row = document.createElement("div");
    row.className = "sale-line";
    row.style.cursor = "pointer";
    row.textContent = `${entry.name} · ${entry.enabled ? "فعال" : "غیرفعال"} · ترتیب ${entry.sortOrder ?? 0}`;
    row.addEventListener("click", () => populateCatalogEditor(entry));
    list.appendChild(row);
  });
}

bindClick("mgrCatalogAdminBtn", async () => {
  await refreshCatalogAdminPanel();
  const panel = document.getElementById("catalogAdminPanel");
  if (panel) panel.classList.remove("hidden");
});

bindClick("catalogSaveBtn", async () => {
  const name = document.getElementById("catalogName").value.trim();
  const categoryId = Number(document.getElementById("catalogCategoryId").value || "1");
  const executable = document.getElementById("catalogExecutable").value.trim();
  const args = document.getElementById("catalogArgs").value.trim();
  const icon = document.getElementById("catalogIcon").value.trim();
  const order = Number(document.getElementById("catalogOrder").value || "0");
  const enabled = document.getElementById("catalogEnabled").checked;
  const allowlist = document
    .getElementById("catalogAllowlist")
    .value.split(",")
    .map((v) => v.trim())
    .filter(Boolean);
  const groups = document
    .getElementById("catalogGroups")
    .value.split(",")
    .map((v) => v.trim())
    .filter(Boolean);
  const editId = document.getElementById("catalogEditId").value.trim();
  if (editId) {
    await api(`/api/operator/games/${editId}`, {
      method: "PUT",
      body: JSON.stringify({
        name,
        categoryId,
        enabled,
        executableOrUri: executable,
        arguments: args || null,
        iconUrl: icon || null,
        sortOrder: order,
        groupRestrictions: groups,
        allowedProcessNames: allowlist,
      }),
    });
  } else {
    await api("/api/operator/games", {
      method: "POST",
      body: JSON.stringify({
        name,
        categoryId,
        executableOrUri: executable,
        arguments: args || null,
        iconUrl: icon || null,
        sortOrder: order,
        enabled,
        groupRestrictions: groups,
        allowedProcessNames: allowlist,
      }),
    });
  }
  await refreshCatalogAdminPanel();
});

bindClick("mgrOpeningBtn", async () => {
  const linked = await resolveLinkedCustomerForWallet();
  if (!linked) return showError("عضو پیوسته نیست.");
  const memberName = linked.name != null ? String(linked.name) : "";
  await cpForm({
    title: "مانده افتتاحیه",
    body: `${memberName}. فقط خانه‌هایی را پر کنید که لازم است.`,
    confirmLabel: "ثبت مانده",
    cancelLabel: "انصراف",
    fields: [
      { kind: "money", name: "realToman", label: "واقعی (تومان)", required: false },
      { kind: "money", name: "giftToman", label: "هدیه (تومان)", required: false },
      {
        kind: "money",
        name: "debtToman",
        label: "بدهی (تومان)",
        required: false,
        helper: "بدهی را به صورت عدد مثبت وارد کنید.",
      },
      {
        kind: "number",
        name: "lifetimeHours",
        label: "ساعت بازی",
        suffix: "ساعت",
        required: false,
        min: 0,
        errorMessages: {
          format: "عدد درست نیست؛ فقط رقم بنویسید.",
          tooLong: "عدد نباید بیشتر از ۱۵ رقم باشد.",
          range: "عدد درست نیست؛ فقط رقم بنویسید.",
        },
      },
    ],
    validate: (values) => {
      const real = values.realToman;
      const gift = values.giftToman;
      const debt = values.debtToman;
      const hours = values.lifetimeHours;
      // N1 / Q3 A: hasAny after omitting debtToman === 0
      const hasAny =
        real != null || gift != null || (debt != null && debt > 0) || hours != null;
      if (!hasAny) return { _form: "دست‌کم یک خانه را پر کنید." };
      if (real != null && real > 0 && debt != null && debt > 0) {
        return { debtToman: "مانده واقعی و بدهی را با هم وارد نکنید." };
      }
      return null;
    },
    onSubmit: async (values) => {
      const body = {};
      if (values.realToman != null) body.realToman = values.realToman;
      if (values.giftToman != null) body.giftToman = values.giftToman;
      // Q3 A: omit debtToman when empty or 0; send positive integer when > 0
      if (values.debtToman != null && values.debtToman > 0) body.debtToman = values.debtToman;
      if (values.lifetimeHours != null) body.lifetimeHours = values.lifetimeHours;
      await api(`/api/operator/members/customers/${linked.id}/opening-balance`, {
        method: "POST",
        body: JSON.stringify(body),
      });
      await refreshWalletBalance();
    },
  });
});

bindClick("mgrFloorBtn", async () => {
  await cpPrompt({
    title: "سقف نسیه",
    label: "سقف نسیه (تومان)",
    helper: "خالی یا ۰ یعنی نسیه ممنوع. فقط برای کنسول و میز.",
    kind: "money",
    negative: true,
    required: false,
    confirmLabel: "ذخیره",
    cancelLabel: "انصراف",
    onSubmit: async (val) => {
      await api("/api/operator/members/settings/debt-floor", {
        method: "PUT",
        body: JSON.stringify({ floorToman: val }),
      });
      cpToast({ tone: "success", text: "سقف نسیه ذخیره شد." });
    },
  });
});

function f20FindCheck(panel, labelText) {
  return [...panel.querySelectorAll("label.cp-check")].find((lab) => {
    const t = (lab.textContent || "").trim();
    return t === labelText;
  }) || null;
}

function f20SetControlDisabled(wrap, on) {
  if (!wrap) return;
  const nodes = wrap.querySelectorAll("input, select, textarea, button");
  nodes.forEach((inp) => {
    inp.disabled = !!on;
    if (on) inp.setAttribute("aria-disabled", "true");
    else inp.removeAttribute("aria-disabled");
  });
  if (on) wrap.setAttribute("aria-disabled", "true");
  else wrap.removeAttribute("aria-disabled");
}

function f20EnsureCheckHelper(lab, helpText) {
  if (!lab || !helpText) return;
  let help = lab.nextElementSibling;
  if (!help || !help.classList || !help.classList.contains("cp-field-helper")) {
    help = document.createElement("div");
    help.className = "cp-field-helper";
    help.textContent = helpText;
    lab.insertAdjacentElement("afterend", help);
  } else {
    help.textContent = helpText;
  }
}

function f20BindDeps(panel) {
  if (!panel) return;
  const enabledLab = f20FindCheck(panel, F20_COPY.enabled);
  const stepWrap = panel.querySelector('[data-cp-field="stepToman"]');
  const dirWrap = panel.querySelector('[data-cp-field="direction"]');
  f20EnsureCheckHelper(enabledLab, F20_COPY.enabledHelp);
  const enabledInp = enabledLab ? enabledLab.querySelector('input[type="checkbox"]') : null;
  const apply = () => {
    const en = !!(enabledInp && enabledInp.checked);
    f20SetControlDisabled(stepWrap, !en);
    f20SetControlDisabled(dirWrap, !en);
  };
  if (enabledInp) enabledInp.addEventListener("change", apply);
  apply();
}

function pcWriteOffBindDeps(panel) {
  if (!panel) return;
  const enabledLab = f20FindCheck(panel, PC_WRITEOFF_COPY.enabled);
  const capWrap = panel.querySelector('[data-cp-field="capToman"]');
  f20EnsureCheckHelper(enabledLab, PC_WRITEOFF_COPY.enabledHelp);
  const enabledInp = enabledLab ? enabledLab.querySelector('input[type="checkbox"]') : null;
  const apply = () => {
    const en = !!(enabledInp && enabledInp.checked);
    f20SetControlDisabled(capWrap, !en);
  };
  if (enabledInp) enabledInp.addEventListener("change", apply);
  apply();
}

bindClick("mgrRoundingBtn", async () => {
  if (currentRole !== "Manager" && currentRole !== "Owner") return;
  let cur;
  try {
    cur = await api("/api/operator/settings/rounding");
  } catch (_) {
    return;
  }
  const moneyErr = {
    empty: "مبلغ را وارد کنید.",
    format: "مبلغ درست نیست؛ فقط رقم بنویسید.",
    leadingZero: "مبلغ نباید با صفر شروع شود.",
    tooLong: "مبلغ نباید بیشتر از ۱۵ رقم باشد.",
    zero: "مبلغ باید عدد صحیح مثبت باشد.",
  };
  await cpForm({
    title: F20_COPY.title,
    confirmLabel: "ذخیره",
    cancelLabel: "انصراف",
    fields: [
      {
        kind: "checkbox",
        name: "enabled",
        label: F20_COPY.enabled,
        value: cur?.enabled === true,
      },
      {
        kind: "money",
        name: "stepToman",
        label: F20_COPY.step,
        helper: F20_COPY.stepHelp,
        value: cur?.stepToman ?? 5000,
        positive: true,
        errorMessages: moneyErr,
      },
      {
        kind: "radios",
        name: "direction",
        label: F20_COPY.direction,
        helper: F20_COPY.directionHelp,
        value: cur?.direction === "Down" ? "Down" : "Up",
        hideId: true,
        items: [
          { id: "Up", title: F20_COPY.up },
          { id: "Down", title: F20_COPY.down },
        ],
      },
    ],
    attachApi: () => {
      const panel = document.querySelector(".cp-panel:not(.hidden)");
      f20BindDeps(panel);
    },
    onSubmit: async (values) => {
      const body = {
        enabled: !!values.enabled,
        stepToman: Number(values.stepToman),
        direction: values.direction === "Down" ? "Down" : "Up",
        applyToWallet: false,
        walletMinBillToman: Number(cur?.walletMinBillToman ?? 0),
        allowWalletShortBalanceDebt: !!cur?.allowWalletShortBalanceDebt,
      };
      await api("/api/operator/settings/rounding", {
        method: "PUT",
        body: JSON.stringify(body),
      });
      cpToast({ tone: "success", text: F20_COPY.saved });
    },
  });
});

bindClick("mgrPcWriteOffCapBtn", async () => {
  if (currentRole !== "Manager" && currentRole !== "Owner") return;
  let cur;
  try {
    cur = await api("/api/operator/members/settings/pc-writeoff-cap");
  } catch (_) {
    return;
  }
  const moneyErr = {
    empty: PC_WRITEOFF_COPY.errRequired,
    format: PC_WRITEOFF_COPY.errFormat,
    leadingZero: PC_WRITEOFF_COPY.errLeadingZero,
    tooLong: PC_WRITEOFF_COPY.errTooLong,
  };
  await cpForm({
    title: PC_WRITEOFF_COPY.title,
    confirmLabel: "ذخیره",
    cancelLabel: "انصراف",
    fields: [
      {
        kind: "checkbox",
        name: "enabled",
        label: PC_WRITEOFF_COPY.enabled,
        value: cur?.enabled !== false,
      },
      {
        kind: "money",
        name: "capToman",
        label: PC_WRITEOFF_COPY.cap,
        helper: PC_WRITEOFF_COPY.capHelp,
        value: cur?.capToman ?? 0,
        required: true,
        errorMessages: moneyErr,
      },
    ],
    attachApi: () => {
      const panel = document.querySelector(".cp-panel:not(.hidden)");
      pcWriteOffBindDeps(panel);
    },
    onSubmit: async (values) => {
      const enabled = !!values.enabled;
      const body = enabled
        ? { enabled: true, capToman: Number(values.capToman ?? 0) }
        : { enabled: false, capToman: Number(cur?.capToman ?? 0) };
      try {
        await api("/api/operator/members/settings/pc-writeoff-cap", {
          method: "PUT",
          body: JSON.stringify(body),
        });
        cpToast({ tone: "success", text: PC_WRITEOFF_COPY.saved });
      } catch (_) {
        cpToast({ tone: "danger", text: PC_WRITEOFF_COPY.errGeneric });
        throw _;
      }
    },
  });
});

bindClick("mgrDiscountCapBtn", async () => {
  if (currentRole !== "Manager" && currentRole !== "Owner") return;
  let cur;
  try {
    cur = await api("/api/operator/members/settings/discount-cap");
  } catch (_) {
    return;
  }
  await cpForm({
    title: CAP_COPY.title,
    confirmLabel: "ذخیره",
    cancelLabel: "انصراف",
    fields: [
      {
        kind: "number",
        name: "maxCombinedPercent",
        label: CAP_COPY.label,
        helper: CAP_COPY.helper,
        suffix: "٪",
        value: cur?.maxCombinedPercent ?? 100,
        min: 0,
        max: 100,
        errorMessages: {
          empty: CAP_COPY.empty,
          format: CAP_COPY.format,
          tooLong: CAP_COPY.tooLong,
          range: CAP_COPY.range,
        },
      },
    ],
    onSubmit: async (values) => {
      const n = Number(values.maxCombinedPercent);
      if (!Number.isInteger(n) || n < 0 || n > 100) {
        throw new Error(CAP_COPY.range);
      }
      await api("/api/operator/members/settings/discount-cap", {
        method: "PUT",
        body: JSON.stringify({ maxCombinedPercent: n }),
      });
      cpToast({ tone: "success", text: CAP_COPY.saved });
    },
  });
});

bindClick("mgrBirthdayBtn", async () => {
  let cur;
  try {
    cur = await api("/api/operator/members/settings/birthday");
  } catch (e) {
    return;
  }
  const savedDays = cur?.windowDays ?? 1;
  const savedAnchor = cur?.anchor || "on_and_after";
  let liveDays = savedDays;
  let liveAnchor = savedAnchor;
  await cpForm({
    title: "تنظیم تولد",
    confirmLabel: "ذخیره",
    cancelLabel: "انصراف",
    fields: [
      {
        kind: "number",
        name: "percent",
        label: "درصد تخفیف تولد",
        suffix: "٪",
        value: cur?.percent ?? "",
        min: 0,
        max: 100,
        errorMessages: {
          empty: "درصد را وارد کنید.",
          format: "عدد درست نیست؛ فقط رقم بنویسید.",
          tooLong: "عدد نباید بیشتر از ۱۵ رقم باشد.",
          range: "درصد باید بین ۰ و ۱۰۰ باشد.",
        },
      },
      {
        kind: "radios",
        name: "windowKind",
        label: "بازهٔ تخفیف",
        value: cur?.windowKind || "birth_month",
        hideId: true,
        items: [
          { id: "birth_month", title: "کل ماه تولد" },
          { id: "exact_day", title: "فقط روز تولد" },
          { id: "day_window", title: "چند روز" },
        ],
        onChange: (vals) => {
          if (vals.windowKind === "day_window") {
            /* restore handled via field values when visible */
          }
        },
      },
      {
        kind: "number",
        name: "windowDays",
        label: "تعداد روزها",
        suffix: "روز",
        value: savedDays,
        min: 1,
        visibleWhen: (vals) => vals.windowKind === "day_window",
        errorMessages: {
          empty: "دست‌کم ۱ روز.",
          format: "عدد درست نیست؛ فقط رقم بنویسید.",
          tooLong: "عدد نباید بیشتر از ۱۵ رقم باشد.",
          range: "دست‌کم ۱ روز.",
        },
      },
      {
        kind: "radios",
        name: "anchor",
        label: "حساب روزها",
        value: savedAnchor,
        hideId: true,
        helper: "مثلاً ۳ روز و «دور روز تولد» یعنی یک روز پیش، روز تولد و یک روز بعد.",
        visibleWhen: (vals) => vals.windowKind === "day_window",
        items: [
          { id: "on_and_after", title: "از روز تولد به بعد" },
          { id: "around", title: "دور روز تولد (نیمی پیش، نیمی پس)" },
        ],
      },
    ],
    onSubmit: async (values) => {
      const windowKind = values.windowKind;
      let windowDays;
      let anchor;
      if (windowKind === "day_window") {
        windowDays = values.windowDays;
        anchor = values.anchor;
        liveDays = windowDays;
        liveAnchor = anchor;
      } else {
        windowDays = liveDays ?? 1;
        anchor = liveAnchor || "on_and_after";
      }
      await api("/api/operator/members/settings/birthday", {
        method: "PUT",
        body: JSON.stringify({
          percent: values.percent,
          windowKind,
          windowDays,
          anchor,
        }),
      });
      cpToast({ tone: "success", text: "تنظیم تولد ذخیره شد." });
    },
  });
});

bindClick("mgrCustBirthdayBtn", async () => {
  const linked = await resolveLinkedCustomerForWallet();
  if (!linked) return;
  const memberName = linked.name != null ? String(linked.name) : "";
  await cpForm({
    title: "تاریخ تولد عضو",
    body: memberName,
    confirmLabel: "ذخیره",
    cancelLabel: "انصراف",
    fields: [{ kind: "jalaliDate", name: "birth", required: true }],
    onSubmit: async (values) => {
      const d = values.birth;
      await api(`/api/operator/members/customers/${linked.id}/birthday`, {
        method: "PUT",
        body: JSON.stringify({ year: d.year, month: d.month, day: d.day }),
      });
      cpToast({ tone: "success", text: "تاریخ تولد ذخیره شد." });
    },
  });
});

bindClick("mgrLadderBtn", async () => {
  await openLevelLadderEditor();
});

bindClick("mgrGiftCapBtn", async () => {
  const cur = await api("/api/operator/members/settings/operator-gift-cap");
  await cpForm({
    title: "سقف هدیه اپراتور",
    confirmLabel: "ذخیره",
    cancelLabel: "انصراف",
    fields: [
      { kind: "money", name: "maxToman", label: "سقف مبلغ هدیه (تومان)", value: cur?.maxToman ?? 0 },
      {
        kind: "number",
        name: "maxPercent",
        label: "سقف درصد هدیه",
        suffix: "٪",
        value: cur?.maxPercent ?? 0,
        min: 0,
        max: 100,
        errorMessages: {
          empty: "درصد را وارد کنید.",
          format: "عدد درست نیست؛ فقط رقم بنویسید.",
          tooLong: "عدد نباید بیشتر از ۱۵ رقم باشد.",
          range: "درصد باید بین ۰ و ۱۰۰ باشد.",
        },
      },
    ],
    onSubmit: async (values) => {
      await api("/api/operator/members/settings/operator-gift-cap", {
        method: "PUT",
        body: JSON.stringify({ maxToman: values.maxToman, maxPercent: values.maxPercent }),
      });
      cpToast({ tone: "success", text: "سقف هدیه ذخیره شد." });
    },
  });
});

bindClick("mgrCorrectionsBtn", async () => {
  const rows = await api("/api/operator/members/wallet/corrections");
  const lines = (rows || []).map(
    (r) =>
      `${fmtWalletTopUpWhen(r.atUtc)}: موجودی ${r.beforeAmountToman}←${r.afterAmountToman} · هدیه ${r.beforeGiftToman}←${r.afterGiftToman}`
  );
  await cpAlert({
    title: "اصلاح موجودی کیف‌پول",
    body: lines.length ? lines.join("\n") : "اصلاحی ثبت نشده",
    okLabel: "بستن",
  });
});

async function refreshShiftState() {
  const state = await api("/api/operator/shift/state");
  const el = document.getElementById("shiftState");
  if (!el) return;
  const open = state.openShift;
  el.textContent = state.shiftsEnabled
    ? open ? `شیفت باز — تنخواه ${open.openingFloatToman}` : "شیفت بسته است"
    : "حالت روزکاری (بدون شیفت)";
}

bindClick("openShiftBtn", async () => {
  await cpPrompt({
    title: "باز کردن شیفت",
    label: "تنخواه (تومان)",
    kind: "money",
    value: "0",
    required: true,
    selectOnFocus: true,
    confirmLabel: "باز کردن شیفت",
    cancelLabel: "انصراف",
    onSubmit: async (openingFloatToman) => {
      await api("/api/operator/shift/open", {
        method: "POST",
        body: JSON.stringify({ openingFloatToman }),
      });
      await refreshShiftState();
    },
  });
});

function toFaDigits(n) {
  try {
    return String(n).replace(/\d/g, (d) => "۰۱۲۳۴۵۶۷۸۹"[Number(d)]);
  } catch (_) {
    return String(n);
  }
}

async function openLevelLadderEditor() {
  let rows = [];
  let validateFn = null;

  function lastHours() {
    if (!rows.length) return 0;
    const h = rows[rows.length - 1].minimumLifetimeHours;
    if (typeof h === "number") return Number.isFinite(h) ? h : 0;
    const p = cpParseInt(h);
    const n = p.ok ? p.value : NaN;
    return Number.isFinite(n) ? n : 0;
  }

  await cpCustom({
    title: "جدول سطح‌ها",
    helper: "هر مشتری بالاترین سطحی را می‌گیرد که به حداقل ساعت بازی‌اش رسیده است.",
    confirmLabel: "ذخیرهٔ جدول",
    cancelLabel: "انصراف",
    wide: true,
    primaryDisabled: true,
    onMount: (host) => {
      const body = host.panelBody;

      function readDomIntoRows() {
        const nameIns = body.querySelectorAll("[data-ladder-name]");
        const hourIns = body.querySelectorAll("[data-ladder-hours]");
        const pctIns = body.querySelectorAll("[data-ladder-pct]");
        for (let i = 0; i < rows.length; i++) {
          if (nameIns[i]) rows[i].name = nameIns[i].value;
          if (hourIns[i]) rows[i].minimumLifetimeHours = hourIns[i].value;
          if (pctIns[i]) rows[i].discountPercent = pctIns[i].value;
        }
      }

      function clearCellErrors() {
        body.querySelectorAll(".cp-field-error").forEach((e) => e.remove());
        body.querySelectorAll("[aria-invalid]").forEach((el) => el.removeAttribute("aria-invalid"));
        const sum = body.querySelector("[data-ladder-summary]");
        if (sum) sum.remove();
      }

      function showCellError(input, msg) {
        if (!input) return;
        input.setAttribute("aria-invalid", "true");
        const box = document.createElement("div");
        box.className = "cp-field-error";
        box.textContent = msg;
        const cell = input.closest(".cp-ladder-cell") || input.parentElement;
        cell.appendChild(box);
      }

      function focusNext(inp) {
        const fields = [...body.querySelectorAll("[data-ladder-name], [data-ladder-hours], [data-ladder-pct]")];
        const idx = fields.indexOf(inp);
        if (idx >= 0 && idx < fields.length - 1) fields[idx + 1].focus();
        else {
          const add = body.querySelector(".cp-ladder-add");
          if (add) add.focus();
        }
      }

      function makeInput(attrs, value) {
        const inp = document.createElement("input");
        inp.type = "text";
        inp.className = "cp-input";
        Object.keys(attrs).forEach((k) => inp.setAttribute(k, attrs[k]));
        inp.value = value;
        inp.addEventListener("input", () => {
          const err = inp.parentElement && inp.parentElement.querySelector(".cp-field-error");
          if (err) err.remove();
          inp.removeAttribute("aria-invalid");
          const sum = body.querySelector("[data-ladder-summary]");
          if (sum) sum.remove();
        });
        inp.addEventListener("keydown", (ev) => {
          if (ev.key === "Enter" && (ev.ctrlKey || ev.metaKey)) {
            ev.preventDefault();
            ev.stopPropagation();
            const primary = document.querySelector('.cp-panel:not(.hidden) [data-cp="primary"]');
            if (primary && !primary.disabled) primary.click();
            return;
          }
          if (ev.key === "Enter") {
            ev.preventDefault();
            ev.stopPropagation();
            focusNext(inp);
          }
        });
        return inp;
      }

      function buildRow(row, i, asTable) {
        const nameVal = row.name != null ? String(row.name) : "";
        const hoursVal =
          row.minimumLifetimeHours != null && row.minimumLifetimeHours !== ""
            ? String(row.minimumLifetimeHours)
            : "";
        const pctVal =
          row.discountPercent != null && row.discountPercent !== ""
            ? String(row.discountPercent)
            : "";

        if (asTable) {
          const tr = document.createElement("tr");
          tr.className = "cp-ladder-row";
          const tdName = document.createElement("td");
          tdName.className = "cp-ladder-cell";
          tdName.appendChild(
            makeInput(
              { "data-ladder-name": String(i), dir: "auto", "aria-label": `نام سطح، سطح ${i + 1}` },
              nameVal
            )
          );
          const tdH = document.createElement("td");
          tdH.className = "cp-ladder-cell";
          tdH.appendChild(
            makeInput(
              {
                "data-ladder-hours": String(i),
                inputmode: "numeric",
                dir: "ltr",
                "aria-label": `حداقل ساعت بازی، سطح ${i + 1}`,
              },
              hoursVal
            )
          );
          const tdP = document.createElement("td");
          tdP.className = "cp-ladder-cell";
          tdP.appendChild(
            makeInput(
              {
                "data-ladder-pct": String(i),
                inputmode: "numeric",
                dir: "ltr",
                "aria-label": `درصد تخفیف، سطح ${i + 1}`,
              },
              pctVal
            )
          );
          const tdDel = document.createElement("td");
          const del = document.createElement("button");
          del.type = "button";
          del.className = "cp-btn cp-ladder-del";
          del.textContent = "حذف";
          del.setAttribute(
            "aria-label",
            nameVal ? `حذف سطح ${nameVal}` : `حذف سطح ${toFaDigits(i + 1)}`
          );
          del.addEventListener("click", () => {
            readDomIntoRows();
            rows.splice(i, 1);
            renderEditor();
          });
          tdDel.appendChild(del);
          tr.appendChild(tdName);
          tr.appendChild(tdH);
          tr.appendChild(tdP);
          tr.appendChild(tdDel);
          return tr;
        }

        const card = document.createElement("div");
        card.className = "cp-ladder-card";
        card.setAttribute("role", "group");
        card.setAttribute("aria-label", `سطح ${toFaDigits(i + 1)}`);
        const head = document.createElement("div");
        head.className = "cp-ladder-card-head";
        const lab = document.createElement("span");
        lab.className = "cp-field-helper";
        lab.textContent = `سطح ${toFaDigits(i + 1)}`;
        const del = document.createElement("button");
        del.type = "button";
        del.className = "cp-btn cp-ladder-del";
        del.textContent = "حذف";
        del.addEventListener("click", () => {
          readDomIntoRows();
          rows.splice(i, 1);
          renderEditor();
        });
        head.appendChild(lab);
        head.appendChild(del);
        card.appendChild(head);
        const nameCell = document.createElement("div");
        nameCell.className = "cp-ladder-cell";
        const nameLab = document.createElement("label");
        nameLab.className = "cp-field-label";
        nameLab.textContent = "نام سطح";
        nameCell.appendChild(nameLab);
        nameCell.appendChild(makeInput({ "data-ladder-name": String(i), dir: "auto" }, nameVal));
        card.appendChild(nameCell);
        const row2 = document.createElement("div");
        row2.className = "cp-ladder-card-row";
        const hCell = document.createElement("div");
        hCell.className = "cp-ladder-cell";
        const hLab = document.createElement("label");
        hLab.className = "cp-field-label";
        hLab.textContent = "حداقل ساعت بازی";
        hCell.appendChild(hLab);
        hCell.appendChild(
          makeInput({ "data-ladder-hours": String(i), inputmode: "numeric", dir: "ltr" }, hoursVal)
        );
        const pCell = document.createElement("div");
        pCell.className = "cp-ladder-cell";
        const pLab = document.createElement("label");
        pLab.className = "cp-field-label";
        pLab.textContent = "درصد تخفیف";
        pCell.appendChild(pLab);
        pCell.appendChild(
          makeInput({ "data-ladder-pct": String(i), inputmode: "numeric", dir: "ltr" }, pctVal)
        );
        row2.appendChild(hCell);
        row2.appendChild(pCell);
        card.appendChild(row2);
        return card;
      }

      function renderEditor() {
        while (body.firstChild) body.removeChild(body.firstChild);
        if (!rows.length) {
          const empty = document.createElement("div");
          empty.className = "cp-ladder-empty";
          const t = document.createElement("p");
          t.textContent = "هنوز سطحی نیست.";
          const b = document.createElement("p");
          b.className = "cp-field-helper";
          b.textContent = "با «افزودن سطح» اولین سطح را بسازید.";
          empty.appendChild(t);
          empty.appendChild(b);
          body.appendChild(empty);
        } else {
          const isWide = window.matchMedia && window.matchMedia("(min-width: 768px)").matches;
          if (isWide) {
            const table = document.createElement("table");
            table.className = "cp-ladder-table";
            const cap = document.createElement("caption");
            cap.className = "sr-only";
            cap.textContent = "جدول سطح‌ها";
            table.appendChild(cap);
            const thead = document.createElement("thead");
            const hr = document.createElement("tr");
            ["نام سطح", "حداقل ساعت بازی", "درصد تخفیف", ""].forEach((h) => {
              const th = document.createElement("th");
              th.scope = "col";
              th.textContent = h;
              hr.appendChild(th);
            });
            thead.appendChild(hr);
            table.appendChild(thead);
            const tbody = document.createElement("tbody");
            rows.forEach((row, i) => tbody.appendChild(buildRow(row, i, true)));
            table.appendChild(tbody);
            body.appendChild(table);
          } else {
            const list = document.createElement("div");
            list.className = "cp-ladder-cards";
            rows.forEach((row, i) => list.appendChild(buildRow(row, i, false)));
            body.appendChild(list);
          }
        }
        const add = document.createElement("button");
        add.type = "button";
        add.className = "cp-btn cp-btn-cancel cp-ladder-add";
        add.textContent = "افزودن سطح";
        add.addEventListener("click", () => {
          readDomIntoRows();
          clearCellErrors();
          const nextH = rows.length ? lastHours() + 1 : 0;
          rows.push({ name: "", minimumLifetimeHours: nextH, discountPercent: 0 });
          renderEditor();
          const names = body.querySelectorAll("[data-ladder-name]");
          const last = names[names.length - 1];
          if (last) last.focus();
        });
        body.appendChild(add);
      }

      validateFn = () => {
        readDomIntoRows();
        clearCellErrors();
        if (!rows.length) {
          const sum = document.createElement("div");
          sum.className = "cp-server-error";
          sum.setAttribute("role", "alert");
          sum.setAttribute("data-ladder-summary", "1");
          sum.textContent = "دست‌کم یک سطح لازم است.";
          body.insertBefore(sum, body.firstChild);
          return null;
        }
        const parsed = [];
        let errCount = 0;
        let firstBad = null;
        const nameIns = body.querySelectorAll("[data-ladder-name]");
        const hourIns = body.querySelectorAll("[data-ladder-hours]");
        const pctIns = body.querySelectorAll("[data-ladder-pct]");

        for (let i = 0; i < rows.length; i++) {
          const nameRaw = String(nameIns[i]?.value ?? "");
          const name = nameRaw.trim();
          const hoursRaw = String(hourIns[i]?.value ?? "");
          const pctRaw = String(pctIns[i]?.value ?? "");
          let hoursOk = null;
          let pctOk = null;

          if (!name) {
            showCellError(nameIns[i], "نام سطح را وارد کنید.");
            errCount++;
            if (!firstBad) firstBad = nameIns[i];
          }

          if (String(hoursRaw).trim() === "") {
            showCellError(hourIns[i], "حداقل ساعت را وارد کنید.");
            errCount++;
            if (!firstBad) firstBad = hourIns[i];
          } else {
            const hr = cpParseInt(hoursRaw);
            if (!hr.ok) {
              showCellError(
                hourIns[i],
                hr.reason === "tooLong"
                  ? "عدد نباید بیشتر از ۱۵ رقم باشد."
                  : "عدد درست نیست؛ فقط رقم بنویسید."
              );
              errCount++;
              if (!firstBad) firstBad = hourIns[i];
            } else if (hr.value < 0) {
              showCellError(hourIns[i], "عدد درست نیست؛ فقط رقم بنویسید.");
              errCount++;
              if (!firstBad) firstBad = hourIns[i];
            } else {
              hoursOk = hr.value;
            }
          }

          if (String(pctRaw).trim() === "") {
            showCellError(pctIns[i], "درصد را وارد کنید.");
            errCount++;
            if (!firstBad) firstBad = pctIns[i];
          } else {
            const pr = cpParseInt(pctRaw);
            if (!pr.ok) {
              showCellError(
                pctIns[i],
                pr.reason === "tooLong"
                  ? "عدد نباید بیشتر از ۱۵ رقم باشد."
                  : "عدد درست نیست؛ فقط رقم بنویسید."
              );
              errCount++;
              if (!firstBad) firstBad = pctIns[i];
            } else if (pr.value < 0 || pr.value > 100) {
              showCellError(pctIns[i], "درصد باید بین ۰ و ۱۰۰ باشد.");
              errCount++;
              if (!firstBad) firstBad = pctIns[i];
            } else {
              pctOk = pr.value;
            }
          }

          parsed.push({
            name,
            hoursOk,
            pctOk,
            nameIn: nameIns[i],
            hourIn: hourIns[i],
            pctIn: pctIns[i],
          });
        }

        const seen = Object.create(null);
        for (let i = 0; i < parsed.length; i++) {
          const n = parsed[i].name;
          if (!n) continue;
          if (seen[n]) {
            showCellError(parsed[i].nameIn, "این نام برای سطح دیگری هم آمده است.");
            errCount++;
            if (!firstBad) firstBad = parsed[i].nameIn;
          } else {
            seen[n] = true;
          }
        }

        let prevH = null;
        for (let i = 0; i < parsed.length; i++) {
          if (parsed[i].hoursOk == null) continue;
          if (prevH != null && parsed[i].hoursOk <= prevH) {
            showCellError(
              parsed[i].hourIn,
              `باید از سطح قبلی (${toFaDigits(prevH)} ساعت) بیشتر باشد.`
            );
            errCount++;
            if (!firstBad) firstBad = parsed[i].hourIn;
          } else {
            prevH = parsed[i].hoursOk;
          }
        }

        if (errCount > 0) {
          const sum = document.createElement("div");
          sum.className = "cp-server-error";
          sum.setAttribute("role", "alert");
          sum.setAttribute("data-ladder-summary", "1");
          sum.textContent = `${toFaDigits(errCount)} خانه درست نیست. خانه‌های قرمز را درست کنید.`;
          body.insertBefore(sum, body.firstChild);
          if (firstBad) {
            try {
              firstBad.focus();
            } catch (_) {}
          }
          return null;
        }

        return parsed.map((p) => ({
          name: p.name,
          minimumLifetimeHours: p.hoursOk,
          discountPercent: p.pctOk,
        }));
      };

      async function loadLadder() {
        while (body.firstChild) body.removeChild(body.firstChild);
        const loading = document.createElement("p");
        loading.className = "cp-field-helper";
        loading.textContent = "در حال بارگذاری…";
        body.appendChild(loading);
        host.setPrimaryDisabled(true);
        try {
          const cur = await api("/api/operator/members/settings/level-ladder", {
            suppressError: true,
          });
          rows = Array.isArray(cur)
            ? cur.map((r) => ({
                name: r.name != null ? String(r.name) : "",
                minimumLifetimeHours: r.minimumLifetimeHours,
                discountPercent: r.discountPercent,
              }))
            : [];
          renderEditor();
          host.setPrimaryDisabled(false);
        } catch (_) {
          while (body.firstChild) body.removeChild(body.firstChild);
          const err = document.createElement("div");
          err.className = "cp-server-error";
          err.setAttribute("role", "alert");
          err.textContent = "جدول سطح‌ها بارگذاری نشد.";
          body.appendChild(err);
          const retry = document.createElement("button");
          retry.type = "button";
          retry.className = "cp-btn cp-btn-cancel";
          retry.textContent = "تلاش دوباره";
          retry.addEventListener("click", () => {
            void loadLadder();
          });
          body.appendChild(retry);
          host.setPrimaryDisabled(true);
        }
      }

      void loadLadder();
    },
    onSubmit: async () => {
      const payload = validateFn ? validateFn() : null;
      if (!payload) {
        const err = new Error("");
        err.cpSilent = true;
        throw err;
      }
      await api("/api/operator/members/settings/level-ladder", {
        method: "PUT",
        body: JSON.stringify(payload),
      });
      cpToast({ tone: "success", text: "جدول سطح‌ها ذخیره شد." });
    },
  });
}


let closeBaseExpectedCash = 0;
let closeSettleExtraToman = 0;
let closePreviewMeta = null;

function closeDisplayExpectedCash() {
  return closeBaseExpectedCash + closeSettleExtraToman;
}

function destinationCardIdOrdinalCompare(a, b) {
  const sa = String(a ?? "");
  const sb = String(b ?? "");
  const len = Math.min(sa.length, sb.length);
  for (let i = 0; i < len; i++) {
    const ca = sa.charCodeAt(i);
    const cb = sb.charCodeAt(i);
    if (ca !== cb) return ca - cb;
  }
  return sa.length - sb.length;
}

function closePreviewMutedCaptionLines(meta) {
  const e = meta.expected || {};
  const latNum = (n) => {
    const x = Number(n ?? 0);
    return Number.isFinite(x) ? x.toLocaleString("en-US") : "0";
  };
  const cashExpected = closeDisplayExpectedCash();
  const destSorted = [...(meta.destinationCards || [])].sort((a, b) =>
    destinationCardIdOrdinalCompare(a.destinationCardId, b.destinationCardId)
  );
  const destParts = destSorted.map((d) => `${d.destinationCardId}: ${latNum(d.totalToman)}`).join("؛ ");
  const destSegment = destParts ? `مقصد: ${destParts}` : "مقصد: —";
  const previewLine = `مورد انتظار: نقد ${latNum(cashExpected)} | کارت‌خوان ${latNum(e.cardReaderExpected ?? 0)} | کارت‌به‌کارت تأییدشده ${latNum(e.cardToCardConfirmedExpected ?? 0)} | ${destSegment}`;
  const recv = meta.received || {};
  const post = meta.postCloseCorrections || {};
  const giftIssued = meta.giftIssuedToman ?? 0;
  const receivedCaption =
    `دریافتی: نقد ${latNum(recv.cashReceived ?? 0)} | کارتخوان ${latNum(recv.cardReaderReceived ?? 0)} | هدیه داده‌شده ${latNum(giftIssued)} | تعدیل اصلاح شارژ: نقد ${latNum(post.cash ?? 0)} کارت ${latNum(post.card ?? 0)} کارت‌به‌کارت ${latNum(post.c2c ?? 0)} هدیه ${latNum(post.gift ?? 0)}`;
  const lines = [
    { id: "closePreviewPreviewLine", text: previewLine },
    { id: "closePreviewPendingCaption", text: `در انتظار تأیید: ${latNum(e.cardToCardPending ?? 0)}` },
    // pendingWalletTopUps: UI still ignores wallet pending; insert «کیف در انتظار تأیید: N» here when product decides (follow-ups.md).
    { id: "closePreviewReceivedCaption", text: receivedCaption },
  ];
  return lines;
}

function resetClosePreviewAfterClose() {
  closePreviewMeta = null;
  refreshClosePreviewSummary();
}

function refreshClosePreviewSummary() {
  const host = document.getElementById("closePreviewSummary");
  if (!host) return;
  if (!closePreviewMeta) {
    host.replaceChildren();
    return;
  }
  host.replaceChildren();
  for (const line of closePreviewMutedCaptionLines(closePreviewMeta)) {
    const el = document.createElement("p");
    el.className = "muted";
    el.id = line.id;
    el.textContent = line.text;
    host.append(el);
  }
}

function recalcCloseExpectedCash() {
  refreshClosePreviewSummary();
}

async function jalaliToGregorian(jy, jm, jd) {
  return api(`/api/operator/shift/jalali/${jy}/${jm}/${jd}`);
}

async function gregorianToJalali(gy, gm, gd) {
  return api(`/api/operator/shift/gregorian/${gy}/${gm}/${gd}`);
}

function aggregateIncomeBreakdowns(body) {
  function collectDayRows(node) {
    if (!node) return [];
    if (Array.isArray(node.days) && node.days.length > 0) {
      return node.days.flatMap(collectDayRows);
    }
    return [node];
  }

  const dayRows = body?.days ? collectDayRows(body) : body ? [body] : [];
  const byStation = {};
  const byOperator = {};
  const destinationCards = {};

  for (const row of dayRows) {
    for (const s of row.byStation || []) {
      byStation[s.stationId] = (byStation[s.stationId] || 0) + Number(s.receivedMoneyToman || 0);
    }
    for (const o of row.byOperator || []) {
      byOperator[o.operatorId] = (byOperator[o.operatorId] || 0) + Number(o.receivedMoneyToman || 0);
    }
    for (const c of row.destinationCards || []) {
      destinationCards[c.destinationCardId] =
        (destinationCards[c.destinationCardId] || 0) + Number(c.totalToman || 0);
    }
  }

  return {
    byStation: Object.entries(byStation).map(([stationId, receivedMoneyToman]) => ({
      stationId,
      receivedMoneyToman,
    })),
    byOperator: Object.entries(byOperator).map(([operatorId, receivedMoneyToman]) => ({
      operatorId,
      receivedMoneyToman,
    })),
    destinationCards: Object.entries(destinationCards).map(([destinationCardId, totalToman]) => ({
      destinationCardId,
      totalToman,
    })),
  };
}

function gregorianDayRangeUtc(g) {
  const from = new Date(Date.UTC(g.year, g.month - 1, g.day, -3, -30, 0));
  const to = new Date(Date.UTC(g.year, g.month - 1, g.day, 20, 29, 59));
  return { fromUtc: from.toISOString(), toUtc: to.toISOString() };
}

function renderReportsTable(title, headers, rows) {
  const head = headers.map((h) => `<th>${h}</th>`).join("");
  const body = rows.map((r) => `<tr>${r.map((c) => `<td>${c}</td>`).join("")}</tr>`).join("");
  return `<h3>${title}</h3><table dir="rtl" border="1" cellpadding="4"><thead><tr>${head}</tr></thead><tbody>${body}</tbody></table>`;
}

function renderIncomeSummary(body, formatAmount) {
  const rollup = aggregateIncomeBreakdowns(body);
  const merged = {
    ...body,
    byStation: body.byStation?.length ? body.byStation : rollup.byStation,
    byOperator: body.byOperator?.length ? body.byOperator : rollup.byOperator,
    destinationCards: body.destinationCards?.length ? body.destinationCards : rollup.destinationCards,
  };
  const categoryCell = (n) => {
    const v = n ?? 0;
    return formatAmount ? formatAmount(v) : v;
  };
  const breakdownCell = (n) => (formatAmount ? formatAmount(n) : n);
  const categories = renderReportsTable(
    "ستون‌های درآمد",
    ["بازی", "بوفه", "خدمات", "گرد کردن", "خدمت ویژه", "هدیه داده‌شده", "شارژ کیف", "دریافتی", "نقد", "کارتخوان", "کارت‌به‌کارت"],
    [
      [
        categoryCell(merged.playToman),
        categoryCell(merged.buffetToman),
        categoryCell(merged.servicesToman),
        categoryCell(merged.roundingToman),
        categoryCell(merged.surchargeToman),
        categoryCell(merged.giftIssuedToman),
        categoryCell(merged.walletTopUpToman),
        categoryCell(merged.receivedMoneyToman),
        categoryCell(merged.receivedCashToman),
        categoryCell(merged.receivedCardReaderToman),
        categoryCell(merged.receivedCardToCardToman),
      ],
    ]
  );
  const byStation = (merged.byStation || []).map((s) => [s.stationId, breakdownCell(s.receivedMoneyToman)]);
  const byOperator = (merged.byOperator || []).map((o) => [o.operatorId, breakdownCell(o.receivedMoneyToman)]);
  const dest = (merged.destinationCards || []).map((d) => [d.destinationCardId, breakdownCell(d.totalToman)]);
  return (
    categories +
    renderReportsTable("بر اساس ایستگاه", ["ایستگاه", "دریافتی"], byStation.length ? byStation : [["—", 0]]) +
    renderReportsTable("بر اساس اپراتور", ["اپراتور", "دریافتی"], byOperator.length ? byOperator : [["—", 0]]) +
    renderReportsTable("کارت مقصد", ["کارت", "جمع"], dest.length ? dest : [["—", 0]])
  );
}

const historyTableHeaders = [
  "شماره",
  "وضعیت",
  "مبلغ",
  "ایستگاه",
  "تسویه‌کننده",
  "سال",
  "ماه",
  "روز",
  "پرداخت‌ها",
  "یادداشت",
  "علت باطل",
];

async function historyRowsFromApi(rows) {
  const out = [];
  for (const r of rows || []) {
    const wd = r.workingDay;
    let year = "—";
    let month = "—";
    let day = "—";
    const gy = wd?.workingDayYear ?? wd?.year;
    const gm = wd?.workingDayMonth ?? wd?.month;
    const gd = wd?.workingDayDay ?? wd?.day;
    if (gy != null && gm != null && gd != null) {
      const jalali = await gregorianToJalali(gy, gm, gd);
      year = jalali.year;
      month = jalali.month;
      day = jalali.day;
    }
    const payments = formatPaymentsFa(r.payments);
    out.push([
      r.number,
      invoiceStatusFa(r.status),
      r.collectibleToman,
      r.stationId ?? "—",
      r.settledByUserId ?? "—",
      year,
      month,
      day,
      payments,
      r.operatorNote ?? "",
      r.voidReason ?? "",
    ]);
  }
  return out;
}

async function historyQuery() {
  const q = new URLSearchParams();
  const fromJy = Number(document.getElementById("histFromJy")?.value);
  const fromJm = Number(document.getElementById("histFromJm")?.value);
  const fromJd = Number(document.getElementById("histFromJd")?.value);
  const toJy = Number(document.getElementById("histToJy")?.value);
  const toJm = Number(document.getElementById("histToJm")?.value);
  const toJd = Number(document.getElementById("histToJd")?.value);
  if (fromJy && fromJm && fromJd) {
    const g = await jalaliToGregorian(fromJy, fromJm, fromJd);
    q.set("fromUtc", gregorianDayRangeUtc(g).fromUtc);
  }
  if (toJy && toJm && toJd) {
    const g = await jalaliToGregorian(toJy, toJm, toJd);
    q.set("toUtc", gregorianDayRangeUtc(g).toUtc);
  }
  const st = document.getElementById("histStation")?.value?.trim();
  const cust = document.getElementById("histCustomer")?.value?.trim();
  const oper = document.getElementById("histOperator")?.value?.trim();
  const meth = document.getElementById("histMethod")?.value?.trim();
  if (st) q.set("stationId", st);
  if (cust) q.set("customerId", cust);
  if (oper) q.set("operatorId", oper);
  if (meth) q.set("method", meth);
  const s = q.toString();
  return s ? `?${s}` : "";
}

function renderCloseSessions(openSessions) {
  const host = document.getElementById("closeSessionList");
  if (!host) return;
  closeSettleExtraToman = 0;
  if (!openSessions?.length) {
    host.innerHTML = "<p>جلسهٔ بازی باز نیست.</p>";
    return;
  }
  host.innerHTML = openSessions
    .map(
      (s) => `<div data-session="${s.sessionId}">
        <strong>${stationNameById(s.stationId)}</strong> — ${sessionStatusFa(s.status)}
        <button type="button" data-action="settle" data-session="${s.sessionId}">تسویه در همین بستن</button>
        <button type="button" data-action="carry" data-session="${s.sessionId}">انتقال به دوره بعد</button>
      </div>`
    )
    .join("");
  host.querySelectorAll("button[data-action]").forEach((btn) => {
    btn.addEventListener("click", async () => {
      const sid = btn.getAttribute("data-session");
      const row = host.querySelector(`div[data-session="${sid}"]`);
      if (!row) return;
      const action = btn.getAttribute("data-action");
      if (action === "settle") {
        try {
          const bill = await api(`/api/operator/sessions/${sid}/close-settle-preview`);
          const prev = Number(row.dataset.settleAmount || 0);
          const next = Number(bill.collectibleToman || 0);
          closeSettleExtraToman += next - prev;
          row.dataset.settleAmount = String(next);
          row.dataset.choice = "settle";
          row.classList.add("cp-close-session-selected");
          recalcCloseExpectedCash();
        } catch (e) {
          showError(String(e.message || e));
        }
      } else {
        const prev = Number(row.dataset.settleAmount || 0);
        if (row.dataset.choice === "settle") {
          closeSettleExtraToman -= prev;
          delete row.dataset.settleAmount;
          recalcCloseExpectedCash();
        }
        row.classList.remove("cp-close-session-selected");
        row.dataset.choice = "carry";
        row.classList.add("cp-close-session-selected");
      }
    });
  });
}

function collectSessionActions() {
  const host = document.getElementById("closeSessionList");
  if (!host) return [];
  const rows = [...host.querySelectorAll("div[data-session]")];
  if (rows.length === 0) return [];
  if (rows.some((row) => !row.dataset.choice)) {
    return null;
  }
  return rows.map((row) => ({
    sessionId: row.getAttribute("data-session"),
    action: row.dataset.choice,
  }));
}

bindClick("closePreviewBtn", async () => {
  const preview = await api("/api/operator/shift/close/preview");
  renderCloseSessions(preview.openSessions);
  const e = preview.expected || {};
  closeBaseExpectedCash = Number(e.cashExpected ?? 0);
  closeSettleExtraToman = 0;
  closePreviewMeta = preview;
  refreshClosePreviewSummary();
  document.getElementById("closeReader").value = e.cardReaderExpected ?? 0;
});

bindClick("closeShiftBtn", async () => {
  const sessionActions = collectSessionActions();
  if (sessionActions === null) {
    showError("برای هر جلسهٔ باز باید «تسویه» یا «انتقال» را انتخاب کنید.");
    return;
  }
  const jy = Number(document.getElementById("closeJy").value);
  const jm = Number(document.getElementById("closeJm").value);
  const jd = Number(document.getElementById("closeJd").value);
  const g = await jalaliToGregorian(jy, jm, jd);
  const actualCashToman = Number(String(document.getElementById("closeCash").value || "0").replace(/,/g, ""));
  const actualCardReaderToman = Number(String(document.getElementById("closeReader").value || "0").replace(/,/g, ""));
  const discrepancyExplanation = document.getElementById("closeExpl").value.trim() || null;
  await api("/api/operator/shift/close", {
    method: "POST",
    body: JSON.stringify({
      workingDay: g,
      actualCashToman,
      actualCardReaderToman,
      discrepancyExplanation,
      sessionActions,
    }),
  });
  await refreshShiftState();
  resetClosePreviewAfterClose();
  renderCloseSessions([]);
});

bindClick("saveCafeSettingsBtn", async () => {
  const showErrorCode = document.getElementById("showErrorCodeToggle").checked;
  await api("/api/operator/shift/settings", {
    method: "PUT",
    body: JSON.stringify({
      shiftsEnabled: document.getElementById("shiftsEnabledToggle").checked,
      multiOperatorEnabled: document.getElementById("multiOperatorToggle").checked,
      showErrorCode,
    }),
  });
  showErrorCodeOn = !!showErrorCode;
});

bindClick("dailyIncomeBtn", async () => {
  const jy = Number(document.getElementById("repJy").value);
  const jm = Number(document.getElementById("repJm").value);
  const jd = Number(document.getElementById("repJd").value);
  const g = await jalaliToGregorian(jy, jm, jd);
  const body = await api(`/api/operator/reports/income/daily?year=${g.year}&month=${g.month}&day=${g.day}`);
  document.getElementById("reportsOut").innerHTML = renderIncomeSummary(body);
});
// --- income month day table ---
function im11aFmtAmount(n) {
  if (n == null || n === "") return "0";
  const num = Number(n);
  if (!Number.isFinite(num)) return String(n);
  return num.toLocaleString("en-US");
}

var im11aFmtToman = im11aFmtAmount;
var im11aLatNum = im11aFmtAmount;

var im11aMonthlyIncomeLoadSeq = 0;

async function im11aLoadMonthlyIncomeReports(deps) {
  const getEl = deps?.getElementById ?? ((id) => document.getElementById(id));
  const apiFn =
    deps?.api ??
    ((path, options) => api(path, { background: true, ...options }));
  const renderSummary = deps?.renderIncomeSummary ?? renderIncomeSummary;
  const appendTable = deps?.im11aAppendIncomeMonthDayTable ?? im11aAppendIncomeMonthDayTable;
  const onError = deps?.showError ?? showError;
  const jy = Number(getEl("repJy").value);
  const jm = Number(getEl("repJm").value);
  const seq = ++im11aMonthlyIncomeLoadSeq;
  const host = getEl("reportsOut");
  try {
    const daysBody = await apiFn(
      `/api/operator/reports/income/monthly-days?year=${jy}&month=${jm}`,
      { background: true, suppressError: true }
    );
    if (seq !== im11aMonthlyIncomeLoadSeq) return;
    onError("");
    const summaryBody = daysBody.monthlyIncome ?? daysBody;
    host.innerHTML = renderSummary(summaryBody, im11aFmtToman);
    appendTable(host, daysBody);
  } catch (e) {
    if (seq !== im11aMonthlyIncomeLoadSeq) return;
    onError(String(e.message || e));
  }
}
var im11aIncomeColumnHeaders = [
  "بازی",
  "بوفه",
  "خدمات",
  "گرد کردن",
  "خدمت ویژه",
  "هدیه داده‌شده",
  "شارژ کیف",
  "دریافتی",
  "نقد",
  "کارتخوان",
  "کارت‌به‌کارت",
  "کارت‌به‌کارت در انتظار",
];

function im11aFmtJalaliDate(jy, jm, jd) {
  return `${jy}/${jm}/${jd}`;
}

function im11aIncomeRowAmountCells(row) {
  const r = row || {};
  return [
    r.playToman ?? 0,
    r.buffetToman ?? 0,
    r.servicesToman ?? 0,
    r.roundingToman ?? 0,
    r.surchargeToman ?? 0,
    r.giftIssuedToman ?? 0,
    r.walletTopUpToman ?? 0,
    r.receivedMoneyToman ?? 0,
    r.receivedCashToman ?? 0,
    r.receivedCardReaderToman ?? 0,
    r.receivedCardToCardToman ?? 0,
    r.pendingCardToCardToman ?? 0,
  ];
}

function im11aRenderIncomeMonthDayTable(body) {
  const safeBody = body || {};
  const wrap = document.createElement("div");
  wrap.className = "im11a-income-month-wrap";
  wrap.style.overflowX = "auto";
  const title = document.createElement("h3");
  title.textContent = "درآمد روزبه‌روز ماه";
  wrap.appendChild(title);

  const table = document.createElement("table");
  table.dir = "rtl";
  table.border = "1";
  table.cellPadding = "4";

  const thead = document.createElement("thead");
  const headRow = document.createElement("tr");
  const headers = ["روز", ...im11aIncomeColumnHeaders];
  for (const h of headers) {
    const th = document.createElement("th");
    th.textContent = h;
    headRow.appendChild(th);
  }
  thead.appendChild(headRow);
  table.appendChild(thead);

  const tbody = document.createElement("tbody");
  for (const row of safeBody.rows || []) {
    const tr = document.createElement("tr");
    const dayCell = document.createElement("td");
    dayCell.textContent = im11aFmtJalaliDate(row.jalaliYear, row.jalaliMonth, row.jalaliDay);
    tr.appendChild(dayCell);
    for (const amount of im11aIncomeRowAmountCells(row)) {
      const td = document.createElement("td");
      td.textContent = im11aLatNum(amount);
      tr.appendChild(td);
    }
    tbody.appendChild(tr);
  }

  const total = safeBody.total || {};
  const totalRow = document.createElement("tr");
  const totalLabel = document.createElement("td");
  totalLabel.textContent = "جمع";
  totalRow.appendChild(totalLabel);
  for (const amount of im11aIncomeRowAmountCells(total)) {
    const td = document.createElement("td");
    td.textContent = im11aLatNum(amount);
    totalRow.appendChild(td);
  }
  tbody.appendChild(totalRow);
  table.appendChild(tbody);
  wrap.appendChild(table);
  return wrap;
}

function im11aAppendIncomeMonthDayTable(host, body) {
  const existing = host.querySelector(".im11a-income-month-wrap");
  if (existing) existing.remove();
  host.appendChild(im11aRenderIncomeMonthDayTable(body));
}
// --- end income month day table ---
bindClick("monthlyIncomeBtn", async () => {
  await im11aLoadMonthlyIncomeReports();
});
bindClick("yearlyIncomeBtn", async () => {
  const jy = Number(document.getElementById("repJy").value);
  const body = await api(`/api/operator/reports/income/yearly?year=${jy}`);
  document.getElementById("reportsOut").innerHTML = renderIncomeSummary(body);
});
bindClick("usageBtn", async () => {
  const from = await jalaliToGregorian(
    Number(document.getElementById("usageFromJy").value),
    Number(document.getElementById("usageFromJm").value),
    Number(document.getElementById("usageFromJd").value)
  );
  const to = await jalaliToGregorian(
    Number(document.getElementById("usageToJy").value),
    Number(document.getElementById("usageToJm").value),
    Number(document.getElementById("usageToJd").value)
  );
  const range = gregorianDayRangeUtc(from);
  const rangeTo = gregorianDayRangeUtc(to);
  const body = await api(
    `/api/operator/reports/usage?fromUtc=${encodeURIComponent(range.fromUtc)}&toUtc=${encodeURIComponent(rangeTo.toUtc)}`
  );
  const stations = (body.byStation || []).map((s) => [s.stationId, s.durationSeconds]);
  const peaks = (body.peakHours || []).map((h) => [h.hour, h.durationSeconds]);
  document.getElementById("reportsOut").innerHTML =
    renderReportsTable("مصرف ایستگاه (ثانیه)", ["ایستگاه", "مدت"], stations.length ? stations : [["—", 0]]) +
    renderReportsTable(
      "ساعات اوج تهران",
      ["ساعت", "مدت (ثانیه)"],
      peaks.length ? peaks : [["—", 0]]
    );
});
bindClick("cu8Btn", async () => {
  const body = await api("/api/operator/reports/wallet/cu8");
  document.getElementById("reportsOut").innerHTML = renderReportsTable("ماندهٔ کیف پول اعضا", ["نقد", "هدیه", "هدایای صادرشده"], [
    [body.realMoneyLiabilityToman, body.giftCreditLiabilityToman, body.giftsIssuedToman],
  ]);
});
bindClick("historyBtn", async () => {
  const rows = await api(`/api/operator/reports/history${await historyQuery()}`);
  const table = await historyRowsFromApi(rows);
  document.getElementById("reportsOut").innerHTML = renderReportsTable(
    "تاریخچه",
    historyTableHeaders,
    table.length ? table : [historyTableHeaders.map(() => "—")]
  );
});
bindClick("exportHistoryBtn", async () => {
  const res = await fetch(`/api/operator/reports/history/export${await historyQuery()}`, { credentials: "include" });
  const text = await res.text();
  document.getElementById("reportsOut").innerHTML = `<h3>خروجی CSV</h3><pre>${text.replace(/</g, "&lt;")}</pre>`;
});

function refreshVoidForRole() {
  const btn = document.getElementById("voidInvoiceBtn");
  if (!btn) return;
  const show = currentRole === "Manager" || currentRole === "Owner";
  btn.classList.toggle("hidden", !show);
}

async function refreshCafeSettingsUi() {
  const state = await api("/api/operator/shift/state");
  const isMgr = currentRole === "Manager" || currentRole === "Owner";
  document.getElementById("cafeSettings").classList.toggle("hidden", !isMgr);
  document.getElementById("reportsPanel").classList.toggle("hidden", !isMgr);
  refreshVoidForRole();
  showErrorCodeOn = !!state.showErrorCode;
  if (isMgr) {
    document.getElementById("shiftsEnabledToggle").checked = !!state.shiftsEnabled;
    document.getElementById("multiOperatorToggle").checked = !!state.multiOperatorEnabled;
    const showCode = document.getElementById("showErrorCodeToggle");
    if (showCode) showCode.checked = !!state.showErrorCode;
    const idle = document.getElementById("mgrFreeIdleMinutes");
    if (idle && state.kioskFreeUseIdleMinutes != null) {
      idle.value = String(state.kioskFreeUseIdleMinutes).replace(/\d/g, (d) => "۰۱۲۳۴۵۶۷۸۹"[d]);
    }
  }
  if (typeof ss14RefreshManagerGameUi === "function") {
    ss14RefreshManagerGameUi(isMgr);
  }
  if (typeof pcInternetRefreshManagerRatesUi === "function") {
    pcInternetRefreshManagerRatesUi(isMgr);
  }
  if (typeof pllRefreshForRole === "function") {
    pllRefreshForRole(isMgr ? currentRole : "Operator");
  }
  if (typeof kioskpwRefreshForRole === "function") {
    kioskpwRefreshForRole(isMgr ? currentRole : "Operator");
  }
  if (typeof usersRefreshForRole === "function") {
    usersRefreshForRole(isMgr ? currentRole : "Operator");
  }
}

// --- SS-14 game tariff ---
function ss14IsConsoleTile(t) {
  const gk = t?.groupKind ?? "";
  return !(gk === "Pc" || gk === "1" || String(t?.groupId || "").startsWith("pc"));
}

let ss14GamePickerEl = null;

function ss14EnsureGamePicker() {
  if (ss14GamePickerEl) return ss14GamePickerEl;
  const el = document.createElement("div");
  el.id = "ss14GamePicker";
  el.className = "panel hidden";
  // temp text
  el.innerHTML =
    '<h3>انتخاب بازی</h3><p id="ss14GamePickerHint"></p><select id="ss14GameSelect" size="8"></select><div><button type="button" id="ss14GameOkBtn">تأیید</button><button type="button" id="ss14GameCancelBtn">انصراف</button></div>';
  document.body.appendChild(el);
  ss14GamePickerEl = el;
  return el;
}

async function ss14FetchGamesForOption(mode, playerCount) {
  const qs = new URLSearchParams({ mode: String(mode), playerCount: String(playerCount) });
  return api(`/api/operator/game-titles/selectable?${qs}`, { background: true });
}

async function ss14ShowGamePicker({ hint, mode, playerCount, onConfirm }) {
  const panel = ss14EnsureGamePicker();
  panel.classList.remove("hidden");
  document.getElementById("ss14GamePickerHint").textContent = hint || "";
  const select = document.getElementById("ss14GameSelect");
  select.replaceChildren();
  const none = document.createElement("option");
  none.value = "";
  none.textContent = "بدون بازی خاص";
  select.appendChild(none);
  const games = await ss14FetchGamesForOption(mode, playerCount);
  for (const g of games) {
    const opt = document.createElement("option");
    opt.value = String(g.id);
    opt.textContent = g.name;
    select.appendChild(opt);
  }
  return await new Promise((resolve) => {
    const cleanup = () => {
      panel.classList.add("hidden");
      document.getElementById("ss14GameOkBtn").onclick = null;
      document.getElementById("ss14GameCancelBtn").onclick = null;
    };
    document.getElementById("ss14GameCancelBtn").onclick = () => {
      cleanup();
      resolve(null);
    };
    document.getElementById("ss14GameOkBtn").onclick = async () => {
      const raw = select.value;
      const gameTitleId = raw === "" ? null : Number(raw);
      cleanup();
      try {
        if (onConfirm) await onConfirm(gameTitleId);
        resolve(gameTitleId);
      } catch (_) {
        resolve(null);
      }
    };
  });
}

async function ss14StartConsoleStation(tile) {
  if (!ss14IsConsoleTile(tile)) {
    await api(`/api/operator/stations/${encodeURIComponent(tile.id)}/start`, { method: "POST" });
    return;
  }
  await ss14ShowGamePicker({
    hint: "شروع کنسول",
    mode: tile.defaultPlayMode || "Offline",
    playerCount: tile.defaultPlayerCount || 1,
    onConfirm: async (gameTitleId) => {
      await api(`/api/operator/stations/${encodeURIComponent(tile.id)}/start`, {
        method: "POST",
        body: JSON.stringify(gameTitleId == null ? {} : { gameTitleId }),
      });
    },
  });
}

function ss14EnsureSessionGameControls() {
  let btn = document.getElementById("ss14GameChangeBtn");
  if (!btn) {
    btn = document.createElement("button");
    btn.type = "button";
    btn.id = "ss14GameChangeBtn";
    // temp text
    btn.textContent = "تغییر بازی";
    const host = document.getElementById("sessionActions");
    const anchor = document.getElementById("playerCountBtn");
    host.insertBefore(btn, anchor);
    btn.onclick = async () => {
      const tile = (lastGridTiles || []).find((x) => x.sessionId === selectedSessionId);
      if (!tile) return;
      const cmd = newCommandId();
      await ss14ShowGamePicker({
        hint: "تغییر بازی",
        mode: tile.playMode || "Offline",
        playerCount: tile.playerCount || 1,
        onConfirm: async (gameTitleId) => {
          await api(`/api/operator/sessions/${selectedSessionId}/game`, {
            method: "POST",
            body: JSON.stringify({
              gameTitleId,
              expectedVersion: tile.rowVersion,
              commandId: cmd,
            }),
          });
          await refreshGrid();
        },
      });
    };
  }
  let label = document.getElementById("ss14CurrentGameLbl");
  if (!label) {
    label = document.createElement("p");
    label.id = "ss14CurrentGameLbl";
    const host = document.getElementById("sessionActions");
    host.insertBefore(label, document.getElementById("sessionLabel").nextSibling);
  }
  return { btn, label };
}

async function ss14FilterPlayerCountSelect(tile) {
  const select = document.getElementById("playerCountSelect");
  if (!select) return;
  const mode = tile?.playMode || "Offline";
  if (!tile?.currentGameTitleId) {
    for (const opt of select.options) {
      opt.disabled = false;
      opt.hidden = false;
    }
    return;
  }
  const rated = tile.currentGameRatedPlayerCounts;
  if (Array.isArray(rated) && rated.length >= 0) {
    for (const opt of select.options) {
      const count = Number(opt.value);
      const ok = rated.length === 0 ? false : rated.includes(count);
      opt.disabled = !ok;
      opt.hidden = !ok;
    }
    return;
  }
  for (const opt of select.options) {
    const count = Number(opt.value);
    const games = await ss14FetchGamesForOption(mode, count).catch(() => []);
    const ok = games.some((g) => g.id === tile.currentGameTitleId);
    opt.disabled = !ok;
    opt.hidden = !ok;
  }
}

function ss14RefreshSessionGameUi(tile, isPcStation) {
  const { btn, label } = ss14EnsureSessionGameControls();
  const show = !isPcStation && (tile.status === "Playing" || tile.status === "Paused");
  btn.classList.toggle("hidden", !show);
  label.classList.toggle("hidden", !show);
  label.textContent = tile.currentGameTitleName
    ? `بازی: ${tile.currentGameTitleName}`
    : "بدون بازی خاص";
}

function ss14RenderTileGameBadge(el, tile) {
  if (!tile?.currentGameTitleName) return;
  const span = document.createElement("span");
  span.className = "ss14-game-badge";
  span.textContent = tile.currentGameTitleName;
  el.appendChild(span);
}

let ss14MgrTitles = [];
let ss14MgrConsoleKeys = [];
let ss14MgrSelectedId = null;

function ss14FmtToman(n) {
  if (n == null || n === "") return "";
  const num = Number(n);
  if (!Number.isFinite(num)) return String(n);
  return num.toLocaleString("fa-IR");
}

function ss14IsRateDigitChar(ch) {
  return /[0-9\u06F0-\u06F9\u0660-\u0669]/.test(ch);
}

function ss14IsRateSepChar(ch) {
  return ch === "," || ch === "\u060C" || ch === "\u066C";
}

function ss14HasValidThousandsGrouping(trimmed) {
  const groups = [];
  let cur = "";
  for (const ch of trimmed) {
    if (ss14IsRateSepChar(ch)) {
      if (cur.length === 0) return false;
      groups.push(cur);
      cur = "";
    } else if (ss14IsRateDigitChar(ch)) {
      cur += ch;
    } else {
      return false;
    }
  }
  if (cur.length === 0 && groups.length > 0) return false;
  if (cur.length > 0) groups.push(cur);
  if (groups.length === 0) return false;
  for (const g of groups) {
    if (g.length === 0) return false;
  }
  if (groups.length === 1) return true;
  if (groups[0].length < 1 || groups[0].length > 3) return false;
  for (let i = 1; i < groups.length; i++) {
    if (groups[i].length !== 3) return false;
  }
  return true;
}

function ss14RateDigitsNoIllegalLeadingZero(trimmed) {
  let digits = "";
  const fa = "۰۱۲۳۴۵۶۷۸۹";
  for (const ch of trimmed) {
    if (ss14IsRateSepChar(ch)) continue;
    if (!ss14IsRateDigitChar(ch)) continue;
    if (ch >= "0" && ch <= "9") digits += ch;
    else if (ch >= "\u06F0" && ch <= "\u06F9") digits += String(fa.indexOf(ch));
    else digits += String("0123456789"[ch.charCodeAt(0) - 0x0660]);
  }
  return !(digits.length > 1 && digits[0] === "0");
}

function ss14IsAllowedRateInput(raw) {
  if (raw == null) return false;
  const trimmed = String(raw).trim();
  if (trimmed === "") return false;
  if (!/^[0-9\u06F0-\u06F9\u0660-\u0669,\u060C\u066C]+$/.test(trimmed)) return false;
  if (!ss14HasValidThousandsGrouping(trimmed)) return false;
  return ss14RateDigitsNoIllegalLeadingZero(trimmed);
}

function ss14ParseTomanInput(raw) {
  if (raw == null) return null;
  const trimmed = String(raw).trim();
  if (trimmed === "" || !ss14IsAllowedRateInput(trimmed)) return null;
  const fa = "۰۱۲۳۴۵۶۷۸۹";
  const s = trimmed
    .replace(/[,\u060C\u066C]/g, "")
    .replace(/[\u06F0-\u06F9]/g, (d) => String(fa.indexOf(d)))
    .replace(/[\u0660-\u0669]/g, (d) => String("0123456789"[d.charCodeAt(0) - 0x0660]));
  if (!s || !/^[0-9]+$/.test(s)) return null;
  if (s.length > 1 && s[0] === "0") return null;
  const n = Number(s);
  return Number.isFinite(n) && n > 0 ? n : null;
}

function ss14OptionLabel(mode, playerCount) {
  if (String(mode).toLowerCase() === "online") return "آنلاین";
  const p = playerCount ?? 1;
  return `آفلاین ${p.toLocaleString("fa-IR")} دسته`;
}

function ss14EnsureManagerPanelStyles() {
  if (document.getElementById("ss14GameRatesStyle")) return;
  const style = document.createElement("style");
  style.id = "ss14GameRatesStyle";
  style.textContent =
    "#ss14GameRatesPanel{max-width:100%;overflow-x:hidden;box-sizing:border-box}" +
    "#ss14GameRatesPanel #ss14GameEditForm{display:flex;flex-direction:column;gap:0.5rem;max-width:100%}" +
    "#ss14GameRatesPanel #ss14GameRatesTable{width:100%;max-width:100%;border-collapse:collapse}" +
    "#ss14GameRatesPanel #ss14GameRatesTable thead{display:none}" +
    "#ss14GameRatesPanel #ss14GameRatesTable tr{display:block;border:1px solid var(--cp-border);margin:0.5rem 0;padding:0.5rem;box-sizing:border-box}" +
    "#ss14GameRatesPanel #ss14GameRatesTable td{display:block;width:100%;max-width:100%;box-sizing:border-box;padding:0.25rem 0}" +
    "#ss14GameRatesPanel #ss14GameRatesTable td.ss14-rate-cell label{display:block;font-size:0.85rem;line-height:1.35;margin:0 0 0.25rem;word-wrap:break-word;overflow-wrap:anywhere;max-width:100%;min-width:1px;min-height:1em}" +
    "#ss14GameRatesPanel #ss14GameRatesTable input[type=\"text\"]{width:100%;max-width:100%;box-sizing:border-box}" +
    "#ss14GameRatesPanel .ss14-game-rates-error{display:block;width:100%;max-width:100%;margin:0.35rem 0 0;color:var(--cp-error-fg);font-size:0.9rem;line-height:1.35;word-wrap:break-word;overflow-wrap:anywhere}";
  document.head.appendChild(style);
}

function ss14EnsureManagerPanel() {
  let section = document.getElementById("ss14GameRatesPanel");
  if (section) return section;
  ss14EnsureManagerPanelStyles();
  section = document.createElement("section");
  section.id = "ss14GameRatesPanel";
  section.className = "panel";
  // temp text
  section.innerHTML =
    '<h2>نرخ بازی</h2>' +
    '<ul id="ss14GameTitleList"></ul>' +
    // temp text
    '<button type="button" id="ss14GameNewBtn">بازی جدید</button>' +
    '<div id="ss14GameEditForm">' +
    '<label>نام <input id="ss14GameName" type="text" autocomplete="off"></label> ' +
    '<label><input type="checkbox" id="ss14GameEnabled" checked> فعال</label>' +
    '<table id="ss14GameRatesTable"><thead><tr><th>گزینه</th><th>نرخ عادی (تومان)</th><th>نرخ ساعت خاص (تومان)</th><th></th></tr></thead>' +
    '<tbody id="ss14GameRatesBody"></tbody></table>' +
    '<button type="button" id="ss14GameSaveBtn">ذخیره</button> ' +
    '<p id="ss14GameRatesError" class="ss14-game-rates-error" role="alert"></p> ' +
    '<button type="button" id="ss14GameDeleteBtn">حذف</button>' +
    "</div>";
  document.getElementById("cafeSettings").parentElement.insertBefore(section, document.getElementById("cafeSettings"));
  document.getElementById("ss14GameNewBtn").onclick = () => {
    ss14MgrSelectedId = null;
    ss14RenderManagerForm(null);
  };
  document.getElementById("ss14GameSaveBtn").onclick = () => ss14SaveManagerTitle();
  document.getElementById("ss14GameDeleteBtn").onclick = () => ss14DeleteManagerTitle();
  return section;
}

function ss14RenderManagerTitleList() {
  const list = document.getElementById("ss14GameTitleList");
  if (!list) return;
  list.replaceChildren();
  for (const t of ss14MgrTitles) {
    const li = document.createElement("li");
    const btn = document.createElement("button");
    btn.type = "button";
    btn.textContent = `${t.name}${t.enabled ? "" : " (غیرفعال)"}`;
    btn.onclick = () => {
      ss14MgrSelectedId = t.id;
      ss14RenderManagerForm(t);
    };
    if (ss14MgrSelectedId === t.id) btn.setAttribute("aria-current", "true");
    li.appendChild(btn);
    list.appendChild(li);
  }
}

function ss14RenderManagerForm(title) {
  const nameEl = document.getElementById("ss14GameName");
  const enEl = document.getElementById("ss14GameEnabled");
  const body = document.getElementById("ss14GameRatesBody");
  const delBtn = document.getElementById("ss14GameDeleteBtn");
  if (!body) return;
  nameEl.value = title?.name ?? "";
  enEl.checked = title?.enabled !== false;
  delBtn.classList.toggle("hidden", !title?.id);
  const ratesByKey = new Map();
  for (const r of title?.rates ?? []) {
    const key = `${r.mode}:${r.playerCount ?? "-"}`;
    ratesByKey.set(key, r);
  }
  body.replaceChildren();
  for (const k of ss14MgrConsoleKeys) {
    const key = `${k.mode}:${k.playerCount ?? "-"}`;
    const row = ratesByKey.get(key);
    const tr = document.createElement("tr");
    tr.dataset.mode = k.mode;
    tr.dataset.playerCount = k.playerCount ?? "";
    const tdLabel = document.createElement("td");
    tdLabel.textContent = ss14OptionLabel(k.mode, k.playerCount);
    const safeKey = key.replace(/:/g, "-");
    const lblHourlyText = "نرخ عادی (تومان در ساعت)";
    const lblNightText = "نرخ ساعت خاص (تومان در ساعت)";
    const idH = `ss14RateHourly-${safeKey}`;
    const idN = `ss14RateNight-${safeKey}`;
    const tdH = document.createElement("td");
    tdH.className = "ss14-rate-cell";
    const lblH = document.createElement("label");
    lblH.htmlFor = idH;
    lblH.textContent = lblHourlyText;
    const inH = document.createElement("input");
    inH.id = idH;
    inH.type = "text";
    inH.inputMode = "numeric";
    inH.dataset.rate = "hourly";
    inH.setAttribute("aria-label", lblHourlyText);
    inH.value = row?.hourlyToman != null ? ss14FmtToman(row.hourlyToman) : "";
    tdH.append(lblH, inH);
    const tdN = document.createElement("td");
    tdN.className = "ss14-rate-cell";
    const lblN = document.createElement("label");
    lblN.htmlFor = idN;
    lblN.textContent = lblNightText;
    const inN = document.createElement("input");
    inN.id = idN;
    inN.type = "text";
    inN.inputMode = "numeric";
    inN.dataset.rate = "night";
    inN.setAttribute("aria-label", lblNightText);
    inN.value = row?.nightHourlyToman != null ? ss14FmtToman(row.nightHourlyToman) : "";
    tdN.append(lblN, inN);
    const tdNote = document.createElement("td");
    /* temp text */
    if (title?.id && row?.hourlyToman == null) {
      tdNote.textContent = "در فهرست شروع نمی‌آید";
    }
    tr.append(tdLabel, tdH, tdN, tdNote);
    body.appendChild(tr);
  }
}

async function ss14LoadManagerData() {
  ss14MgrTitles = (await api("/api/operator/game-titles", { background: true })) || [];
  ss14MgrConsoleKeys = (await api("/api/operator/game-titles/console-options", { background: true })) || [];
  if (!ss14MgrConsoleKeys.length && ss14MgrTitles[0]?.rates?.length) {
    ss14MgrConsoleKeys = ss14MgrTitles[0].rates.map((r) => ({
      mode: r.mode,
      playerCount: r.playerCount,
    }));
  }
  if (ss14MgrSelectedId != null && !ss14MgrTitles.some((t) => t.id === ss14MgrSelectedId)) {
    ss14MgrSelectedId = ss14MgrTitles[0]?.id ?? null;
  }
  if (ss14MgrSelectedId == null && ss14MgrTitles.length) {
    ss14MgrSelectedId = ss14MgrTitles[0].id;
  }
  ss14RenderManagerTitleList();
  const sel = ss14MgrTitles.find((t) => t.id === ss14MgrSelectedId);
  ss14RenderManagerForm(ss14MgrSelectedId == null ? null : sel ?? null);
}

function ss14CollectManagerRates() {
  const rows = [];
  const body = document.getElementById("ss14GameRatesBody");
  if (!body) return rows;
  for (const tr of body.querySelectorAll("tr")) {
    const hourlyRaw = tr.querySelector('input[data-rate="hourly"]')?.value;
    const hourlyTrim = hourlyRaw != null ? String(hourlyRaw).trim() : "";
    if (hourlyTrim === "") continue;
    const hourly = ss14ParseTomanInput(hourlyTrim);
    if (hourly == null) {
      throw new Error("مقدار نرخ عادی نامعتبر است.");
    }
    const nightRaw = tr.querySelector('input[data-rate="night"]')?.value;
    const nightTrim = nightRaw != null ? String(nightRaw).trim() : "";
    const night = nightTrim === "" ? null : ss14ParseTomanInput(nightTrim);
    if (nightTrim !== "" && night == null) {
      throw new Error("مقدار نرخ ساعت خاص نامعتبر است.");
    }
    if (hourly <= 0) {
      throw new Error("نرخ عادی باید بیشتر از صفر باشد.");
    }
    if (night != null && night <= 0) {
      throw new Error("نرخ ساعت خاص باید خالی یا بیشتر از صفر باشد.");
    }
    const mode = tr.dataset.mode;
    const pc = tr.dataset.playerCount === "" ? null : Number(tr.dataset.playerCount);
    rows.push({
      mode,
      playerCount: String(mode).toLowerCase() === "online" ? null : pc,
      hourlyToman: hourly,
      nightHourlyToman: night,
    });
  }
  return rows;
}

function ss14ShowManagerError(msg) {
  const el = document.getElementById("ss14GameRatesError");
  if (el) el.textContent = msg || "";
}

async function ss14SaveManagerTitle() {
  ss14ShowManagerError("");
  try {
    const name = document.getElementById("ss14GameName")?.value?.trim();
    if (!name) {
      ss14ShowManagerError("نام بازی الزامی است.");
      return;
    }
    const enabled = !!document.getElementById("ss14GameEnabled")?.checked;
    const rates = ss14CollectManagerRates();
    const body = { name, enabled, rates };
    const saveOpts = { method: "POST", body: JSON.stringify(body), background: true };
    if (ss14MgrSelectedId == null) {
      const created = await api("/api/operator/game-titles", saveOpts);
      ss14MgrSelectedId = created.id;
    } else {
      await api(`/api/operator/game-titles/${ss14MgrSelectedId}`, { ...saveOpts, method: "PUT" });
    }
    await ss14LoadManagerData();
    ss14ShowManagerError("");
  } catch (e) {
    ss14ShowManagerError(String(e.message || e));
  }
}

async function ss14DeleteManagerTitle() {
  if (ss14MgrSelectedId == null) return;
  const deleteId = ss14MgrSelectedId;
  const titleRow = (ss14MgrTitles || []).find((t) => t.id === deleteId);
  const gameName = titleRow && titleRow.name != null && String(titleRow.name).trim() !== ""
    ? String(titleRow.name)
    : "";
  const titleText = gameName
    ? `حذف بازی ${wrapFsi(gameName)}؟`
    : "حذف این بازی؟";
  await cpConfirm({
    title: titleText,
    body: "این بازی از فهرست بازی‌ها حذف می‌شود.",
    confirmLabel: "حذف بازی",
    cancelLabel: "انصراف",
    tone: "danger",
    onConfirm: async () => {
      try {
        await api(`/api/operator/game-titles/${deleteId}`, { method: "DELETE" });
        ss14MgrSelectedId = null;
        await ss14LoadManagerData();
      } catch (_) {
        /* api() shows Persian error / layer */
        throw _;
      }
    },
  });
}

async function ss14RefreshManagerGameUi(isMgr) {
  const section = ss14EnsureManagerPanel();
  section.classList.toggle("hidden", !isMgr);
  if (isMgr) {
    try {
      await ss14LoadManagerData();
    } catch (_) {
      /* errors via showError */
    }
  }
}
// --- end SS-14 ---

// --- K-OP (MVP installer B) ---
const KIOSK_OP_FREE_IDLE_ERR_FORBIDDEN = "فقط مدیر می‌تواند این را عوض کند.";
const KIOSK_OP_FREE_IDLE_ERR_INVALID = "یک عدد کامل از ۱ تا ۲۴۰ وارد کنید.";

function kioskOpFreeIdleErrorMessage(code, message) {
  if (code === "free_idle_forbidden") return KIOSK_OP_FREE_IDLE_ERR_FORBIDDEN;
  if (code === "free_idle_invalid") return KIOSK_OP_FREE_IDLE_ERR_INVALID;
  if (typeof message === "string" && message.length > 0 && !message.startsWith("mgr.")) return message;
  return "ذخیره نشد. دوباره امتحان کنید.";
}

function kioskOpShowMgrFreeIdleErr(text) {
  const el = document.getElementById("mgrFreeIdleErr");
  if (!el) return;
  if (!text) {
    el.textContent = "";
    el.classList.add("hidden");
    return;
  }
  el.textContent = text;
  el.classList.remove("hidden");
}

async function kioskOpSaveFreeIdleMinutes() {
  kioskOpShowMgrFreeIdleErr("");
  const raw = (document.getElementById("mgrFreeIdleMinutes").value || "").replace(/[۰-۹]/g, (c) =>
    String("۰۱۲۳۴۵۶۷۸۹".indexOf(c))
  );
  if (!raw.trim()) {
    kioskOpShowMgrFreeIdleErr("تعداد دقیقه را وارد کنید.");
    return;
  }
  const minutes = Number(raw);
  if (!Number.isInteger(minutes) || minutes < 1 || minutes > 240) {
    kioskOpShowMgrFreeIdleErr(KIOSK_OP_FREE_IDLE_ERR_INVALID);
    return;
  }
  try {
    const res = await fetch("/api/operator/shift/settings/kiosk-free-idle", {
      method: "PUT",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ kioskFreeUseIdleMinutes: minutes }),
    });
    const text = await res.text();
    if (!res.ok) {
      let code;
      let message;
      try {
        const j = JSON.parse(text);
        code = j.code;
        message = j.message;
      } catch (_) {}
      kioskOpShowMgrFreeIdleErr(kioskOpFreeIdleErrorMessage(code, message));
      return;
    }
    kioskOpShowMgrFreeIdleErr("");
    const saved = document.getElementById("mgrFreeIdleSaved");
    if (saved) {
      saved.textContent = "ذخیره شد.";
      saved.classList.remove("hidden");
      window.setTimeout(() => saved.classList.add("hidden"), 3000);
    }
  } catch (_) {
    kioskOpShowMgrFreeIdleErr("ذخیره نشد. دوباره امتحان کنید.");
  }
}
function kioskOpFormatElapsed(startedAtUtc) {
  const start = new Date(startedAtUtc).getTime();
  const sec = Math.max(0, Math.floor((Date.now() - start) / 1000));
  return kioskOpFormatDurationSeconds(sec);
}

function kioskOpFormatElapsedBetween(startedAtUtc, endUtc) {
  const start = new Date(startedAtUtc).getTime();
  const end = new Date(endUtc).getTime();
  const sec = Math.max(0, Math.floor((end - start) / 1000));
  return kioskOpFormatDurationSeconds(sec);
}

function kioskOpFormatDurationSeconds(totalSec) {
  const m = Math.floor(totalSec / 60);
  const h = Math.floor(m / 60);
  const mm = String(m % 60).padStart(2, "0");
  const hh = String(h).padStart(2, "0");
  return `${hh}:${mm}`;
}

function kioskOpFormatDurationPersian(totalSec) {
  if (totalSec < 60) return "کمتر از ۱ دقیقه";
  const m = Math.floor(totalSec / 60);
  const h = Math.floor(m / 60);
  const rem = m % 60;
  if (h > 0) return `${h} ساعت و ${rem} دقیقه`;
  return `${m} دقیقه`;
}

function kioskOpFreeUseReasonLabel(r) {
  if (r.endedAtUtc) {
    if (r.endReason === "manual") return "دستی";
    if (r.endReason === "auto_idle") return "خودکار";
    if (r.endReason === "restart") return "خاموش/ری‌استارت";
    return r.endReason || "—";
  }
  if (r.noContact) return "بی‌ارتباط";
  return "در جریان";
}

function kioskOpRenderFreeUseReport(body) {
  const note =
    '<p class="muted">این استفاده‌ها رایگان‌اند و در درآمد و جمع دریافتی حساب نمی‌شوند.</p>';
  const totalDur = kioskOpFormatDurationPersian(body.totalDurationSeconds || 0);
  let summary = `<p>${body.count} مورد — مجموع مدت: ${totalDur}</p>`;
  if (body.openLiveCount > 0) {
    summary += `<p class="muted">(${body.openLiveCount} مورد هنوز باز است و تا همین حالا حساب شده است.)</p>`;
  }
  if (body.noContactCount > 0) {
    summary += `<p class="muted">(${body.noContactCount} مورد بی‌ارتباط است و تا آخرین ارتباط حساب شده است.)</p>`;
  }
  const restartNote = body.hasRestartEnd
    ? '<p class="muted">برای «خاموش/ری‌استارت»، زمان پایان آخرین زمان فعالیت ثبت‌شدهٔ همان سیستم است.</p>'
    : "";
  const noContactNote =
    (body.noContactCount || 0) > 0
      ? '<p class="muted">برای «بی‌ارتباط»، مدت تا آخرین ارتباط سیستم با سرور حساب شده است.</p>'
      : "";
  const rows = (body.rows || []).map((r) => {
    let duration = kioskOpFormatDurationPersian(r.durationSeconds || 0);
    if (!r.endedAtUtc && r.noContact) duration = `${duration} تا آخرین ارتباط`;
    else if (!r.endedAtUtc) duration = `${duration} تا الان`;
    return [
      r.stationId,
      r.actorRole === "manager" ? "مدیر کیوسک" : "اپراتور کیوسک",
      r.startedAtUtc,
      r.endedAtUtc || "—",
      duration,
      kioskOpFreeUseReasonLabel(r),
    ];
  });
  return (
    `<h3>استفادهٔ رایگان کیوسک</h3>${note}${summary}${restartNote}${noContactNote}` +
    renderReportsTable(
      "استفادهٔ رایگان کیوسک",
      ["PC", "اپراتور کیوسک", "شروع", "پایان", "مدت", "علت پایان"],
      rows.length ? rows : [["—", "—", "—", "—", "—", "—"]]
    )
  );
}

bindClick("freeUseReportBtn", async () => {
  const from = await jalaliToGregorian(
    Number(document.getElementById("usageFromJy").value),
    Number(document.getElementById("usageFromJm").value),
    Number(document.getElementById("usageFromJd").value)
  );
  const to = await jalaliToGregorian(
    Number(document.getElementById("usageToJy").value),
    Number(document.getElementById("usageToJm").value),
    Number(document.getElementById("usageToJd").value)
  );
  const range = gregorianDayRangeUtc(from);
  const rangeTo = gregorianDayRangeUtc(to);
  const body = await api(
    `/api/operator/reports/free-use?fromUtc=${encodeURIComponent(range.fromUtc)}&toUtc=${encodeURIComponent(rangeTo.toUtc)}`
  );
  document.getElementById("reportsOut").innerHTML = kioskOpRenderFreeUseReport(body);
});

bindClick("mgrFreeIdleSaveBtn", async () => {
  await kioskOpSaveFreeIdleMinutes();
});

const mgrFreeIdleInput = document.getElementById("mgrFreeIdleMinutes");
if (mgrFreeIdleInput) {
  mgrFreeIdleInput.addEventListener("input", () => kioskOpShowMgrFreeIdleErr(""));
}
// --- end K-OP ---
// --- PC internet (operator panel) ---
function pcInternetFormatToman(n) {
  if (n == null) return "—";
  const digits = "۰۱۲۳۴۵۶۷۸۹";
  return String(n)
    .replace(/\B(?=(\d{3})+(?!\d))/g, "٬")
    .replace(/[0-9]/g, (d) => digits[d]);
}

const PC_INTERNET_ERROR_MESSAGES = {
  firewall_not_configured: "فایروال این PC تنظیم نشده است",
  firewall_service_stopped: "سرویس فایروال ویندوز خاموش است",
  verify_mismatch: "تغییر فایروال تأیید نشد",
  powershell_error: "اجرای دستور فایروال خطا داد",
  rejected_signature: "امضای دستور معتبر نبود",
  rejected_station: "دستور برای این PC نبود",
  rejected_stale: "دستور قدیمی بود و رد شد",
};

function pcInternetErrorMessage(code) {
  if (!code) return "";
  const base = String(code).includes(":") ? String(code).split(":").pop() : code;
  return PC_INTERNET_ERROR_MESSAGES[base] || "خطای ناشناخته";
}

function pcInternetRenderTileChips(el, t) {
  const gk = t.groupKind ?? "";
  const isPc = gk === "Pc" || gk === "1" || (t.groupId || "").startsWith("pc");
  if (!isPc) return;
  if (!t.sessionId && t.internetPending && t.internetDesiredOn) {
    el.appendChild(pcInternetChip("وصل اینترنت در صف"));
    return;
  }
  if (t.status === "Playing" || t.status === "Paused") {
    if (t.internetOn === false) el.appendChild(pcInternetChip("اینترنت قطع"));
    const status = [];
    if (t.internetError) status.push({ p: 8, text: "اعمال نشد" });
    if (!t.kioskConnected && t.internetPending) status.push({ p: 7, text: "دستور در صف" });
    else if (t.internetPending) status.push({ p: 5, text: "در حال اعمال…" });
    if (!t.kioskConnected) status.push({ p: 6, text: "قطع از سرور" });
    status.sort((a, b) => b.p - a.p);
    const seen = new Set();
    for (const s of status) {
      if (seen.has(s.text)) continue;
      seen.add(s.text);
      el.appendChild(pcInternetChip(s.text));
      if (seen.size >= 2) break;
    }
  }
}

function pcInternetChip(text) {
  const span = document.createElement("span");
  span.className = "pc-inet-chip";
  span.textContent = text;
  return span;
}

function pcInternetRefreshSessionUi(tile) {
  const btn = document.getElementById("pcInternetToggleBtn");
  const hint = document.getElementById("pcInternetHint");
  if (!btn || !hint) return;
  const gk = tile?.groupKind ?? "";
  const isPc = gk === "Pc" || gk === "1" || (tile?.groupId || "").startsWith("pc");
  const playing = tile && (tile.status === "Playing" || tile.status === "Paused");
  const hideSection =
    !isPc || !playing || tile.status === "Waiting for payment" || tile.status === "Manual settle";
  btn.classList.toggle("hidden", hideSection);
  hint.classList.toggle("hidden", hideSection);
  if (hideSection) {
    btn.onclick = null;
    hint.textContent = "";
    return;
  }
  const wantOn = tile.internetOn !== true;
  btn.textContent = wantOn ? "وصل اینترنت" : "قطع اینترنت";
  let hintText = "";
  if (!tile.offlineRateAvailable) hintText = "نرخ آفلاین این گروه وارد نشده است.";
  else if (tile.snapshotOfflineRatesMissing) hintText = "این جلسه قبل از ثبت نرخ آفلاین شروع شده است.";
  else if (tile.internetError)
    hintText = `PC نتوانست اینترنت را تغییر دهد: ${pcInternetErrorMessage(tile.internetError)}`;
  else if (!tile.kioskConnected && tile.internetPending)
    hintText =
      "دستور در صف است و وقتی PC وصل شد اعمال می‌شود. نرخ از لحظهٔ زدن کلید عوض شده است.";
  else if (!tile.kioskConnected) hintText = "این PC به سرور وصل نیست";
  hint.textContent = hintText;
  btn.disabled = !tile.internetToggleAllowed;
  btn.onclick = async () => {
    try {
      await pcInternetConfirmToggle(tile, wantOn);
    } catch (e) {
      if (e?.code === "stale_version") {
        await refreshGrid();
        const fresh = lastGridTiles.find((x) => x.id === tile.id);
        if (fresh) {
          selectedTile = fresh;
          pcInternetRefreshSessionUi(fresh);
        }
      }
    }
  };
}

async function pcInternetConfirmToggle(tile, turnOn) {
  const modeWord = turnOn ? "آنلاین" : "آفلاین";
  const bandWord = tile.nextBand === "night" ? "شب" : "روز";
  const title = `${turnOn ? "وصل" : "قطع"} اینترنت \u2066${tile.id}\u2069؟`;
  const rate = pcInternetFormatToman(tile.nextHourlyToman);
  let body = `از همین لحظه نرخ می‌شود ${rate} تومان در ساعت (${modeWord} ${bandWord}).`;
  if (!tile.kioskConnected) body += "\n\nاین PC الان به سرور وصل نیست؛ دستور در صف می‌ماند.";
  const confirmLabel = turnOn ? "وصل اینترنت" : "قطع اینترنت";
  const sessionId = tile.sessionId;
  const version = tile.rowVersion ?? 0;
  await cpConfirm({
    title,
    body,
    confirmLabel,
    cancelLabel: "انصراف",
    tone: "danger",
    onConfirm: async () => {
      const commandId = newCommandId();
      try {
        await api(`/api/operator/sessions/${sessionId}/internet`, {
          method: "POST",
          suppressError: true,
          body: JSON.stringify({
            on: turnOn,
            expectedVersion: version,
            commandId,
          }),
        });
      } catch (e) {
        if (e?.code === "stale_version") {
          await refreshGrid();
          const staleFresh = lastGridTiles.find((x) => x.id === tile.id);
          if (staleFresh && selectedTile?.id === tile.id) {
            selectedTile = staleFresh;
            pcInternetRefreshSessionUi(staleFresh);
          }
          if (typeof cpLayer !== "undefined" && cpLayer.closeAll) cpLayer.closeAll();
          return;
        }
        throw e;
      }
      await refreshGrid();
      const fresh = lastGridTiles.find((x) => x.id === tile.id);
      if (fresh && selectedTile?.id === tile.id) {
        selectedTile = fresh;
        pcInternetRefreshSessionUi(fresh);
      }
    },
  });
}

function pcInternetRefreshManagerRatesUi(isMgr) {
  document.getElementById("mgrPcRatesBtn")?.classList.toggle("hidden", !isMgr);
  if (!isMgr) {
    document.getElementById("pcRatesPanel")?.classList.add("hidden");
  }
}

function pcEnsurePcRatesPanel() {
  const panel = document.getElementById("pcRatesPanel");
  if (!panel) return null;
  document.getElementById("mgrPcRatesBtn")?.addEventListener("click", () => {
    panel.classList.toggle("hidden");
    pcLoadPcRates().catch(() => {});
  });
  return panel;
}

async function pcLoadPcRates() {
  const host = document.getElementById("pcRatesTables");
  const err = document.getElementById("pcRatesError");
  if (!host) return;
  err.textContent = "";
  host.replaceChildren();
  let groups;
  try {
    groups = await api("/api/operator/pc-rates");
  } catch (e) {
    err.textContent = String(e.message || e);
    return;
  }
  for (const g of groups) {
    const wrap = document.createElement("div");
    wrap.className = "pc-rates-group";
    wrap.innerHTML = `<h4>${g.name || `گروه ${g.groupId}`}</h4>
      <label>آنلاین روز <input data-g="${g.groupId}" data-f="onlineDay" value="${g.onlineDay ?? ""}"/></label>
      <label>آنلاین شب <input data-g="${g.groupId}" data-f="onlineNight" value="${g.onlineNight ?? ""}"/></label>
      <label>آفلاین روز <input data-g="${g.groupId}" data-f="offlineDay" value="${g.offlineDay ?? ""}"/></label>
      <label>آفلاین شب <input data-g="${g.groupId}" data-f="offlineNight" value="${g.offlineNight ?? ""}"/></label>
      <button type="button">ذخیره</button>`;
    wrap.querySelector("button").onclick = () => pcSavePcRates(g.groupId, wrap, err);
    host.appendChild(wrap);
  }
}

async function pcSavePcRates(groupId, wrap, errEl) {
  const read = (f) => {
    const el = wrap.querySelector(`input[data-f="${f}"]`);
    const t = (el?.value || "").trim();
    if (t === "") return null;
    const n = ss14ParseTomanInput(t);
    if (n == null) return null;
    return n;
  };
  const readOffline = (f) => {
    const el = wrap.querySelector(`input[data-f="${f}"]`);
    const t = (el?.value || "").trim();
    if (t === "") return { empty: true, value: null };
    const n = ss14ParseTomanInput(t);
    if (n == null) return { empty: false, value: undefined };
    return { empty: false, value: n };
  };
  const onlineDay = read("onlineDay");
  const onlineNight = read("onlineNight");
  const offlineDay = readOffline("offlineDay");
  const offlineNight = readOffline("offlineNight");
  if (onlineDay == null || onlineNight == null) {
    errEl.textContent = "عدد معتبر وارد کنید.";
    return;
  }
  if (offlineDay.value === undefined || offlineNight.value === undefined) {
    errEl.textContent = "عدد معتبر وارد کنید.";
    return;
  }
  const body = { onlineDay, onlineNight, offlineDay: offlineDay.value, offlineNight: offlineNight.value };
  if ((body.offlineDay == null) !== (body.offlineNight == null)) {
    errEl.textContent = "نرخ آفلاین روز و شب را با هم وارد کنید.";
    return;
  }
  errEl.textContent = "";
  try {
    await api(`/api/operator/pc-rates/${encodeURIComponent(groupId)}`, { method: "PUT", body: JSON.stringify(body) });
    document.getElementById("pcRatesSaveMsg").textContent =
      "ذخیره شد. جلسه‌های در حال بازی با نرخ شروع خودشان ادامه می‌دهند.";
  } catch (e) {
    errEl.textContent = String(e.message || e);
  }
}

document.addEventListener("DOMContentLoaded", () => pcEnsurePcRatesPanel());
// --- panel login lock UI ---
const PLL_POLL_MS = 30000;
const PLL_UNLOCK_GONE_MS = 4000;
const PLL_EXPIRE_REFRESH_DELAY_MS = 2000;

let pllLocksRoot = null;
let pllSettingsRoot = null;
let pllListRows = new Map();
let pllUnlockInFlight = new Set();
let pllPollTimer = null;
let pllTickTimer = null;
let pllFetchGen = 0;
let pllStaleBanner = false;
let pllSettingsCache = null;
let pllExpireRefreshTimer = null;

function pllCssEscape(value) {
  if (typeof CSS !== "undefined" && typeof CSS.escape === "function") return CSS.escape(value);
  return String(value).replace(/\\/g, "\\\\").replace(/"/g, '\\"');
}

function pllGetPollIntervalMs() {
  return PLL_POLL_MS;
}

function pllIsMgrRole(role) {
  const r = role || (typeof currentRole !== "undefined" ? currentRole : "");
  return r === "Manager" || r === "Owner";
}

function pllApi(path, options) {
  const fn = globalThis.api || api;
  return fn(path, options);
}

function pllFmtLatnTehranHm(iso) {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return "—";
  const parts = new Intl.DateTimeFormat("en-GB", {
    timeZone: "Asia/Tehran",
    hour: "2-digit",
    minute: "2-digit",
    hour12: false,
  }).formatToParts(d);
  const hh = parts.find((p) => p.type === "hour")?.value ?? "00";
  const mm = parts.find((p) => p.type === "minute")?.value ?? "00";
  const dayParts = new Intl.DateTimeFormat("en-CA", {
    timeZone: "Asia/Tehran",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).formatToParts(new Date());
  const lockDay = new Intl.DateTimeFormat("en-CA", {
    timeZone: "Asia/Tehran",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).format(d);
  const today = `${dayParts.find((p) => p.type === "year")?.value}-${dayParts.find((p) => p.type === "month")?.value}-${dayParts.find((p) => p.type === "day")?.value}`;
  if (lockDay === today) return `${hh}:${mm}`;
  const j = new Intl.DateTimeFormat("fa-IR-u-ca-persian-nu-latn", {
    timeZone: "Asia/Tehran",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hour12: false,
  }).format(d);
  return j.replace(",", "");
}

function pllFmtRemaining(sec) {
  const s = Math.max(0, Math.floor(sec));
  const h = Math.floor(s / 3600);
  const m = Math.floor((s % 3600) / 60);
  const r = s % 60;
  const mm = String(m).padStart(2, "0");
  const ss = String(r).padStart(2, "0");
  if (h > 0) return `${h}:${mm}:${ss}`;
  return `${mm}:${ss}`;
}

function pllFmtUpdatedAt(date) {
  return new Intl.DateTimeFormat("en-GB", {
    timeZone: "Asia/Tehran",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    hour12: false,
  }).format(date);
}

function pllEnsureUi() {
  const mgr = document.getElementById("managerPanel");
  const cafe = document.getElementById("cafeSettings");
  if (!mgr || !cafe) return;

  if (!document.getElementById("pllIpLocksSection")) {
    const section = document.createElement("div");
    section.id = "pllIpLocksSection";
    section.dir = "rtl";
    section.innerHTML = "";
    const header = document.createElement("div");
    header.className = "pll-section-header";
    const title = document.createElement("h3");
    title.id = "pllIpLocksTitle";
    title.tabIndex = -1;
    title.textContent = "قفل‌های IP";
    const refreshBtn = document.createElement("button");
    refreshBtn.type = "button";
    refreshBtn.id = "pllRefreshBtn";
    refreshBtn.textContent = "تازه‌سازی";
    refreshBtn.addEventListener("click", () => pllLoadList({ manual: true }));
    header.appendChild(title);
    header.appendChild(refreshBtn);
    const body = document.createElement("p");
    body.id = "pllBodyHelp";
    body.className = "muted";
    body.textContent =
      "دستگاه‌هایی که به‌خاطر رمز اشتباه زیاد نمی‌توانند وارد پنل شوند. باز کردن قفل در گزارش ثبت می‌شود.";
    const rule = document.createElement("p");
    rule.id = "pllRuleLine";
    rule.className = "muted";
    rule.hidden = true;
    const ruleLink = document.createElement("button");
    ruleLink.type = "button";
    ruleLink.id = "pllRuleLink";
    ruleLink.textContent = "تغییر در تنظیمات کافه";
    ruleLink.addEventListener("click", () => {
      document.getElementById("pllIpSettingsSection")?.scrollIntoView?.({ behavior: "smooth" });
      document.getElementById("pllWrongLimit")?.focus?.();
    });
    const updated = document.createElement("p");
    updated.id = "pllUpdatedAt";
    updated.className = "muted";
    updated.hidden = true;
    const stale = document.createElement("p");
    stale.id = "pllStaleBanner";
    stale.className = "muted";
    stale.hidden = true;
    stale.setAttribute("role", "status");
    stale.textContent = "فهرست تازه نشد؛ ممکن است قدیمی باشد.";
    const content = document.createElement("div");
    content.id = "pllLocksContent";
    const sr = document.createElement("span");
    sr.id = "pllSrCount";
    sr.className = "sr-only";
    sr.setAttribute("aria-live", "polite");
    section.appendChild(header);
    section.appendChild(body);
    section.appendChild(rule);
    section.appendChild(ruleLink);
    section.appendChild(updated);
    section.appendChild(stale);
    section.appendChild(content);
    section.appendChild(sr);
    mgr.appendChild(section);
    pllLocksRoot = section;
  }

  if (!document.getElementById("pllIpSettingsSection")) {
    const box = document.createElement("div");
    box.id = "pllIpSettingsSection";
    box.dir = "rtl";
    const title = document.createElement("h3");
    title.id = "pllIpSettingsTitle";
    title.textContent = "قفل IP ورود";
    const help = document.createElement("p");
    help.id = "pllSettingsHelp";
    help.className = "muted";
    help.textContent =
      "اگر از یک دستگاه در بازهٔ شمارش به تعداد مجاز رمز اشتباه زده شود، ورود به پنل از آن دستگاه مدتی بسته می‌شود. قفل حساب‌ها (5 رمز اشتباه) جداست و این‌جا عوض نمی‌شود.";
    const mkField = (id, label, helpText, suffix) => {
      const wrap = document.createElement("div");
      const lab = document.createElement("label");
      lab.htmlFor = id;
      lab.textContent = label;
      const input = document.createElement("input");
      input.id = id;
      input.type = "text";
      input.inputMode = "numeric";
      input.dir = "ltr";
      const h = document.createElement("p");
      h.className = "muted";
      h.textContent = helpText;
      const err = document.createElement("p");
      err.id = id + "Err";
      err.className = "hidden";
      err.setAttribute("role", "alert");
      wrap.appendChild(lab);
      wrap.appendChild(input);
      if (suffix) {
        const suf = document.createElement("span");
        suf.className = "muted";
        suf.textContent = suffix;
        wrap.appendChild(suf);
      }
      wrap.appendChild(h);
      wrap.appendChild(err);
      return wrap;
    };
    box.appendChild(title);
    box.appendChild(help);
    box.appendChild(
      mkField(
        "pllWrongLimit",
        "تعداد رمز اشتباه از یک دستگاه",
        "پیش‌فرض 20. عدد کامل از 1 تا 500.",
        null,
      ),
    );
    box.appendChild(
      mkField(
        "pllFailureWindowMinutes",
        "بازهٔ شمارش",
        "پیش‌فرض 15 دقیقه. فقط رمزهای اشتباهِ همین چند دقیقهٔ اخیر شمرده می‌شوند؛ قدیمی‌تر کنار می‌رود. عدد کامل از 1 تا 1440.",
        "دقیقه",
      ),
    );
    box.appendChild(
      mkField(
        "pllLockMinutes",
        "مدت قفل",
        "پیش‌فرض 15 دقیقه. عدد کامل از 1 تا 1440.",
        "دقیقه",
      ),
    );
    const summary = document.createElement("p");
    summary.id = "pllSettingsSummary";
    summary.className = "muted";
    summary.hidden = true;
    const applyNote = document.createElement("p");
    applyNote.className = "muted";
    applyNote.textContent =
      "مقدار تازه برای قفل‌های بعدی است؛ قفل‌های فعلی با مدت قبلی تمام می‌شوند.";
    const save = document.createElement("button");
    save.type = "button";
    save.id = "pllSettingsSaveBtn";
    save.textContent = "ذخیره";
    save.addEventListener("click", () => pllSaveSettings());
    const formErr = document.createElement("p");
    formErr.id = "pllSettingsFormErr";
    formErr.className = "hidden";
    formErr.setAttribute("role", "alert");
    const saved = document.createElement("p");
    saved.id = "pllSettingsSaved";
    saved.className = "muted hidden";
    const retry = document.createElement("button");
    retry.type = "button";
    retry.id = "pllSettingsRetryBtn";
    retry.textContent = "تلاش دوباره";
    retry.hidden = true;
    retry.addEventListener("click", () => pllLoadSettings());
    box.appendChild(summary);
    box.appendChild(applyNote);
    box.appendChild(save);
    box.appendChild(formErr);
    box.appendChild(saved);
    box.appendChild(retry);
    cafe.appendChild(box);
    pllSettingsRoot = box;
    ["pllWrongLimit", "pllFailureWindowMinutes", "pllLockMinutes"].forEach((id) => {
      document.getElementById(id)?.addEventListener("input", () => pllUpdateSettingsSummary());
    });
  }
}

function pllDestroyUi() {
  document.getElementById("pllIpLocksSection")?.remove();
  document.getElementById("pllIpSettingsSection")?.remove();
  pllLocksRoot = null;
  pllSettingsRoot = null;
  pllListRows = new Map();
  pllStopTimers();
}

function pllStopTimers() {
  if (pllPollTimer) {
    clearInterval(pllPollTimer);
    pllPollTimer = null;
  }
  if (pllTickTimer) {
    clearInterval(pllTickTimer);
    pllTickTimer = null;
  }
  if (pllExpireRefreshTimer) {
    clearTimeout(pllExpireRefreshTimer);
    pllExpireRefreshTimer = null;
  }
}

function pllStartTimers() {
  pllStopTimers();
  pllPollTimer = setInterval(() => {
    if (document.hidden) return;
    if (pllUnlockInFlight.size > 0) return;
    if (!document.getElementById("pllIpLocksSection")) return;
    pllLoadList({ background: true });
  }, pllGetPollIntervalMs());
  pllTickTimer = setInterval(() => pllTickCountdowns(), 1000);
  if (typeof pllPollTimer?.unref === "function") pllPollTimer.unref();
  if (typeof pllTickTimer?.unref === "function") pllTickTimer.unref();
}

function pllRefreshForRole(role) {
  const r = role || (typeof currentRole !== "undefined" ? currentRole : "");
  if (!pllIsMgrRole(r)) {
    pllDestroyUi();
    return;
  }
  pllEnsureUi();
  pllStartTimers();
  pllLoadList({ initial: true });
  pllLoadSettings();
}

function pllRemainingOf(row) {
  const elapsed = (performance.now() - row._fetchedAt) / 1000;
  return Math.max(0, row.retryAfterSeconds - elapsed);
}

function pllTickCountdowns() {
  if (document.hidden) return;
  let hitZero = false;
  for (const [ip, row] of pllListRows) {
    if (row._unlockedFlash) continue;
    const rem = pllRemainingOf(row);
    const el = document.querySelector(`[data-pll-remaining="${pllCssEscape(ip)}"]`);
    if (el) el.textContent = pllFmtRemaining(rem);
    if (rem <= 0 && !row._expiredUi) {
      row._expiredUi = true;
      hitZero = true;
      const btn = document.querySelector(`[data-pll-unlock="${pllCssEscape(ip)}"]`);
      if (btn) {
        const badge = document.createElement("span");
        badge.textContent = "باز شد";
        btn.replaceWith(badge);
      }
    }
  }
  if (hitZero && !pllExpireRefreshTimer) {
    pllExpireRefreshTimer = setTimeout(() => {
      pllExpireRefreshTimer = null;
      pllLoadList({ background: true });
    }, PLL_EXPIRE_REFRESH_DELAY_MS);
    if (typeof pllExpireRefreshTimer?.unref === "function") pllExpireRefreshTimer.unref();
  }
}

function pllRenderRuleLine(settings) {
  const rule = document.getElementById("pllRuleLine");
  if (!rule) return;
  if (!settings) {
    rule.hidden = true;
    return;
  }
  rule.hidden = false;
  rule.textContent = `قاعدهٔ فعلی: \u2068${settings.wrongLimit}\u2069 رمز اشتباه در \u2068${settings.failureWindowMinutes}\u2069 دقیقه ← \u2068${settings.lockMinutes}\u2069 دقیقه قفل.`;
}

async function pllLoadSettings() {
  const retry = document.getElementById("pllSettingsRetryBtn");
  const formErr = document.getElementById("pllSettingsFormErr");
  try {
    const s = await pllApi("/api/operator/panel-login-lock/ip-settings", {
      background: true,
      suppressError: true,
    });
    pllSettingsCache = s;
    document.getElementById("pllWrongLimit").value = String(s.wrongLimit);
    document.getElementById("pllFailureWindowMinutes").value = String(s.failureWindowMinutes);
    document.getElementById("pllLockMinutes").value = String(s.lockMinutes);
    if (retry) retry.hidden = true;
    if (formErr) {
      formErr.textContent = "";
      formErr.classList.add("hidden");
    }
    pllRenderRuleLine(s);
    pllUpdateSettingsSummary();
  } catch (e) {
    pllSettingsCache = null;
    pllRenderRuleLine(null);
    if (formErr) {
      formErr.textContent =
        e && e.message && /network|fetch|Failed to fetch/i.test(String(e.message))
          ? "سرور در دسترس نیست. اتصال را بررسی کنید."
          : "تنظیم قفل IP خوانده نشد.";
      formErr.classList.remove("hidden");
    }
    if (retry) retry.hidden = false;
  }
}

function pllParseIntField(raw) {
  const mapped = String(raw ?? "")
    .trim()
    .replace(/[۰-۹]/g, (d) => "۰۱۲۳۴۵۶۷۸۹".indexOf(d))
    .replace(/[٠-٩]/g, (d) => "٠١٢٣٤٥٦٧٨٩".indexOf(d));
  if (mapped === "") return { empty: true };
  if (!/^\d+$/.test(mapped)) return { bad: true };
  if (mapped.length > 15) return { tooLong: true };
  return { value: Number(mapped) };
}

function pllUpdateSettingsSummary() {
  const summary = document.getElementById("pllSettingsSummary");
  if (!summary) return;
  const a = pllParseIntField(document.getElementById("pllWrongLimit")?.value);
  const b = pllParseIntField(document.getElementById("pllFailureWindowMinutes")?.value);
  const c = pllParseIntField(document.getElementById("pllLockMinutes")?.value);
  if (a.value == null || b.value == null || c.value == null) {
    summary.hidden = true;
    return;
  }
  if (a.value < 1 || a.value > 500 || b.value < 1 || b.value > 1440 || c.value < 1 || c.value > 1440) {
    summary.hidden = true;
    return;
  }
  summary.hidden = false;
  summary.textContent = `با \u2068${a.value}\u2069 رمز اشتباه از یک دستگاه در \u2068${b.value}\u2069 دقیقه، ورود از آن دستگاه \u2068${c.value}\u2069 دقیقه بسته می‌شود.`;
}

function pllFieldError(id, text) {
  const el = document.getElementById(id + "Err");
  if (!el) return;
  el.textContent = text || "";
  el.classList.toggle("hidden", !text);
}

async function pllSaveSettings() {
  ["pllWrongLimit", "pllFailureWindowMinutes", "pllLockMinutes"].forEach((id) => pllFieldError(id, ""));
  const formErr = document.getElementById("pllSettingsFormErr");
  if (formErr) {
    formErr.textContent = "";
    formErr.classList.add("hidden");
  }
  const fields = [
    { id: "pllWrongLimit", min: 1, max: 500 },
    { id: "pllFailureWindowMinutes", min: 1, max: 1440 },
    { id: "pllLockMinutes", min: 1, max: 1440 },
  ];
  const values = {};
  for (const f of fields) {
    const parsed = pllParseIntField(document.getElementById(f.id)?.value);
    if (parsed.empty) {
      pllFieldError(f.id, "عدد را وارد کنید.");
      return;
    }
    if (parsed.bad) {
      pllFieldError(f.id, "عدد درست نیست؛ فقط رقم بنویسید.");
      return;
    }
    if (parsed.tooLong) {
      pllFieldError(f.id, "عدد نباید بیشتر از ۱۵ رقم باشد.");
      return;
    }
    if (parsed.value < f.min || parsed.value > f.max) {
      pllFieldError(f.id, `عدد باید از \u2068${f.min}\u2069 تا \u2068${f.max}\u2069 باشد.`);
      return;
    }
    values[f.id] = parsed.value;
  }
  const body = {
    wrongLimit: values.pllWrongLimit,
    failureWindowMinutes: values.pllFailureWindowMinutes,
    lockMinutes: values.pllLockMinutes,
  };
  const saveBtn = document.getElementById("pllSettingsSaveBtn");
  if (saveBtn) {
    saveBtn.disabled = true;
    saveBtn.textContent = "…";
  }
  try {
    const saved = await pllApi("/api/operator/panel-login-lock/ip-settings", {
      method: "PUT",
      body: JSON.stringify(body),
      suppressError: true,
    });
    document.getElementById("pllWrongLimit").value = String(saved.wrongLimit);
    document.getElementById("pllFailureWindowMinutes").value = String(saved.failureWindowMinutes);
    document.getElementById("pllLockMinutes").value = String(saved.lockMinutes);
    pllSettingsCache = saved;
    pllRenderRuleLine(saved);
    pllUpdateSettingsSummary();
    const toast = document.getElementById("pllSettingsSaved");
    if (toast) {
      toast.textContent = "تنظیم قفل IP ذخیره شد.";
      toast.classList.remove("hidden");
    }
  } catch (e) {
    if (e && e.status === 400) {
      for (const f of fields) {
        const v = values[f.id];
        if (v < f.min || v > f.max) {
          pllFieldError(f.id, `عدد باید از \u2068${f.min}\u2069 تا \u2068${f.max}\u2069 باشد.`);
          break;
        }
      }
    } else if (e && e.status === 403) {
      if (formErr) {
        formErr.textContent = "شما اجازهٔ این کار را ندارید.";
        formErr.classList.remove("hidden");
      }
    } else if (formErr) {
      formErr.textContent =
        e && /network|fetch|Failed to fetch/i.test(String(e.message || e))
          ? "سرور در دسترس نیست. اتصال را بررسی کنید."
          : "کار انجام نشد. دوباره تلاش کنید.";
      formErr.classList.remove("hidden");
    }
  } finally {
    if (saveBtn) {
      saveBtn.disabled = false;
      saveBtn.textContent = "ذخیره";
    }
  }
}

function pllRenderList() {
  const content = document.getElementById("pllLocksContent");
  if (!content) return;
  content.textContent = "";
  const rows = [...pllListRows.values()].filter((r) => !r._removeAfterFlash || r._unlockedFlash);
  if (rows.length === 0) {
    const empty = document.createElement("div");
    empty.id = "pllEmptyState";
    const et = document.createElement("p");
    et.id = "pllEmptyTitle";
    et.textContent = "هیچ IP قفل‌شده‌ای نیست.";
    const eb = document.createElement("p");
    eb.className = "muted";
    eb.textContent = "اگر از دستگاهی رمز اشتباه زیاد زده شود، این‌جا می‌آید.";
    empty.appendChild(et);
    empty.appendChild(eb);
    content.appendChild(empty);
    return;
  }

  const table = document.createElement("table");
  table.id = "pllLocksTable";
  const caption = document.createElement("caption");
  caption.className = "sr-only";
  caption.textContent = "قفل‌های IP";
  table.appendChild(caption);
  const thead = document.createElement("thead");
  const hr = document.createElement("tr");
  for (const h of ["IP", "پایان قفل", "زمان مانده", "تلاش اشتباه", ""]) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = h;
    if (!h) th.setAttribute("aria-label", "کار");
    hr.appendChild(th);
  }
  thead.appendChild(hr);
  table.appendChild(thead);
  const tbody = document.createElement("tbody");
  for (const row of rows) {
    const tr = document.createElement("tr");
    tr.setAttribute("data-pll-client-ip", row.clientIp);
    const ipTd = document.createElement("td");
    const bdi = document.createElement("bdi");
    bdi.dir = "ltr";
    bdi.textContent = row.clientIp;
    ipTd.appendChild(bdi);
    if (row.isCurrentClient === true) {
      const badge = document.createElement("span");
      badge.className = "pll-self-badge";
      badge.textContent = "IP شما";
      ipTd.appendChild(document.createTextNode(" "));
      ipTd.appendChild(badge);
    }
    const untilTd = document.createElement("td");
    untilTd.textContent = pllFmtLatnTehranHm(row.lockedUntilUtc);
    const remTd = document.createElement("td");
    remTd.setAttribute("data-pll-remaining", row.clientIp);
    remTd.setAttribute("role", "timer");
    remTd.setAttribute("aria-live", "off");
    remTd.textContent = row._unlockedFlash ? "—" : pllFmtRemaining(pllRemainingOf(row));
    const failTd = document.createElement("td");
    failTd.textContent = String(row.failureCount);
    const actTd = document.createElement("td");
    if (row._unlockedFlash) {
      const ok = document.createElement("p");
      ok.setAttribute("role", "status");
      ok.setAttribute("aria-live", "polite");
      ok.textContent = "قفل این دستگاه باز شد.";
      actTd.appendChild(ok);
    } else if (row._expiredUi) {
      const badge = document.createElement("span");
      badge.textContent = "باز شد";
      actTd.appendChild(badge);
    } else {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.textContent = "باز کردن قفل";
      btn.setAttribute("data-pll-unlock", row.clientIp);
      btn.setAttribute("aria-label", `باز کردن قفل \u2068${row.clientIp}\u2069`);
      btn.addEventListener("click", () => pllUnlock(row.clientIp));
      actTd.appendChild(btn);
    }
    tr.appendChild(ipTd);
    tr.appendChild(untilTd);
    tr.appendChild(remTd);
    tr.appendChild(failTd);
    tr.appendChild(actTd);
    tbody.appendChild(tr);
    if (row._rowError) {
      const er = document.createElement("tr");
      const td = document.createElement("td");
      td.colSpan = 5;
      td.setAttribute("role", "alert");
      td.textContent = row._rowError;
      er.appendChild(td);
      tbody.appendChild(er);
    }
  }
  table.appendChild(tbody);
  content.appendChild(table);
  const sr = document.getElementById("pllSrCount");
  if (sr) sr.textContent = `\u2068${rows.length}\u2069 دستگاه قفل‌شده`;
}

async function pllUnlock(clientIp) {
  if (pllUnlockInFlight.has(clientIp)) return;
  const row = pllListRows.get(clientIp);
  if (!row) return;
  pllUnlockInFlight.add(clientIp);
  const btn = document.querySelector(`[data-pll-unlock="${pllCssEscape(clientIp)}"]`);
  if (btn) {
    btn.disabled = true;
    btn.setAttribute("aria-busy", "true");
    btn.textContent = "در حال باز کردن…";
  }
  const refreshBtn = document.getElementById("pllRefreshBtn");
  if (refreshBtn) refreshBtn.disabled = true;
  try {
    await pllApi("/api/operator/panel-login-lock/client-ips/unlock", {
      method: "POST",
      body: JSON.stringify({ clientIp }),
      suppressError: true,
    });
    row._unlockedFlash = true;
    row._rowError = null;
    pllRenderList();
    setTimeout(() => {
      pllListRows.delete(clientIp);
      pllRenderList();
    }, PLL_UNLOCK_GONE_MS);
  } catch (e) {
    if (e && e.status === 403) {
      pllShowForbidden();
    } else {
      row._rowError =
        e && /network|fetch|Failed to fetch/i.test(String(e.message || e))
          ? "سرور در دسترس نیست. اتصال را بررسی کنید."
          : "کار انجام نشد. دوباره تلاش کنید.";
      pllRenderList();
    }
  } finally {
    pllUnlockInFlight.delete(clientIp);
    if (refreshBtn) refreshBtn.disabled = pllUnlockInFlight.size > 0;
  }
}

function pllShowForbidden() {
  const content = document.getElementById("pllLocksContent");
  if (!content) return;
  pllStopTimers();
  content.textContent = "";
  const p = document.createElement("p");
  p.setAttribute("role", "alert");
  p.textContent = "شما اجازهٔ این کار را ندارید.";
  content.appendChild(p);
  document.getElementById("pllRefreshBtn")?.remove();
}

async function pllLoadList({ initial = false, manual = false, background = false } = {}) {
  const content = document.getElementById("pllLocksContent");
  const refreshBtn = document.getElementById("pllRefreshBtn");
  const stale = document.getElementById("pllStaleBanner");
  if (!content) return;
  if (pllUnlockInFlight.size > 0 && !initial) return;
  const gen = ++pllFetchGen;
  if (initial && pllListRows.size === 0) {
    content.textContent = "";
    const loading = document.createElement("p");
    loading.className = "muted";
    loading.textContent = "در حال خواندن…";
    content.appendChild(loading);
    if (refreshBtn) refreshBtn.disabled = true;
  }
  if (manual && refreshBtn) {
    refreshBtn.setAttribute("aria-busy", "true");
    refreshBtn.textContent = "…";
  }
  try {
    const rows = (await pllApi("/api/operator/panel-login-lock/client-ips", {
      background: background || !initial,
      suppressError: true,
    })) || [];
    if (gen !== pllFetchGen) return;
    const now = performance.now();
    const next = new Map();
    for (const r of rows) {
      const prev = pllListRows.get(r.clientIp);
      next.set(r.clientIp, {
        clientIp: r.clientIp,
        failureCount: r.failureCount,
        lockedUntilUtc: r.lockedUntilUtc,
        retryAfterSeconds: r.retryAfterSeconds,
        isCurrentClient: r.isCurrentClient === true,
        _fetchedAt: now,
        _unlockedFlash: prev?._unlockedFlash || false,
        _rowError: null,
        _expiredUi: false,
      });
    }
    for (const [ip, prev] of pllListRows) {
      if (prev._unlockedFlash && !next.has(ip)) next.set(ip, prev);
    }
    pllListRows = next;
    pllStaleBanner = false;
    if (stale) stale.hidden = true;
    const updated = document.getElementById("pllUpdatedAt");
    if (updated) {
      updated.hidden = false;
      updated.textContent = `به‌روز شده: \u2068${pllFmtUpdatedAt(new Date())}\u2069`;
    }
    pllRenderList();
  } catch (e) {
    if (gen !== pllFetchGen) return;
    if (e && e.status === 403) {
      pllShowForbidden();
      return;
    }
    if (pllListRows.size > 0) {
      pllStaleBanner = true;
      if (stale) stale.hidden = false;
    } else {
      content.textContent = "";
      const err = document.createElement("p");
      err.setAttribute("role", "alert");
      err.textContent =
        e && /network|fetch|Failed to fetch/i.test(String(e.message || e))
          ? "سرور در دسترس نیست. اتصال را بررسی کنید."
          : "فهرست قفل‌ها خوانده نشد.";
      const retry = document.createElement("button");
      retry.type = "button";
      retry.textContent = "تلاش دوباره";
      retry.addEventListener("click", () => pllLoadList({ initial: true }));
      content.appendChild(err);
      content.appendChild(retry);
    }
  } finally {
    if (refreshBtn) {
      refreshBtn.disabled = pllUnlockInFlight.size > 0;
      refreshBtn.removeAttribute("aria-busy");
      refreshBtn.textContent = "تازه‌سازی";
    }
  }
}

if (typeof window !== "undefined") {
  window.pllEnsureUi = pllEnsureUi;
  window.pllRefreshForRole = pllRefreshForRole;
  window.pllGetPollIntervalMs = pllGetPollIntervalMs;
  window.pllLoadList = pllLoadList;
  window.pllUnlock = pllUnlock;
}
// --- end panel login lock UI ---

// --- kiosk passwords UI ---
var kioskpwRoot = null;
var kioskpwStatus = null;
var kioskpwGetGen = 0;
var kioskpwPutInFlight = Object.create(null);
var kioskpwMountedOnce = false;

var KIOSKPW_COPY = {
  title: "رمزهای کیوسک",
  body: "کیوسک‌ها رمز تازه را با اتصال بعدی می‌گیرند.",
  managerTitle: "رمز مدیر کیوسک",
  operatorTitle: "رمز اپراتور کیوسک",
  statusSet: "ساخته شده",
  statusUnset: "هنوز ساخته نشده",
  managerDesc:
    "کیوسک‌ها در راه‌اندازی اول همین رمز را می‌پرسند. منوی مدیر کیوسک هم با همین رمز باز می‌شود.",
  operatorDesc: "منوی اپراتور کیوسک با این رمز باز می‌شود.",
  fieldNew: "رمز تازه",
  fieldHint: "دست‌کم ۶ نویسه؛ فقط حرف لاتین و رقم.",
  fieldRepeat: "تکرار رمز تازه",
  btnCreate: "ساختن رمز",
  btnChange: "عوض کردن رمز",
  btnSaving: "در حال ذخیره…",
  loading: "در حال خواندن…",
  retry: "تلاش دوباره",
  newEmpty: "رمز تازه را وارد کنید.",
  repeatEmpty: "رمز تازه را دوباره وارد کنید.",
  tooShort: "رمز باید دست‌کم ۶ نویسه باشد.",
  charset: "رمز فقط حرف لاتین و رقم می‌پذیرد.",
  mismatch: "دو رمز یکی نیستند.",
  mustDiffer: "رمز مدیر کیوسک و رمز اپراتور کیوسک باید فرق داشته باشند.",
  warnCaps: "کلید ⁨Caps Lock⁩ روشن است.",
  persianLayout: "زبان صفحه‌کلید فارسی است. رمز فقط حرف لاتین و رقم می‌پذیرد.",
  saved: "ذخیره شد. با اتصال بعدی کیوسک اعمال می‌شود.",
  offlinePanel: "سرور در دسترس نیست. اتصال را بررسی کنید.",
  generic: "کار انجام نشد. دوباره تلاش کنید.",
  role: "فقط مدیر می‌تواند رمزهای کیوسک را بسازد یا عوض کند.",
  eyeShow: "نمایش رمز",
  eyeHide: "پنهان کردن رمز",
  timeout: "زمان درخواست تمام شد؛ دوباره تلاش کنید.",
  readFail: "وضعیت رمزها خوانده نشد.",
};

function kioskpwIsMgrRole(role) {
  return role === "Manager" || role === "Owner";
}

function kioskpwText(el, s) {
  if (!el) return;
  el.textContent = s == null ? "" : String(s);
}

function kioskpwIsPersianText(s) {
  return typeof s === "string" && /[\u0600-\u06FF]/.test(s);
}

function kioskpwTimeoutMs() {
  if (typeof window !== "undefined" && window.__pendingActionTimeoutMs != null) {
    return window.__pendingActionTimeoutMs;
  }
  return typeof PENDING_ACTION_TIMEOUT_MS === "number" ? PENDING_ACTION_TIMEOUT_MS : 15000;
}

async function kioskpwWithTimeout(run) {
  var controller = new AbortController();
  var timer = setTimeout(function () {
    controller.abort();
  }, kioskpwTimeoutMs());
  try {
    return await run(controller.signal);
  } finally {
    clearTimeout(timer);
  }
}

async function kioskpwApi(path, options) {
  options = options || {};
  return await api(path, Object.assign({}, options, { suppressError: true }));
}

function kioskpwClassifyError(err, phase) {
  if (!err) {
    return { kind: "generic", message: KIOSKPW_COPY.generic };
  }
  if (err.name === "AbortError") {
    // N3: GET abort → offlinePanel (+ retry at call site); PUT abort → timeout
    if (phase === "get") {
      return { kind: "offline", message: KIOSKPW_COPY.offlinePanel };
    }
    return { kind: "timeout", message: KIOSKPW_COPY.timeout };
  }
  if (err instanceof TypeError || (err.status == null && /network|fetch|Failed to fetch/i.test(String(err.message || err)))) {
    return { kind: "offline", message: KIOSKPW_COPY.offlinePanel };
  }
  if (err.status === 403) {
    return { kind: "forbidden", message: KIOSKPW_COPY.role };
  }
  if (phase === "get") {
    return { kind: "readFail", message: KIOSKPW_COPY.readFail };
  }
  var code = err.code;
  var msg = err.message != null ? String(err.message) : "";
  if (err.status === 400 && code === "kiosk_passwords_must_differ") {
    // Prefer authentic must-differ Persian; operator middleware may remap unknown
    // codes to generic Fallback which is Persian but not the right sentence.
    var mustDifferMsg =
      kioskpwIsPersianText(msg) && msg.indexOf("فرق") >= 0 ? msg : KIOSKPW_COPY.mustDiffer;
    return { kind: "must_differ", message: mustDifferMsg };
  }
  if (err.status === 400) {
    if (kioskpwIsPersianText(msg)) {
      return { kind: "format", message: msg };
    }
    if (typeof console !== "undefined" && console.warn) {
      console.warn("kioskpw format error (non-Persian)", code || "invalid_password");
    }
    return { kind: "format", message: null, revalidate: true };
  }
  if (kioskpwIsPersianText(msg)) {
    return { kind: "generic", message: msg };
  }
  return { kind: "generic", message: KIOSKPW_COPY.generic };
}

function kioskpwClearSecretsIn(el) {
  if (!el) return;
  el.querySelectorAll('input[type="password"], input[type="text"][data-kioskpw-field]').forEach(function (inp) {
    inp.value = "";
  });
}

function kioskpwDestroyUi() {
  kioskpwGetGen += 1;
  Object.keys(kioskpwPutInFlight).forEach(function (k) {
    try {
      kioskpwPutInFlight[k].abort();
    } catch (_) {}
  });
  kioskpwPutInFlight = Object.create(null);
  if (kioskpwRoot) {
    kioskpwClearSecretsIn(kioskpwRoot);
    kioskpwRoot.remove();
  }
  kioskpwRoot = null;
  kioskpwStatus = null;
  kioskpwMountedOnce = false;
}

function kioskpwShowForbidden() {
  var mgr = document.getElementById("managerPanel");
  if (!mgr) return;
  var section = document.getElementById("kioskPasswordsSection");
  if (!section) {
    section = document.createElement("section");
    section.id = "kioskPasswordsSection";
    section.className = "kioskpw-section";
    section.setAttribute("aria-labelledby", "kioskPasswordsTitle");
    var title = document.createElement("h3");
    title.id = "kioskPasswordsTitle";
    kioskpwText(title, KIOSKPW_COPY.title);
    section.appendChild(title);
    mgr.appendChild(section);
  }
  kioskpwClearSecretsIn(section);
  var cards = section.querySelector("#kioskpwCards");
  if (cards) cards.remove();
  var loading = section.querySelector("#kioskpwLoading");
  if (loading) loading.remove();
  var errHost = section.querySelector("#kioskpwSectionError");
  if (!errHost) {
    errHost = document.createElement("div");
    errHost.id = "kioskpwSectionError";
    section.appendChild(errHost);
  }
  // B-1: existing #kioskpwSectionError from EnsureUi starts .hidden without role
  errHost.className = "kioskpw-section-error kioskpw-inline-error kioskpw-danger";
  errHost.classList.remove("hidden");
  errHost.setAttribute("role", "alert");
  errHost.replaceChildren();
  kioskpwText(errHost, KIOSKPW_COPY.role);
  kioskpwRoot = section;
  kioskpwStatus = null;
  Object.keys(kioskpwPutInFlight).forEach(function (k) {
    try {
      kioskpwPutInFlight[k].abort();
    } catch (_) {}
  });
  kioskpwPutInFlight = Object.create(null);
}

function kioskpwInsertSection(section) {
  var mgr = document.getElementById("managerPanel");
  if (!mgr) return;
  var pll = document.getElementById("pllIpLocksSection");
  if (pll && pll.parentNode === mgr) {
    if (pll.nextSibling) {
      mgr.insertBefore(section, pll.nextSibling);
    } else {
      mgr.appendChild(section);
    }
  } else {
    mgr.appendChild(section);
  }
}

function kioskpwEnsureUi() {
  var mgr = document.getElementById("managerPanel");
  if (!mgr) return null;
  var existing = document.getElementById("kioskPasswordsSection");
  if (existing) {
    kioskpwRoot = existing;
    return existing;
  }
  var section = document.createElement("section");
  section.id = "kioskPasswordsSection";
  section.className = "kioskpw-section";
  section.setAttribute("aria-labelledby", "kioskPasswordsTitle");
  section.dir = "rtl";

  var title = document.createElement("h3");
  title.id = "kioskPasswordsTitle";
  title.className = "kioskpw-title";
  kioskpwText(title, KIOSKPW_COPY.title);

  var body = document.createElement("p");
  body.id = "kioskpwBody";
  body.className = "kioskpw-body muted";
  kioskpwText(body, KIOSKPW_COPY.body);

  var loading = document.createElement("div");
  loading.id = "kioskpwLoading";
  loading.className = "kioskpw-loading hidden";
  loading.setAttribute("aria-live", "polite");
  var spin = document.createElement("span");
  spin.className = "kioskpw-spinner";
  spin.setAttribute("aria-hidden", "true");
  loading.appendChild(spin);
  var loadCap = document.createElement("span");
  loadCap.className = "kioskpw-loading-caption";
  kioskpwText(loadCap, KIOSKPW_COPY.loading);
  loading.appendChild(loadCap);

  var errHost = document.createElement("div");
  errHost.id = "kioskpwSectionError";
  errHost.className = "kioskpw-section-error hidden";

  var cards = document.createElement("div");
  cards.id = "kioskpwCards";
  cards.className = "kioskpw-cards hidden";

  section.appendChild(title);
  section.appendChild(body);
  section.appendChild(loading);
  section.appendChild(errHost);
  section.appendChild(cards);
  kioskpwInsertSection(section);
  kioskpwRoot = section;
  return section;
}

function kioskpwValidateNew(val) {
  if (val === "") return KIOSKPW_COPY.newEmpty;
  if (val.length < 6) return KIOSKPW_COPY.tooShort;
  if (!/^[A-Za-z0-9]+$/.test(val)) return KIOSKPW_COPY.charset;
  return null;
}

function kioskpwValidateRepeat(newVal, repeatVal) {
  if (repeatVal === "") return KIOSKPW_COPY.repeatEmpty;
  if (repeatVal !== newVal) return KIOSKPW_COPY.mismatch;
  return null;
}

function kioskpwCardEls(role) {
  var section = document.getElementById("kioskPasswordsSection");
  if (!section) return null;
  var card = section.querySelector('[data-kioskpw-role="' + role + '"]');
  if (!card) return null;
  return {
    card: card,
    newInput: card.querySelector('[data-kioskpw-field="new"]'),
    repeatInput: card.querySelector('[data-kioskpw-field="repeat"]'),
    newErr: card.querySelector('[data-kioskpw-err="new"]'),
    repeatErr: card.querySelector('[data-kioskpw-err="repeat"]'),
    newHint: card.querySelector('[data-kioskpw-hint="new"]'),
    advisory: card.querySelector("[data-kioskpw-advisory]"),
    crossWarn: card.querySelector("[data-kioskpw-cross]"),
    btn: card.querySelector("[data-kioskpw-save]"),
    result: card.querySelector("[data-kioskpw-result]"),
    badge: card.querySelector("[data-kioskpw-badge]"),
    eyes: card.querySelectorAll("[data-kioskpw-eye]"),
  };
}

function kioskpwSetFieldError(role, which, msg) {
  var els = kioskpwCardEls(role);
  if (!els) return;
  var errEl = which === "new" ? els.newErr : els.repeatErr;
  var input = which === "new" ? els.newInput : els.repeatInput;
  var hint = which === "new" ? els.newHint : null;
  if (msg) {
    kioskpwText(errEl, msg);
    errEl.classList.remove("hidden");
    if (hint) hint.classList.add("hidden");
    if (input) input.setAttribute("aria-invalid", "true");
  } else {
    kioskpwText(errEl, "");
    errEl.classList.add("hidden");
    if (hint) hint.classList.remove("hidden");
    if (input) input.removeAttribute("aria-invalid");
  }
}

function kioskpwClearCardResult(role) {
  var els = kioskpwCardEls(role);
  if (!els || !els.result) return;
  kioskpwText(els.result, "");
  els.result.classList.add("hidden");
  els.result.removeAttribute("role");
}

function kioskpwSetResult(role, kind, message) {
  var els = kioskpwCardEls(role);
  if (!els || !els.result) return;
  els.result.replaceChildren();
  if (!message) {
    els.result.classList.add("hidden");
    return;
  }
  els.result.classList.remove("hidden");
  els.result.className =
    "kioskpw-result " + (kind === "ok" ? "kioskpw-result-ok" : "kioskpw-result-err");
  if (kind === "ok") {
    els.result.setAttribute("role", "status");
    els.result.setAttribute("aria-live", "polite");
  } else {
    els.result.setAttribute("role", "alert");
  }
  var icon = document.createElement("span");
  icon.setAttribute("aria-hidden", "true");
  icon.className = "kioskpw-result-icon";
  kioskpwText(icon, kind === "ok" ? "✓" : "!");
  var text = document.createElement("span");
  kioskpwText(text, message);
  els.result.appendChild(icon);
  els.result.appendChild(text);
}

function kioskpwSetBadge(role, set) {
  var els = kioskpwCardEls(role);
  if (!els || !els.badge) return;
  els.badge.replaceChildren();
  els.badge.className = "kioskpw-badge " + (set ? "kioskpw-badge-set" : "kioskpw-badge-unset");
  var icon = document.createElement("span");
  icon.setAttribute("aria-hidden", "true");
  icon.className = "kioskpw-badge-icon";
  kioskpwText(icon, set ? "✓" : "!");
  var lab = document.createElement("span");
  kioskpwText(lab, set ? KIOSKPW_COPY.statusSet : KIOSKPW_COPY.statusUnset);
  els.badge.appendChild(icon);
  els.badge.appendChild(lab);
  if (els.btn && !els.btn.getAttribute("aria-busy")) {
    kioskpwText(els.btn, set ? KIOSKPW_COPY.btnChange : KIOSKPW_COPY.btnCreate);
  }
}

function kioskpwToggleEye(input, btn) {
  if (!input || !btn) return;
  if (input.type === "password") {
    input.type = "text";
    btn.setAttribute("aria-label", KIOSKPW_COPY.eyeHide);
    btn.setAttribute("aria-pressed", "true");
  } else {
    input.type = "password";
    btn.setAttribute("aria-label", KIOSKPW_COPY.eyeShow);
    btn.setAttribute("aria-pressed", "false");
  }
}

function kioskpwClearCardSecrets(role) {
  var els = kioskpwCardEls(role);
  if (!els) return;
  if (els.newInput) {
    els.newInput.value = "";
    els.newInput.type = "password";
  }
  if (els.repeatInput) {
    els.repeatInput.value = "";
    els.repeatInput.type = "password";
  }
  els.eyes.forEach(function (btn) {
    btn.setAttribute("aria-label", KIOSKPW_COPY.eyeShow);
    btn.setAttribute("aria-pressed", "false");
  });
}

function kioskpwSetBusy(role, busy) {
  var els = kioskpwCardEls(role);
  if (!els) return;
  if (els.newInput) els.newInput.disabled = !!busy;
  if (els.repeatInput) els.repeatInput.disabled = !!busy;
  els.eyes.forEach(function (b) {
    b.disabled = !!busy;
  });
  if (els.btn) {
    els.btn.disabled = !!busy;
    if (busy) {
      els.btn.setAttribute("aria-busy", "true");
      kioskpwText(els.btn, KIOSKPW_COPY.btnSaving);
    } else {
      els.btn.removeAttribute("aria-busy");
      var set =
        role === "manager"
          ? !!(kioskpwStatus && kioskpwStatus.managerSet)
          : !!(kioskpwStatus && kioskpwStatus.operatorSet);
      kioskpwText(els.btn, set ? KIOSKPW_COPY.btnChange : KIOSKPW_COPY.btnCreate);
    }
  }
}

function kioskpwUpdateCrossCardWarn() {
  var m = kioskpwCardEls("manager");
  var o = kioskpwCardEls("operator");
  if (!m || !o) return;
  var mv = (m.newInput && m.newInput.value) || "";
  var ov = (o.newInput && o.newInput.value) || "";
  var show = mv !== "" && ov !== "" && mv === ov;
  [m, o].forEach(function (els) {
    if (!els.crossWarn) return;
    if (show) {
      kioskpwText(els.crossWarn, KIOSKPW_COPY.mustDiffer);
      els.crossWarn.classList.remove("hidden");
    } else {
      kioskpwText(els.crossWarn, "");
      els.crossWarn.classList.add("hidden");
    }
  });
}

function kioskpwUpdateCapsHint(role, which, ev) {
  var els = kioskpwCardEls(role);
  if (!els || !els.advisory) return;
  var on = !!(ev && ev.getModifierState && ev.getModifierState("CapsLock"));
  var input = which === "new" ? els.newInput : els.repeatInput;
  var hasFieldErr =
    which === "new"
      ? els.newErr && !els.newErr.classList.contains("hidden") && els.newErr.textContent
      : els.repeatErr && !els.repeatErr.classList.contains("hidden") && els.repeatErr.textContent;
  if (hasFieldErr) return;
  if (on && input && document.activeElement === input) {
    kioskpwText(els.advisory, KIOSKPW_COPY.warnCaps);
    els.advisory.classList.remove("hidden");
    els.advisory.className = "kioskpw-advisory kioskpw-warn";
  } else if (els.advisory.textContent === KIOSKPW_COPY.warnCaps) {
    kioskpwText(els.advisory, "");
    els.advisory.classList.add("hidden");
  }
}

function kioskpwUpdatePersianHint(role, which, val) {
  var els = kioskpwCardEls(role);
  if (!els || !els.advisory) return;
  var hasFieldErr =
    which === "new"
      ? els.newErr && !els.newErr.classList.contains("hidden") && els.newErr.textContent
      : els.repeatErr && !els.repeatErr.classList.contains("hidden") && els.repeatErr.textContent;
  if (hasFieldErr) return;
  if (/[\u0600-\u06FF]/.test(val || "")) {
    kioskpwText(els.advisory, KIOSKPW_COPY.persianLayout);
    els.advisory.classList.remove("hidden");
    els.advisory.className = "kioskpw-advisory kioskpw-danger";
  } else if (els.advisory.textContent === KIOSKPW_COPY.persianLayout) {
    kioskpwText(els.advisory, "");
    els.advisory.classList.add("hidden");
  }
}

function kioskpwClearFieldErrorOnInput(role, which) {
  kioskpwSetFieldError(role, which, null);
  kioskpwClearCardResult(role);
  var els = kioskpwCardEls(role);
  if (els && els.newErr && which === "new") {
    // also clear server-under-new if any leftover via result already cleared
  }
}

function kioskpwOnRepeatBlur(role) {
  var els = kioskpwCardEls(role);
  if (!els) return;
  var nv = els.newInput ? els.newInput.value : "";
  var rv = els.repeatInput ? els.repeatInput.value : "";
  if (nv !== "" && rv !== "" && nv !== rv) {
    kioskpwSetFieldError(role, "repeat", KIOSKPW_COPY.mismatch);
  }
}

function kioskpwValidateCard(role) {
  var els = kioskpwCardEls(role);
  if (!els) return { ok: false };
  var nv = els.newInput ? els.newInput.value : "";
  var rv = els.repeatInput ? els.repeatInput.value : "";
  var ne = kioskpwValidateNew(nv);
  var re = kioskpwValidateRepeat(nv, rv);
  kioskpwSetFieldError(role, "new", ne);
  kioskpwSetFieldError(role, "repeat", re);
  if (ne) {
    els.newInput && els.newInput.focus();
    return { ok: false };
  }
  if (re) {
    els.repeatInput && els.repeatInput.focus();
    return { ok: false };
  }
  return { ok: true, newPassword: nv };
}

function kioskpwBuildField(role, which, labelText, hintText) {
  var wrap = document.createElement("div");
  wrap.className = "kioskpw-field";
  var lab = document.createElement("label");
  var id = "kp-" + role + "-" + which;
  lab.htmlFor = id;
  kioskpwText(lab, labelText);
  var row = document.createElement("div");
  row.className = "kioskpw-input-row";
  var input = document.createElement("input");
  input.id = id;
  input.type = "password";
  input.autocomplete = "new-password";
  input.dir = "ltr";
  input.setAttribute("autocapitalize", "off");
  input.setAttribute("autocorrect", "off");
  input.setAttribute("spellcheck", "false");
  input.setAttribute("data-kioskpw-field", which);
  input.setAttribute("enterkeyhint", which === "new" ? "next" : "done");
  var eye = document.createElement("button");
  eye.type = "button";
  eye.className = "kioskpw-eye pin-eye-btn";
  eye.setAttribute("data-kioskpw-eye", which);
  eye.setAttribute("aria-label", KIOSKPW_COPY.eyeShow);
  eye.setAttribute("aria-pressed", "false");
  eye.addEventListener("click", function () {
    kioskpwToggleEye(input, eye);
  });
  row.appendChild(input);
  row.appendChild(eye);
  var hint = document.createElement("p");
  hint.id = id + "-hint";
  hint.className = "kioskpw-hint muted";
  hint.setAttribute("data-kioskpw-hint", which);
  if (hintText) kioskpwText(hint, hintText);
  else hint.classList.add("hidden");
  var err = document.createElement("p");
  err.id = id + "-err";
  err.className = "kioskpw-field-err kioskpw-danger hidden";
  err.setAttribute("data-kioskpw-err", which);
  err.setAttribute("role", "alert");
  // FU-2: aria-describedby only references real element ids
  input.setAttribute("aria-describedby", hint.id + " " + err.id);
  input.addEventListener("input", function () {
    kioskpwClearFieldErrorOnInput(role, which);
    kioskpwUpdateCrossCardWarn();
    kioskpwUpdatePersianHint(role, which, input.value);
  });
  input.addEventListener("keydown", function (ev) {
    kioskpwUpdateCapsHint(role, which, ev);
    if (ev.key === "Enter") {
      ev.preventDefault();
      if (which === "new") {
        var els = kioskpwCardEls(role);
        els && els.repeatInput && els.repeatInput.focus();
      } else {
        kioskpwSaveRole(role);
      }
    }
  });
  if (which === "repeat") {
    input.addEventListener("blur", function () {
      kioskpwOnRepeatBlur(role);
    });
  }
  wrap.appendChild(lab);
  wrap.appendChild(row);
  wrap.appendChild(hint);
  wrap.appendChild(err);
  return wrap;
}

function kioskpwBuildCard(role, set) {
  var card = document.createElement("div");
  card.className = "kioskpw-card";
  card.setAttribute("role", "group");
  card.setAttribute("data-kioskpw-role", role);
  var titleId = "kioskpw-card-title-" + role;
  card.setAttribute("aria-labelledby", titleId);

  var head = document.createElement("div");
  head.className = "kioskpw-card-head";
  var h = document.createElement("h4");
  h.id = titleId;
  kioskpwText(h, role === "manager" ? KIOSKPW_COPY.managerTitle : KIOSKPW_COPY.operatorTitle);
  var badge = document.createElement("span");
  badge.setAttribute("data-kioskpw-badge", "");
  head.appendChild(h);
  head.appendChild(badge);

  var desc = document.createElement("p");
  desc.className = "kioskpw-card-desc muted";
  kioskpwText(desc, role === "manager" ? KIOSKPW_COPY.managerDesc : KIOSKPW_COPY.operatorDesc);

  var fields = document.createElement("div");
  fields.className = "kioskpw-fields";
  fields.appendChild(kioskpwBuildField(role, "new", KIOSKPW_COPY.fieldNew, KIOSKPW_COPY.fieldHint));
  fields.appendChild(kioskpwBuildField(role, "repeat", KIOSKPW_COPY.fieldRepeat, null));

  var advisory = document.createElement("p");
  advisory.className = "kioskpw-advisory hidden";
  advisory.setAttribute("data-kioskpw-advisory", "");

  var cross = document.createElement("p");
  cross.className = "kioskpw-cross kioskpw-warn hidden";
  cross.setAttribute("data-kioskpw-cross", "");
  cross.setAttribute("role", "status");

  var btn = document.createElement("button");
  btn.type = "button";
  btn.className = "kioskpw-save";
  btn.setAttribute("data-kioskpw-save", "");
  btn.addEventListener("click", function () {
    kioskpwSaveRole(role);
  });

  var result = document.createElement("div");
  result.className = "kioskpw-result hidden";
  result.setAttribute("data-kioskpw-result", "");

  card.appendChild(head);
  card.appendChild(desc);
  card.appendChild(fields);
  card.appendChild(advisory);
  card.appendChild(cross);
  card.appendChild(btn);
  card.appendChild(result);

  // badge/button text via setBadge after attach
  return card;
}

function kioskpwRenderCards(status) {
  var section = document.getElementById("kioskPasswordsSection");
  if (!section) return;
  var host = section.querySelector("#kioskpwCards");
  if (!host) return;
  host.replaceChildren();
  host.classList.remove("hidden");
  var loading = section.querySelector("#kioskpwLoading");
  if (loading) loading.classList.add("hidden");
  var errHost = section.querySelector("#kioskpwSectionError");
  if (errHost) {
    errHost.classList.add("hidden");
    errHost.replaceChildren();
  }
  kioskpwStatus = {
    managerSet: !!status.managerSet,
    operatorSet: !!status.operatorSet,
  };
  host.appendChild(kioskpwBuildCard("manager", kioskpwStatus.managerSet));
  host.appendChild(kioskpwBuildCard("operator", kioskpwStatus.operatorSet));
  kioskpwSetBadge("manager", kioskpwStatus.managerSet);
  kioskpwSetBadge("operator", kioskpwStatus.operatorSet);
}

function kioskpwShowSectionError(message, withRetry) {
  var section = document.getElementById("kioskPasswordsSection");
  if (!section) return;
  var host = section.querySelector("#kioskpwCards");
  if (host) {
    host.classList.add("hidden");
    host.replaceChildren();
  }
  var loading = section.querySelector("#kioskpwLoading");
  if (loading) loading.classList.add("hidden");
  var errHost = section.querySelector("#kioskpwSectionError");
  if (!errHost) return;
  errHost.classList.remove("hidden");
  errHost.replaceChildren();
  var p = document.createElement("p");
  p.className = "kioskpw-inline-error kioskpw-danger";
  p.setAttribute("role", "alert");
  kioskpwText(p, message);
  errHost.appendChild(p);
  if (withRetry) {
    var retry = document.createElement("button");
    retry.type = "button";
    retry.className = "kioskpw-retry";
    kioskpwText(retry, KIOSKPW_COPY.retry);
    retry.addEventListener("click", function () {
      kioskpwLoadStatus({ retry: true });
    });
    errHost.appendChild(retry);
  }
}

async function kioskpwLoadStatus(opts) {
  opts = opts || {};
  var section = kioskpwEnsureUi();
  if (!section) return;
  var gen = ++kioskpwGetGen;
  var loading = section.querySelector("#kioskpwLoading");
  var cards = section.querySelector("#kioskpwCards");
  var errHost = section.querySelector("#kioskpwSectionError");
  if (cards) {
    cards.classList.add("hidden");
    cards.replaceChildren();
  }
  if (errHost) {
    errHost.classList.add("hidden");
    errHost.replaceChildren();
  }
  if (loading) loading.classList.remove("hidden");
  try {
    var data = await kioskpwWithTimeout(function (signal) {
      return kioskpwApi("/api/operator/kiosk-credentials", { signal: signal });
    });
    if (gen !== kioskpwGetGen) return;
    kioskpwRenderCards(data || {});
  } catch (e) {
    if (gen !== kioskpwGetGen) return;
    var classified = kioskpwClassifyError(e, "get");
    if (classified.kind === "forbidden") {
      kioskpwShowForbidden();
      return;
    }
    kioskpwShowSectionError(classified.message, true);
  }
}

function kioskpwApplyPutSuccess(role) {
  kioskpwClearCardSecrets(role);
  if (!kioskpwStatus) kioskpwStatus = { managerSet: false, operatorSet: false };
  if (role === "manager") kioskpwStatus.managerSet = true;
  else kioskpwStatus.operatorSet = true;
  kioskpwSetBadge(role, true);
  kioskpwSetResult(role, "ok", KIOSKPW_COPY.saved);
  kioskpwUpdateCrossCardWarn(); // FU-1: clear stale cross-card warn after wipe
  var els = kioskpwCardEls(role);
  if (els && els.btn) els.btn.focus();
}

function kioskpwApplyPutError(role, classified, submittedVal) {
  var els = kioskpwCardEls(role);
  if (classified.kind === "forbidden") {
    kioskpwShowForbidden();
    return;
  }
  if (classified.kind === "must_differ" || classified.kind === "format") {
    var msg = classified.message;
    if (classified.revalidate) {
      msg = kioskpwValidateNew(submittedVal || "") || KIOSKPW_COPY.generic;
    }
    kioskpwSetFieldError(role, "new", msg);
    els && els.newInput && els.newInput.focus();
    return;
  }
  kioskpwSetResult(role, "err", classified.message || KIOSKPW_COPY.generic);
}

async function kioskpwSaveRole(role) {
  if (kioskpwPutInFlight[role]) return;
  var checked = kioskpwValidateCard(role);
  if (!checked.ok) return;
  // Cross-card warn is advisory only — do not block
  kioskpwUpdateCrossCardWarn();
  var password = checked.newPassword;
  kioskpwSetBusy(role, true);
  kioskpwClearCardResult(role);
  var controller = new AbortController();
  kioskpwPutInFlight[role] = controller;
  var timer = setTimeout(function () {
    controller.abort();
  }, kioskpwTimeoutMs());
  // B-2: clear busy before success/error focus so .focus() hits an enabled control
  var putOutcome = null;
  var putClassified = null;
  try {
    await kioskpwApi("/api/operator/kiosk-credentials/" + role, {
      method: "PUT",
      body: JSON.stringify({ newPassword: password }),
      signal: controller.signal,
    });
    putOutcome = "ok";
  } catch (e) {
    putClassified = kioskpwClassifyError(e, "put");
    putOutcome = "err";
  } finally {
    clearTimeout(timer);
    delete kioskpwPutInFlight[role];
    kioskpwSetBusy(role, false);
  }
  if (putOutcome === "ok") {
    kioskpwApplyPutSuccess(role);
  } else if (putOutcome === "err") {
    kioskpwApplyPutError(role, putClassified, password);
  }
}

function kioskpwRefreshForRole(role) {
  var r = role || (typeof currentRole !== "undefined" ? currentRole : "");
  if (!kioskpwIsMgrRole(r)) {
    kioskpwDestroyUi();
    return;
  }
  var already = !!document.getElementById("kioskPasswordsSection");
  kioskpwEnsureUi();
  // N1/N2: only auto-GET on fresh mount (not same-role re-refresh; avoids duplicate login GET + input wipe)
  if (!already) {
    kioskpwMountedOnce = true;
    kioskpwLoadStatus({ initial: true });
  }
}

if (typeof window !== "undefined") {
  window.kioskpwIsMgrRole = kioskpwIsMgrRole;
  window.kioskpwEnsureUi = kioskpwEnsureUi;
  window.kioskpwDestroyUi = kioskpwDestroyUi;
  window.kioskpwShowForbidden = kioskpwShowForbidden;
  window.kioskpwRefreshForRole = kioskpwRefreshForRole;
  window.kioskpwLoadStatus = kioskpwLoadStatus;
  window.kioskpwSaveRole = kioskpwSaveRole;
  window.kioskpwValidateNew = kioskpwValidateNew;
  window.kioskpwValidateRepeat = kioskpwValidateRepeat;
  window.kioskpwClassifyError = kioskpwClassifyError;
  window.kioskpwToggleEye = kioskpwToggleEye;
  window.kioskpwSetBusy = kioskpwSetBusy;
  window.kioskpwApplyPutSuccess = kioskpwApplyPutSuccess;
  window.kioskpwApplyPutError = kioskpwApplyPutError;
  window.kioskpwRenderCards = kioskpwRenderCards;
  window.kioskpwSetBadge = kioskpwSetBadge;
  window.kioskpwText = kioskpwText;
  window.kioskpwOnRepeatBlur = kioskpwOnRepeatBlur;
  window.kioskpwUpdateCrossCardWarn = kioskpwUpdateCrossCardWarn;
  window.kioskpwUpdateCapsHint = kioskpwUpdateCapsHint;
  window.kioskpwUpdatePersianHint = kioskpwUpdatePersianHint;
  window.kioskpwClearFieldErrorOnInput = kioskpwClearFieldErrorOnInput;
  window.KIOSKPW_COPY = KIOSKPW_COPY;
}
// --- end kiosk passwords UI ---

// --- users admin UI ---
var usersRoot = null;
var usersListRows = new Map();
var usersFetchGen = 0;
var usersGetAbort = null;
var usersUnlockInFlight = new Map();
var usersTickTimer = null;
var usersMountedOnce = false;

var USERS_COPY = {
  title: "کاربران",
  body: "فهرست حساب‌های پنل و وضعیت قفل ورود آن‌ها.",
  refresh: "تازه‌سازی",
  loading: "در حال خواندن…",
  retry: "تلاش دوباره",
  badgeLocked: "قفل‌شده",
  badgeActive: "فعال",
  unlock: "باز کردن قفل",
  roleOwner: "مدیر",
  roleManager: "مدیر",
  roleOperator: "اپراتور",
  offline: "سرور در دسترس نیست. اتصال را بررسی کنید.",
  readFail: "فهرست کاربران خوانده نشد.",
  role: "فقط مدیر می‌تواند این کار را انجام دهد.",
  selfUnlock: "قفل حساب خودتان را نمی‌توانید باز کنید.",
  generic: "کار انجام نشد. دوباره تلاش کنید.",
  timeout: "زمان درخواست تمام شد؛ دوباره تلاش کنید.",
};
var W2_PIN_HELPER = "۴ تا ۳۲ نویسه؛ حروف انگلیسی و عدد";

function usersNormId(id) {
  return String(id == null ? "" : id).toLowerCase();
}

function usersIsPersianText(s) {
  if (s == null) return false;
  var t = String(s).trim();
  if (!t) return false;
  return /[\u0600-\u06FF]/.test(t);
}

function usersText(el, s) {
  if (!el) return;
  el.textContent = s == null ? "" : String(s);
}

function usersRememberLogin(user) {
  currentUserId = user && user.id != null ? String(user.id) : null;
  currentUsername = user && user.username != null ? String(user.username) : null;
}

function usersClearIdentity() {
  currentUserId = null;
  currentUsername = null;
}

function usersIsMgrRole(role) {
  return role === "Manager" || role === "Owner";
}

function usersTimeoutMs() {
  try {
    if (typeof window !== "undefined" && window.__pendingActionTimeoutMs != null) {
      return Number(window.__pendingActionTimeoutMs);
    }
  } catch (_) {}
  try {
    if (typeof PENDING_ACTION_TIMEOUT_MS !== "undefined") return PENDING_ACTION_TIMEOUT_MS;
  } catch (_) {}
  return 15000;
}

function usersWithTimeout(run) {
  var ctrl = new AbortController();
  usersGetAbort = ctrl;
  var ms = usersTimeoutMs();
  var timer = setTimeout(function () {
    try {
      ctrl.abort();
    } catch (_) {}
  }, ms);
  return Promise.resolve()
    .then(function () {
      return run(ctrl.signal);
    })
    .finally(function () {
      clearTimeout(timer);
      if (usersGetAbort === ctrl) usersGetAbort = null;
    });
}

function usersApi(path, options) {
  var opts = options || {};
  return api(path, Object.assign({}, opts, { suppressError: true }));
}

function usersClassifyGetError(err) {
  if (err && (err.name === "AbortError" || (err.message && /aborted/i.test(String(err.message))))) {
    return { kind: "timeout", message: USERS_COPY.timeout };
  }
  if (err && err.status === 403) {
    return { kind: "forbidden", message: USERS_COPY.role };
  }
  if (!err || err.status == null) {
    return { kind: "offline", message: USERS_COPY.offline };
  }
  return { kind: "readFail", message: USERS_COPY.readFail };
}

function usersClassifyUnlockError(err) {
  if (err && err.code === "self_unlock_forbidden") {
    return { kind: "selfUnlock", message: USERS_COPY.selfUnlock };
  }
  if (err && (err.name === "AbortError" || (err.message && /aborted/i.test(String(err.message))))) {
    return { kind: "timeout", message: USERS_COPY.timeout };
  }
  if (err && err.status === 403) {
    return { kind: "forbidden", message: USERS_COPY.role };
  }
  if (!err || err.status == null) {
    return { kind: "offline", message: USERS_COPY.offline };
  }
  var msg = err && err.message != null ? String(err.message) : "";
  if (usersIsPersianText(msg)) {
    return { kind: "other", message: msg };
  }
  return { kind: "other", message: USERS_COPY.generic };
}

function usersRoleLabel(role) {
  if (role === "Owner" || role === "Manager") return USERS_COPY.roleManager;
  if (role === "Operator") return USERS_COPY.roleOperator;
  return "";
}

function usersRemainingSec(row, nowMs) {
  if (!row || !row.isLocked || !row.lockedUntilUtc || row._expiredUi) return 0;
  var until = Date.parse(row.lockedUntilUtc);
  if (!Number.isFinite(until)) return 0;
  return Math.max(0, Math.floor((until - nowMs) / 1000));
}

function usersIsLockedUi(row, nowMs) {
  return !!(row && row.isLocked === true && !row._expiredUi && usersRemainingSec(row, nowMs) > 0);
}

function usersStopTick() {
  if (usersTickTimer) {
    clearInterval(usersTickTimer);
    usersTickTimer = null;
  }
}

function usersHasTickTimer() {
  return usersTickTimer != null;
}

function usersStartTick() {
  if (usersTickTimer) return;
  usersTickTimer = setInterval(function () {
    usersTickCountdowns();
  }, 1000);
  if (typeof usersTickTimer?.unref === "function") usersTickTimer.unref();
}

function usersSyncRefreshDisabled() {
  var btn = document.getElementById("usersRefreshBtn");
  if (btn) btn.disabled = usersUnlockInFlight.size > 0;
}

function usersSetRowBusy(id, busy) {
  var key = usersNormId(id);
  var btn = document.querySelector('[data-users-unlock="' + key + '"]');
  if (!btn) return;
  btn.disabled = !!busy || usersUnlockInFlight.size > 0 && usersUnlockInFlight.has(key);
  if (busy) btn.setAttribute("aria-busy", "true");
  else btn.removeAttribute("aria-busy");
  usersSyncRefreshDisabled();
}

function usersInsertSection(section) {
  var mgr = document.getElementById("managerPanel");
  if (!mgr) return;
  var kiosk = document.getElementById("kioskPasswordsSection");
  if (kiosk && kiosk.parentNode === mgr) {
    if (kiosk.nextSibling) mgr.insertBefore(section, kiosk.nextSibling);
    else mgr.appendChild(section);
    return;
  }
  var pll = document.getElementById("pllIpLocksSection");
  if (pll && pll.parentNode === mgr) {
    if (pll.nextSibling) mgr.insertBefore(section, pll.nextSibling);
    else mgr.appendChild(section);
    return;
  }
  mgr.appendChild(section);
}

function usersEnsureUi() {
  var mgr = document.getElementById("managerPanel");
  if (!mgr) return null;
  var existing = document.getElementById("usersAdminSection");
  if (existing) {
    usersRoot = existing;
    return existing;
  }
  var section = document.createElement("section");
  section.id = "usersAdminSection";
  section.className = "users-section";
  section.setAttribute("aria-labelledby", "usersAdminTitle");
  section.dir = "rtl";

  var header = document.createElement("div");
  header.className = "users-section-header";
  var title = document.createElement("h3");
  title.id = "usersAdminTitle";
  usersText(title, USERS_COPY.title);
  var refreshBtn = document.createElement("button");
  refreshBtn.type = "button";
  refreshBtn.id = "usersRefreshBtn";
  usersText(refreshBtn, USERS_COPY.refresh);
  refreshBtn.addEventListener("click", function () {
    usersLoadList({ manual: true });
  });
  var addBtn = document.createElement("button");
  addBtn.type = "button";
  addBtn.id = "usersAddBtn";
  addBtn.className = "btn-primary";
  usersText(addBtn, "افزودن کاربر جدید");
  addBtn.addEventListener("click", function () {
    void w2UsersOpenForm(null);
  });
  header.appendChild(title);
  header.appendChild(addBtn);
  header.appendChild(refreshBtn);

  var body = document.createElement("p");
  body.id = "usersAdminBody";
  body.className = "users-body muted";
  usersText(body, USERS_COPY.body);

  var loading = document.createElement("div");
  loading.id = "usersLoading";
  loading.className = "users-loading hidden";
  loading.setAttribute("aria-live", "polite");
  var spin = document.createElement("span");
  spin.className = "users-spinner";
  spin.setAttribute("aria-hidden", "true");
  loading.appendChild(spin);
  var loadCap = document.createElement("span");
  usersText(loadCap, USERS_COPY.loading);
  loading.appendChild(loadCap);

  var errHost = document.createElement("div");
  errHost.id = "usersSectionError";
  errHost.className = "users-section-error hidden";

  var listHost = document.createElement("div");
  listHost.id = "usersListHost";
  listHost.className = "users-list-host";

  section.appendChild(header);
  section.appendChild(body);
  section.appendChild(loading);
  section.appendChild(errHost);
  section.appendChild(listHost);
  usersInsertSection(section);
  usersRoot = section;
  return section;
}

function usersDestroyUi() {
  if (usersGetAbort) {
    try {
      usersGetAbort.abort();
    } catch (_) {}
    usersGetAbort = null;
  }
  usersUnlockInFlight.forEach(function (ctrl) {
    try {
      ctrl.abort();
    } catch (_) {}
  });
  usersUnlockInFlight.clear();
  usersStopTick();
  var section = document.getElementById("usersAdminSection");
  if (section) section.remove();
  usersRoot = null;
  usersListRows = new Map();
  usersMountedOnce = false;
  usersFetchGen++;
}

function usersShowForbidden() {
  usersEnsureUi();
  usersStopTick();
  usersUnlockInFlight.forEach(function (ctrl) {
    try {
      ctrl.abort();
    } catch (_) {}
  });
  usersUnlockInFlight.clear();
  usersSyncRefreshDisabled();
  var loading = document.getElementById("usersLoading");
  if (loading) loading.classList.add("hidden");
  var listHost = document.getElementById("usersListHost");
  if (listHost) listHost.replaceChildren();
  usersListRows = new Map();
  var errHost = document.getElementById("usersSectionError");
  if (!errHost) return;
  errHost.className = "users-section-error users-inline-error users-danger";
  errHost.classList.remove("hidden");
  errHost.setAttribute("role", "alert");
  errHost.replaceChildren();
  usersText(errHost, USERS_COPY.role);
}

function usersFlipRowUnlocked(row) {
  if (!row) return;
  row.isLocked = false;
  row.lockedUntilUtc = null;
  row._expiredUi = true;
  var key = usersNormId(row.id);
  var badge = document.querySelector('[data-users-badge="' + key + '"]');
  if (badge) {
    badge.className = "users-badge users-badge-active";
    usersText(badge, USERS_COPY.badgeActive);
  }
  var rem = document.querySelector('[data-users-remaining="' + key + '"]');
  if (rem) usersText(rem, "");
  var btn = document.querySelector('[data-users-unlock="' + key + '"]');
  if (btn) btn.remove();
  var err = document.querySelector('[data-users-row-error="' + key + '"]');
  if (err) usersText(err, "");
}

function usersTickCountdowns() {
  if (typeof document !== "undefined" && document.hidden) return;
  var now = Date.now();
  var anyLocked = false;
  usersListRows.forEach(function (row) {
    if (!row || row._expiredUi) return;
    if (!(row.isLocked === true && row.lockedUntilUtc)) return;
    var rem = usersRemainingSec(row, now);
    var key = usersNormId(row.id);
    var el = document.querySelector('[data-users-remaining="' + key + '"]');
    if (el && rem > 0) {
      usersText(el, typeof pllFmtRemaining === "function" ? pllFmtRemaining(rem) : String(rem));
      anyLocked = true;
    }
    if (rem <= 0) {
      usersFlipRowUnlocked(row);
    } else {
      anyLocked = true;
    }
  });
  if (!anyLocked) usersStopTick();
}

function usersRenderList() {
  var host = document.getElementById("usersListHost");
  if (!host) return;
  host.replaceChildren();
  var now = Date.now();
  var selfId = usersNormId(currentUserId);
  usersListRows.forEach(function (row) {
    var key = usersNormId(row.id);
    var rowEl = document.createElement("div");
    rowEl.className = "users-row";
    rowEl.setAttribute("data-users-id", key);

    var nameEl = document.createElement("div");
    nameEl.className = "users-username";
    usersText(nameEl, row.username);

    var roleEl = document.createElement("div");
    roleEl.className = "users-role";
    usersText(roleEl, usersRoleLabel(row.role));

    var badge = document.createElement("span");
    badge.setAttribute("data-users-badge", key);
    var lockedUi = usersIsLockedUi(row, now);
    badge.className = "users-badge " + (lockedUi ? "users-badge-locked" : "users-badge-active");
    usersText(badge, lockedUi ? USERS_COPY.badgeLocked : USERS_COPY.badgeActive);

    var remEl = document.createElement("div");
    remEl.className = "users-remaining";
    remEl.setAttribute("data-users-remaining", key);
    if (lockedUi) {
      usersText(remEl, typeof pllFmtRemaining === "function" ? pllFmtRemaining(usersRemainingSec(row, now)) : "");
    } else {
      usersText(remEl, "");
    }

    var statusEl = document.createElement("span");
    statusEl.className = "users-status-col";
    usersText(statusEl, row.isActive === false ? "غیرفعال" : "فعال");
    var actions = document.createElement("div");
    actions.className = "users-actions";
    if (usersIsMgrRole(currentRole) && key !== selfId && row.role !== "Owner") {
      var roleBtn = document.createElement("button");
      roleBtn.type = "button";
      usersText(roleBtn, "تغییر نقش");
      roleBtn.onclick = function () { void w2UsersChangeRole(row); };
      actions.appendChild(roleBtn);
      var pinBtn = document.createElement("button");
      pinBtn.type = "button";
      usersText(pinBtn, "تغییر رمز");
      pinBtn.onclick = function () { void w2UsersChangePin(row); };
      actions.appendChild(pinBtn);
      var actBtn = document.createElement("button");
      actBtn.type = "button";
      usersText(actBtn, row.isActive === false ? "فعال‌سازی" : "غیرفعال");
      actBtn.onclick = function () { void w2UsersToggleActive(row); };
      actions.appendChild(actBtn);
    }
    if (lockedUi && key !== selfId) {
      var btn = document.createElement("button");
      btn.type = "button";
      btn.className = "users-unlock-btn";
      btn.setAttribute("data-users-unlock", key);
      usersText(btn, USERS_COPY.unlock);
      btn.addEventListener("click", function () {
        usersUnlock(row.id);
      });
      if (usersUnlockInFlight.has(key)) {
        btn.disabled = true;
        btn.setAttribute("aria-busy", "true");
      }
      actions.appendChild(btn);
    }
    var rowErr = document.createElement("div");
    rowErr.className = "users-row-error users-danger";
    rowErr.setAttribute("data-users-row-error", key);
    rowErr.setAttribute("role", "alert");
    if (row._rowError) usersText(rowErr, row._rowError);

    rowEl.appendChild(nameEl);
    rowEl.appendChild(roleEl);
    rowEl.appendChild(statusEl);
    rowEl.appendChild(badge);
    rowEl.appendChild(remEl);
    rowEl.appendChild(actions);
    rowEl.appendChild(rowErr);
    host.appendChild(rowEl);
  });
}

async function usersLoadList(opts) {
  opts = opts || {};
  var initial = !!opts.initial;
  var manual = !!opts.manual;
  usersEnsureUi();
  var loading = document.getElementById("usersLoading");
  var errHost = document.getElementById("usersSectionError");
  var listHost = document.getElementById("usersListHost");
  var refreshBtn = document.getElementById("usersRefreshBtn");
  if (usersUnlockInFlight.size > 0 && !initial) return;
  var gen = ++usersFetchGen;
  if (usersGetAbort) {
    try {
      usersGetAbort.abort();
    } catch (_) {}
  }
  if (initial && usersListRows.size === 0 && loading) {
    loading.classList.remove("hidden");
  }
  if (errHost) {
    errHost.classList.add("hidden");
    errHost.replaceChildren();
  }
  if (refreshBtn) refreshBtn.disabled = usersUnlockInFlight.size > 0;
  try {
    var rows = await usersWithTimeout(function (signal) {
      return usersApi("/api/operator/users", { signal: signal, background: !initial && !manual });
    });
    if (gen !== usersFetchGen) return;
    var next = new Map();
    (rows || []).forEach(function (r) {
      var id = usersNormId(r.id);
      next.set(id, {
        id: r.id,
        username: r.username,
        role: r.role,
        isActive: r.isActive !== false,
        isLocked: !!r.isLocked,
        lockedUntilUtc: r.lockedUntilUtc || null,
        _expiredUi: false,
        _rowError: null,
      });
    });
    usersListRows = next;
    if (loading) loading.classList.add("hidden");
    if (errHost) {
      errHost.classList.add("hidden");
      errHost.replaceChildren();
    }
    usersRenderList();
    var now = Date.now();
    var anyLocked = false;
    usersListRows.forEach(function (row) {
      if (usersIsLockedUi(row, now)) anyLocked = true;
    });
    if (anyLocked) usersStartTick();
    else usersStopTick();
  } catch (e) {
    if (gen !== usersFetchGen) return;
    if (loading) loading.classList.add("hidden");
    var classified = usersClassifyGetError(e);
    if (classified.kind === "forbidden") {
      usersShowForbidden();
      return;
    }
    if (errHost) {
      errHost.className = "users-section-error users-inline-error users-danger";
      errHost.classList.remove("hidden");
      errHost.setAttribute("role", "alert");
      errHost.replaceChildren();
      var p = document.createElement("p");
      usersText(p, classified.message);
      errHost.appendChild(p);
      var retry = document.createElement("button");
      retry.type = "button";
      retry.className = "users-retry";
      usersText(retry, USERS_COPY.retry);
      retry.addEventListener("click", function () {
        usersLoadList({ initial: true });
      });
      errHost.appendChild(retry);
    }
    if (listHost && usersListRows.size === 0) listHost.replaceChildren();
  } finally {
    usersSyncRefreshDisabled();
  }
}

async function usersUnlock(userId) {
  var key = usersNormId(userId);
  if (!key) return;
  if (key === usersNormId(currentUserId)) return;
  if (usersUnlockInFlight.has(key)) return;
  var row = usersListRows.get(key);
  if (!row || !usersIsLockedUi(row, Date.now())) return;

  var ctrl = new AbortController();
  usersUnlockInFlight.set(key, ctrl);
  usersSetRowBusy(key, true);
  if (row) row._rowError = null;
  var errEl = document.querySelector('[data-users-row-error="' + key + '"]');
  if (errEl) usersText(errEl, "");

  try {
    await usersWithTimeout(function (signal) {
      // Prefer unlock-specific controller linked to withTimeout signal.
      if (signal) {
        if (signal.aborted) {
          try {
            ctrl.abort();
          } catch (_) {}
        } else {
          signal.addEventListener(
            "abort",
            function () {
              try {
                ctrl.abort();
              } catch (_) {}
            },
            { once: true },
          );
        }
      }
      return usersApi("/api/operator/users/" + encodeURIComponent(String(userId)) + "/unlock", {
        method: "POST",
        signal: ctrl.signal,
      });
    });
    usersFlipRowUnlocked(row);
    // silent T2 A — no toast / no success sentence
  } catch (e) {
    var classified = usersClassifyUnlockError(e);
    if (classified.kind === "forbidden") {
      usersShowForbidden();
      return;
    }
    if (row) row._rowError = classified.message;
    errEl = document.querySelector('[data-users-row-error="' + key + '"]');
    if (errEl) usersText(errEl, classified.message);
  } finally {
    usersUnlockInFlight.delete(key);
    usersSetRowBusy(key, false);
    var btn = document.querySelector('[data-users-unlock="' + key + '"]');
    if (btn) {
      btn.disabled = false;
      btn.removeAttribute("aria-busy");
    }
    usersSyncRefreshDisabled();
  }
}

function usersRefreshForRole(role) {
  var r = role || (typeof currentRole !== "undefined" ? currentRole : "");
  if (!usersIsMgrRole(r)) {
    usersDestroyUi();
    return;
  }
  var already = !!document.getElementById("usersAdminSection");
  usersEnsureUi();
  if (!already) {
    usersMountedOnce = true;
    usersLoadList({ initial: true });
  }
}

if (typeof window !== "undefined") {
  window.usersIsMgrRole = usersIsMgrRole;
  window.usersEnsureUi = usersEnsureUi;
  window.usersDestroyUi = usersDestroyUi;
  window.usersShowForbidden = usersShowForbidden;
  window.usersRefreshForRole = usersRefreshForRole;
  window.usersLoadList = usersLoadList;
  window.usersUnlock = usersUnlock;
  window.usersRenderList = usersRenderList;
  window.usersRememberLogin = usersRememberLogin;
  window.usersClearIdentity = usersClearIdentity;
  window.usersClassifyGetError = usersClassifyGetError;
  window.usersClassifyUnlockError = usersClassifyUnlockError;
  window.usersRemainingSec = usersRemainingSec;
  window.usersTickCountdowns = usersTickCountdowns;
  window.usersHasTickTimer = usersHasTickTimer;
  window.usersStopTick = usersStopTick;
  window.usersStartTick = usersStartTick;
  window.usersText = usersText;
  window.usersNormId = usersNormId;
  window.usersGetListRows = function () {
    return usersListRows;
  };
  window.USERS_COPY = USERS_COPY;
}
// --- end users admin UI ---

// --- 057 first-run setup + backup settings ---
var SETUP_COPY = {
  title: "تنظیمات اولیهٔ حساب‌ها و رمزها",
  subtitle: "برای شروع، حساب‌های پنل را بسازید. یک مدیر و یک اپراتور الزامی است.",
  managersTitle: "مدیران",
  managersBody: "هر مدیر حساب جدای خودش را دارد.",
  manager1: "مدیر اول",
  required: "(الزامی)",
  managersMore: "مدیر دیگری هم اضافه می‌کنم",
  managersCount: "تعداد مدیران دیگر",
  operatorsTitle: "اپراتورها",
  operatorsBody: "اپراتور با این حساب وارد پنل می‌شود.",
  operator1: "اپراتور اول",
  operatorsMore: "اپراتور دیگری هم اضافه می‌کنم",
  operatorsCount: "تعداد اپراتورهای دیگر",
  username: "نام کاربری",
  usernameHint: "۳ تا ۲۰ نویسه؛ حرف لاتین، رقم، _ و .",
  pin: "رمز",
  pinHint: "۴ تا ۳۲ نویسه؛ حرف انگلیسی و رقم. رمز خیلی ساده مثل ۱۲۳۴ پذیرفته نمی‌شود.",
  pinRepeat: "تکرار رمز",
  showPins: "نمایش رمزها",
  eyeShow: "نمایش رمز",
  eyeHide: "پنهان کردن رمز",
  ordinals: ["", "اول", "دوم", "سوم", "چهارم", "پنجم", "ششم", "هفتم", "هشتم", "نهم", "دهم"],
  faDigits: ["۰", "۱", "۲", "۳", "۴", "۵", "۶", "۷", "۸", "۹"],
  submit: "ساخت حساب‌ها",
  submitting: "در حال ساخت حساب‌ها…",
  done: "حساب‌ها ساخته شد. با نام کاربری و رمز یکی از مدیرها وارد شوید.",
  alreadyDone: "حساب‌ها قبلاً روی این سرور ساخته شده‌اند. با حساب خودتان وارد شوید.",
  statusFail: "وضعیت راه‌اندازی خوانده نشد. صفحه را تازه کنید.",
  retry: "تلاش دوباره",
  lanOnly: "راه‌اندازی اولیه فقط از خود رایانهٔ سرور قابل انجام است. پنل را روی رایانهٔ سرور باز کنید و حساب‌ها را بسازید.",
  errUserEmpty: "نام کاربری را وارد کنید.",
  errUserLen: "نام کاربری باید ۳ تا ۲۰ نویسه باشد.",
  errUserChars: "نام کاربری فقط حرف لاتین، رقم، _ و . می‌پذیرد.",
  errUserDup: "این نام کاربری برای حساب دیگری در همین فرم انتخاب شده است.",
  errPinEmpty: "رمز را وارد کنید.",
  errPinLen: "رمز باید ۴ تا ۳۲ نویسه و فقط حرف انگلیسی و رقم باشد.",
  errPinWeak: "این رمز ساده است و پذیرفته نمی‌شود.",
  errPin2Empty: "رمز را دوباره وارد کنید.",
  errPin2Match: "دو رمز یکی نیستند."
};

var BACKUP_COPY = {
  title: "پشتیبان‌گیری",
  body: "پشتیبان روزانه ساعت ۹ صبح ساخته می‌شود. هیچ پشتیبانی خودکار پاک نمی‌شود.",
  bodyWithPath: function (primaryBackupDir) {
    return "پشتیبان روزانه ساعت ۹ صبح در ⁨" + primaryBackupDir + "⁩ ساخته می‌شود. هیچ پشتیبانی خودکار پاک نمی‌شود.";
  },
  secondaryTitle: "پوشهٔ دوم پشتیبان",
  secondaryBody: "یک پوشه روی دیسک دیگر یا فلشِ وصل به رایانهٔ سرور بنویسید تا یک نسخه هم آنجا ذخیره شود.",
  pathLabel: "مسیر پوشه روی رایانهٔ سرور",
  placeholder: "D:\\CheckpointBackup",
  hint: "مثال: ⁨D:\\CheckpointBackup⁩ یا ⁨E:\\Checkpoint\\backups⁩",
  check: "بررسی مسیر",
  save: "ذخیره",
  warnEmpty: "بدون پوشهٔ دوم، فقط یک نسخه از پشتیبان روی همین دیسک می‌ماند. بعداً می‌توانید پوشه را اضافه کنید.",
  warnSame: "این پوشه روی همان دیسک پشتیبان اصلی است. اگر این دیسک خراب شود، هر دو از دست می‌روند.",
  warnUnavailable: "پوشهٔ دوم پشتیبان در زمان اجرا در دسترس نیست.",
  checkOk: "این مسیر روی سرور پیدا شد و قابل نوشتن است.",
  saved: "ذخیره شد.",
  savedCleared: "پوشهٔ دوم برداشته شد.",
  loading: "در حال خواندن…",
  saving: "در حال ذخیره…",
  readFail: "تنظیم پشتیبان خوانده نشد.",
  retry: "تلاش دوباره",
  offline: "سرور در دسترس نیست. اتصال را بررسی کنید.",
  role: "فقط مدیر می‌تواند این کار را انجام دهد.",
  generic: "کار انجام نشد. دوباره تلاش کنید."
};

function setupText(el, value) {
  if (el) el.textContent = value == null ? "" : String(value);
}

function setupNormalizeDigits(value) {
  return String(value || "").replace(/[\u06F0-\u06F9]/g, function (c) {
    return String(c.charCodeAt(0) - 0x06F0);
  }).replace(/[\u0660-\u0669]/g, function (c) {
    return String(c.charCodeAt(0) - 0x0660);
  });
}

function setupShowLoginOnly() {
  var setup = document.getElementById("firstRunSetup");
  var lan = document.getElementById("firstRunLanOnly");
  var login = document.getElementById("login");
  if (setup) setup.classList.add("hidden");
  if (lan) lan.classList.add("hidden");
  if (login) login.classList.remove("hidden");
}

async function setupBoot() {
  var fail = document.getElementById("setupStatusFail");
  var retry = document.getElementById("setupStatusRetry");
  if (fail) fail.classList.add("hidden");
  if (retry) retry.remove();
  try {
    var res = await fetch("/api/operator/setup/status", { credentials: "include" });
    if (!res.ok) throw new Error("status");
    var body = await res.json();
    if (body && body.needsSetup && body.canSetupHere) {
      setupRenderForm();
      return;
    }
    if (body && body.needsSetup && !body.canSetupHere) {
      var login = document.getElementById("login");
      var setup = document.getElementById("firstRunSetup");
      var lan = document.getElementById("firstRunLanOnly");
      if (login) login.classList.add("hidden");
      if (setup) setup.classList.add("hidden");
      if (lan) {
        lan.replaceChildren();
        var lanLockup = document.createElement("img");
        lanLockup.id = "firstRunLanLockup";
        lanLockup.alt = "";
        lanLockup.src =
          "/operator/brand/checkpoint-lockup-stacked-" +
          (cpReadTheme() === "dark" ? "dark" : "light") +
          ".svg";
        lan.appendChild(lanLockup);
        var lanMsg = document.createElement("p");
        setupText(lanMsg, SETUP_COPY.lanOnly);
        lan.appendChild(lanMsg);
        lan.classList.remove("hidden");
      }
      return;
    }
    setupShowLoginOnly();
  } catch (_) {
    setupShowLoginOnly();
    if (fail) {
      setupText(fail, SETUP_COPY.statusFail);
      fail.classList.remove("hidden");
    }
    var login = document.getElementById("login");
    if (login && !document.getElementById("setupStatusRetry")) {
      retry = document.createElement("button");
      retry.type = "button";
      retry.id = "setupStatusRetry";
      setupText(retry, SETUP_COPY.retry);
      retry.addEventListener("click", function () { setupBoot(); });
      login.appendChild(retry);
    }
  }
}

function setupRenderForm() {
  var login = document.getElementById("login");
  var root = document.getElementById("firstRunSetup");
  if (login) login.classList.add("hidden");
  if (!root) return;
  root.classList.remove("hidden");
  root.replaceChildren();
  var lockup = document.createElement("img");
  lockup.id = "firstRunBrandLockup";
  lockup.src =
    "/operator/brand/checkpoint-lockup-stacked-" +
    (cpReadTheme() === "dark" ? "dark" : "light") +
    ".svg";
  lockup.alt = "";
  root.appendChild(lockup);
  var title = document.createElement("h1");
  title.id = "firstRunSetupTitle";
  setupText(title, SETUP_COPY.title);
  root.appendChild(title);
  var sub = document.createElement("p");
  sub.className = "setup-sub";
  setupText(sub, SETUP_COPY.subtitle);
  root.appendChild(sub);
  var cols = document.createElement("div");
  cols.className = "setup-columns";
  cols.appendChild(setupRoleCard("managers"));
  cols.appendChild(setupRoleCard("operators"));
  root.appendChild(cols);
  var show = document.createElement("label");
  show.className = "setup-check";
  var showBox = document.createElement("input");
  showBox.type = "checkbox";
  showBox.id = "setupShowPins";
  show.appendChild(showBox);
  show.appendChild(document.createTextNode(SETUP_COPY.showPins));
  root.appendChild(show);
  showBox.addEventListener("change", function () { setupSyncPinVisibility(); });
  var btn = document.createElement("button");
  btn.type = "button";
  btn.id = "setupSubmitBtn";
  btn.className = "kioskpw-save";
  setupText(btn, SETUP_COPY.submit);
  root.appendChild(btn);
  var err = document.createElement("p");
  err.id = "setupServerError";
  err.setAttribute("role", "alert");
  root.appendChild(err);
  var live = document.createElement("p");
  live.id = "setupLive";
  live.setAttribute("aria-live", "polite");
  root.appendChild(live);
  btn.addEventListener("click", setupSubmit);
}

function setupCardTitle(kind, index) {
  var ord = SETUP_COPY.ordinals[index] || String(index);
  return (kind === "managers" ? "مدیر " : "اپراتور ") + ord;
}

function setupRoleCard(kind) {
  var isMgr = kind === "managers";
  var section = document.createElement("section");
  section.className = "setup-card";
  section.setAttribute("aria-labelledby", isMgr ? "setupManagersTitle" : "setupOperatorsTitle");
  var h2 = document.createElement("h2");
  h2.id = isMgr ? "setupManagersTitle" : "setupOperatorsTitle";
  setupText(h2, isMgr ? SETUP_COPY.managersTitle : SETUP_COPY.operatorsTitle);
  var body = document.createElement("p");
  body.className = "setup-sub";
  setupText(body, isMgr ? SETUP_COPY.managersBody : SETUP_COPY.operatorsBody);
  section.appendChild(h2);
  section.appendChild(body);
  section.appendChild(setupAccountCard(kind, 1, true));
  var more = document.createElement("label");
  more.className = "setup-check";
  var box = document.createElement("input");
  box.type = "checkbox";
  box.id = isMgr ? "setupMoreManagers" : "setupMoreOperators";
  more.appendChild(box);
  more.appendChild(document.createTextNode(isMgr ? SETUP_COPY.managersMore : SETUP_COPY.operatorsMore));
  section.appendChild(more);
  var countWrap = document.createElement("div");
  countWrap.id = isMgr ? "setupManagerCountWrap" : "setupOperatorCountWrap";
  countWrap.className = "hidden";
  var countLabel = document.createElement("label");
  setupText(countLabel, isMgr ? SETUP_COPY.managersCount : SETUP_COPY.operatorsCount);
  var select = document.createElement("select");
  select.id = isMgr ? "setupManagerCount" : "setupOperatorCount";
  for (var n = 1; n <= 9; n++) {
    var opt = document.createElement("option");
    opt.value = String(n);
    setupText(opt, SETUP_COPY.faDigits[n]);
    select.appendChild(opt);
  }
  countLabel.appendChild(select);
  countWrap.appendChild(countLabel);
  section.appendChild(countWrap);
  var extras = document.createElement("div");
  extras.id = isMgr ? "setupManagerExtras" : "setupOperatorExtras";
  extras.setAttribute("aria-live", "polite");
  section.appendChild(extras);
  function sync() {
    countWrap.classList.toggle("hidden", !box.checked);
    extras.classList.toggle("hidden", !box.checked);
    if (!box.checked) return;
    var count = parseInt(select.value, 10) || 1;
    var want = count + 1;
    for (var i = 2; i <= 10; i++) {
      var existing = extras.querySelector('[data-setup-card="' + kind + "-" + i + '"]');
      if (i <= want) {
        if (!existing) extras.appendChild(setupAccountCard(kind, i, false));
        else existing.classList.remove("hidden");
      } else if (existing) {
        existing.classList.add("hidden");
      }
    }
    setupSyncPinVisibility();
  }
  box.addEventListener("change", sync);
  select.addEventListener("change", sync);
  return section;
}

function setupAccountCard(kind, index, required) {
  var card = document.createElement("div");
  card.className = "setup-account";
  card.setAttribute("data-setup-card", kind + "-" + index);
  card.setAttribute("role", "group");
  var titleId = "setupCardTitle-" + kind + "-" + index;
  card.setAttribute("aria-labelledby", titleId);
  var h = document.createElement("h3");
  h.id = titleId;
  var label = index === 1
    ? (kind === "managers" ? SETUP_COPY.manager1 : SETUP_COPY.operator1)
    : setupCardTitle(kind, index);
  setupText(h, required ? label + " " + SETUP_COPY.required : label);
  card.appendChild(h);
  card.appendChild(setupField(kind, index, "username", SETUP_COPY.username, "text", SETUP_COPY.usernameHint));
  card.appendChild(setupField(kind, index, "pin", SETUP_COPY.pin, "password", SETUP_COPY.pinHint));
  card.appendChild(setupField(kind, index, "pinConfirm", SETUP_COPY.pinRepeat, "password", ""));
  return card;
}

function setupField(kind, index, field, labelText, type, hint) {
  var wrap = document.createElement("div");
  wrap.className = "cp-field";
  var id = "setup-" + kind + "-" + index + "-" + field;
  var label = document.createElement("label");
  label.setAttribute("for", id);
  setupText(label, labelText);
  wrap.appendChild(label);
  var input = document.createElement("input");
  input.id = id;
  input.type = type;
  input.dir = "ltr";
  input.spellcheck = false;
  input.setAttribute("data-setup-kind", kind);
  input.setAttribute("data-setup-index", String(index));
  input.setAttribute("data-setup-field", field);
  if (field === "username") {
    input.setAttribute("autocomplete", "off");
    input.setAttribute("autocapitalize", "off");
    input.maxLength = 20;
  } else {
    input.setAttribute("data-setup-pin", "1");
    input.setAttribute("autocomplete", "new-password");
    input.maxLength = 32;
  }
  if (field !== "username") {
    var row = document.createElement("div");
    row.className = "kioskpw-input-row";
    row.appendChild(input);
    var eye = document.createElement("button");
    eye.type = "button";
    eye.className = "kioskpw-eye pin-eye-btn";
    eye.setAttribute("aria-label", SETUP_COPY.eyeShow);
    eye.setAttribute("aria-pressed", "false");
    eye.addEventListener("click", function () {
      var show = input.type === "password";
      input.type = show ? "text" : "password";
      eye.setAttribute("aria-pressed", show ? "true" : "false");
      eye.setAttribute("aria-label", show ? SETUP_COPY.eyeHide : SETUP_COPY.eyeShow);
    });
    row.appendChild(eye);
    wrap.appendChild(row);
  } else {
    wrap.appendChild(input);
  }
  if (hint) {
    var help = document.createElement("p");
    help.className = "cp-field-helper";
    setupText(help, hint);
    wrap.appendChild(help);
  }
  var err = document.createElement("span");
  err.className = "cp-field-error";
  err.id = "setup-error-" + kind + "-" + index + "-" + field;
  err.setAttribute("data-setup-error", kind + "-" + index + "-" + field);
  wrap.appendChild(err);
  input.setAttribute("aria-describedby", err.id);
  input.addEventListener("input", function () { setupClearFieldError(input); });
  return wrap;
}

function setupClearFieldError(input) {
  input.removeAttribute("aria-invalid");
  var err = document.querySelector('[data-setup-error="' + input.getAttribute("data-setup-kind") + "-" + input.getAttribute("data-setup-index") + "-" + input.getAttribute("data-setup-field") + '"]');
  setupText(err, "");
}

function setupSyncPinVisibility() {
  var showBox = document.getElementById("setupShowPins");
  var show = !!(showBox && showBox.checked);
  document.querySelectorAll("#firstRunSetup input[data-setup-pin]").forEach(function (input) {
    input.type = show ? "text" : "password";
    var eye = input.parentNode && input.parentNode.querySelector(".kioskpw-eye");
    if (eye) {
      eye.setAttribute("aria-pressed", show ? "true" : "false");
      eye.setAttribute("aria-label", show ? SETUP_COPY.eyeHide : SETUP_COPY.eyeShow);
    }
  });
}

function setupVisibleCards() {
  var cards = [];
  document.querySelectorAll("#firstRunSetup [data-setup-card]").forEach(function (card) {
    if (card.classList.contains("hidden")) return;
    var extras = card.parentNode;
    if (extras && extras.classList && extras.classList.contains("hidden")) return;
    cards.push(card);
  });
  return cards;
}

function setupReadCard(card) {
  function val(field) {
    var input = card.querySelector('[data-setup-field="' + field + '"]');
    return input ? input.value : "";
  }
  var kind = (card.getAttribute("data-setup-card") || "").split("-")[0];
  return {
    kind: kind,
    index: (card.getAttribute("data-setup-card") || "").split("-")[1],
    username: String(val("username") || "").trim(),
    pin: setupNormalizeDigits(val("pin")),
    pinConfirm: setupNormalizeDigits(val("pinConfirm")),
    role: kind === "managers" ? "Manager" : "Operator"
  };
}

function setupMarkField(kind, index, field, msg) {
  var input = document.querySelector('[data-setup-kind="' + kind + '"][data-setup-index="' + index + '"][data-setup-field="' + field + '"]');
  var el = document.querySelector('[data-setup-error="' + kind + "-" + index + "-" + field + '"]');
  setupText(el, msg);
  if (input) input.setAttribute("aria-invalid", "true");
  return input;
}

function setupValidate() {
  var cards = setupVisibleCards().map(setupReadCard);
  var seen = {};
  var firstBad = null;
  cards.forEach(function (row) {
    ["username", "pin", "pinConfirm"].forEach(function (field) {
      var input = document.querySelector('[data-setup-kind="' + row.kind + '"][data-setup-index="' + row.index + '"][data-setup-field="' + field + '"]');
      if (input) input.removeAttribute("aria-invalid");
      var el = document.querySelector('[data-setup-error="' + row.kind + "-" + row.index + "-" + field + '"]');
      setupText(el, "");
    });
    function mark(field, msg) {
      var input = setupMarkField(row.kind, row.index, field, msg);
      if (!firstBad) firstBad = input;
    }
    if (!row.username) mark("username", SETUP_COPY.errUserEmpty);
    else if (row.username.length < 3 || row.username.length > 20) mark("username", SETUP_COPY.errUserLen);
    else if (!/^[A-Za-z0-9_.]+$/.test(row.username)) mark("username", SETUP_COPY.errUserChars);
    else if (seen[row.username.toLowerCase()]) mark("username", SETUP_COPY.errUserDup);
    else seen[row.username.toLowerCase()] = true;
    if (!row.pin) mark("pin", SETUP_COPY.errPinEmpty);
    else if (row.pin.length < 4 || row.pin.length > 32 || !/^[A-Za-z0-9]+$/.test(row.pin)) mark("pin", SETUP_COPY.errPinLen);
    else if (row.pin === "1234" || row.pin === "1111" || row.pin === "0000" || /^(.)\1+$/.test(row.pin)) mark("pin", SETUP_COPY.errPinWeak);
    if (!row.pinConfirm) mark("pinConfirm", SETUP_COPY.errPin2Empty);
    else if (row.pinConfirm !== row.pin) mark("pinConfirm", SETUP_COPY.errPin2Match);
  });
  if (firstBad) firstBad.focus();
  return firstBad ? null : cards;
}

function setupSetReadonly(on) {
  document.querySelectorAll("#firstRunSetup input").forEach(function (input) {
    input.readOnly = !!on;
  });
}

function setupClearPasswords() {
  document.querySelectorAll("#firstRunSetup input[data-setup-pin]").forEach(function (input) {
    input.value = "";
  });
}

async function setupSubmit() {
  var btn = document.getElementById("setupSubmitBtn");
  var err = document.getElementById("setupServerError");
  setupText(err, "");
  var cards = setupValidate();
  if (!cards) return;
  if (btn) {
    btn.disabled = true;
    btn.setAttribute("aria-busy", "true");
    setupText(btn, SETUP_COPY.submitting);
  }
  setupSetReadonly(true);
  try {
    var res = await fetch("/api/operator/setup", {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ users: cards.map(function (c) {
        return { username: c.username, pin: c.pin, pinConfirm: c.pinConfirm, role: c.role };
      }) })
    });
    var body = {};
    try { body = await res.json(); } catch (_) {}
    if (res.status === 409) {
      setupClearPasswords();
      setupShowLoginOnly();
      var already = document.getElementById("setupAlreadyBanner");
      if (already) {
        setupText(already, SETUP_COPY.alreadyDone);
        already.classList.remove("hidden");
      }
      return;
    }
    if (!res.ok) {
      setupText(err, normalizeOperatorDisplayMessage(body.message || BACKUP_COPY.generic));
      if (body && body.index != null && body.field) {
        var card = cards[body.index];
        if (card) {
          var input = setupMarkField(card.kind, card.index, body.field, normalizeOperatorDisplayMessage(body.message || BACKUP_COPY.generic));
          if (input) input.focus();
        }
      }
      return;
    }
    var firstManager = cards.filter(function (c) { return c.role === "Manager"; })[0];
    setupClearPasswords();
    setupShowLoginOnly();
    var done = document.getElementById("setupDoneBanner");
    if (done) {
      setupText(done, SETUP_COPY.done);
      done.classList.remove("hidden");
    }
    var username = document.getElementById("username");
    var pin = document.getElementById("pin");
    if (username && firstManager) username.value = firstManager.username;
    if (pin) {
      pin.value = "";
      pin.focus();
    }
  } catch (_) {
    setupText(err, BACKUP_COPY.offline);
  } finally {
    setupSetReadonly(false);
    if (btn) {
      btn.disabled = false;
      btn.removeAttribute("aria-busy");
      setupText(btn, SETUP_COPY.submit);
    }
  }
}

function backupDestroyUi() {
  var section = document.getElementById("backupSecondarySection");
  if (section) section.remove();
}

function backupRefreshForRole(role) {
  if (role !== "Manager" && role !== "Owner") {
    backupDestroyUi();
    return;
  }
  backupEnsureUi();
}

function backupEnsureUi() {
  var mgr = document.getElementById("managerPanel");
  if (!mgr) return;
  if (document.getElementById("backupSecondarySection")) {
    backupLoad();
    return;
  }
  var section = document.createElement("section");
  section.id = "backupSecondarySection";
  section.setAttribute("aria-labelledby", "backupSecondaryTitle");
  var h = document.createElement("h3");
  h.id = "backupSecondaryTitle";
  setupText(h, BACKUP_COPY.title);
  var body = document.createElement("p");
  body.className = "backup-muted";
  setupText(body, BACKUP_COPY.body);
  var h4 = document.createElement("h4");
  setupText(h4, BACKUP_COPY.secondaryTitle);
  var cap = document.createElement("p");
  cap.className = "backup-muted";
  setupText(cap, BACKUP_COPY.secondaryBody);
  var field = document.createElement("div");
  field.className = "cp-field";
  var label = document.createElement("label");
  label.setAttribute("for", "backupSecondaryPath");
  setupText(label, BACKUP_COPY.pathLabel);
  var input = document.createElement("input");
  input.id = "backupSecondaryPath";
  input.dir = "ltr";
  input.placeholder = BACKUP_COPY.placeholder;
  input.setAttribute("autocomplete", "off");
  input.setAttribute("spellcheck", "false");
  input.setAttribute("autocapitalize", "off");
  var hint = document.createElement("p");
  hint.className = "cp-field-helper";
  hint.id = "backupSecondaryHint";
  hint.innerHTML =
    `مسیر پیش‌فرض پشتیبان اصلی: ${backupPathBdi("C:\\ProgramData\\Checkpoint\\backups")}. ` +
    `مثال: ${backupPathBdi("D:\\CheckpointBackup")} یا ${backupPathBdi("E:\\Checkpoint\\backups")}`;
  var fieldErr = document.createElement("p");
  fieldErr.id = "backupFieldError";
  fieldErr.className = "cp-field-error";
  fieldErr.setAttribute("role", "alert");
  field.appendChild(label);
  field.appendChild(input);
  field.appendChild(hint);
  field.appendChild(fieldErr);
  var warn = document.createElement("p");
  warn.id = "backupSecondaryWarn";
  warn.className = "alert cp-warning";
  warn.setAttribute("role", "status");
  var actions = document.createElement("div");
  actions.className = "backup-actions";
  var saveBtn = document.createElement("button");
  saveBtn.type = "button";
  saveBtn.id = "backupSaveBtn";
  setupText(saveBtn, BACKUP_COPY.save);
  var checkBtn = document.createElement("button");
  checkBtn.type = "button";
  checkBtn.id = "backupCheckBtn";
  setupText(checkBtn, BACKUP_COPY.check);
  actions.appendChild(saveBtn);
  actions.appendChild(checkBtn);
  var result = document.createElement("p");
  result.id = "backupSaveResult";
  result.setAttribute("role", "status");
  section.appendChild(h);
  section.appendChild(body);
  section.appendChild(h4);
  section.appendChild(cap);
  section.appendChild(field);
  section.appendChild(warn);
  section.appendChild(actions);
  section.appendChild(result);
  var users = document.getElementById("usersAdminSection");
  if (users && users.parentNode === mgr) {
    if (users.nextSibling) mgr.insertBefore(section, users.nextSibling);
    else mgr.appendChild(section);
  } else {
    var kiosk = document.getElementById("kioskPasswordsSection");
    if (kiosk && kiosk.parentNode === mgr) {
      if (kiosk.nextSibling) mgr.insertBefore(section, kiosk.nextSibling);
      else mgr.appendChild(section);
    } else mgr.appendChild(section);
  }
  input.addEventListener("input", function () {
    backupClearFieldError();
    backupSetResult("", "");
    backupPaintWarning(input.value, "");
  });
  checkBtn.addEventListener("click", backupCheck);
  saveBtn.addEventListener("click", backupSave);
  backupLoad();
}

var backupPrimaryDir = "";

function backupDriveLetter(path) {
  if (!path || path.length < 2 || path.charAt(1) !== ":") return "";
  return path.charAt(0).toUpperCase();
}

function backupPaintBody() {
  var section = document.getElementById("backupSecondarySection");
  if (!section) return;
  var body = section.querySelector("p.backup-muted");
  if (!body) return;
  if (backupPrimaryDir) {
    body.innerHTML = `پشتیبان روزانه ساعت ۹ صبح در ${backupPathBdi(backupPrimaryDir)} ساخته می‌شود. هیچ پشتیبانی خودکار پاک نمی‌شود.`;
  } else {
    setupText(body, BACKUP_COPY.body);
  }
}

function backupPaintWarning(path, serverWarning) {
  var warn = document.getElementById("backupSecondaryWarn");
  if (!warn) return;
  var text = "";
  var primaryDrive = backupDriveLetter(backupPrimaryDir);
  var pathDrive = backupDriveLetter(path);
  if (serverWarning === "runtime_unavailable") text = BACKUP_COPY.warnUnavailable;
  else if (serverWarning === "same_drive" || (path && primaryDrive && pathDrive && pathDrive === primaryDrive)) text = BACKUP_COPY.warnSame;
  else if (!path) text = BACKUP_COPY.warnEmpty;
  setupText(warn, text);
  warn.classList.toggle("hidden", !text);
}

function backupSetResult(text, kind) {
  var result = document.getElementById("backupSaveResult");
  if (!result) return;
  setupText(result, text || "");
  result.classList.toggle("backup-ok", kind === "ok");
  result.classList.toggle("backup-err", kind === "err");
}

function backupShowFieldError(msg) {
  var input = document.getElementById("backupSecondaryPath");
  var err = document.getElementById("backupFieldError");
  setupText(err, msg || "");
  if (input) {
    if (msg) input.setAttribute("aria-invalid", "true");
    else input.removeAttribute("aria-invalid");
  }
}

function backupClearFieldError() {
  backupShowFieldError("");
}

function backupSetBusy(on) {
  var saveBtn = document.getElementById("backupSaveBtn");
  var checkBtn = document.getElementById("backupCheckBtn");
  var input = document.getElementById("backupSecondaryPath");
  if (saveBtn) {
    saveBtn.disabled = !!on;
    setupText(saveBtn, on ? BACKUP_COPY.saving : BACKUP_COPY.save);
  }
  if (checkBtn) checkBtn.disabled = !!on;
  if (input) input.readOnly = !!on;
}

async function backupLoad() {
  var input = document.getElementById("backupSecondaryPath");
  var retry = document.getElementById("backupRetryBtn");
  if (retry) retry.remove();
  try {
    var data = await api("/api/operator/settings/backup");
    backupPrimaryDir = data.primaryBackupDir || "";
    backupPaintBody();
    if (input) {
      input.value = data.secondaryBackupDir || "";
      input.readOnly = false;
      input.disabled = false;
    }
    backupPaintWarning(input ? input.value : "", data.warning || "");
  } catch (e) {
    if (input) {
      input.readOnly = true;
      input.disabled = true;
    }
    backupShowFieldError(e && e.status === 403 ? BACKUP_COPY.role : BACKUP_COPY.readFail);
    var section = document.getElementById("backupSecondarySection");
    if (section && !document.getElementById("backupRetryBtn")) {
      retry = document.createElement("button");
      retry.type = "button";
      retry.id = "backupRetryBtn";
      setupText(retry, BACKUP_COPY.retry);
      retry.addEventListener("click", function () { backupLoad(); });
      section.appendChild(retry);
    }
  }
}

async function backupCheck() {
  var input = document.getElementById("backupSecondaryPath");
  backupClearFieldError();
  backupSetResult("", "");
  if (!input || !String(input.value || "").trim()) {
    backupPaintWarning("", "");
    return;
  }
  try {
    var res = await fetch("/api/operator/settings/backup/check", {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ secondaryBackupDir: input.value })
    });
    var body = await res.json();
    if (!res.ok) {
      backupShowFieldError(normalizeOperatorDisplayMessage(body.message || BACKUP_COPY.generic));
      return;
    }
    backupSetResult(BACKUP_COPY.checkOk, "ok");
    backupPaintWarning(input.value, body.warning || "");
  } catch (_) {
    backupShowFieldError(BACKUP_COPY.offline);
  }
}

async function backupSave() {
  var input = document.getElementById("backupSecondaryPath");
  backupClearFieldError();
  backupSetResult("", "");
  backupSetBusy(true);
  try {
    var res = await fetch("/api/operator/settings/backup", {
      method: "PUT",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ secondaryBackupDir: input ? input.value : "" })
    });
    var body = await res.json();
    if (!res.ok) {
      backupShowFieldError(normalizeOperatorDisplayMessage(body.message || BACKUP_COPY.generic));
      return;
    }
    backupSetResult((input && !input.value) ? BACKUP_COPY.savedCleared : BACKUP_COPY.saved, "ok");
    backupPaintWarning(input ? input.value : "", body.warning || "");
  } catch (_) {
    backupShowFieldError(BACKUP_COPY.offline);
  } finally {
    backupSetBusy(false);
  }
}

// --- wave2 settings CRUD + start overlay (Variant C MVP wave 2) ---
var W2_MISSING_TARIFF_MSG = "برای این ترکیب نرخ پایه تعریف نشده است.";
var W2_TABS = [
  { id: "legacy", label: "نرخ‌ها و تنظیمات" },
  { id: "stations", label: "مدیریت ایستگاه‌ها" },
  { id: "consoleRates", label: "نرخ پایهٔ کنسول و میز" },
  { id: "buffet", label: "بوفه و خدمات" },
];

function w2EnsureShell() {
  var shift = document.getElementById("shiftPanel");
  if (!shift || document.getElementById("w2SettingsShell")) return;
  var shell = document.createElement("section");
  shell.id = "w2SettingsShell";
  shell.className = "panel";
  shell.innerHTML =
    '<h2>نرخ‌ها و تنظیمات</h2>' +
    '<div class="w2-tabs" role="tablist" id="w2TabBar"></div>' +
    '<section id="w2PanelStations" class="w2-panel"><h3>فهرست ایستگاه‌ها</h3>' +
    '<p class="w2-muted">در نصب تازه فقط «بوفه» هست؛ ایستگاه‌های PS5، کنسول، میز و PC از همین‌جا اضافه می‌شوند.</p>' +
    '<button type="button" id="w2StationRefreshBtn">تازه‌سازی</button> ' +
    '<button type="button" id="w2StationAddBtn" class="cp-btn cp-btn-primary">افزودن ایستگاه</button>' +
    '<p id="w2StationsErr" class="cp-server-error hidden" role="alert"></p>' +
    '<div id="w2StationsHost"></div></section>' +
    '<section id="w2PanelConsoleRates" class="w2-panel"><h3>نرخ پایهٔ کنسول و میز</h3>' +
    '<p class="w2-muted">نرخ هر جلسه هنگام شروع از همین جدول خوانده می‌شود: نوع/گروه ایستگاه + تعداد دسته + آنلاین/آفلاین + روز/شب.</p>' +
    '<div id="w2RatesHost"></div><p id="w2RatesErr" class="cp-server-error hidden"></p>' +
    '<button type="button" id="w2RatesSaveBtn" class="cp-btn cp-btn-primary">ذخیرهٔ نرخ‌ها</button></section>' +
    '<section id="w2PanelBuffet" class="w2-panel"><h3>بوفه و خدمات</h3>' +
    '<p class="w2-muted w2-buffet-count">۰ مورد در کاتالوگ</p>' +
    '<div id="w2BuffetHost"></div></section>';
  shift.insertBefore(shell, shift.firstChild);
  var bar = document.getElementById("w2TabBar");
  W2_TABS.forEach(function (tab) {
    var btn = document.createElement("button");
    btn.type = "button";
    btn.className = "w2-tab";
    btn.setAttribute("role", "tab");
    btn.dataset.w2Tab = tab.id;
    btn.textContent = tab.label;
    btn.addEventListener("click", function () {
      w2SelectTab(tab.id);
    });
    bar.appendChild(btn);
  });
  document.getElementById("w2StationRefreshBtn").onclick = function () {
    void w2LoadStations();
  };
  document.getElementById("w2StationAddBtn").onclick = function () {
    void w2StationForm(null);
  };
  document.getElementById("w2RatesSaveBtn").onclick = function () {
    void w2SaveConsoleRates();
  };
}

function w2SelectTab(tabId) {
  var app = document.getElementById("app");
  if (!app) return;
  app.setAttribute("data-w2-tab", tabId || "legacy");
  document.querySelectorAll(".w2-tab").forEach(function (b) {
    b.setAttribute("aria-selected", b.dataset.w2Tab === tabId ? "true" : "false");
  });
  document.querySelectorAll(".w2-panel").forEach(function (p) {
    p.classList.toggle("w2-active", p.id === "w2Panel" + (tabId === "stations" ? "Stations" : tabId === "consoleRates" ? "ConsoleRates" : tabId === "buffet" ? "Buffet" : ""));
  });
  if (tabId === "stations") void w2LoadStations();
  if (tabId === "consoleRates") void w2LoadConsoleRates();
  if (tabId === "buffet") void w2LoadBuffet();
}

function w2OnSettingsNav() {
  if (!navIsManagerRole(currentRole)) return;
  w2EnsureShell();
  w2SelectTab("legacy");
}

function w2GroupPillLabel(groupId) {
  var g = String(groupId || "");
  if (g === "ps5") return "PS5";
  if (g === "console") return "کنسول";
  if (g === "table") return "میز";
  if (g === "pc-normal") return "PC عادی";
  if (g === "pc-vip") return "PC ویژه";
  if (g === "buffet-only") return "بوفه";
  return g;
}

function w2SessionStatusLabel(state) {
  if (state === "busy") return "مشغول";
  if (state === "awaiting") return "منتظر پرداخت";
  return "آزاد";
}

var w2StationsFilter = "all";
var w2StationsGroupFilter = "all";
var w2StationsRowsCache = [];

function w2CustomerSearchFetch(q) {
  return api("/api/operator/customers/search?q=" + encodeURIComponent(String(q || "").trim()));
}

async function w2LoadStations() {
  var host = document.getElementById("w2StationsHost");
  var err = document.getElementById("w2StationsErr");
  if (!host) return;
  if (err) err.classList.add("hidden");
  try {
    w2StationsRowsCache = await api("/api/operator/stations/admin");
    w2RenderStationsUi(host);
  } catch (e) {
    if (err) {
      err.textContent = e?.message || "فهرست ایستگاه‌ها خوانده نشد.";
      err.classList.remove("hidden");
    }
    host.replaceChildren();
  }
}

function w2FilteredStations() {
  var rows = w2StationsRowsCache || [];
  var out = rows;
  if (w2StationsFilter === "active") out = out.filter(function (s) { return s.isActive; });
  if (w2StationsFilter === "inactive") out = out.filter(function (s) { return !s.isActive; });
  if (w2StationsGroupFilter !== "all") {
    out = out.filter(function (s) {
      return String(s.groupId) === w2StationsGroupFilter;
    });
  }
  return out;
}

function w2RenderStationsUi(host) {
  host.replaceChildren();
  var chips = document.createElement("div");
  chips.className = "w2-filter-chips";
  [
    { id: "all", label: "همه" },
    { id: "active", label: "فعال" },
    { id: "inactive", label: "غیرفعال" },
  ].forEach(function (c) {
    var b = document.createElement("button");
    b.type = "button";
    b.className = "w2-filter-chip";
    if (w2StationsFilter === c.id) b.setAttribute("aria-pressed", "true");
    b.textContent = c.label;
    b.onclick = function () {
      w2StationsFilter = c.id;
      w2RenderStationsUi(host);
    };
    chips.appendChild(b);
  });
  var groupChips = document.createElement("div");
  groupChips.className = "w2-filter-chips";
  [{ id: "all", label: "همهٔ گروه‌ها" }]
    .concat(
      ["ps5", "console", "table", "pc-normal", "pc-vip"].map(function (gid) {
        return { id: gid, label: w2GroupPillLabel(gid) };
      })
    )
    .forEach(function (c) {
      var gb = document.createElement("button");
      gb.type = "button";
      gb.className = "w2-filter-chip";
      if (w2StationsGroupFilter === c.id) gb.setAttribute("aria-pressed", "true");
      gb.textContent = c.label;
      gb.onclick = function () {
        w2StationsGroupFilter = c.id;
        w2RenderStationsUi(host);
      };
      groupChips.appendChild(gb);
    });
  var filtered = w2FilteredStations();
  var counter = document.createElement("p");
  counter.className = "w2-muted";
  counter.textContent = filtered.length + " ایستگاه";
  host.appendChild(chips);
  host.appendChild(groupChips);
  host.appendChild(counter);
  var wrap = document.createElement("div");
  wrap.className = "w2-stations-wrap";
  var table = document.createElement("table");
  table.className = "w2-stations-table w2-desktop-only";
  var thead = document.createElement("thead");
  var hr = document.createElement("tr");
  ["نام", "کد", "گروه", "وضعیت جلسه", "فعال", ""].forEach(function (h) {
    var th = document.createElement("th");
    th.textContent = h;
    hr.appendChild(th);
  });
  thead.appendChild(hr);
  table.appendChild(thead);
  var tb = document.createElement("tbody");
  var cards = document.createElement("div");
  cards.className = "w2-station-cards w2-mobile-only";
  filtered.forEach(function (s) {
    var isBuffet = String(s.groupId) === "buffet-only";
    var tr = document.createElement("tr");
    if (!s.isActive) tr.className = "w2-inactive-row";
    var tdName = document.createElement("td");
    tdName.textContent = String(s.name || "");
    var tdId = document.createElement("td");
    tdId.dir = "ltr";
    tdId.textContent = String(s.id || "");
    var tdGroup = document.createElement("td");
    var pill = document.createElement("span");
    pill.className = "w2-group-pill";
    pill.textContent = w2GroupPillLabel(s.groupId);
    tdGroup.appendChild(pill);
    var tdSess = document.createElement("td");
    tdSess.textContent = w2SessionStatusLabel(s.sessionState);
    var tdAct = document.createElement("td");
    tdAct.textContent = s.isActive ? "فعال" : "غیرفعال";
    var tdBtn = document.createElement("td");
    if (!isBuffet) {
      var edit = document.createElement("button");
      edit.type = "button";
      edit.textContent = "ویرایش";
      edit.onclick = function () { void w2StationForm(s); };
      tdBtn.appendChild(edit);
      var tog = document.createElement("button");
      tog.type = "button";
      tog.textContent = s.isActive ? "غیرفعال" : "فعال";
      tog.onclick = function () { void w2ToggleStationActive(s); };
      tdBtn.appendChild(tog);
    }
    tr.appendChild(tdName);
    tr.appendChild(tdId);
    tr.appendChild(tdGroup);
    tr.appendChild(tdSess);
    tr.appendChild(tdAct);
    tr.appendChild(tdBtn);
    tb.appendChild(tr);
    var card = document.createElement("article");
    card.className = "w2-station-card" + (s.isActive ? "" : " w2-inactive-row");
    var t = document.createElement("h4");
    t.textContent = String(s.name || "");
    card.appendChild(t);
    var meta = document.createElement("p");
    meta.className = "w2-muted";
    meta.textContent =
      w2GroupPillLabel(s.groupId) +
      " · " +
      w2SessionStatusLabel(s.sessionState) +
      " · " +
      (s.isActive ? "فعال" : "غیرفعال");
    card.appendChild(meta);
    if (!isBuffet) {
      var actions = document.createElement("div");
      actions.className = "w2-card-actions";
      var e2 = document.createElement("button");
      e2.type = "button";
      e2.textContent = "ویرایش";
      e2.onclick = function () { void w2StationForm(s); };
      actions.appendChild(e2);
      var t2 = document.createElement("button");
      t2.type = "button";
      t2.textContent = s.isActive ? "غیرفعال" : "فعال";
      t2.onclick = function () { void w2ToggleStationActive(s); };
      actions.appendChild(t2);
      card.appendChild(actions);
    }
    cards.appendChild(card);
  });
  table.appendChild(tb);
  wrap.appendChild(table);
  wrap.appendChild(cards);
  host.appendChild(wrap);
}

async function w2ToggleStationActive(row) {
  var path =
    "/api/operator/stations/admin/" +
    encodeURIComponent(row.id) +
    (row.isActive ? "/deactivate" : "/activate");
  try {
    await api(path, { method: "POST" });
    await w2LoadStations();
    await refreshGrid();
  } catch (e) {
    showError(e?.message || "ایستگاه غیرفعال نشد.");
  }
}

async function w2StationForm(existing) {
  if (typeof cpForm !== "function") return;
  var groups = [
    { id: "ps5", title: "PS5" },
    { id: "console", title: "کنسول" },
    { id: "table", title: "میز" },
    { id: "pc-normal", title: "PC عادی" },
    { id: "pc-vip", title: "PC ویژه" },
  ];
  await cpForm({
    title: existing ? "ویرایش ایستگاه" : "افزودن ایستگاه",
    confirmLabel: existing ? "ذخیرهٔ تغییرات" : "افزودن ایستگاه",
    cancelLabel: "انصراف",
    fields: [
      { kind: "text", name: "name", label: "نام ایستگاه", value: existing?.name || "" },
      {
        kind: "text",
        name: "id",
        label: "شماره/کد",
        value: existing?.id || "",
        disabled: !!existing,
      },
      {
        kind: "radios",
        name: "groupId",
        hideId: true,
        items: groups.map(function (g) {
          return { id: g.id, title: g.title };
        }),
        value: existing?.groupId || "console",
      },
    ],
    onSubmit: async function (values) {
      if (existing) {
        await api("/api/operator/stations/admin/" + encodeURIComponent(existing.id), {
          method: "PATCH",
          body: JSON.stringify({ name: values.name, groupId: values.groupId }),
        });
      } else {
        await api("/api/operator/stations/admin", {
          method: "POST",
          body: JSON.stringify({ id: values.id, name: values.name, groupId: values.groupId }),
        });
      }
      await w2LoadStations();
      await refreshGrid();
    },
  });
}

var w2RatesDraft = null;
var w2RatesGroupId = "ps5";

function w2RateInputKey(groupId, playerCount, mode, isSpecialBand) {
  return groupId + "|" + playerCount + "|" + mode + "|" + (isSpecialBand ? "1" : "0");
}

async function w2LoadConsoleRates() {
  var host = document.getElementById("w2RatesHost");
  if (!host) return;
  try {
    var groups = await api("/api/operator/console-table-rates");
    w2RatesDraft = groups;
    host.replaceChildren();
    var seg = document.createElement("div");
    seg.className = "w2-rates-seg w2-mobile-only";
    var labels = { ps5: "PS5", console: "کنسول", table: "میز" };
    ["ps5", "console", "table"].forEach(function (gid) {
      var b = document.createElement("button");
      b.type = "button";
      b.className = "w2-tab";
      b.textContent = labels[gid] || gid;
      b.setAttribute("aria-selected", w2RatesGroupId === gid ? "true" : "false");
      b.onclick = function () {
        w2RatesGroupId = gid;
        void w2LoadConsoleRates();
      };
      seg.appendChild(b);
    });
    host.appendChild(seg);
    (groups || []).forEach(function (g) {
      if (w2RatesGroupId && g.groupId !== w2RatesGroupId && window.innerWidth < 600) return;
      var card = document.createElement("div");
      card.className = "panel w2-rate-card";
      card.dataset.groupId = g.groupId;
      var h = document.createElement("h4");
      h.textContent = String(g.displayName || g.groupId);
      card.appendChild(h);
      var grid = document.createElement("table");
      grid.className = "w2-rate-matrix";
      var isPs5 = g.groupId === "ps5";
      var head = document.createElement("tr");
      ["تعداد", "آنلاین روز", "آنلاین شب", "آفلاین روز", "آفلاین شب"].forEach(function (t) {
        var th = document.createElement("th");
        th.textContent = t;
        head.appendChild(th);
      });
      grid.appendChild(head);
      (g.rows || []).forEach(function (row) {
        var tr = document.createElement("tr");
        var tdPc = document.createElement("td");
        tdPc.textContent = String(row.playerCount);
        tr.appendChild(tdPc);
        [
          { v: row.onlineDay, mode: "Online", band: false },
          { v: row.onlineNight, mode: "Online", band: true },
          { v: row.offlineDay, mode: "Offline", band: false },
          { v: row.offlineNight, mode: "Offline", band: true },
        ].forEach(function (cell) {
          var td = document.createElement("td");
          if (isPs5 && cell.mode === "Online" && row.playerCount > 1) {
            td.textContent = "—";
          } else {
            var inp = document.createElement("input");
            inp.type = "number";
            inp.min = "1";
            inp.dir = "ltr";
            inp.dataset.w2Rate = w2RateInputKey(g.groupId, row.playerCount, cell.mode, cell.band);
            if (cell.v != null) inp.value = String(cell.v);
            td.appendChild(inp);
          }
          tr.appendChild(td);
        });
        grid.appendChild(tr);
      });
      card.appendChild(grid);
      host.appendChild(card);
    });
    var bar = document.createElement("div");
    bar.className = "w2-rates-savebar";
    var cancel = document.createElement("button");
    cancel.type = "button";
    cancel.textContent = "انصراف";
    cancel.onclick = function () { void w2LoadConsoleRates(); };
    var save = document.createElement("button");
    save.type = "button";
    save.className = "btn-primary";
    save.id = "w2RatesSaveSticky";
    save.textContent = "ذخیرهٔ نرخ‌ها";
    save.onclick = function () { void w2SaveConsoleRates(); };
    bar.appendChild(cancel);
    bar.appendChild(save);
    host.appendChild(bar);
  } catch (e) {
    host.textContent = e?.message || "";
  }
}

async function w2SaveConsoleRates() {
  if (!w2RatesDraft) return;
  var err = document.getElementById("w2RatesErr");
  for (var gi = 0; gi < w2RatesDraft.length; gi++) {
    var g = w2RatesDraft[gi];
    var cells = [];
    (g.rows || []).forEach(function (row) {
      [
        { mode: "Online", band: false, v: row.onlineDay },
        { mode: "Online", band: true, v: row.onlineNight },
        { mode: "Offline", band: false, v: row.offlineDay },
        { mode: "Offline", band: true, v: row.offlineNight },
      ].forEach(function (spec) {
        var key = w2RateInputKey(g.groupId, row.playerCount, spec.mode, spec.band);
        var inp = document.querySelector('input[data-w2-rate="' + key + '"]');
        if (!inp || inp.value === "") return;
        var hourly = Number(inp.value);
        if (!(hourly > 0)) return;
        cells.push({
          playerCount: row.playerCount,
          mode: spec.mode,
          isSpecialBand: spec.band,
          hourlyToman: hourly,
        });
      });
    });
    if (g.groupId === "ps5") {
      cells = cells.filter(function (c, i, arr) {
        if (c.mode !== "Online") return true;
        return arr.findIndex(function (x) { return x.mode === "Online" && x.isSpecialBand === c.isSpecialBand; }) === i;
      });
    }
    try {
      await api("/api/operator/console-table-rates/" + encodeURIComponent(g.groupId), {
        method: "PUT",
        body: JSON.stringify({ cells: cells }),
      });
      if (err) err.classList.add("hidden");
      if (typeof cpToast === "function") cpToast({ tone: "success", text: "نرخ‌ها ذخیره شد." });
    } catch (e) {
      if (err) {
        err.textContent = e?.message || "نرخ باید عددی بزرگ‌تر از صفر باشد.";
        err.classList.remove("hidden");
      }
      return;
    }
  }
}

var w2BuffetFilter = "all";
var w2BuffetItems = [];

async function w2LoadBuffet() {
  var host = document.getElementById("w2BuffetHost");
  if (!host) return;
  try {
    var cats = await api("/api/operator/catalog?includeInactive=true");
    w2BuffetItems = [];
    (cats || []).forEach(function (c) {
      (c.items || []).forEach(function (it) {
        w2BuffetItems.push({
          id: it.id,
          name: it.name,
          kind: it.kind,
          categoryId: c.id,
          stockQuantity: it.stockQuantity,
          unitPriceToman: it.unitPriceToman,
          isActive: it.isActive !== false,
          lowStockWarning: it.lowStockWarning,
          lowStockWarningThreshold: it.lowStockWarningThreshold,
        });
      });
    });
    var subtitle = document.querySelector("#w2PanelBuffet .w2-buffet-count");
    if (subtitle) subtitle.textContent = w2BuffetItems.length + " مورد در کاتالوگ";
    w2RenderBuffetUi(host);
  } catch (e) {
    host.textContent = e?.message || "";
  }
}

function w2BuffetFiltered() {
  return w2BuffetItems.filter(function (it) {
    if (w2BuffetFilter === "inactive") return it.isActive === false;
    if (it.isActive === false) return false;
    if (w2BuffetFilter === "food") return it.categoryId === "food";
    if (w2BuffetFilter === "all") return true;
    return it.categoryId === w2BuffetFilter;
  });
}

async function w2BuffetStockAdjust(it, delta) {
  await api("/api/operator/catalog/items/" + encodeURIComponent(it.id) + "/stock-adjust", {
    method: "POST",
    body: JSON.stringify({ delta: delta }),
  });
  await w2LoadBuffet();
}

async function w2BuffetReactivate(it) {
  await api("/api/operator/catalog/items/" + encodeURIComponent(it.id), {
    method: "PUT",
    body: JSON.stringify({
      categoryId: it.categoryId,
      name: it.name,
      kind: it.kind,
      unitPriceToman: it.unitPriceToman,
      stockQuantity: it.stockQuantity,
      lowStockWarningThreshold: it.lowStockWarningThreshold,
      reactivate: true,
    }),
  });
  await w2LoadBuffet();
}

async function w2BuffetOpenForm(existing) {
  if (typeof cpForm !== "function") return;
  await cpForm({
    title: existing ? "ویرایش مورد" : "افزودن مورد",
    confirmLabel: existing ? "ذخیره" : "افزودن",
    cancelLabel: "انصراف",
    fields: [
      {
        kind: "text",
        name: "id",
        label: "شناسه",
        value: existing?.id || "",
        disabled: !!existing,
      },
      { kind: "text", name: "name", label: "نام", value: existing?.name || "" },
      {
        kind: "select",
        name: "categoryId",
        items: [
          { id: "drinks", label: "نوشیدنی" },
          { id: "food", label: "تنقلات" },
          { id: "services", label: "خدمت" },
        ],
        value: existing?.categoryId || "drinks",
      },
      {
        kind: "radios",
        name: "kind",
        label: "نوع",
        items: [
          { id: "Stocked", title: "موجودی‌دار" },
          { id: "Service", title: "خدمت" },
        ],
        value: existing?.kind || "Stocked",
      },
      { kind: "money", name: "unitPriceToman", label: "قیمت", value: existing?.unitPriceToman ?? "" },
      { kind: "number", name: "stockQuantity", label: "موجودی", value: existing?.stockQuantity ?? "" },
      { kind: "number", name: "lowStockWarningThreshold", label: "آستانه کمبود", value: existing?.lowStockWarningThreshold ?? "" },
    ],
    onSubmit: async function (values) {
      var payload = {
        categoryId: values.categoryId,
        name: values.name,
        kind: values.kind,
        unitPriceToman: Number(values.unitPriceToman || 0),
      };
      if (values.kind === "Stocked") {
        payload.stockQuantity = Number(values.stockQuantity || 0);
        payload.lowStockWarningThreshold = Number(values.lowStockWarningThreshold || 0);
      }
      if (existing && existing.isActive === false) payload.reactivate = true;
      await api("/api/operator/catalog/items/" + encodeURIComponent(values.id), {
        method: "PUT",
        body: JSON.stringify(payload),
      });
      await w2LoadBuffet();
    },
  });
}

async function w2BuffetDeactivate(it) {
  var ok = await cpConfirm({
    title: "غیرفعال کردن مورد؟",
    body: it.name || it.id,
    confirmLabel: "غیرفعال",
    cancelLabel: "انصراف",
    tone: "danger",
  });
  if (!ok) return;
  await api("/api/operator/catalog/items/" + encodeURIComponent(it.id) + "/deactivate", { method: "POST" });
  await w2LoadBuffet();
}

function w2RenderBuffetUi(host) {
  host.replaceChildren();
  var toolbar = document.createElement("div");
  toolbar.className = "w2-buffet-toolbar";
  var addBtn = document.createElement("button");
  addBtn.type = "button";
  addBtn.className = "cp-btn cp-btn-primary";
  addBtn.textContent = "افزودن مورد";
  addBtn.onclick = function () {
    void w2BuffetOpenForm(null);
  };
  toolbar.appendChild(addBtn);
  host.appendChild(toolbar);
  var chips = document.createElement("div");
  chips.className = "w2-filter-chips";
  [
    { id: "all", label: "همه" },
    { id: "drinks", label: "نوشیدنی" },
    { id: "food", label: "تنقلات" },
    { id: "food2", label: "غذا", filter: "food" },
    { id: "services", label: "خدمت" },
    { id: "inactive", label: "غیرفعال" },
  ].forEach(function (c) {
    var id = c.filter || c.id;
    if (c.id === "food2") id = "food";
    var b = document.createElement("button");
    b.type = "button";
    b.className = "w2-filter-chip";
    b.textContent = c.label;
    if (w2BuffetFilter === id) b.setAttribute("aria-pressed", "true");
    b.onclick = function () {
      w2BuffetFilter = id;
      w2RenderBuffetUi(host);
    };
    chips.appendChild(b);
  });
  host.appendChild(chips);
  var list = document.createElement("div");
  list.className = "w2-buffet-list";
  w2BuffetFiltered().forEach(function (it) {
    var row = document.createElement("div");
    row.className = "w2-buffet-row";
    row.setAttribute("data-w2-category", it.categoryId || "");
    var title = document.createElement("span");
    title.textContent = it.name || it.id;
    row.appendChild(title);
    if (it.kind === "ServiceFixed" || it.kind === "ServiceCustom" || it.kind === "Unstocked") {
      var svc = document.createElement("span");
      svc.className = "w2-group-pill";
      svc.textContent = "خدمت";
      row.appendChild(svc);
    }
    if (it.unitPriceToman != null && it.unitPriceToman > 0) {
      var price = document.createElement("span");
      price.className = "w2-buffet-price";
      price.textContent = wrapFsi(String(it.unitPriceToman)) + " تومان";
      row.appendChild(price);
    }
    var pill = document.createElement("span");
    pill.className = "w2-stock-pill";
    var stock = it.stockQuantity;
    if (it.isActive === false) pill.textContent = "غیرفعال";
    else if (stock === 0) pill.textContent = "ناموجود";
    else if (stock == null) pill.textContent = "خدمت";
    else if (it.lowStockWarning) pill.textContent = "کمبود";
    else pill.textContent = "موجود";
    row.appendChild(pill);
    if (it.kind === "Stocked" && it.isActive !== false) {
      var step = document.createElement("span");
      step.className = "w2-stock-stepper";
      var minus = document.createElement("button");
      minus.type = "button";
      minus.className = "w2-stock-btn w2-stock-minus";
      minus.textContent = "−";
      minus.disabled = !(stock > 0);
      minus.onclick = function () {
        void w2BuffetStockAdjust(it, -1);
      };
      var plus = document.createElement("button");
      plus.type = "button";
      plus.className = "w2-stock-btn w2-stock-plus";
      plus.textContent = "+";
      plus.onclick = function () {
        void w2BuffetStockAdjust(it, 1);
      };
      step.appendChild(minus);
      step.appendChild(plus);
      row.appendChild(step);
    }
    if (it.id !== "custom-service") {
      var actions = document.createElement("span");
      actions.className = "w2-buffet-actions";
      if (it.isActive === false) {
        var react = document.createElement("button");
        react.type = "button";
        react.textContent = "فعال‌سازی مجدد";
        react.onclick = function () {
          void w2BuffetReactivate(it);
        };
        actions.appendChild(react);
      } else {
        var edit = document.createElement("button");
        edit.type = "button";
        edit.textContent = "ویرایش";
        edit.onclick = function () {
          void w2BuffetOpenForm(it);
        };
        actions.appendChild(edit);
        var off = document.createElement("button");
        off.type = "button";
        off.textContent = "غیرفعال";
        off.onclick = function () {
          void w2BuffetDeactivate(it);
        };
        actions.appendChild(off);
      }
      row.appendChild(actions);
    }
    list.appendChild(row);
  });
  host.appendChild(list);
}

async function w2OpenStartSession(tile) {
  if (!tile || typeof cpForm !== "function") {
    if (typeof ss14StartConsoleStation === "function") await ss14StartConsoleStation(tile);
    else await api("/api/operator/stations/" + encodeURIComponent(tile.id) + "/start", { method: "POST" });
    return;
  }
  var isPc = tile.groupKind === "Pc" || String(tile.groupId || "").indexOf("pc-") === 0;
  var quoteGen = 0;
  var quoteEl = null;
  var startDisabled = false;
  var sheetApi = null;
  var fields = [];
  var consoleStartDefer = null;
  if (!isPc) {
    fields.push({
      kind: "radios",
      name: "playerCount",
      label: "تعداد دسته",
      hideId: true,
      items: [1, 2, 3, 4].map(function (n) {
        return { id: String(n), title: String(n) + " دسته" };
      }),
      value: String(tile.defaultPlayerCount || 1),
    });
    fields.push({
      kind: "radios",
      name: "mode",
      label: "حالت اتصال",
      hideId: true,
      items: [
        { id: "Online", title: "آنلاین" },
        { id: "Offline", title: "آفلاین" },
      ],
      value: tile.defaultPlayMode || "Offline",
    });
  }
  if (!isPc) {
    fields.push({
      kind: "search",
      name: "customerSearch",
      label: "جستجوی مشتری (اختیاری)",
      placeholder: "\u200Eجستجو\u2026",
      emptyText: "مشتری یافت نشد.",
    });
  }
  await cpForm({
    title: "شروع جلسه",
    body:
      stationDisplayName(tile) +
      " · " +
      (tile.groupDisplayName || tile.groupId || "") +
      "\nایستگاه، تعداد دسته و حالت اتصال را انتخاب کنید.",
    confirmLabel: "شروع جلسه",
    cancelLabel: "انصراف",
    fields: fields,
    attachApi: function (apiObj) {
      sheetApi = apiObj;
      var host = document.querySelector(".cp-fields");
      if (host && !quoteEl) {
        quoteEl = document.createElement("p");
        quoteEl.className = "w2-muted";
        quoteEl.setAttribute("data-start-quote", "");
        host.appendChild(quoteEl);
      }
      if (!isPc && sheetApi?.getValues) {
        void (async function () {
          var values = sheetApi.getValues();
          var gen = ++quoteGen;
          var pc = values.playerCount || String(tile.defaultPlayerCount || 1);
          var mode = values.mode || tile.defaultPlayMode || "Offline";
          try {
            var q = await api(
              "/api/operator/stations/" +
                encodeURIComponent(tile.id) +
                "/start-quote?playerCount=" +
                encodeURIComponent(pc) +
                "&mode=" +
                encodeURIComponent(mode)
            );
            if (gen !== quoteGen) return;
            if (quoteEl)
              quoteEl.textContent =
                "نرخ ساعتی (" +
                (q.label || "") +
                "): " +
                wrapFsi(String(q.hourlyToman || "")) +
                " تومان";
          } catch (e) {
            if (gen !== quoteGen) return;
            if (quoteEl)
              quoteEl.textContent = e?.code === "tariff_not_found" ? W2_MISSING_TARIFF_MSG : "";
          }
        })();
      }
    },
    onValuesChange: async function (values) {
      if (isPc) return;
      var gen = ++quoteGen;
      var pc = values.playerCount || String(tile.defaultPlayerCount || 1);
      var mode = values.mode || tile.defaultPlayMode || "Offline";
      var pbtn = document.querySelector("#cpLayerRoot .cp-btn-primary");
      try {
        var q = await api(
          "/api/operator/stations/" +
            encodeURIComponent(tile.id) +
            "/start-quote?playerCount=" +
            encodeURIComponent(pc) +
            "&mode=" +
            encodeURIComponent(mode)
        );
        if (gen !== quoteGen) return;
        startDisabled = false;
        if (quoteEl)
          quoteEl.textContent =
            "نرخ ساعتی (" +
            (q.label || "") +
            "): " +
            wrapFsi(String(q.hourlyToman || "")) +
            " تومان";
      } catch (e) {
        if (gen !== quoteGen) return;
        startDisabled = e?.code === "tariff_not_found";
        if (quoteEl) quoteEl.textContent = startDisabled ? W2_MISSING_TARIFF_MSG : "";
      }
      if (pbtn) {
        pbtn.disabled = startDisabled;
        if (startDisabled) pbtn.setAttribute("data-cp-keep-disabled", "1");
        else pbtn.removeAttribute("data-cp-keep-disabled");
      }
    },
    onSubmit: async function (values) {
      if (startDisabled) throw new Error(W2_MISSING_TARIFF_MSG);
      var body = {};
      if (!isPc) {
        body.playerCount = Number(values.playerCount || 1);
        body.mode = values.mode || "Offline";
      }
      var custId = values.customerSearch || null;
      async function afterStart(res) {
        if (custId && res && res.id) {
          await api("/api/operator/sessions/" + encodeURIComponent(String(res.id)) + "/customer", {
            method: "PUT",
            body: JSON.stringify({ customerId: custId }),
          });
        }
        await refreshGrid();
      }
      if (ss14IsConsoleTile(tile)) {
        consoleStartDefer = { body: body, custId: custId };
        return;
      }
      var res = await api("/api/operator/stations/" + encodeURIComponent(tile.id) + "/start", {
        method: "POST",
        body: JSON.stringify(body),
      });
      await afterStart(res);
    },
  });
  if (consoleStartDefer) {
    var body = consoleStartDefer.body || {};
    var custId = consoleStartDefer.custId || null;
    async function afterStart(res) {
      if (custId && res && res.id) {
        await api("/api/operator/sessions/" + encodeURIComponent(String(res.id)) + "/customer", {
          method: "PUT",
          body: JSON.stringify({ customerId: custId }),
        });
      }
      await refreshGrid();
    }
    await ss14ShowGamePicker({
      hint: "شروع جلسه",
      mode: body.mode || tile.defaultPlayMode || "Offline",
      playerCount: body.playerCount || tile.defaultPlayerCount || 1,
      onConfirm: async function (gameTitleId) {
        if (gameTitleId != null) body.gameTitleId = gameTitleId;
        var res = await api("/api/operator/stations/" + encodeURIComponent(tile.id) + "/start", {
          method: "POST",
          body: JSON.stringify(body),
        });
        await afterStart(res);
      },
    });
  }
}
async function w2UsersOpenForm(existing) {
  if (typeof cpForm !== "function") return;
  await cpForm({
    title: existing ? "ویرایش کاربر" : "افزودن کاربر جدید",
    confirmLabel: existing ? "ذخیره" : "افزودن کاربر",
    cancelLabel: "انصراف",
    fields: existing
      ? []
      : [
          { kind: "text", name: "username", label: "نام کاربری", value: "" },
          { kind: "password", name: "pin", label: "رمز", helper: W2_PIN_HELPER, required: true },
          {
            kind: "radios",
            name: "role",
            label: "نقش",
            hideId: true,
            items: [
              { id: "Manager", title: "مدیر" },
              { id: "Operator", title: "اپراتور" },
            ],
            value: "Manager",
          },
        ],
    onSubmit: async function (values) {
      if (existing) return;
      await usersApi("/api/operator/users", {
        method: "POST",
        body: JSON.stringify({ username: values.username, pin: values.pin, role: values.role }),
      });
      await usersLoadList({ manual: true });
    },
  });
}

async function w2UsersChangeRole(row) {
  await cpForm({
    title: "تغییر نقش",
    confirmLabel: "ذخیره",
    cancelLabel: "انصراف",
    fields: [
      {
        kind: "radios",
        name: "role",
        hideId: true,
        items: [
          { id: "Manager", title: "مدیر" },
          { id: "Operator", title: "اپراتور" },
        ],
        value: row.role === "Operator" ? "Operator" : "Manager",
      },
    ],
    onSubmit: async function (values) {
      await usersApi("/api/operator/users/" + encodeURIComponent(String(row.id)) + "/role", {
        method: "PATCH",
        body: JSON.stringify({ role: values.role }),
      });
      await usersLoadList({ manual: true });
    },
  });
}

async function w2UsersChangePin(row) {
  await cpForm({
    title: "تغییر رمز",
    confirmLabel: "ذخیره",
    cancelLabel: "انصراف",
    fields: [{ kind: "password", name: "pin", label: "رمز جدید", helper: W2_PIN_HELPER }],
    onSubmit: async function (values) {
      await usersApi("/api/operator/users/" + encodeURIComponent(String(row.id)) + "/pin", {
        method: "PATCH",
        body: JSON.stringify({ pin: values.pin }),
      });
    },
  });
}

async function w2UsersToggleActive(row) {
  if (row.isActive !== false) {
    var ok = await cpConfirm({
      title: "غیرفعال کردن کاربر؟",
      body: row.username,
      confirmLabel: "غیرفعال",
      cancelLabel: "انصراف",
      tone: "danger",
    });
    if (!ok) return;
  }
  try {
    var path =
      "/api/operator/users/" +
      encodeURIComponent(String(row.id)) +
      (row.isActive === false ? "/activate" : "/deactivate");
    await usersApi(path, { method: "POST" });
    await usersLoadList({ manual: true });
  } catch (e) {
  if (e?.code === "last_active_manager" || (e?.message || "").indexOf("دست‌کم") >= 0) {
      await cpAlert({ title: "غیرفعال نشد", body: OperatorUserAdminServiceLastActiveMsg() });
    } else {
      showError(e?.message || "کاربر غیرفعال نشد.");
    }
  }
}

function OperatorUserAdminServiceLastActiveMsg() {
  return "دست‌کم یک مدیر فعال باید بماند.";
}

if (typeof window !== "undefined") {
  window.w2CustomerSearchFetch = w2CustomerSearchFetch;
}

// --- end wave2 settings ---

// --- Operator panel navigation (redesign) ---
var NAV_STORAGE_KEY = "checkpoint.nav.page";
var NAV_PAGE_LABELS = {
  hall: "سالن",
  customers: "مشتریان",
  pending: "در انتظارها",
  shift: "شیفت و صندوق",
  reports: "گزارش‌ها و فاکتورها",
  settings: "نرخ‌ها و تنظیمات",
  security: "کاربران و امنیت",
};
var CP_THEME_KEY = "checkpoint.theme";
var NAV_MORE_PAGES = ["reports", "settings", "security"];

function cpReadTheme() {
  try {
    var t = localStorage.getItem(CP_THEME_KEY) || "light";
    return t === "dark" ? "dark" : "light";
  } catch (_) {
    return "light";
  }
}

function cpApplyTheme(theme) {
  var t = theme === "dark" ? "dark" : "light";
  document.documentElement.setAttribute("data-theme", t);
  try {
    localStorage.setItem(CP_THEME_KEY, t);
  } catch (_) {}
  var suffix = t === "dark" ? "dark" : "light";
  [
    ["loginBrandLockup", "checkpoint-lockup-stacked"],
    ["firstRunBrandLockup", "checkpoint-lockup-stacked"],
    ["firstRunLanLockup", "checkpoint-lockup-stacked"],
    ["appHeaderMark", "checkpoint-mark"],
  ].forEach(function (pair) {
    var el = document.getElementById(pair[0]);
    if (el) el.src = "/operator/brand/" + pair[1] + "-" + suffix + ".svg";
  });
}

function cpThemeToggle() {
  cpApplyTheme(cpReadTheme() === "dark" ? "light" : "dark");
}

function cpThemeInit() {
  cpApplyTheme(cpReadTheme());
  document.querySelectorAll("#preAuthThemeToggle, [data-cp-theme-toggle]").forEach(function (btn) {
    if (btn.dataset.themeWired) return;
    btn.dataset.themeWired = "1";
    btn.addEventListener("click", cpThemeToggle);
  });
  if (typeof MutationObserver === "undefined") return;
  var root = document.getElementById("cpLayerRoot");
  if (!root || root.dataset.layerObs) return;
  root.dataset.layerObs = "1";
  var obs = new MutationObserver(function () {
    var open = !!document.querySelector("#cpLayerRoot .cp-scrim:not(.hidden)");
    document.body.classList.toggle("cp-layer-open", open);
  });
  obs.observe(root, { childList: true, subtree: true, attributes: true, attributeFilter: ["class"] });
}

function navPendingTabAccName(count) {
  if (count <= 0) return "در انتظارها";
  return "در انتظارها، " + navFaCount(count) + " مورد";
}

function navSyncBottomNav(pageId) {
  var bar = document.getElementById("navBottomNav");
  if (!bar) return;
  var moreActive = NAV_MORE_PAGES.indexOf(pageId) >= 0;
  var pendingN = navPendingCount();
  bar.querySelectorAll(".nav-bottom-tab").forEach(function (btn) {
    var t = btn.getAttribute("data-nav-target");
    if (t === pageId && !moreActive) btn.setAttribute("aria-current", "page");
    else if (t === "more" && moreActive) btn.setAttribute("aria-current", "page");
    else btn.removeAttribute("aria-current");
    if (t === "pending") btn.setAttribute("aria-label", navPendingTabAccName(pendingN));
    else btn.removeAttribute("aria-label");
  });
}

function navBuildBottomNav(role) {
  var ul = document.querySelector("#navBottomNav .nav-bottom-tabs");
  if (!ul) return;
  ul.replaceChildren();
  var tabs = [
    { id: "hall", label: "سالن", icon: "hall" },
    { id: "pending", label: "در انتظارها", icon: "pending", badge: true },
    { id: "customers", label: "مشتریان", icon: "customers" },
    { id: "shift", label: "شیفت و صندوق", icon: "shift" },
    { id: "more", label: "بیشتر", icon: "more" },
  ];
  tabs.forEach(function (tab) {
    var li = document.createElement("li");
    var btn = document.createElement("button");
    btn.type = "button";
    btn.className = "nav-bottom-tab";
    btn.setAttribute("data-nav-target", tab.id);
    if (tab.id === "more") {
      btn.setAttribute("aria-haspopup", "dialog");
      btn.setAttribute("aria-expanded", "false");
      btn.setAttribute("aria-controls", "cpMoreSheet");
    }
    var icon = document.createElement("span");
    icon.className = "nav-item-icon nav-icon-" + tab.icon;
    icon.setAttribute("aria-hidden", "true");
    btn.appendChild(icon);
    btn.appendChild(document.createTextNode(tab.label));
    if (tab.badge) {
      var badge = document.createElement("span");
      badge.id = "navPendingBadgeBottom";
      badge.className = "nav-pending-badge hidden";
      badge.setAttribute("aria-live", "polite");
      btn.appendChild(badge);
    }
    btn.addEventListener("click", function () {
      if (tab.id === "more") void navOpenMoreSheet(role);
      else navGo(tab.id);
    });
    li.appendChild(btn);
    ul.appendChild(li);
  });
}

function navMoreThemeRowLabel() {
  return cpReadTheme() === "dark" ? "تم روشن" : "تم تیره";
}

function navFocusPageTitle() {
  var title = document.getElementById("navPageTitle");
  if (title) {
    title.setAttribute("tabindex", "-1");
    try {
      title.focus();
    } catch (_) {}
    return;
  }
  var h1 = document.querySelector("#appHeader h1");
  if (h1) {
    h1.setAttribute("tabindex", "-1");
    try {
      h1.focus();
    } catch (_) {}
  }
}

async function navOpenMoreSheet(role) {
  var moreBtn = document.querySelector('#navBottomNav .nav-bottom-tab[data-nav-target="more"]');
  if (moreBtn) moreBtn.setAttribute("aria-expanded", "true");
  var pick = null;
  var destRows = [{ id: "reports", title: NAV_PAGE_LABELS.reports }];
  if (navIsManagerRole(role)) {
    destRows.push({ id: "settings", title: NAV_PAGE_LABELS.settings });
    destRows.push({ id: "security", title: NAV_PAGE_LABELS.security });
  }
  await cpCustom({
    title: "بیشتر",
    cancelOnly: true,
    cancelLabel: "بستن",
    isNavMoreSheet: true,
    initialFocusSelector: ".cp-more-dest-row",
    onMount: function (api) {
      var body = api.body;
      body.className = "cp-custom-body cp-more-sheet-body";
      destRows.forEach(function (row) {
        var btn = document.createElement("button");
        btn.type = "button";
        btn.className = "cp-more-dest-row";
        btn.setAttribute("data-nav-target", row.id);
        btn.textContent = row.title;
        btn.addEventListener("click", function () {
          pick = row.id;
          api.closeSuccess();
        });
        body.appendChild(btn);
      });
      if (canShowChangeMyPasswordEntry(role)) {
        var passwordBtn = document.createElement("button");
        passwordBtn.type = "button";
        passwordBtn.id = "changeMyPasswordMobileBtn";
        passwordBtn.className = "cp-more-dest-row";
        passwordBtn.textContent = "تغییر رمز من";
        passwordBtn.setAttribute("aria-haspopup", "dialog");
        passwordBtn.addEventListener("click", function () {
          pick = "change-password";
          api.closeSuccess();
        });
        body.appendChild(passwordBtn);
      }
      var themeBtn = document.createElement("button");
      themeBtn.type = "button";
      themeBtn.className = "cp-more-theme-row";
      themeBtn.textContent = navMoreThemeRowLabel();
      themeBtn.addEventListener("click", function () {
        cpThemeToggle();
        themeBtn.textContent = navMoreThemeRowLabel();
        try {
          themeBtn.focus();
        } catch (_) {}
      });
      body.appendChild(themeBtn);
      var logoutBtn = document.createElement("button");
      logoutBtn.type = "button";
      logoutBtn.className = "cp-more-logout-row";
      logoutBtn.setAttribute("data-action", "logout");
      logoutBtn.textContent = "خروج";
      logoutBtn.addEventListener("click", function () {
        pick = "logout";
        api.closeSuccess();
      });
      body.appendChild(logoutBtn);
    },
    onClose: function (_reason, meta) {
      if (moreBtn) moreBtn.setAttribute("aria-expanded", "false");
      if (meta && meta.desktopNavFocus) {
        var app = document.getElementById("app");
        var pageId = app ? app.getAttribute("data-nav-active") : "hall";
        var side = document.querySelector('#navMenu .nav-item[data-nav-target="' + pageId + '"]');
        if (side) {
          try {
            side.focus();
          } catch (_) {}
        } else {
          navFocusPageTitle();
        }
      }
    },
  });
  if (pick === "change-password") {
    openChangeMyPasswordDialog(moreBtn);
    return;
  }
  if (pick === "logout") {
    await logoutUser();
    return;
  }
  if (pick) {
    navGo(pick);
    if (pick === "reports" || pick === "settings" || pick === "security") navFocusPageTitle();
  }
}

var NAV_ITEMS = [
  { id: "hall", label: "سالن", mgr: true },
  { id: "customers", label: "مشتریان", mgr: true },
  { id: "pending", label: "در انتظارها", mgr: true },
  { id: "shift", label: "شیفت و صندوق", mgr: true },
  { id: "reports", label: "گزارش‌ها و فاکتورها", mgr: true },
  { id: "settings", label: "نرخ‌ها و تنظیمات", mgr: false },
  { id: "security", label: "کاربران و امنیت", mgr: false },
];
var navBadgeObservers = [];

function navResolveMode() {
  var params = new URLSearchParams(typeof location !== "undefined" ? location.search : "");
  var q = params.get("nav");
  if (q === "single") return "single";
  if (q === "all") return "all";
  if (typeof navigator !== "undefined" && navigator.webdriver) return "all";
  return "single";
}

function navRoleFa(role) {
  if (role === "Owner" || role === "Manager") return "مدیر";
  return "اپراتور";
}

function navIsManagerRole(role) {
  return role === "Manager" || role === "Owner";
}

function navFaCount(n) {
  var fa = ["۰", "۱", "۲", "۳", "۴", "۵", "۶", "۷", "۸", "۹"];
  return String(n).replace(/[0-9]/g, function (d) {
    return fa[Number(d)];
  });
}

function navPendingCount() {
  function lis(id) {
    var ul = document.getElementById(id);
    return ul ? ul.querySelectorAll("li:not(.pending-empty)").length : 0;
  }
  return lis("manualSettleList") + lis("pendingC2cList") + lis("pendingWalletList");
}

var PENDING_EMPTY_COPY = {
  manual: "صف تسویهٔ دستی خالی است.",
  c2c: "پرداخت کارت‌به‌کارت در انتظاری وجود ندارد.",
  wallet: "شارژ کیف پول در انتظاری وجود ندارد.",
};

function appendPendingEmpty(ul, text) {
  var li = document.createElement("li");
  li.className = "pending-empty";
  li.textContent = text;
  ul.appendChild(li);
}

function navPaintBadge() {
  var n = navPendingCount();
  var text = n > 99 ? "۹۹+" : n > 0 ? navFaCount(n) : "";
  ["navPendingBadge", "navPendingBadgeTop", "navPendingBadgeBottom"].forEach(function (bid) {
    var el = document.getElementById(bid);
    if (!el) return;
    if (n <= 0) {
      el.classList.add("hidden");
      el.textContent = "";
      if (bid !== "navPendingBadgeBottom") el.removeAttribute("aria-label");
      return;
    }
    el.classList.remove("hidden");
    el.textContent = text;
    if (bid !== "navPendingBadgeBottom") {
      el.setAttribute("aria-label", navFaCount(n) + " مورد در انتظار");
    }
  });
  if (typeof navSyncBottomNav === "function") {
    navSyncBottomNav(document.getElementById("app")?.getAttribute("data-nav-active") || "hall");
  }
}

function navCloseDrawer() {
  var menu = document.getElementById("navMenu");
  var scrim = document.getElementById("navScrim");
  var btn = document.getElementById("navMenuBtn");
  if (menu) menu.classList.remove("nav-drawer-open");
  if (scrim) scrim.classList.add("hidden");
  if (btn) btn.setAttribute("aria-expanded", "false");
}

function navOpenDrawer() {
  var menu = document.getElementById("navMenu");
  var scrim = document.getElementById("navScrim");
  var btn = document.getElementById("navMenuBtn");
  if (menu) menu.classList.remove("hidden");
  if (menu) menu.classList.add("nav-drawer-open");
  if (scrim) scrim.classList.remove("hidden");
  if (btn) btn.setAttribute("aria-expanded", "true");
}

function navGo(pageId) {
  var app = document.getElementById("app");
  if (!app || app.classList.contains("hidden")) return;
  if (!NAV_PAGE_LABELS[pageId]) pageId = "hall";
  if (!navIsManagerRole(currentRole) && (pageId === "settings" || pageId === "security")) pageId = "hall";
  app.setAttribute("data-nav-active", pageId);
  app.setAttribute("data-nav-mode", navResolveMode());
  if (pageId !== "settings") app.removeAttribute("data-w2-tab");
  try {
    sessionStorage.setItem(NAV_STORAGE_KEY, pageId);
  } catch (_) {}
  var label = NAV_PAGE_LABELS[pageId] || pageId;
  var title = document.getElementById("navPageTitle");
  if (title) title.textContent = label;
  var headerH1 = document.querySelector("#appHeader h1");
  if (headerH1) headerH1.textContent = label;
  document.querySelectorAll("#navMenu .nav-item").forEach(function (btn) {
    btn.setAttribute("aria-current", btn.getAttribute("data-nav-target") === pageId ? "page" : "false");
  });
  navSyncBottomNav(pageId);
  navCloseDrawer();
  if (pageId === "settings" && typeof w2OnSettingsNav === "function") w2OnSettingsNav();
}

function navBuildMenu(role) {
  var menu = document.getElementById("navMenu");
  if (!menu) return;
  menu.replaceChildren();
  menu.classList.remove("hidden");
  NAV_ITEMS.forEach(function (item) {
    if (!item.mgr && !navIsManagerRole(role)) return;
    var btn = document.createElement("button");
    btn.type = "button";
    btn.className = "nav-item";
    btn.setAttribute("data-nav-target", item.id);
    var icon = document.createElement("span");
    icon.className = "nav-item-icon nav-icon-" + item.id;
    icon.setAttribute("aria-hidden", "true");
    btn.appendChild(icon);
    btn.appendChild(document.createTextNode(item.label));
    if (item.id === "pending") {
      var badge = document.createElement("span");
      badge.id = "navPendingBadge";
      badge.className = "nav-pending-badge hidden";
      btn.appendChild(badge);
    }
    btn.addEventListener("click", function () {
      navGo(item.id);
    });
    menu.appendChild(btn);
  });
}

function navWireDrawer() {
  var btn = document.getElementById("navMenuBtn");
  var scrim = document.getElementById("navScrim");
  if (btn && !btn.dataset.navWired) {
    btn.dataset.navWired = "1";
    btn.addEventListener("click", function () {
      if (document.getElementById("navMenu").classList.contains("nav-drawer-open")) navCloseDrawer();
      else navOpenDrawer();
    });
  }
  if (scrim && !scrim.dataset.navWired) {
    scrim.dataset.navWired = "1";
    scrim.addEventListener("click", navCloseDrawer);
  }
  if (!document.body.dataset.navEscWired) {
    document.body.dataset.navEscWired = "1";
    document.addEventListener("keydown", function (ev) {
      if (ev.key === "Escape") navCloseDrawer();
    });
  }
}

function navWatchPendingLists() {
  navBadgeObservers.forEach(function (o) {
    try {
      o.disconnect();
    } catch (_) {}
  });
  navBadgeObservers = [];
  ["manualSettleList", "pendingC2cList", "pendingWalletList"].forEach(function (id) {
    var ul = document.getElementById(id);
    if (!ul || typeof MutationObserver === "undefined") return;
    var obs = new MutationObserver(function () {
      navPaintBadge();
    });
    obs.observe(ul, { childList: true });
    navBadgeObservers.push(obs);
  });
  navPaintBadge();
}

function navWireAutoJump() {
  ["bill", "sessionActions", "buffetPanel"].forEach(function (id) {
    var el = document.getElementById(id);
    if (!el || el.dataset.navObs) return;
    el.dataset.navObs = "1";
    if (typeof MutationObserver === "undefined") return;
    var obs = new MutationObserver(function () {
      if (!el.classList.contains("hidden") && navResolveMode() === "single") navGo("hall");
    });
    obs.observe(el, { attributes: true, attributeFilter: ["class"] });
  });
}

function canShowChangeMyPasswordEntry(role) {
  return role === "Manager" || role === "Owner";
}

function renderNavSidebarUserCard(role) {
  var footer = document.getElementById("navSidebarFooter");
  if (!footer) return;
  var prior = document.getElementById("navSidebarUser");
  if (prior) prior.remove();
  var card = document.createElement("div");
  card.id = "navSidebarUser";
  card.setAttribute("role", "group");
  card.setAttribute("aria-label", "حساب کاربری");
  card.setAttribute("dir", "rtl");
  if (!canShowChangeMyPasswordEntry(role)) card.classList.add("nav-sidebar-user-operator");
  var textWrap = document.createElement("div");
  textWrap.className = "nav-sidebar-user-text";
  var nameBdi = document.createElement("bdi");
  nameBdi.className = "nav-sidebar-username";
  nameBdi.setAttribute("dir", "ltr");
  if (currentUsername) nameBdi.textContent = currentUsername;
  textWrap.appendChild(nameBdi);
  var roleSpan = document.createElement("span");
  roleSpan.className = "nav-sidebar-user-role";
  roleSpan.textContent = navRoleFa(role);
  textWrap.appendChild(roleSpan);
  card.appendChild(textWrap);
  if (canShowChangeMyPasswordEntry(role)) {
    var keyBtn = document.createElement("button");
    keyBtn.type = "button";
    keyBtn.id = "changeMyPasswordBtn";
    keyBtn.setAttribute("aria-label", "تغییر رمز من");
    keyBtn.setAttribute("aria-haspopup", "dialog");
    keyBtn.innerHTML =
      '<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false"><circle cx="8" cy="15" r="4"></circle><path d="m11 12 9-9m-4 4 3 3m-6 0 2 2"></path></svg>';
    keyBtn.addEventListener("click", function () {
      card.classList.remove("nav-sidebar-show-password-tip");
      openChangeMyPasswordDialog(keyBtn);
    });
    card.appendChild(keyBtn);
    var tip = document.createElement("span");
    tip.className = "nav-sidebar-password-tip";
    tip.setAttribute("aria-hidden", "true");
    tip.textContent = "تغییر رمز من";
    card.appendChild(tip);
    var showTip = function () {
      card.classList.add("nav-sidebar-show-password-tip");
    };
    var hideTip = function () {
      card.classList.remove("nav-sidebar-show-password-tip");
    };
    keyBtn.addEventListener("mouseenter", showTip);
    keyBtn.addEventListener("mouseleave", hideTip);
    keyBtn.addEventListener("focus", showTip);
    keyBtn.addEventListener("blur", hideTip);
    tip.addEventListener("mouseenter", showTip);
    tip.addEventListener("mouseleave", hideTip);
  }
  var logoutBtn = document.createElement("button");
  logoutBtn.type = "button";
  logoutBtn.id = "logoutBtn";
  var logoutVisual = document.createElement("span");
  logoutVisual.className = "nav-sidebar-logout-visual";
  logoutVisual.textContent = "خروج";
  logoutBtn.appendChild(logoutVisual);
  logoutBtn.onclick = function () {
    void logoutUser();
  };
  card.appendChild(logoutBtn);
  footer.appendChild(card);
  wireLogout();
}

const CHANGE_PIN_SUCCESS_TOAST = "رمز تغییر کرد. نشست‌های دیگر بسته شدند.";

function changePasswordFormHasData(values) {
  return ["currentPin", "newPin", "confirmNewPin"].some(function (k) {
    var v = values[k];
    return v != null && String(v) !== "";
  });
}

function validateChangePasswordValues(values) {
  var errs = {};
  var current = values.currentPin == null ? "" : String(values.currentPin);
  if (current === "") errs.currentPin = "رمز فعلی را وارد کنید.";
  var newRaw = values.newPin == null ? "" : String(values.newPin);
  if (newRaw === "") errs.newPin = "رمز جدید را وارد کنید.";
  else if (typeof cpValidateChangePasswordNewPin === "function") {
    var checked = cpValidateChangePasswordNewPin(newRaw, current);
    if (!checked.ok) errs.newPin = checked.message;
  }
  var confirm = values.confirmNewPin == null ? "" : String(values.confirmNewPin);
  if (confirm === "") errs.confirmNewPin = "رمز جدید را دوباره وارد کنید.";
  else if (!errs.newPin && newRaw !== confirm) errs.confirmNewPin = "تکرار رمز با رمز جدید یکسان نیست.";
  return Object.keys(errs).length ? errs : null;
}

function openChangeMyPasswordDialog(trigger) {
  if (!canShowChangeMyPasswordEntry(currentRole)) return;
  if (typeof cpForm !== "function") return;
  var opener = trigger || document.getElementById("changeMyPasswordBtn");
  var pinApi = null;
  var formSubmitted = false;
  var pinHelp =
    typeof CHANGE_PIN_NEW_HELP === "string"
      ? CHANGE_PIN_NEW_HELP
      : "رمز جدید باید ۴ تا ۳۲ نویسه و فقط شامل حروف انگلیسی و اعداد باشد. تفاوت حروف بزرگ و کوچک مهم است. رمزهای ساده مثل ۱۲۳۴ یا تکرار یک نویسه پذیرفته نمی‌شوند.";
  void cpForm({
    title: "تغییر رمز من",
    confirmLabel: "ذخیرهٔ رمز جدید",
    cancelLabel: "انصراف",
    submitBusyLabel: "در حال ذخیره…",
    readonlyOnBusy: true,
    focusPanelOnBusy: true,
    panelClass: "cp-panel-change-password",
    formNote: "این نشست باز می‌ماند و سایر نشست‌های حساب شما بسته می‌شوند.",
    formNoteDescribedBy: true,
    guardDiscard: changePasswordFormHasData,
    mountBeforeFields: function (host) {
      if (currentUsername) {
        var line = document.createElement("p");
        line.className = "cp-body change-pin-account";
        line.appendChild(document.createTextNode("حساب شما: "));
        var bdi = document.createElement("bdi");
        bdi.setAttribute("dir", "ltr");
        bdi.textContent = currentUsername;
        line.appendChild(bdi);
        line.appendChild(document.createTextNode(" (مدیر)"));
        host.appendChild(line);
      }
      var req = document.createElement("p");
      req.className = "cp-body change-pin-required";
      req.textContent = "تکمیل هر سه فیلد الزامی است.";
      host.appendChild(req);
    },
    fields: [
      {
        kind: "password",
        name: "currentPin",
        label: "رمز فعلی",
        autocomplete: "current-password",
        noTrim: true,
        passwordToggle: true,
        toggleLabel: "نمایش رمز فعلی",
        blurValidate: true,
        errorMessages: { empty: "رمز فعلی را وارد کنید." },
        validateBlur: function (raw) {
          if (!formSubmitted && (raw == null || String(raw) === "")) return null;
          if (raw == null || String(raw) === "") return "رمز فعلی را وارد کنید.";
          return null;
        },
      },
      {
        kind: "password",
        name: "newPin",
        label: "رمز جدید",
        autocomplete: "new-password",
        noTrim: true,
        passwordToggle: true,
        toggleLabel: "نمایش رمز جدید",
        blurValidate: true,
        helper: pinHelp,
        keepHelpOnError: true,
        errorMessages: { empty: "رمز جدید را وارد کنید." },
        validateBlur: function (raw, ctl) {
          if (!formSubmitted && (raw == null || String(raw) === "")) return null;
          if (typeof cpValidateChangePasswordNewPin !== "function") return null;
          var cur = ctl._valuesRef && ctl._valuesRef.currentPin != null ? String(ctl._valuesRef.currentPin) : "";
          var checked = cpValidateChangePasswordNewPin(raw, cur);
          return checked.ok ? null : checked.message;
        },
      },
      {
        kind: "password",
        name: "confirmNewPin",
        label: "تکرار رمز جدید",
        autocomplete: "new-password",
        noTrim: true,
        passwordToggle: true,
        toggleLabel: "نمایش تکرار رمز جدید",
        blurValidate: true,
        errorMessages: { empty: "رمز جدید را دوباره وارد کنید." },
        validateBlur: function (raw, ctl) {
          if (!formSubmitted && (raw == null || String(raw) === "")) return null;
          if (raw == null || String(raw) === "") return "رمز جدید را دوباره وارد کنید.";
          var vals = ctl._valuesRef || {};
          if (vals.newPin != null && String(vals.newPin) !== String(raw)) return "تکرار رمز با رمز جدید یکسان نیست.";
          return null;
        },
      },
    ],
    validate: validateChangePasswordValues,
    onValidateFailed: function () {
      formSubmitted = true;
    },
    attachApi: function (api) {
      pinApi = api;
    },
    onFieldError: function (err, field) {
      if (err && err.code === "current_pin_invalid" && pinApi) pinApi.setFieldValue("currentPin", "");
    },
    onSubmit: async function (values) {
      formSubmitted = true;
      if (!canShowChangeMyPasswordEntry(currentRole)) {
        throw new Error("اجازهٔ انجام این کار را ندارید.");
      }
      var localErr = validateChangePasswordValues(values);
      if (localErr) {
        var blocked = new Error("validation");
        blocked.cpSilent = true;
        blocked.cpField = Object.keys(localErr)[0];
        blocked.message = localErr[blocked.cpField];
        throw blocked;
      }
      try {
        var normNew =
          typeof cpNormalizeOperatorPin === "function" ? cpNormalizeOperatorPin(values.newPin) : values.newPin;
        await api("/api/operator/auth/change-password", {
          method: "POST",
          body: JSON.stringify({ currentPin: values.currentPin, newPin: normNew }),
          suppressError: true,
        });
      } catch (e) {
        if (e && e.body && ["currentPin", "newPin"].includes(e.body.field)) {
          e.cpField = e.body.field;
          e.cpSilent = true;
          if (e.body.message) e.message = e.body.message;
        }
        throw e;
      }
      if (typeof cpToast === "function") {
        cpToast({ text: CHANGE_PIN_SUCCESS_TOAST, tone: "success", durationMs: 6000 });
      }
      if (opener && typeof opener.focus === "function") opener.focus();
    },
  });
}

function navInit(role) {
  var app = document.getElementById("app");
  if (!app) return;
  navBuildMenu(role);
  navBuildBottomNav(role);
  renderNavSidebarUserCard(role);
  navWireDrawer();
  wireLogout();
  cpThemeInit();
  var pre = document.getElementById("preAuthTopBar");
  if (pre) pre.classList.add("hidden");
  document.body.classList.remove("pre-auth");
  var roleLbl = document.getElementById("navRoleLabel");
  if (roleLbl) roleLbl.textContent = navRoleFa(role);
  var top = document.getElementById("navTopbar");
  if (top) top.classList.add("hidden");
  var stored = "hall";
  try {
    stored = sessionStorage.getItem(NAV_STORAGE_KEY) || "hall";
  } catch (_) {}
  if (!navIsManagerRole(role) && (stored === "settings" || stored === "security")) stored = "hall";
  navGo(stored);
  navWatchPendingLists();
  navWireAutoJump();
  setTimeout(function () {
    var link = document.getElementById("pllRuleLink");
    if (link && !link.dataset.navWired) {
      link.dataset.navWired = "1";
      link.addEventListener("click", function () {
        navGo("security");
      });
    }
  }, 0);
}

function navTeardown() {
  try {
    sessionStorage.removeItem(NAV_STORAGE_KEY);
  } catch (_) {}
  navBadgeObservers.forEach(function (o) {
    try {
      o.disconnect();
    } catch (_) {}
  });
  navBadgeObservers = [];
}

function wireLoginPinEye() {
  var pin = document.getElementById("pin");
  var eye = document.getElementById("navLoginPinEye");
  if (!pin || !eye || eye.dataset.wired) return;
  eye.dataset.wired = "1";
  eye.addEventListener("click", function () {
    var show = pin.type === "password";
    pin.type = show ? "text" : "password";
    eye.setAttribute("aria-pressed", show ? "true" : "false");
    eye.setAttribute("aria-label", show ? "پنهان کردن رمز" : "نمایش رمز");
  });
}

if (typeof document !== "undefined") {
  document.body.classList.add("pre-auth");
  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", function () {
      wireLoginPinEye();
      cpThemeInit();
      wireLogout();
    });
  } else {
    wireLoginPinEye();
    cpThemeInit();
    wireLogout();
  }
}

if (typeof window !== "undefined") {
  window.setupBoot = setupBoot;
  window.backupRefreshForRole = backupRefreshForRole;
  window.backupDestroyUi = backupDestroyUi;
  window.navGo = navGo;
  window.navResolveMode = navResolveMode;
  window.navInit = navInit;
  window.navTeardown = navTeardown;
  window.normalizeOperatorDisplayMessage = normalizeOperatorDisplayMessage;
  window.cpThemeInit = cpThemeInit;
  window.cpApplyTheme = cpApplyTheme;
  window.cpReadTheme = cpReadTheme;
  window.logoutUser = logoutUser;
  window.canShowChangeMyPasswordEntry = canShowChangeMyPasswordEntry;
  window.openChangeMyPasswordDialog = openChangeMyPasswordDialog;
  window.renderNavSidebarUserCard = renderNavSidebarUserCard;
  window.PENDING_EMPTY_COPY = PENDING_EMPTY_COPY;
  window.appendPendingEmpty = appendPendingEmpty;
}
