/*! S51-04 cp-layer — operator in-page sheets/dialogs/toasts + pure helpers */
(function (global) {
  "use strict";

  var FALLBACK_ERR = "کار انجام نشد. دوباره تلاش کنید.";
  var TIMEOUT_MSG = "زمان درخواست تمام شد؛ دوباره تلاش کنید.";
  var DEFAULT_TIMEOUT = 15000;

  function pendingTimeoutMs() {
    try {
      if (typeof global !== "undefined" && global.__pendingActionTimeoutMs != null) {
        return Number(global.__pendingActionTimeoutMs);
      }
    } catch (_) {}
    try {
      if (typeof PENDING_ACTION_TIMEOUT_MS !== "undefined") return PENDING_ACTION_TIMEOUT_MS;
    } catch (_) {}
    return DEFAULT_TIMEOUT;
  }

  function isPersianText(s) {
    if (s == null) return false;
    var t = String(s).trim();
    if (!t) return false;
    return /[\u0600-\u06FF]/.test(t);
  }

  function normalizeLayerError(msg) {
    var raw = msg == null ? "" : String(msg);
    if (isPersianText(raw)) return raw;
    try {
      if (typeof console !== "undefined" && console && raw) console.warn("[cp-layer]", raw);
    } catch (_) {}
    return FALLBACK_ERR;
  }

  /* ---------- pure helpers (C10/C11) ---------- */

  function isDigit(ch) {
    return (ch >= "0" && ch <= "9") || (ch >= "\u06F0" && ch <= "\u06F9") || (ch >= "\u0660" && ch <= "\u0669");
  }
  function isSep(ch) {
    return ch === "," || ch === "\u060C" || ch === "\u066C";
  }
  function digitToAscii(ch) {
    if (ch >= "0" && ch <= "9") return ch;
    if (ch >= "\u06F0" && ch <= "\u06F9") return String("۰۱۲۳۴۵۶۷۸۹".indexOf(ch));
    return String("0123456789"[ch.charCodeAt(0) - 0x0660]);
  }

  function hasValidThousandsGrouping(trimmed) {
    var groups = [];
    var cur = "";
    for (var i = 0; i < trimmed.length; i++) {
      var ch = trimmed[i];
      if (isSep(ch)) {
        if (cur.length === 0) return false;
        groups.push(cur);
        cur = "";
      } else if (isDigit(ch)) {
        cur += ch;
      } else {
        return false;
      }
    }
    if (cur.length === 0 && groups.length > 0) return false;
    if (cur.length > 0) groups.push(cur);
    if (groups.length === 0) return false;
    if (groups.length === 1) return true;
    if (groups[0].length < 1 || groups[0].length > 3) return false;
    for (var g = 1; g < groups.length; g++) {
      if (groups[g].length !== 3) return false;
    }
    return true;
  }

  function cpParseMoney(raw, opts) {
    opts = opts || {};
    if (raw == null) return { ok: false, reason: "empty" };
    var trimmed = String(raw).trim();
    if (trimmed === "") return { ok: false, reason: "empty" };
    for (var i = 0; i < trimmed.length; i++) {
      var ch = trimmed[i];
      if (!isDigit(ch) && !isSep(ch)) return { ok: false, reason: "format" };
    }
    if (!hasValidThousandsGrouping(trimmed)) return { ok: false, reason: "format" };
    var digits = "";
    for (var j = 0; j < trimmed.length; j++) {
      var c = trimmed[j];
      if (isSep(c)) continue;
      digits += digitToAscii(c);
    }
    if (!digits) return { ok: false, reason: "format" };
    if (digits.length > 15) return { ok: false, reason: "tooLong" };
    if (digits.length > 1 && digits[0] === "0") return { ok: false, reason: "leadingZero" };
    var n = Number(digits);
    if (!Number.isFinite(n)) return { ok: false, reason: "format" };
    if (opts.positive && n === 0) return { ok: false, reason: "zero" };
    return { ok: true, value: n };
  }

  var CHANGE_PIN_NEW_HELP =
    "رمز جدید باید ۴ تا ۳۲ نویسه و فقط شامل حروف انگلیسی و اعداد باشد. تفاوت حروف بزرگ و کوچک مهم است. رمزهای ساده مثل ۱۲۳۴ یا تکرار یک نویسه پذیرفته نمی‌شوند.";

  function cpNormalizeOperatorPin(value) {
    if (value == null) return "";
    var s = String(value);
    var out = "";
    for (var i = 0; i < s.length; i++) {
      var c = s.charAt(i);
      if ((c >= "0" && c <= "9") || (c >= "A" && c <= "Z") || (c >= "a" && c <= "z")) {
        out += c;
      } else if (c >= "\u06F0" && c <= "\u06F9") {
        out += String("۰۱۲۳۴۵۶۷۸۹".indexOf(c));
      } else if (c >= "\u0660" && c <= "\u0669") {
        out += String("0123456789"[c.charCodeAt(0) - 0x0660]);
      } else {
        out += c;
      }
    }
    return out;
  }

  function cpIsAllowedOperatorPinCharset(pin) {
    for (var i = 0; i < pin.length; i++) {
      var c = pin.charAt(i);
      var ok = (c >= "A" && c <= "Z") || (c >= "a" && c <= "z") || (c >= "0" && c <= "9");
      if (!ok) return false;
    }
    return true;
  }

  function cpIsWeakOperatorPin(pin) {
    if (pin === "1234" || pin === "1111" || pin === "0000") return true;
    if (!pin.length) return false;
    var ch = pin.charAt(0);
    for (var i = 1; i < pin.length; i++) {
      if (pin.charAt(i) !== ch) return false;
    }
    return true;
  }

  function cpValidateChangePasswordNewPin(raw, currentRaw) {
    if (raw == null || String(raw) === "") {
      return { ok: false, message: "رمز جدید را وارد کنید." };
    }
    var normalized = cpNormalizeOperatorPin(raw);
    if (!cpIsAllowedOperatorPinCharset(normalized)) {
      return {
        ok: false,
        message:
          "رمز جدید فقط می‌تواند شامل حروف انگلیسی و اعداد باشد. حرف فارسی، فاصله و علامت‌ها مجاز نیستند.",
      };
    }
    if (normalized.length < 4) {
      return { ok: false, message: "رمز جدید باید دست‌کم ۴ نویسه باشد." };
    }
    if (normalized.length > 32) {
      return { ok: false, message: "رمز جدید نباید بیشتر از ۳۲ نویسه باشد." };
    }
    if (cpIsWeakOperatorPin(normalized)) {
      return { ok: false, message: "این رمز ساده است و پذیرفته نمی‌شود." };
    }
    var cur = cpNormalizeOperatorPin(currentRaw == null ? "" : currentRaw);
    if (cur.length && normalized === cur) {
      return { ok: false, message: "رمز جدید باید با رمز فعلی متفاوت باشد." };
    }
    return { ok: true, value: normalized };
  }

  function cpParseInt(raw) {
    if (raw == null) return { ok: false, reason: "empty" };
    var trimmed = String(raw).trim();
    if (trimmed === "") return { ok: false, reason: "empty" };
    var digits = "";
    for (var i = 0; i < trimmed.length; i++) {
      var ch = trimmed[i];
      if (!isDigit(ch)) return { ok: false, reason: "format" };
      digits += digitToAscii(ch);
    }
    if (digits.length > 15) return { ok: false, reason: "tooLong" };
    var n = Number(digits);
    if (!Number.isFinite(n)) return { ok: false, reason: "format" };
    return { ok: true, value: n };
  }

  // Exact .NET PersianCalendar.IsLeapYear for years 1..3000 (N1) — bitset generated from .NET 10
  var LEAP_B64 = "EBERESEiIiJCREREhIiIiAgREREhIiIiQkRERISIiIgIERERESIiIkJEREREiIiIiBAREREiIiIiRERERIiIiIgQERERISIiIkJERESEiIiICBERESEiIiJCREREhIiIiAgRERERIiIiIkRERESIiIiIEBERESEiIiJCREREhIiIiAgRERERIiIiQkRERISIiIiIEBERESIiIiJEREREiIiIiBAREREhIiIiQkRERISIiIgIERERESIiIkJERESEiIiIiBAREREiIiIiRERERIiIiIgQERERISIiIkJERESEiIiICBEREREiIiIiRERERIiIiIgQERERISIiIkRERESIiIiIEBEREREiIiJCREREhIiIiAgRERERIiIiIkRERESIiIiIEBERESEiIiJCREREhIiIiAgRERERIiIiIkRERISIiIgIERERESEiIiJCREREiIiIiBAREREhIiIiIkRERISIiIgIERERESIiIiJEREREiIiI";
  var leapBytes = null;
  function leapBytesInit() {
    if (leapBytes) return leapBytes;
    var bin;
    if (typeof atob === "function") {
      bin = atob(LEAP_B64);
      leapBytes = new Uint8Array(bin.length);
      for (var i = 0; i < bin.length; i++) leapBytes[i] = bin.charCodeAt(i);
    } else if (typeof Buffer !== "undefined") {
      leapBytes = new Uint8Array(Buffer.from(LEAP_B64, "base64"));
    } else {
      throw new Error("no base64 decoder");
    }
    return leapBytes;
  }
  function cpJalaliIsLeapYear(jy) {
    var y = Number(jy);
    if (!Number.isInteger(y) || y < 1 || y > 3000) return false;
    var b = leapBytesInit();
    return !!(b[(y - 1) >> 3] & (1 << ((y - 1) & 7)));
  }
  function cpJalaliDaysInMonth(jy, jm) {
    var m = Number(jm);
    if (m >= 1 && m <= 6) return 31;
    if (m >= 7 && m <= 11) return 30;
    if (m === 12) return cpJalaliIsLeapYear(jy) ? 30 : 29;
    return 0;
  }
  function cpJalaliIsValidDate(jy, jm, jd) {
    var y = Number(jy), m = Number(jm), d = Number(jd);
    if (!Number.isInteger(y) || !Number.isInteger(m) || !Number.isInteger(d)) return false;
    if (String(Math.abs(y)).length !== 4 && !(y >= 1000 && y <= 9999)) {
      // year must be 4 digits
      if (!(y >= 1000 && y <= 9999)) return false;
    }
    if (!(y >= 1000 && y <= 9999)) return false;
    if (m < 1 || m > 12) return false;
    var dim = cpJalaliDaysInMonth(y, m);
    return d >= 1 && d <= dim;
  }

  // N4: Asia/Tehran fixed UTC+3:30 Gregorian→Jalali (no ICU / locale digits)
  function gregorianToJalali(gy, gm, gd) {
    var g_d_m = [0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334];
    var gy2 = gm > 2 ? gy + 1 : gy;
    var days = 355666 + 365 * gy + Math.floor((gy2 + 3) / 4) - Math.floor((gy2 + 99) / 100) +
      Math.floor((gy2 + 399) / 400) + gd + g_d_m[gm - 1];
    var jy = -1595 + 33 * Math.floor(days / 12053);
    days %= 12053;
    jy += 4 * Math.floor(days / 1461);
    days %= 1461;
    if (days > 365) {
      jy += Math.floor((days - 1) / 365);
      days = (days - 1) % 365;
    }
    var jm, jd;
    if (days < 186) {
      jm = 1 + Math.floor(days / 31);
      jd = 1 + (days % 31);
    } else {
      jm = 7 + Math.floor((days - 186) / 30);
      jd = 1 + ((days - 186) % 30);
    }
    return { jy: jy, jm: jm, jd: jd };
  }

  function cpCurrentJalaliYear() {
    var now = new Date();
    var tehranMs = now.getTime() + (3.5 * 60 * 60 * 1000);
    var d = new Date(tehranMs);
    var gy = d.getUTCFullYear();
    var gm = d.getUTCMonth() + 1;
    var gd = d.getUTCDate();
    return gregorianToJalali(gy, gm, gd).jy;
  }

  function cpParseJalaliMonthDay(raw) {
    if (raw == null) return { ok: false, reason: "empty" };
    var trimmed = String(raw).trim();
    if (trimmed === "") return { ok: false, reason: "empty" };
    var digits = "";
    for (var i = 0; i < trimmed.length; i++) {
      var ch = trimmed[i];
      if (!isDigit(ch)) return { ok: false, reason: "format" };
      digits += digitToAscii(ch);
    }
    if (digits.length < 1 || digits.length > 2) return { ok: false, reason: "format" };
    var n = Number(digits);
    if (!Number.isFinite(n) || !Number.isInteger(n)) return { ok: false, reason: "format" };
    return { ok: true, value: n };
  }

  /* ---------- DOM / controller ---------- */

  var root = null;
  var scrim = null;
  var panel = null;
  var toastHost = null;
  var active = null;
  var queue = [];
  var pendingDrop = null;
  var closedTokens = Object.create(null);
  var scrollY0 = null;
  var keyListenerBound = false;
  var layerSeq = 0;
  var toastTimer = null;
  var toastEl = null;

  function ensureDom() {
    if (root) return;
    var doc = global.document;
    root = doc.getElementById("cpLayerRoot");
    if (!root) {
      root = doc.createElement("div");
      root.id = "cpLayerRoot";
      doc.body.appendChild(root);
    }
    scrim = root.querySelector(".cp-scrim");
    if (!scrim) {
      scrim = doc.createElement("div");
      scrim.className = "cp-scrim hidden";
      scrim.setAttribute("data-cp", "scrim");
      root.appendChild(scrim);
    }
    panel = root.querySelector(".cp-panel");
    if (!panel) {
      panel = doc.createElement("div");
      panel.className = "cp-panel hidden";
      panel.setAttribute("data-cp", "panel");
      root.appendChild(panel);
    }
    toastHost = root.querySelector(".cp-toast-host");
    if (!toastHost) {
      toastHost = doc.createElement("div");
      toastHost.className = "cp-toast-host";
      toastHost.setAttribute("data-cp", "toast-host");
      root.appendChild(toastHost);
    }
    scrim.addEventListener("click", function () {
      if (!active || active.busy || active.kind === "confirm") return;
      if (typeof active.requestClose === "function") active.requestClose("cancel");
      else closeActive("cancel");
    });
    if (!keyListenerBound) {
      keyListenerBound = true;
      doc.addEventListener("keydown", onDocKeyDown, true);
    }
    if (!global.__cpHistBound) {
      global.__cpHistBound = true;
      global.addEventListener("popstate", onPopState);
    }
    if (!global.__cpResizeBound) {
      global.__cpResizeBound = true;
      global.addEventListener("resize", function () {
        syncLayerPresentationForViewport();
      });
    }
  }

  function textNode(s) {
    return global.document.createTextNode(s == null ? "" : String(s));
  }
  function el(tag, cls, attrs) {
    var n = global.document.createElement(tag);
    if (cls) n.className = cls;
    if (attrs) {
      Object.keys(attrs).forEach(function (k) {
        if (k === "text") n.appendChild(textNode(attrs[k]));
        else if (attrs[k] != null) n.setAttribute(k, String(attrs[k]));
      });
    }
    return n;
  }

  function setPageInert(on) {
    var doc = global.document;
    var targets = [];
    if (doc.getElementById("app")) {
      targets.push(doc.getElementById("login"), doc.getElementById("app"));
    }
    var bottomNav = doc.getElementById("navBottomNav");
    if (bottomNav) targets.push(bottomNav);
    targets.forEach(function (t) {
      if (!t || t === root) return;
      if (on) {
        try { t.inert = true; } catch (_) {}
        t.setAttribute("aria-hidden", "true");
      } else {
        try { t.inert = false; } catch (_) {}
        t.removeAttribute("aria-hidden");
      }
    });
  }

  function lockScroll() {
    var doc = global.document;
    if (scrollY0 == null) {
      scrollY0 = global.scrollY || doc.documentElement.scrollTop || 0;
    }
    doc.documentElement.style.overflow = "hidden";
    doc.body.style.overflow = "hidden";
  }
  function unlockScroll() {
    var doc = global.document;
    doc.documentElement.style.overflow = "";
    doc.body.style.overflow = "";
    if (scrollY0 != null && !active && queue.length === 0) {
      var y = scrollY0;
      scrollY0 = null;
      try { global.scrollTo(0, y); } catch (_) {}
    }
  }

  function onDocKeyDown(ev) {
    if (!active) return;
    if (active.busy) {
      if (ev.key === "Escape" || ev.key === "Enter") {
        ev.preventDefault();
        ev.stopPropagation();
      }
      return;
    }
    if (ev.key === "Escape") {
      ev.preventDefault();
      ev.stopPropagation();
      if (active.discardConfirmActive) {
        restoreFormFromSnapshot(active, active.formSnapshot, active.discardConfirmFocus);
        return;
      }
      if (typeof active.requestClose === "function") active.requestClose("cancel");
      else closeActive("cancel");
      return;
    }
    if (ev.key === "Enter") {
      var t = ev.target;
      var attr = t && typeof t.getAttribute === "function" ? function (n) { return t.getAttribute(n); } : function () { return null; };
      if (t && t.tagName === "TEXTAREA") return;
      // Enter on × / انصراف closes as cancel (never activates primary)
      if (attr("data-cp") === "password-toggle") {
        return;
      }
      if (attr("data-cp") === "cancel" || attr("data-cp") === "close") {
        ev.preventDefault();
        if (typeof active.requestClose === "function") active.requestClose("cancel");
        else closeActive("cancel");
        return;
      }
      if (attr("data-cp") === "back") {
        ev.preventDefault();
        t.click();
        return;
      }
      var pickRow = t && typeof t.closest === "function" ? t.closest(".cp-pick-row") : null;
      if (pickRow) {
        ev.preventDefault();
        pickRow.click();
        return;
      }
      if ((active.kind === "confirm" || active.kind === "form") && active.tone === "danger") {
        if (attr("data-cp") === "primary") {
          ev.preventDefault();
          activatePrimary();
          return;
        }
        // danger: Enter activates primary only when focus is on primary (Q6 A)
        return;
      }
      // custom/cpDialog: Enter on inputs is host-owned (F14: next cell / Ctrl+Enter save)
      if (active.kind === "custom") {
        if (attr("data-cp") === "primary") {
          ev.preventDefault();
          activatePrimary();
        }
        return;
      }
      if (t && (t.tagName === "INPUT" || t.tagName === "BUTTON" || attr("role") === "radio")) {
        if (ev.repeat || ev.isComposing) {
          ev.preventDefault();
          return;
        }
        ev.preventDefault();
        activatePrimary();
      }
    }
    if (ev.key === "Tab") {
      trapFocus(ev);
    }
  }

  function focusables() {
    if (!panel) return [];
    return Array.prototype.slice.call(
      panel.querySelectorAll('button:not([disabled]), [href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])')
    ).filter(function (n) {
      return n.offsetParent !== null || n === global.document.activeElement;
    });
  }

  function trapFocus(ev) {
    var list = focusables();
    if (!list.length) return;
    var first = list[0];
    var last = list[list.length - 1];
    if (ev.shiftKey && global.document.activeElement === first) {
      ev.preventDefault();
      last.focus();
    } else if (!ev.shiftKey && global.document.activeElement === last) {
      ev.preventDefault();
      first.focus();
    }
  }

  function activatePrimary() {
    if (!active || active.busy) return;
    var btn = panel.querySelector('[data-cp="primary"]:not([disabled])');
    if (btn) btn.click();
  }

  function currentUrl() {
    return global.location.pathname + global.location.search + global.location.hash;
  }

  function pushLayerHistory(id) {
    try {
      global.history.pushState({ cpLayer: id }, "", currentUrl());
    } catch (_) {}
  }

  function awaitDrop(token) {
    var resolved = false;
    var resolveFn;
    var p = new Promise(function (res) { resolveFn = res; });
    var timer = setTimeout(function () {
      if (!resolved) {
        resolved = true;
        resolveFn();
      }
    }, 500);
    pendingDrop = {
      token: token,
      done: function () {
        if (!resolved) {
          resolved = true;
          clearTimeout(timer);
          resolveFn();
        }
      },
      promise: p,
    };
    try {
      global.history.back();
    } catch (_) {
      pendingDrop.done();
    }
    return p.then(function () {
      if (pendingDrop && pendingDrop.token === token) pendingDrop = null;
    });
  }

  function onPopState(ev) {
    var st = ev && ev.state;
    var token = st && st.cpLayer;

    // Programmatic drop: popstate lands on a state that no longer carries the drop token (B1/B2)
    if (pendingDrop && (!token || token !== pendingDrop.token)) {
      pendingDrop.done();
    }

    // event.state is the entry navigated TO. Leaving an open layer means token !== active.historyId.
    if (active && token !== active.historyId) {
      if (active.busy) {
        // Q5: re-push so Back while busy does not close or leave /operator/
        pushLayerHistory(active.historyId);
        return;
      }
      if (typeof active.onBackStep === "function") {
        active.onBackStep();
        pushLayerHistory(active.historyId);
        return;
      }
      // User Back (or any navigation) away from the open layer entry
      if (typeof active.requestClose === "function") active.requestClose("cancel", { fromPop: true });
      else closeActive("cancel", { fromPop: true });
      return;
    }

    // Forward onto closed / stale token (B3 / C9g) — never reopen
    if (token && closedTokens[token]) {
      try {
        global.history.replaceState({}, "", currentUrl());
      } catch (_) {}
      return;
    }
    if (token && (!active || token !== active.historyId)) {
      try {
        global.history.replaceState({}, "", currentUrl());
      } catch (_) {}
    }
  }

  function clearPanel() {
    while (panel.firstChild) panel.removeChild(panel.firstChild);
  }

  function appendSheetHandleIfMobile() {
    if (global.innerWidth >= 600) {
      panel.classList.remove("cp-mode-sheet");
      return;
    }

    panel.classList.add("cp-mode-sheet");
  }

  function prependSheetHandleIfMobile() {
    var wrap = panel.querySelector(".cp-sheet-handle-wrap");
    if (global.innerWidth >= 600) {
      if (wrap) wrap.remove();
      return;
    }

    if (wrap) return;

    wrap = el("div", "cp-sheet-handle-wrap");
    var handle = el("div", "cp-sheet-handle");
    wrap.appendChild(handle);
    if (panel.firstChild) {
      panel.insertBefore(wrap, panel.firstChild);
    } else {
      panel.appendChild(wrap);
    }
  }

  function syncLayerPresentationForViewport() {
    if (!active) return;
    if (active.isNavMoreSheet) {
      appendSheetHandleIfMobile();
      prependSheetHandleIfMobile();
      if (global.innerWidth >= 1024) {
        active.desktopNavFocusAfterClose = true;
        if (active.busy) {
          active.desktopNavFocusAfterClose = false;
          return;
        }
        closeActive("cancel");
      }
    }
  }

  function toneIconNode(tone) {
    if (tone === "danger" || tone === "warning") {
      var w = el("span", "cp-tone-icon cp-tone-warning");
      w.setAttribute("aria-hidden", "true");
      w.appendChild(textNode("▲"));
      return w;
    }

    if (tone === "info") {
      var i = el("span", "cp-tone-icon cp-tone-info");
      i.setAttribute("aria-hidden", "true");
      i.appendChild(textNode("◆"));
      return i;
    }

    return null;
  }

  function showChrome(kind, tone) {
    ensureDom();
    clearPanel();
    scrim.classList.remove("hidden");
    panel.classList.remove("hidden");
    appendSheetHandleIfMobile();
    prependSheetHandleIfMobile();
    panel.setAttribute("role", tone === "danger" || kind === "confirm" && tone === "danger" ? "alertdialog" : kind === "alert" && tone === "danger" ? "alertdialog" : "dialog");
    if (kind === "confirm" && tone === "danger") panel.setAttribute("role", "alertdialog");
    panel.setAttribute("aria-modal", "true");
    lockScroll();
    setPageInert(true);
  }

  function hideChrome() {
    if (!panel) return;
    panel.classList.add("hidden");
    scrim.classList.add("hidden");
    clearPanel();
    setPageInert(false);
    if (!active && queue.length === 0) unlockScroll();
  }

  function clearFormControlValues(ctls) {
    if (!ctls) return;
    ctls.forEach(function (c) {
      if (c.input && c.kind === "password") {
        try {
          c.input.value = "";
        } catch (_) {}
      }
    });
  }

  function restoreFormFromSnapshot(layer, snap, focusEl) {
    if (!snap) return;
    layer.discardConfirmActive = false;
    layer.discardConfirmFocus = null;
    if (layer._repushAfterDiscardCancel) {
      pushLayerHistory(layer.historyId);
      layer._repushAfterDiscardCancel = false;
    }
    snap.options = snap.baseOptions;
    snap.options.fields = (snap.baseOptions.fields || []).map(function (f) {
      var copy = Object.assign({}, f);
      var v = snap.values[f.name];
      if (v != null) copy.value = v;
      return copy;
    });
    var st = renderFormContent(layer, snap.options, snap.values, snap.ctx || null);
    snap.st = st;
    layer.formSnapshot = snap;
    if (focusEl && typeof focusEl.focus === "function") {
      try {
        focusEl.focus();
      } catch (_) {}
    } else {
      focusFormInitial(st);
    }
  }

  function showDiscardConfirm(layer, reason, opts) {
    opts = opts || {};
    var snap = layer.formSnapshot;
    if (!snap) {
      closeActive(reason, opts);
      return;
    }
    layer.discardConfirmActive = true;
    layer.discardConfirmFocus = global.document.activeElement;
    if (opts.fromPop) layer._repushAfterDiscardCancel = true;
    clearPanel();
    clearServerError();
    panel.appendChild(
      buildHeader("تغییرات ذخیره نشده است", function () {
        restoreFormFromSnapshot(layer, snap, layer.discardConfirmFocus);
      })
    );
    var body = el("p", "cp-body");
    body.appendChild(textNode("رمزهایی که وارد کرده‌اید ذخیره نمی‌شوند. فرم بسته شود؟"));
    panel.appendChild(body);
    prependSheetHandleIfMobile();
    var foot = buildFooter(
      "ادامهٔ ویرایش",
      "بستن بدون ذخیره",
      function () {
        restoreFormFromSnapshot(layer, snap, layer.discardConfirmFocus);
      },
      function () {
        Object.keys(snap.values).forEach(function (k) {
          delete snap.values[k];
        });
        clearFormControlValues(snap.st && snap.st.ctls);
        layer.discardConfirmActive = false;
        closeActive(reason, opts);
      }
    );
    panel.appendChild(foot);
    var focusTarget = foot.querySelector('[data-cp="primary"]');
    if (focusTarget) focusTarget.focus();
  }

  function requestFormClose(reason, opts) {
    opts = opts || {};
    if (!active || active.busy) return;
    var layer = active;
    if (layer.discardConfirmActive) {
      restoreFormFromSnapshot(layer, layer.formSnapshot, layer.discardConfirmFocus);
      return;
    }
    if (typeof layer.guardDiscard === "function" && layer.formSnapshot && layer.guardDiscard(layer.formSnapshot.values)) {
      showDiscardConfirm(layer, reason, opts);
      return;
    }
    closeActive(reason, opts);
  }

  function closeActive(reason, opts) {
    opts = opts || {};
    if (!active) return;
    var layer = active;
    if (layer.busy && !opts.force) return;
    if (layer.formSnapshot && layer.formSnapshot.st) {
      clearFormControlValues(layer.formSnapshot.st.ctls);
    }
    active = null;
    var opener = layer.opener;
    var histId = layer.historyId;
    closedTokens[histId] = true;
    if (layer.panelClass && panel) panel.classList.remove(layer.panelClass);
    hideChrome();
    var finish = function () {
      if (!opts.skipOpenerFocus && opener && typeof opener.focus === "function") {
        try { opener.focus(); } catch (_) {}
      }
      if (typeof layer.onClosed === "function") layer.onClosed(reason);
      drainQueue();
    };
    if (opts.fromPop) {
      finish();
      return;
    }
    awaitDrop(histId).then(finish);
  }

  function drainQueue() {
    if (active) return;
    if (pendingDrop) {
      pendingDrop.promise.then(function () { drainQueue(); });
      return;
    }
    if (!queue.length) {
      unlockScroll();
      return;
    }
    var next = queue.shift();
    next();
  }

  function enqueueOrRun(fn) {
    if (active || pendingDrop) {
      queue.push(fn);
      return;
    }
    fn();
  }

  function setPrimaryBusyLabel(primary, on, busyLabel) {
    if (!primary) return;
    if (on && busyLabel) {
      if (!primary._cpLabelNodes) {
        primary._cpLabelNodes = [];
        while (primary.firstChild) primary.removeChild(primary.firstChild);
        var spin = el("span", "cp-btn-spinner", { "aria-hidden": "true" });
        primary.appendChild(spin);
        primary.appendChild(textNode(busyLabel));
        primary._cpLabelNodes.push(spin);
      }
    } else if (primary._cpSavedLabel != null) {
      while (primary.firstChild) primary.removeChild(primary.firstChild);
      primary.appendChild(textNode(primary._cpSavedLabel));
      primary._cpLabelNodes = null;
      primary._cpSavedLabel = null;
    }
  }

  function setBusy(layer, on) {
    layer.busy = !!on;
    var primary = panel.querySelector('[data-cp="primary"]');
    if (primary) {
      if (on) {
        primary.setAttribute("aria-busy", "true");
        primary.disabled = true;
        if (layer.submitBusyLabel && primary._cpSavedLabel == null) {
          primary._cpSavedLabel = primary.textContent;
          setPrimaryBusyLabel(primary, true, layer.submitBusyLabel);
        }
        if (layer.focusPanelOnBusy) {
          try {
            panel.setAttribute("tabindex", "-1");
            panel.focus();
          } catch (_) {}
        }
      } else {
        primary.removeAttribute("aria-busy");
        setPrimaryBusyLabel(primary, false);
        if (!primary.getAttribute("data-cp-keep-disabled")) primary.disabled = false;
      }
    }
    panel.querySelectorAll('[data-cp="cancel"], [data-cp="close"], [data-cp="back"]').forEach(function (b) {
      b.disabled = !!on;
    });
    panel.querySelectorAll('[data-cp="password-toggle"]').forEach(function (b) {
      b.disabled = !!on;
    });
    panel.querySelectorAll("input, textarea, select").forEach(function (inp) {
      if (layer.readonlyOnBusy) {
        if (on) inp.setAttribute("readonly", "readonly");
        else inp.removeAttribute("readonly");
      } else {
        inp.disabled = !!on;
      }
    });
  }

  function setServerError(msg) {
    if (!active) return;
    var box = panel.querySelector('[data-cp="server-error"]');
    if (!box) {
      box = el("div", "cp-server-error", { role: "alert", "data-cp": "server-error", tabindex: "-1" });
      var footer = panel.querySelector(".cp-footer");
      if (footer) panel.insertBefore(box, footer);
      else panel.appendChild(box);
    }
    while (box.firstChild) box.removeChild(box.firstChild);
    box.appendChild(textNode(normalizeLayerError(msg)));
    try { box.focus(); } catch (_) {}
  }

  function clearServerError() {
    var box = panel && panel.querySelector('[data-cp="server-error"]');
    if (box) box.parentNode.removeChild(box);
  }

  function runWithBusy(layer, asyncFn) {
    setBusy(layer, true);
    clearServerError();
    var timedOut = false;
    var finished = false;
    var ms = pendingTimeoutMs();
    var timer = setTimeout(function () {
      if (finished) return;
      timedOut = true;
      setBusy(layer, false);
      setServerError(TIMEOUT_MSG);
    }, ms);
    return Promise.resolve()
      .then(function () { return asyncFn(); })
      .then(
        function (v) {
          finished = true;
          clearTimeout(timer);
          if (timedOut) {
            // Do not resolve success while the sheet stays open after timeout
            var te = new Error(TIMEOUT_MSG);
            te.name = "CpLayerTimeout";
            return Promise.reject(te);
          }
          setBusy(layer, false);
          closeActive("success");
          return v;
        },
        function (err) {
          finished = true;
          clearTimeout(timer);
          if (timedOut) {
            return Promise.reject(err);
          }
          setBusy(layer, false);
          if (err && (err.cpSilent || err.cpField)) {
            clearServerError();
            throw err;
          }
          var msg = err && err.message != null ? err.message : String(err || "");
          if (err && err.name === "AbortError") msg = TIMEOUT_MSG;
          setServerError(msg);
          throw err;
        }
      );
  }

  function buildHeader(title, onClose, onBack, headerTone) {
    var head = el("div", "cp-header");
    var closeBtn = el("button", "cp-close", { type: "button", "data-cp": "close", "aria-label": "بستن" });
    closeBtn.appendChild(textNode("×"));
    closeBtn.addEventListener("click", function () {
      if (active && !active.busy) onClose();
    });
    var h = el("h2", "cp-title");
    h.id = "cpLayerTitle";
    h.appendChild(textNode(title || ""));
    var icon = toneIconNode(headerTone);
    head.appendChild(closeBtn);
    if (icon) head.appendChild(icon);
    head.appendChild(h);
    if (typeof onBack === "function") {
      var backBtn = el("button", "cp-back", { type: "button", "data-cp": "back", "aria-label": "برگشت" });
      backBtn.appendChild(textNode("→"));
      backBtn.addEventListener("click", function () {
        if (active && !active.busy) onBack();
      });
      head.appendChild(backBtn);
    }
    panel.setAttribute("aria-labelledby", "cpLayerTitle");
    return head;
  }

  function buildFooter(primaryLabel, cancelLabel, onPrimary, onCancel, opts) {
    opts = opts || {};
    var foot = el("div", "cp-footer");
    if (!opts.cancelOnly) {
      var primary = el("button", "cp-btn cp-btn-primary" + (opts.danger ? " cp-btn-danger" : ""), {
        type: "button",
        "data-cp": "primary",
      });
      primary.appendChild(textNode(primaryLabel || ""));
      if (opts.primaryDisabled) {
        primary.disabled = true;
        primary.setAttribute("data-cp-keep-disabled", "1");
      }
      primary.addEventListener("click", function () {
        if (active && !active.busy) onPrimary();
      });
      foot.appendChild(primary);
    }
    var cancel = el("button", "cp-btn cp-btn-cancel", { type: "button", "data-cp": "cancel" });
    cancel.appendChild(textNode(cancelLabel || "انصراف"));
    cancel.addEventListener("click", function () {
      if (active && !active.busy) onCancel();
    });
    foot.appendChild(cancel);
    return foot;
  }

  /* ---------- public APIs ---------- */

  function cpConfirm(options) {
    options = options || {};
    return new Promise(function (resolve) {
      enqueueOrRun(function () {
        ensureDom();
        dismissErrorToastOnUserAction();
        var id = "cp" + ++layerSeq;
        var tone = options.tone || "default";
        var opener = global.document.activeElement;
        showChrome("confirm", tone);
        panel.appendChild(buildHeader(options.title || "", function () {
          closeActive("cancel");
        }, undefined, tone === "danger" ? "warning" : tone));
        if (options.body) {
          var body = el("p", "cp-body");
          body.id = "cpLayerDesc";
          body.appendChild(textNode(options.body));
          panel.appendChild(body);
          panel.setAttribute("aria-describedby", "cpLayerDesc");
        }
        if (options.warning) {
          var w = el("p", "cp-warning");
          w.appendChild(textNode(options.warning));
          panel.appendChild(w);
        }
        var layer = {
          kind: "confirm",
          tone: tone,
          historyId: id,
          opener: opener,
          busy: false,
          setServerError: setServerError,
          onClosed: function (reason) {
            resolve(reason === "success");
          },
        };
        active = layer;
        pushLayerHistory(id);
        var foot = buildFooter(
          options.confirmLabel || "تأیید",
          options.cancelLabel || "انصراف",
          function () {
            if (typeof options.onConfirm === "function") {
              runWithBusy(layer, function () { return options.onConfirm(); }).then(
                function () { /* resolve only via onClosed(reason) */ },
                function () { /* stay open on error/timeout; resolve via onClosed */ }
              );
            } else {
              closeActive("success");
            }
          },
          function () { closeActive("cancel"); },
          { danger: tone === "danger" }
        );
        panel.appendChild(foot);
        var focusTarget =
          tone === "danger"
            ? panel.querySelector('[data-cp="cancel"]')
            : panel.querySelector('[data-cp="primary"]');
        if (focusTarget) focusTarget.focus();
      });
    });
  }

  function cpAlert(options) {
    options = options || {};
    return new Promise(function (resolve) {
      enqueueOrRun(function () {
        ensureDom();
        dismissErrorToastOnUserAction();
        var id = "cp" + ++layerSeq;
        var tone = options.tone || "info";
        var opener = global.document.activeElement;
        showChrome("alert", tone);
        panel.appendChild(buildHeader(options.title || "", function () {
          closeActive("cancel");
        }, undefined, tone === "danger" ? "warning" : tone === "warning" ? "warning" : "info"));
        if (options.body) {
          var body = el("p", "cp-body");
          body.appendChild(textNode(options.body));
          panel.appendChild(body);
        }
        if (options.codeText != null) {
          var code = el("div", "cp-code", { dir: "ltr" });
          code.style.userSelect = "all";
          code.style.webkitUserSelect = "all";
          code.appendChild(textNode(String(options.codeText)));
          panel.appendChild(code);
        }
        if (options.rows && options.rows.length) {
          var ul = el("ul", "cp-rows");
          options.rows.forEach(function (r) {
            var li = el("li");
            li.appendChild(textNode(r.title || ""));
            if (r.subtitle) {
              li.appendChild(el("div", "cp-muted", { text: r.subtitle }));
            }
            ul.appendChild(li);
          });
          panel.appendChild(ul);
        }
        var layer = {
          kind: "alert",
          tone: tone,
          historyId: id,
          opener: opener,
          busy: false,
          setServerError: setServerError,
          onClosed: function () { resolve(); },
        };
        active = layer;
        pushLayerHistory(id);
        var foot = el("div", "cp-footer");
        var ok = el("button", "cp-btn cp-btn-primary", { type: "button", "data-cp": "primary" });
        ok.appendChild(textNode(options.okLabel || "بستن"));
        ok.addEventListener("click", function () {
          if (!active || active.busy) return;
          closeActive("success");
        });
        foot.appendChild(ok);
        panel.appendChild(foot);
        ok.focus();
      });
    });
  }

  var MONEY_MESSAGES = {
    empty: "مبلغ را وارد کنید.",
    format: "مبلغ درست نیست؛ فقط رقم بنویسید.",
    leadingZero: "مبلغ نباید با صفر شروع شود.",
    tooLong: "مبلغ نباید بیشتر از ۱۵ رقم باشد.",
    zero: "مبلغ باید عدد صحیح مثبت باشد.",
  };
  var NUMBER_MESSAGES = {
    format: "عدد درست نیست؛ فقط رقم بنویسید.",
    tooLong: "عدد نباید بیشتر از ۱۵ رقم باشد.",
  };
  var fieldSeq = 0;

  function pickMessage(f, defaults, reason) {
    var custom = f.errorMessages && f.errorMessages[reason];
    if (custom) return custom;
    if (defaults && defaults[reason]) return defaults[reason];
    return FALLBACK_ERR;
  }

  function isInputKind(kind) {
    return (
      kind === "money" ||
      kind === "number" ||
      kind === "text" ||
      kind === "password" ||
      kind === "textarea" ||
      kind === "select" ||
      kind === "jalaliDate"
    );
  }

  function applyFieldVisibility(ctls, values) {
    ctls.forEach(function (c) {
      if (typeof c.visibleWhen !== "function") return;
      var show = !!c.visibleWhen(values);
      c._visible = show;
      if (c.wrap) {
        if (show) c.wrap.classList.remove("cp-field-hidden");
        else {
          c.wrap.classList.add("cp-field-hidden");
          if (typeof c.clearError === "function") c.clearError();
        }
      }
    });
  }

  function renderInputField(f, fieldsHost) {
    var kind = f.kind;
    var name = f.name || kind;
    var required = f.required !== false;
    var fid = "cpf" + ++fieldSeq;
    var errId = fid + "-err";
    var helpId = fid + "-help";
    var wrap = el("div", "cp-field", { "data-cp-field": name });
    var ctl = { name: name, kind: kind, wrap: wrap, input: null, empty: false, visibleWhen: f.visibleWhen, _visible: true };

    if (kind === "jalaliDate") {
      var dateErr = (f.errorMessages && f.errorMessages.invalid) || "تاریخ درست نیست.";
      var row = el("div", "cp-date-row");
      var labels = [
        { key: "year", label: "سال" },
        { key: "month", label: "ماه" },
        { key: "day", label: "روز" },
      ];
      var inputs = {};
      labels.forEach(function (L) {
        var cell = el("div", "cp-date-cell");
        var lab = el("label", "cp-field-label");
        lab.appendChild(textNode(L.label));
        var inp = el("input", "cp-input", {
          type: "text",
          inputmode: "numeric",
          dir: "ltr",
          autocomplete: "off",
          "aria-label": L.label,
        });
        var v0 = f.value && f.value[L.key];
        if (v0 != null && v0 !== "") inp.value = String(v0);
        cell.appendChild(lab);
        cell.appendChild(inp);
        row.appendChild(cell);
        inputs[L.key] = inp;
      });
      wrap.appendChild(row);
      var helperText = f.helper != null ? f.helper : "تاریخ شمسی";
      var helper = el("div", "cp-field-helper", { id: helpId });
      helper.appendChild(textNode(helperText));
      wrap.appendChild(helper);
      fieldsHost.appendChild(wrap);
      ctl.input = inputs.year;
      ctl.inputs = inputs;
      ctl.clearError = function () {
        var old = wrap.querySelector(".cp-field-error");
        if (old) old.parentNode.removeChild(old);
        Object.keys(inputs).forEach(function (k) {
          inputs[k].removeAttribute("aria-invalid");
          inputs[k].removeAttribute("aria-describedby");
        });
        helper.setAttribute("id", helpId);
        Object.keys(inputs).forEach(function (k) {
          inputs[k].setAttribute("aria-describedby", helpId);
        });
      };
      ctl.showError = function (msg) {
        ctl.clearError();
        var box = el("div", "cp-field-error", { id: errId });
        box.appendChild(textNode(msg));
        wrap.appendChild(box);
        Object.keys(inputs).forEach(function (k) {
          inputs[k].setAttribute("aria-invalid", "true");
          inputs[k].setAttribute("aria-describedby", errId);
        });
      };
      ctl.validate = function () {
        var yRaw = inputs.year.value;
        var mRaw = inputs.month.value;
        var dRaw = inputs.day.value;
        if (!required && String(yRaw).trim() === "" && String(mRaw).trim() === "" && String(dRaw).trim() === "") {
          return { ok: true, value: null };
        }
        var y = cpParseInt(yRaw);
        var m = cpParseJalaliMonthDay(mRaw);
        var d = cpParseJalaliMonthDay(dRaw);
        if (!y.ok || !m.ok || !d.ok) return { ok: false, message: dateErr };
        var year = y.value;
        var month = m.value;
        var day = d.value;
        var maxY = cpCurrentJalaliYear();
        if (year < 1300 || year > maxY) return { ok: false, message: dateErr };
        if (!cpJalaliIsValidDate(year, month, day)) return { ok: false, message: dateErr };
        return { ok: true, value: { year: year, month: month, day: day } };
      };
      var onEdit = function () {
        ctl.clearError();
        clearServerError();
      };
      Object.keys(inputs).forEach(function (k) {
        inputs[k].addEventListener("input", onEdit);
        inputs[k].addEventListener("change", onEdit);
      });
      return ctl;
    }

    if (kind === "select" && (!f.items || !f.items.length)) {
      if (required) {
        if (f.label) {
          var lab0 = el("div", "cp-field-label");
          lab0.appendChild(textNode(f.label));
          wrap.appendChild(lab0);
        }
        var empty = el("p", "cp-empty");
        empty.appendChild(textNode(f.emptyText || ""));
        wrap.appendChild(empty);
        fieldsHost.appendChild(wrap);
        ctl.empty = true;
        ctl.validate = function () { return { ok: true, value: undefined }; };
        ctl.showError = function () {};
        ctl.clearError = function () {};
        return ctl;
      }
      // optional + empty items (S51-06 O6/Q13): usable empty <select>, never disable primary, no .cp-empty
      f = Object.assign({}, f, { items: [] });
    }

    var label = el("label", "cp-field-label", { for: fid });
    label.appendChild(textNode(f.label || ""));
    wrap.appendChild(label);
    var helper = null;
    if (f.helper) {
      helper = el("div", "cp-field-helper", { id: helpId });
      helper.appendChild(textNode(f.helper));
      wrap.appendChild(helper);
    }

    var row = el("div", "cp-field-control");
    var input;
    if (kind === "textarea") {
      input = el("textarea", "cp-textarea", { id: fid, rows: f.rows || 3, dir: f.dir || "auto" });
      if (f.value != null) input.value = String(f.value);
    } else if (kind === "select") {
      input = el("select", "cp-select", { id: fid, dir: "ltr" });
      (f.items || []).forEach(function (item, idx) {
        var opt = el("option", "", { value: String(item.id) });
        // N1: blank option uses item.label; non-blank options stay id-only (S51-05 M-07)
        var optLabel = String(item.id) === "" ? String(item.label != null ? item.label : "") : String(item.id);
        opt.appendChild(textNode(optLabel));
        if (idx === 0) opt.selected = true;
        input.appendChild(opt);
      });
      if (f.value != null) input.value = String(f.value);
    } else if (kind === "money" || kind === "number") {
      input = el("input", "cp-input", {
        id: fid,
        type: "text",
        inputmode: "numeric",
        dir: "ltr",
        autocomplete: "off",
      });
      if (f.value != null) input.value = String(f.value);
    } else if (kind === "password") {
      input = el("input", "cp-input", {
        id: fid,
        type: "password",
        dir: "ltr",
        autocomplete: f.autocomplete || "new-password",
        autocapitalize: "off",
        autocorrect: "off",
        spellcheck: "false",
      });
      if (f.required !== false) {
        input.required = true;
        input.setAttribute("aria-required", "true");
      }
      if (f.value != null) input.value = String(f.value);
    } else {
      input = el("input", "cp-input", { id: fid, type: "text", dir: f.dir || "auto", autocomplete: "off" });
      if (f.value != null) input.value = String(f.value);
    }
    if (kind === "money" && f.negative) {
      var neg = el("span", "cp-neg-prefix", { "aria-hidden": "true" });
      neg.appendChild(textNode("\u2212"));
      row.appendChild(neg);
    }
    var toggleBtn = null;
    if (kind === "password" && f.passwordToggle) {
      toggleBtn = el("button", "pin-eye-btn", {
        type: "button",
        "data-cp": "password-toggle",
        "aria-pressed": "false",
        "aria-label": f.toggleLabel || "نمایش رمز",
        "aria-controls": fid,
      });
      toggleBtn.addEventListener("click", function () {
        var show = input.type === "password";
        input.type = show ? "text" : "password";
        toggleBtn.setAttribute("aria-pressed", show ? "true" : "false");
      });
    }
    if (input) row.appendChild(input);
    if (toggleBtn) row.appendChild(toggleBtn);
    var suffix = kind === "money" ? (f.suffix != null ? f.suffix : "تومان") : f.suffix;
    if (suffix) {
      var sfx = el("span", "cp-suffix");
      sfx.appendChild(textNode(suffix));
      row.appendChild(sfx);
    }
    wrap.appendChild(row);
    fieldsHost.appendChild(wrap);
    ctl.input = input;
    ctl.selectOnFocus = !!f.selectOnFocus;

    function describedByDefault() {
      var ids = [];
      if (helper && f.keepHelpOnError !== false) ids.push(helpId);
      if (ids.length) input.setAttribute("aria-describedby", ids.join(" "));
      else input.removeAttribute("aria-describedby");
    }
    describedByDefault();

    ctl.clearError = function () {
      var old = wrap.querySelector(".cp-field-error");
      if (old) old.parentNode.removeChild(old);
      input.removeAttribute("aria-invalid");
      if (input.style) input.style.borderColor = "";
      describedByDefault();
    };
    ctl.showError = function (msg) {
      ctl.clearError();
      var box = el("div", "cp-field-error", { id: errId });
      box.appendChild(textNode(msg));
      wrap.appendChild(box);
      input.setAttribute("aria-invalid", "true");
      var ids = [];
      if (helper && f.keepHelpOnError !== false) ids.push(helpId);
      ids.push(errId);
      input.setAttribute("aria-describedby", ids.join(" "));
    };
    ctl.validate = function () {
      var raw = input.value;
      if (kind === "money") {
        if (!required && String(raw).trim() === "") return { ok: true, value: null };
        var m = cpParseMoney(raw, { positive: !!f.positive });
        if (!m.ok) return { ok: false, message: pickMessage(f, MONEY_MESSAGES, m.reason) };
        if (f.negative) {
          return { ok: true, value: m.value > 0 ? -m.value : 0 };
        }
        return { ok: true, value: m.value };
      }
      if (kind === "number") {
        if (!required && String(raw).trim() === "") return { ok: true, value: null };
        var n = cpParseInt(raw);
        if (!n.ok) return { ok: false, message: pickMessage(f, NUMBER_MESSAGES, n.reason) };
        if ((f.min != null && n.value < f.min) || (f.max != null && n.value > f.max)) {
          return { ok: false, message: pickMessage(f, NUMBER_MESSAGES, "range") };
        }
        return { ok: true, value: n.value };
      }
      if (kind === "select") {
        var sv = String(raw == null ? "" : raw);
        if (!required && sv === "") return { ok: true, value: undefined };
        if (required && sv === "") return { ok: false, message: pickMessage(f, null, "empty") };
        return { ok: true, value: sv };
      }
      var v = f.noTrim ? String(raw == null ? "" : raw) : String(raw == null ? "" : raw).trim();
      if (required && v === "") return { ok: false, message: pickMessage(f, null, "empty") };
      return { ok: true, value: v };
    };
    ctl.setValue = function (val) {
      input.value = val == null ? "" : String(val);
    };
    ctl.blurValidate = f.blurValidate;
    var onEdit = function () {
      if (ctl._valuesRef && ctl.name != null) {
        ctl._valuesRef[ctl.name] = f.noTrim ? input.value : String(input.value).trim();
      }
      ctl.clearError();
      clearServerError();
      if (typeof f.onValueChange === "function") f.onValueChange(input.value, ctl);
    };
    input.addEventListener("input", onEdit);
    input.addEventListener("change", onEdit);
    if (f.blurValidate) {
      input.addEventListener("blur", function () {
        if (!ctl._allowBlurValidate) return;
        var r = ctl.validate();
        if (!r.ok) ctl.showError(r.message);
        else if (typeof f.validateBlur === "function") {
          var msg = f.validateBlur(input.value, ctl);
          if (msg) ctl.showError(msg);
        }
      });
    }
    ctl.enableBlurValidate = function () {
      ctl._allowBlurValidate = true;
    };
    return ctl;
  }

  function validateFieldControls(ctls, values) {
    var firstInvalid = null;
    ctls.forEach(function (c) {
      // N2: skip controls hidden by visibleWhen
      if (typeof c.visibleWhen === "function" && c._visible === false) {
        c.clearError();
        return;
      }
      var r = c.validate();
      if (!r.ok) {
        c.showError(r.message);
        if (!firstInvalid) firstInvalid = c.input;
      } else {
        c.clearError();
        if (!c.empty) values[c.name] = r.value;
      }
    });
    return firstInvalid;
  }

  function renderFormContent(layer, options, values, ctx) {
    ctx = ctx || {};
    clearPanel();
    var onHeaderClose = function () {
      if (typeof layer.requestClose === "function") layer.requestClose("cancel");
      else closeActive("cancel");
    };
    panel.appendChild(buildHeader(options.title || "", onHeaderClose, ctx.onBack));
    if (options.body) {
      var body = el("p", "cp-body");
      body.appendChild(textNode(options.body));
      panel.appendChild(body);
    }
    if (options.warning) {
      var w = el("p", "cp-warning", { role: "status" });
      w.appendChild(textNode(options.warning));
      panel.appendChild(w);
    }
    var fieldsHost = el("div", "cp-fields");
    if (typeof options.mountBeforeFields === "function") options.mountBeforeFields(fieldsHost);
    panel.appendChild(fieldsHost);

    var st = { fieldsHost: fieldsHost, primaryDisabled: false, emptyOnlyCancel: false };
    var ctls = [];

    (options.fields || []).forEach(function (f) {
      if (f.kind === "radios") {
        var radioWrap = el("div", "cp-field", { "data-cp-field": f.name || "target" });
        if (f.label) {
          var rLab = el("div", "cp-field-label");
          rLab.appendChild(textNode(f.label));
          radioWrap.appendChild(rLab);
        }
        var group = el("div", "cp-radios", { role: "radiogroup" });
        if (!f.items || !f.items.length) {
          var empty = el("p", "cp-empty");
          empty.appendChild(textNode(f.emptyText || ""));
          fieldsHost.appendChild(empty);
          st.emptyOnlyCancel = true;
          return;
        }
        var radioName = f.name || "target";
        var matched = f.value != null && f.items.some(function (it) { return String(it.id) === String(f.value); });
        f.items.forEach(function (item) {
          var lab = el("label", "cp-radio-row");
          var inp = el("input", "", { type: "radio", name: f.name || "cpRadio", value: String(item.id) });
          if (matched && String(item.id) === String(f.value)) inp.checked = true;
          inp.addEventListener("change", function () {
            values[radioName] = item.id;
            var p = panel.querySelector('[data-cp="primary"]');
            if (p) {
              p.disabled = false;
              p.removeAttribute("data-cp-keep-disabled");
            }
            clearServerError();
            applyFieldVisibility(ctls, values);
            if (typeof f.onChange === "function") f.onChange(values);
            if (typeof options.onValuesChange === "function") {
              options.onValuesChange(Object.assign({}, values));
            }
          });
          lab.appendChild(inp);
          var nameSpan = el("span", "cp-radio-name");
          nameSpan.appendChild(textNode(item.title || ""));
          lab.appendChild(nameSpan);
          if (!f.hideId) {
            var idSpan = el("span", "cp-radio-id", { dir: "ltr" });
            idSpan.appendChild(textNode(item.subtitle || String(item.id)));
            lab.appendChild(idSpan);
          }
          group.appendChild(lab);
        });
        radioWrap.appendChild(group);
        if (f.helper) {
          var rHelp = el("div", "cp-field-helper");
          rHelp.appendChild(textNode(f.helper));
          radioWrap.appendChild(rHelp);
        }
        fieldsHost.appendChild(radioWrap);
        if (matched) {
          values[radioName] = f.value;
          if (typeof options.onValuesChange === "function") {
            options.onValuesChange(Object.assign({}, values));
          }
        } else {
          st.primaryDisabled = true;
          values[radioName] = null;
        }
        if (typeof f.visibleWhen === "function") {
          ctls.push({
            name: radioName,
            kind: "radios",
            wrap: radioWrap,
            visibleWhen: f.visibleWhen,
            _visible: true,
            empty: false,
            input: group.querySelector("input"),
            validate: function () { return { ok: true, value: values[radioName] }; },
            showError: function () {},
            clearError: function () {},
          });
        }
      } else if (f.kind === "search") {
        var searchName = f.name || "search";
        var searchWrap = el("div", "cp-field", { "data-cp-field": searchName });
        if (f.label) {
          var sLab = el("div", "cp-field-label");
          sLab.appendChild(textNode(f.label));
          searchWrap.appendChild(sLab);
        }
        var sInp = el("input", "cp-input", {
          type: "search",
          autocomplete: "off",
          placeholder: f.placeholder || "",
        });
        var sRes = el("div", "cp-search-results");
        var sSel = el("p", "cp-search-selected hidden");
        var searchTimer = null;
        var selectedId = f.value != null ? f.value : null;
        function paintSelected(label) {
          sSel.classList.remove("hidden");
          sSel.replaceChildren();
          sSel.appendChild(textNode(label || ""));
        }
        if (selectedId) values[searchName] = selectedId;
        sInp.addEventListener("input", function () {
          clearTimeout(searchTimer);
          selectedId = null;
          values[searchName] = null;
          sSel.classList.add("hidden");
          sRes.replaceChildren();
          var q = sInp.value.trim();
          if (!q) return;
          searchTimer = setTimeout(function () {
            var run =
              typeof f.onSearch === "function"
                ? f.onSearch(q)
                : typeof global.w2CustomerSearchFetch === "function"
                  ? global.w2CustomerSearchFetch(q)
                  : Promise.resolve([]);
            Promise.resolve(run)
              .then(function (rows) {
                sRes.replaceChildren();
                (rows || []).forEach(function (row) {
                  var hit = el("button", "customer-hit", { type: "button" });
                  var code = row.membershipCode ? " · " + row.membershipCode : "";
                  hit.appendChild(
                    textNode(String(row.name || "") + " — " + String(row.mobile || "") + code)
                  );
                  hit.addEventListener("click", function () {
                    selectedId = row.id;
                    values[searchName] = row.id;
                    paintSelected(hit.textContent);
                    sRes.replaceChildren();
                    clearServerError();
                    if (typeof f.onChange === "function") f.onChange(values);
                  });
                  sRes.appendChild(hit);
                });
                if (!(rows && rows.length) && f.emptyText) {
                  var emptyS = el("p", "cp-empty");
                  emptyS.appendChild(textNode(f.emptyText));
                  sRes.appendChild(emptyS);
                }
              })
              .catch(function () {
                sRes.replaceChildren();
              });
          }, 250);
        });
        searchWrap.appendChild(sInp);
        searchWrap.appendChild(sRes);
        searchWrap.appendChild(sSel);
        fieldsHost.appendChild(searchWrap);
        ctls.push({
          name: searchName,
          kind: "search",
          wrap: searchWrap,
          input: sInp,
          empty: false,
          validate: function () {
            return { ok: true, value: values[searchName] };
          },
          showError: function () {},
          clearError: function () {},
        });
      } else if (f.kind === "checkbox") {
        var lab2 = el("label", "cp-check");
        var inp2 = el("input", "", { type: "checkbox" });
        inp2.checked = !!f.value;
        values[f.name || "check"] = !!f.value;
        inp2.addEventListener("change", function () {
          values[f.name || "check"] = !!inp2.checked;
          clearServerError();
        });
        lab2.appendChild(inp2);
        lab2.appendChild(textNode(f.label || ""));
        fieldsHost.appendChild(lab2);
      } else if (isInputKind(f.kind)) {
        var ctl = renderInputField(f, fieldsHost);
        ctl._valuesRef = values;
        ctls.push(ctl);
        if (ctl.empty) st.primaryDisabled = true;
      }
    });
    st.ctls = ctls;
    applyFieldVisibility(ctls, values);

    var foot;
    if (st.emptyOnlyCancel) {
      foot = buildFooter(null, options.cancelLabel || "انصراف", function () {}, function () {
        if (typeof layer.requestClose === "function") layer.requestClose("cancel");
        else closeActive("cancel");
      }, { cancelOnly: true });
    } else {
      foot = buildFooter(
        options.confirmLabel || "تأیید",
        options.cancelLabel || "انصراف",
        function () {
          var bad = validateFieldControls(ctls, values);
          if (bad) {
            ctls.forEach(function (c) {
              if (typeof c.enableBlurValidate === "function") c.enableBlurValidate();
            });
            if (typeof options.onValidateFailed === "function") options.onValidateFailed(ctls, values);
            try { bad.focus(); } catch (_) {}
            return;
          }
          if (typeof options.validate === "function") {
            var verr = options.validate(values);
            if (verr) {
              ctls.forEach(function (c) {
                if (typeof c.enableBlurValidate === "function") c.enableBlurValidate();
              });
              if (typeof options.onValidateFailed === "function") options.onValidateFailed(ctls, values);
              var firstBad = null;
              Object.keys(verr).forEach(function (k) {
                if (k === "_form") return;
                var c = null;
                for (var i = 0; i < ctls.length; i++) {
                  if (ctls[i].name === k) { c = ctls[i]; break; }
                }
                if (c && typeof c.showError === "function") {
                  c.showError(verr[k]);
                  if (!firstBad) firstBad = c.input;
                }
              });
              if (verr._form) setServerError(verr._form);
              else if (!firstBad) setServerError(Object.values(verr)[0] || "");
              if (firstBad) {
                try { firstBad.focus(); } catch (_) {}
              }
              return;
            }
          }
          if (typeof options.onSubmit === "function") {
            runWithBusy(layer, function () { return options.onSubmit(values); }).catch(function (err) {
              if (active !== layer || !err || !err.cpField) return;
              clearServerError();
              var field = ctls.find(function (ctl) { return ctl.name === err.cpField; });
              if (!field || !field.showError) return setServerError(err.message);
              field.showError(err.message);
              if (typeof options.onFieldError === "function") options.onFieldError(err, field, values);
              try {
                field.input.focus();
              } catch (_) {}
            });
          } else {
            closeActive("success");
          }
        },
        function () {
          if (typeof layer.requestClose === "function") layer.requestClose("cancel");
          else closeActive("cancel");
        },
        { primaryDisabled: st.primaryDisabled, danger: layer.tone === "danger" }
      );
    }
    panel.appendChild(foot);
    if (options.formNote) {
      var note = el("p", "cp-field-helper change-pin-session-note", { id: options.formNoteId || "cpFormSessionNote" });
      note.appendChild(textNode(options.formNote));
      var footerEl = panel.querySelector(".cp-footer");
      if (footerEl) panel.insertBefore(note, footerEl);
      else panel.appendChild(note);
      if (options.formNoteDescribedBy) {
        var existing = panel.getAttribute("aria-describedby");
        panel.setAttribute(
          "aria-describedby",
          existing ? existing + " " + note.id : note.id
        );
      }
    }
    prependSheetHandleIfMobile();
    return st;
  }

  function focusFormInitial(st) {
    if (st.emptyOnlyCancel) {
      var c0 = panel.querySelector('[data-cp="cancel"]');
      if (c0) c0.focus();
      return;
    }
    // Q6 A: danger forms focus انصراف first
    if (active && active.tone === "danger") {
      var cDanger = panel.querySelector('[data-cp="cancel"]');
      if (cDanger) cDanger.focus();
      return;
    }
    var first = panel.querySelector(
      'input:not([disabled]), textarea:not([disabled]), select:not([disabled]), button[data-cp="primary"]:not([disabled]), button[data-cp="cancel"]'
    );
    if (first) {
      first.focus();
      // Q9 A / Gap 3: selectOnFocus on initially focused field
      if (st.ctls) {
        st.ctls.forEach(function (c) {
          if (c.selectOnFocus && c.input === first && typeof first.select === "function") {
            try { first.select(); } catch (_) {}
          }
        });
      }
    }
  }

  function cpForm(options) {
    options = options || {};
    return new Promise(function (resolve) {
      enqueueOrRun(function () {
        ensureDom();
        dismissErrorToastOnUserAction();
        var id = "cp" + ++layerSeq;
        var tone = options.tone || "default";
        var opener = global.document.activeElement;
        showChrome("form", tone);
        if (options.panelClass) panel.classList.add(options.panelClass);
        var values = {};
        var layer = {
          panelClass: options.panelClass,
          kind: "form",
          tone: tone,
          historyId: id,
          opener: opener,
          busy: false,
          setServerError: setServerError,
          refreshFields: null,
          submitBusyLabel: options.submitBusyLabel,
          readonlyOnBusy: !!options.readonlyOnBusy,
          focusPanelOnBusy: !!options.focusPanelOnBusy,
          guardDiscard: options.guardDiscard,
          discardConfirmActive: false,
          requestClose: function (reason, ro) {
            requestFormClose(reason, ro);
          },
          onClosed: function (reason) {
            if (layer.formSnapshot && layer.formSnapshot.st) {
              clearFormControlValues(layer.formSnapshot.st.ctls);
            }
            if (typeof options.onCloseValues === "function") options.onCloseValues(values);
            resolve(reason === "success" ? values : null);
          },
        };
        var st = renderFormContent(layer, options, values, null);
        layer.formSnapshot = { baseOptions: options, options: options, values: values, st: st, ctx: null };
        active = layer;
        pushLayerHistory(id);

        if (typeof options.attachApi === "function") {
          options.attachApi({
            setServerError: setServerError,
            setFieldValue: function (name, val) {
              var ctl = st.ctls && st.ctls.find(function (c) { return c.name === name; });
              if (ctl && typeof ctl.setValue === "function") ctl.setValue(val);
              values[name] = val;
            },
            rebuildRadios: function (fieldSpec) {
              // used by F4 target-error refresh
              var fieldsHost = st.fieldsHost;
              var old = fieldsHost.querySelector(".cp-radios, .cp-empty");
              if (old) old.parentNode.removeChild(old);
              st.emptyOnlyCancel = false;
              var f = fieldSpec;
              if (!f.items || !f.items.length) {
                var empty = el("p", "cp-empty");
                empty.appendChild(textNode(f.emptyText || ""));
                fieldsHost.insertBefore(empty, fieldsHost.firstChild);
                st.emptyOnlyCancel = true;
                var pbtn = panel.querySelector('[data-cp="primary"]');
                if (pbtn) pbtn.parentNode.removeChild(pbtn);
                values[f.name || "target"] = null;
                return;
              }
              var group = el("div", "cp-radios", { role: "radiogroup" });
              f.items.forEach(function (item) {
                var lab = el("label", "cp-radio-row");
                var inp = el("input", "", { type: "radio", name: f.name || "cpRadio", value: String(item.id) });
                inp.addEventListener("change", function () {
                  values[f.name || "target"] = item.id;
                  var p = panel.querySelector('[data-cp="primary"]');
                  if (p) {
                    p.disabled = false;
                    p.removeAttribute("data-cp-keep-disabled");
                  }
                  clearServerError();
                  if (typeof options.onValuesChange === "function") {
                    options.onValuesChange(Object.assign({}, values));
                  }
                });
                lab.appendChild(inp);
                var nameSpan = el("span", "cp-radio-name");
                nameSpan.appendChild(textNode(item.title || ""));
                lab.appendChild(nameSpan);
                if (!f.hideId) {
                  var idSpan = el("span", "cp-radio-id", { dir: "ltr" });
                  idSpan.appendChild(textNode(item.subtitle || String(item.id)));
                  lab.appendChild(idSpan);
                }
                group.appendChild(lab);
              });
              fieldsHost.insertBefore(group, fieldsHost.firstChild);
              values[f.name || "target"] = null;
              var p2 = panel.querySelector('[data-cp="primary"]');
              if (p2) {
                p2.disabled = true;
                p2.setAttribute("data-cp-keep-disabled", "1");
              }
            },
            getValues: function () { return values; },
          });
        }

        focusFormInitial(st);
      });
    });
  }

  function cpPrompt(options) {
    if (options == null) return Promise.resolve(null);
    var field = options.field ? Object.assign({}, options.field) : {
      kind: options.kind,
      label: options.label,
      positive: options.positive,
      negative: options.negative,
      value: options.value,
      helper: options.helper,
      suffix: options.suffix,
      errorMessages: options.errorMessages,
      required: options.required,
      selectOnFocus: options.selectOnFocus,
      min: options.min,
      max: options.max,
    };
    // N2: top-level selectOnFocus forwards into field when callers pass it outside options.field
    if (options.selectOnFocus != null && field.selectOnFocus == null) {
      field.selectOnFocus = options.selectOnFocus;
    }
    // N3: top-level negative forwards into field
    if (options.negative != null && field.negative == null) {
      field.negative = options.negative;
    }
    field.kind = field.kind || "money";
    field.name = field.name || "value";
    var name = field.name;
    var onSubmit = options.onSubmit;
    return cpForm({
      title: options.title,
      body: options.body,
      warning: options.warning,
      tone: options.tone,
      confirmLabel: options.confirmLabel,
      cancelLabel: options.cancelLabel,
      fields: [field],
      onSubmit: typeof onSubmit === "function"
        ? function (values) { return onSubmit(values[name]); }
        : undefined,
    }).then(function (values) {
      return values == null ? null : values[name];
    });
  }

  function cpCustom(options) {
    options = options || {};
    return new Promise(function (resolve) {
      enqueueOrRun(function () {
        ensureDom();
        dismissErrorToastOnUserAction();
        var id = "cp" + ++layerSeq;
        var tone = options.tone || "default";
        var opener = global.document.activeElement;
        showChrome("custom", tone);
        if (options.wide) panel.classList.add("cp-panel-wide");
        else panel.classList.remove("cp-panel-wide");
        panel.appendChild(buildHeader(options.title || "", function () {
          closeActive("cancel");
        }));
        if (options.body) {
          var body = el("p", "cp-body");
          body.appendChild(textNode(options.body));
          panel.appendChild(body);
        }
        if (options.helper) {
          var help = el("p", "cp-field-helper");
          help.appendChild(textNode(options.helper));
          panel.appendChild(help);
        }
        var bodyHost = el("div", "cp-custom-body");
        panel.appendChild(bodyHost);
        var isNavMore = options.isNavMoreSheet === true;
        var layer = {
          kind: "custom",
          tone: tone,
          historyId: id,
          opener: opener,
          busy: false,
          isNavMoreSheet: isNavMore,
          setServerError: setServerError,
          onClosed: function (reason) {
            panel.classList.remove("cp-panel-wide");
            panel.classList.remove("cp-panel-nav-more");
            panel.removeAttribute("id");
            var meta = { desktopNavFocus: false };
            if (layer.desktopNavFocusAfterClose && global.innerWidth >= 1024) {
              meta.desktopNavFocus = true;
            }
            layer.desktopNavFocusAfterClose = false;
            if (typeof options.onClose === "function") options.onClose(reason, meta);
            resolve(reason === "success" ? true : null);
          },
        };
        active = layer;
        if (isNavMore) {
          panel.classList.add("cp-panel-nav-more");
          panel.id = "cpMoreSheet";
        }
        pushLayerHistory(id);
        var primaryDisabled = !!options.primaryDisabled;
        var cancelOnly = !!options.cancelOnly;
        var foot = buildFooter(
          options.confirmLabel || "تأیید",
          options.cancelLabel || "انصراف",
          function () {
            if (typeof options.onSubmit === "function") {
              runWithBusy(layer, function () { return options.onSubmit(); }).then(
                function () {},
                function () {}
              );
            } else {
              closeActive("success");
            }
          },
          function () { closeActive("cancel"); },
          { primaryDisabled: primaryDisabled, danger: tone === "danger", cancelOnly: cancelOnly }
        );
        panel.appendChild(foot);
        var mountApi = {
          body: bodyHost,
          panelBody: bodyHost,
          setServerError: setServerError,
          clearServerError: clearServerError,
          setBusy: function (on) { setBusy(layer, on); },
          close: function (reason) { closeActive(reason || "cancel"); },
          closeSuccess: function () { closeActive("success"); },
          setPrimaryDisabled: function (on) {
            var p = panel.querySelector('[data-cp="primary"]');
            if (!p) return;
            if (on) {
              p.disabled = true;
              p.setAttribute("data-cp-keep-disabled", "1");
            } else {
              p.removeAttribute("data-cp-keep-disabled");
              if (!layer.busy) p.disabled = false;
            }
          },
          setPrimaryLabel: function (text) {
            var p = panel.querySelector('[data-cp="primary"]');
            if (!p) return;
            while (p.firstChild) p.removeChild(p.firstChild);
            p.appendChild(textNode(text || ""));
          },
          primaryBtn: function () { return panel.querySelector('[data-cp="primary"]'); },
          cancelBtn: function () { return panel.querySelector('[data-cp="cancel"]'); },
        };
        if (typeof options.onMount === "function") options.onMount(mountApi);
        var first = null;
        if (cancelOnly || options.initialFocusSelector) {
          if (options.initialFocusSelector) {
            first = panel.querySelector(options.initialFocusSelector);
          }
          if (!first) {
            first = bodyHost.querySelector("button:not([disabled])");
          }
        }
        if (!first) {
          first = panel.querySelector(
            'input:not([disabled]), button[data-cp="primary"]:not([disabled]), button[data-cp="cancel"]'
          );
        }
        if (first) first.focus();
      });
    });
  }

  function renderPickContent(layer, options, focusIndex) {
    clearPanel();
    panel.appendChild(buildHeader(options.title || "", function () {
      closeActive("cancel");
    }, null));
    var promptText = options.prompt != null ? options.prompt : options.body;
    if (promptText) {
      var body = el("p", "cp-body");
      body.appendChild(textNode(promptText));
      panel.appendChild(body);
    }
    var list = el("div", "cp-pick-list");
    var rows = options.rows || [];
    rows.forEach(function (row) {
      var btn = el("button", "cp-pick-row", { type: "button", tabindex: "0" });
      var main = el("span", "cp-pick-main");
      var t = el("span", "cp-pick-title");
      t.appendChild(textNode(row.title));
      main.appendChild(t);
      if (row.subtitle != null && row.subtitle !== "") {
        var s = el("span", "cp-pick-sub");
        s.appendChild(textNode(row.subtitle));
        main.appendChild(s);
      }
      btn.appendChild(main);
      if (row.action) btn.setAttribute("data-action", row.action);
      if (row.trailing != null && row.trailing !== "") {
        var tr = el("span", "cp-pick-trail");
        tr.appendChild(textNode(row.trailing));
        btn.appendChild(tr);
      }
      btn.addEventListener("click", function () {
        if (!active || active !== layer || active.busy) return;
        layer.picked = row;
        var formOpts = typeof options.formForRow === "function" ? options.formForRow(row) : null;
        if (formOpts) {
          enterPickFormStep(layer, options, row, rows.indexOf(row), formOpts);
          return;
        }
        closeActive("success");
      });
      list.appendChild(btn);
    });
    panel.appendChild(list);
    panel.appendChild(buildFooter(null, options.cancelLabel || "انصراف", function () {}, function () {
      closeActive("cancel");
    }, { cancelOnly: true }));
    var target = list.children[focusIndex >= 0 ? focusIndex : 0] || panel.querySelector('[data-cp="cancel"]');
    if (target) target.focus();
  }

  function enterPickFormStep(layer, pickOptions, row, rowIndex, formOpts) {
    var values = {};
    var goBack = function () {
      layer.step = 1;
      layer.onBackStep = null;
      layer.picked = null;
      renderPickContent(layer, pickOptions, rowIndex);
    };
    layer.step = 2;
    layer.onBackStep = goBack;
    var stepOptions = Object.assign({}, formOpts, {
      onSubmit: typeof formOpts.onSubmit === "function"
        ? function (v) { return formOpts.onSubmit(v, row); }
        : undefined,
    });
    var st = renderFormContent(layer, stepOptions, values, {
      onBack: function () {
        if (active === layer && !layer.busy) goBack();
      },
    });
    focusFormInitial(st);
  }

  function cpPick(options) {
    if (options == null) return Promise.resolve(null);
    return new Promise(function (resolve) {
      enqueueOrRun(function () {
        ensureDom();
        dismissErrorToastOnUserAction();
        var id = "cp" + ++layerSeq;
        var opener = global.document.activeElement;
        showChrome("pick", "default");
        var layer = {
          kind: "pick",
          tone: "default",
          historyId: id,
          opener: opener,
          busy: false,
          step: 1,
          picked: null,
          onBackStep: null,
          setServerError: setServerError,
          onClosed: function (reason) {
            resolve(reason === "success" ? layer.picked : null);
          },
        };
        renderPickContent(layer, options, -1);
        active = layer;
        pushLayerHistory(id);
      });
    });
  }

  function dismissErrorToastOnUserAction() {
    if (toastEl && toastEl.getAttribute("data-tone") === "error") {
      hideToast();
    }
  }

  function hideToast() {
    if (toastTimer) {
      clearTimeout(toastTimer);
      toastTimer = null;
    }
    if (toastEl && toastEl.parentNode) toastEl.parentNode.removeChild(toastEl);
    toastEl = null;
  }

  function cpToast(options) {
    options = options || {};
    ensureDom();
    hideToast();
    var tone = options.tone || "info";
    toastEl = el("div", "cp-toast cp-toast-" + tone, {
      role: "status",
      "aria-live": "polite",
      "data-tone": tone,
    });
    toastEl.appendChild(textNode(options.text || ""));
    toastEl.addEventListener("click", function () { hideToast(); });
    toastHost.appendChild(toastEl);
    if (tone !== "error") {
      var ms = options.durationMs != null ? Number(options.durationMs) : 4000;
      toastTimer = setTimeout(function () { hideToast(); }, ms);
    }
  }

  // strip stale history on load (C9g)
  try {
    if (global.history && global.history.state && global.history.state.cpLayer) {
      global.history.replaceState({}, "", currentUrl());
    }
  } catch (_) {}

  var api = {
    cpConfirm: cpConfirm,
    cpPrompt: cpPrompt,
    cpPick: cpPick,
    cpForm: cpForm,
    cpCustom: cpCustom,
    cpDialog: cpCustom,
    cpAlert: cpAlert,
    cpToast: cpToast,
    cpParseMoney: cpParseMoney,
    cpParseInt: cpParseInt,
    cpJalaliIsLeapYear: cpJalaliIsLeapYear,
    cpJalaliDaysInMonth: cpJalaliDaysInMonth,
    cpJalaliIsValidDate: cpJalaliIsValidDate,
    cpCurrentJalaliYear: cpCurrentJalaliYear,
    normalizeLayerError: normalizeLayerError,
    cpNormalizeOperatorPin: cpNormalizeOperatorPin,
    cpValidateChangePasswordNewPin: cpValidateChangePasswordNewPin,
    CHANGE_PIN_NEW_HELP: CHANGE_PIN_NEW_HELP,
    closeAll: function () {
      queue.length = 0;
      if (active) closeActive("cancel", { force: true, skipOpenerFocus: true });
    },
    get active() {
      return active
        ? {
            busy: active.busy,
            setServerError: setServerError,
            historyId: active.historyId,
          }
        : null;
    },
    _test: {
      hideToast: hideToast,
      dismissErrorToastOnUserAction: dismissErrorToastOnUserAction,
      pendingTimeoutMs: pendingTimeoutMs,
    },
  };

  // cpLayer alias for showError routing
  api.cpLayer = api;

  if (typeof module !== "undefined" && module.exports) {
    module.exports = api;
  }
  Object.keys(api).forEach(function (k) {
    global[k] = api[k];
  });
  global.cpLayer = api;
})(typeof window !== "undefined" ? window : globalThis);
