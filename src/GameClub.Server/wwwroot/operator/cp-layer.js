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
      if (active && !active.busy) closeActive("cancel");
    });
    if (!keyListenerBound) {
      keyListenerBound = true;
      doc.addEventListener("keydown", onDocKeyDown, true);
    }
    if (!global.__cpHistBound) {
      global.__cpHistBound = true;
      global.addEventListener("popstate", onPopState);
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
    var app = doc.getElementById("app") || doc.body;
    var targets = [];
    if (doc.getElementById("app")) {
      targets.push(doc.getElementById("login"), doc.getElementById("app"));
    } else {
      targets.push(doc.body);
    }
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
      closeActive("cancel");
      return;
    }
    if (ev.key === "Enter") {
      var t = ev.target;
      var attr = t && typeof t.getAttribute === "function" ? function (n) { return t.getAttribute(n); } : function () { return null; };
      if (t && t.tagName === "TEXTAREA") return;
      // Enter on × / انصراف closes as cancel (never activates primary)
      if (attr("data-cp") === "cancel" || attr("data-cp") === "close") {
        ev.preventDefault();
        closeActive("cancel");
        return;
      }
      if (active.kind === "confirm" && active.tone === "danger") {
        if (attr("data-cp") === "primary") {
          ev.preventDefault();
          activatePrimary();
          return;
        }
        // default: if focus on انصراف (initial), cancel — handled above
        return;
      }
      if (t && (t.tagName === "INPUT" || t.tagName === "BUTTON" || attr("role") === "radio")) {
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
      // User Back (or any navigation) away from the open layer entry
      closeActive("cancel", { fromPop: true });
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

  function showChrome(kind, tone) {
    ensureDom();
    clearPanel();
    scrim.classList.remove("hidden");
    panel.classList.remove("hidden");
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

  function closeActive(reason, opts) {
    opts = opts || {};
    if (!active) return;
    var layer = active;
    if (layer.busy && !opts.force) return;
    active = null;
    var opener = layer.opener;
    var histId = layer.historyId;
    closedTokens[histId] = true;
    hideChrome();
    var finish = function () {
      if (opener && typeof opener.focus === "function") {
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

  function setBusy(layer, on) {
    layer.busy = !!on;
    var primary = panel.querySelector('[data-cp="primary"]');
    if (primary) {
      if (on) {
        primary.setAttribute("aria-busy", "true");
        primary.disabled = true;
      } else {
        primary.removeAttribute("aria-busy");
        // may stay disabled for other reasons
        if (!primary.getAttribute("data-cp-keep-disabled")) primary.disabled = false;
      }
    }
    panel.querySelectorAll('[data-cp="cancel"], [data-cp="close"]').forEach(function (b) {
      b.disabled = !!on;
    });
    panel.querySelectorAll("input, textarea, select").forEach(function (inp) {
      inp.disabled = !!on;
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
      if (layer.abortController) {
        try { layer.abortController.abort(); } catch (_) {}
      }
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
          var msg = err && err.message != null ? err.message : String(err || "");
          if (err && err.name === "AbortError") msg = TIMEOUT_MSG;
          setServerError(msg);
          throw err;
        }
      );
  }

  function buildHeader(title, onClose) {
    var head = el("div", "cp-header");
    var closeBtn = el("button", "cp-close", { type: "button", "data-cp": "close", "aria-label": "بستن" });
    closeBtn.appendChild(textNode("×"));
    closeBtn.addEventListener("click", function () {
      if (active && !active.busy) onClose();
    });
    var h = el("h2", "cp-title");
    h.id = "cpLayerTitle";
    h.appendChild(textNode(title || ""));
    head.appendChild(closeBtn);
    head.appendChild(h);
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
        }));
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
        }));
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
        panel.appendChild(buildHeader(options.title || "", function () {
          closeActive("cancel");
        }));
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
        var values = {};
        var fieldsHost = el("div", "cp-fields");
        panel.appendChild(fieldsHost);

        var primaryDisabled = false;
        var emptyOnlyCancel = false;

        (options.fields || []).forEach(function (f) {
          if (f.kind === "radios") {
            var group = el("div", "cp-radios", { role: "radiogroup" });
            if (!f.items || !f.items.length) {
              var empty = el("p", "cp-empty");
              empty.appendChild(textNode(f.emptyText || ""));
              fieldsHost.appendChild(empty);
              emptyOnlyCancel = true;
              return;
            }
            f.items.forEach(function (item, idx) {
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
              });
              lab.appendChild(inp);
              var nameSpan = el("span", "cp-radio-name");
              nameSpan.appendChild(textNode(item.title || ""));
              lab.appendChild(nameSpan);
              var idSpan = el("span", "cp-radio-id", { dir: "ltr" });
              idSpan.appendChild(textNode(item.subtitle || String(item.id)));
              lab.appendChild(idSpan);
              group.appendChild(lab);
            });
            fieldsHost.appendChild(group);
            primaryDisabled = true;
            values[f.name || "target"] = null;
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
          }
        });

        var layer = {
          kind: "form",
          tone: tone,
          historyId: id,
          opener: opener,
          busy: false,
          setServerError: setServerError,
          refreshFields: null,
          onClosed: function (reason) {
            if (typeof options.onCloseValues === "function") options.onCloseValues(values);
            resolve(reason === "success" ? values : null);
          },
        };
        active = layer;
        pushLayerHistory(id);

        if (typeof options.attachApi === "function") {
          options.attachApi({
            setServerError: setServerError,
            rebuildRadios: function (fieldSpec) {
              // used by F4 target-error refresh
              var old = fieldsHost.querySelector(".cp-radios, .cp-empty");
              if (old) old.parentNode.removeChild(old);
              emptyOnlyCancel = false;
              var f = fieldSpec;
              if (!f.items || !f.items.length) {
                var empty = el("p", "cp-empty");
                empty.appendChild(textNode(f.emptyText || ""));
                fieldsHost.insertBefore(empty, fieldsHost.firstChild);
                emptyOnlyCancel = true;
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
                });
                lab.appendChild(inp);
                var nameSpan = el("span", "cp-radio-name");
                nameSpan.appendChild(textNode(item.title || ""));
                lab.appendChild(nameSpan);
                var idSpan = el("span", "cp-radio-id", { dir: "ltr" });
                idSpan.appendChild(textNode(item.subtitle || String(item.id)));
                lab.appendChild(idSpan);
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

        var foot;
        if (emptyOnlyCancel) {
          foot = buildFooter(null, options.cancelLabel || "انصراف", function () {}, function () {
            closeActive("cancel");
          }, { cancelOnly: true });
        } else {
          foot = buildFooter(
            options.confirmLabel || "تأیید",
            options.cancelLabel || "انصراف",
            function () {
              if (typeof options.validate === "function") {
                var verr = options.validate(values);
                if (verr) {
                  setServerError(verr._form || Object.values(verr)[0] || "");
                  return;
                }
              }
              if (typeof options.onSubmit === "function") {
                runWithBusy(layer, function () { return options.onSubmit(values); }).then(
                  function () {},
                  function () {}
                );
              } else {
                closeActive("success");
              }
            },
            function () { closeActive("cancel"); },
            { primaryDisabled: primaryDisabled, danger: tone === "danger" }
          );
        }
        panel.appendChild(foot);
        var firstField = panel.querySelector("input, button[data-cp=primary], button[data-cp=cancel]");
        if (emptyOnlyCancel) {
          var c = panel.querySelector('[data-cp="cancel"]');
          if (c) c.focus();
        } else if (firstField) firstField.focus();
      });
    });
  }

  function cpPrompt() {
    return Promise.resolve(null);
  }
  function cpPick() {
    return Promise.resolve(null);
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
      toastTimer = setTimeout(function () { hideToast(); }, 4000);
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
    cpAlert: cpAlert,
    cpToast: cpToast,
    cpParseMoney: cpParseMoney,
    cpParseInt: cpParseInt,
    cpJalaliIsLeapYear: cpJalaliIsLeapYear,
    cpJalaliDaysInMonth: cpJalaliDaysInMonth,
    cpJalaliIsValidDate: cpJalaliIsValidDate,
    normalizeLayerError: normalizeLayerError,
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
