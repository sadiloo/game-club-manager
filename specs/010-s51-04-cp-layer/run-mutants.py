#!/usr/bin/env python3
"""Inject each locked S51-04 app-code mutant, run behavioural killer, revert. Expect kill (nonzero)."""
from __future__ import annotations

import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
os.chdir(ROOT)
os.environ.setdefault(
    "GAMECLUB_TEST_DATABASE",
    "Host=127.0.0.1;Port=55432;Database=postgres;Username=postgres;Password=postgres",
)
os.environ["PATH"] = str(Path.home() / ".dotnet") + os.pathsep + os.environ.get("PATH", "")

CP = Path("src/GameClub.Server/wwwroot/operator/cp-layer.js")
APP = Path("src/GameClub.Server/wwwroot/operator/app.js")
IDX = Path("src/GameClub.Server/wwwroot/operator/index.html")
HELPERS = Path("tests/GameClub.Server.Tests/Scripts/s51-04-helpers-selftest.mjs")
LAYER = Path("tests/GameClub.Server.Tests/Scripts/s51-04-cp-layer-selftest.mjs")
FLOWS = Path("tests/GameClub.Server.Tests/Scripts/s51-04-flows-selftest.mjs")

killed: list[str] = []
survivors: list[str] = []


def run(cmd: list[str], timeout: int = 120) -> int:
    p = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True, timeout=timeout)
    return p.returncode


def run_node(script: Path) -> int:
    return run(["node", str(script)], timeout=90)


def run_e2e(filt: str) -> int:
    return run(
        [
            "scripts/agent/test.sh",
            "tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj",
            "--filter",
            filt,
        ],
        timeout=180,
    )


def mutate_replace(path: Path, old: str, new: str) -> None:
    text = path.read_text(encoding="utf-8")
    if old not in text:
        raise RuntimeError(f"needle missing in {path}: {old[:80]!r}")
    path.write_text(text.replace(old, new, 1), encoding="utf-8")


def kill(mid: str, path: Path, old: str, new: str, killer) -> None:
    bak = path.with_suffix(path.suffix + ".__mutbak")
    shutil.copy2(path, bak)
    try:
        mutate_replace(path, old, new)
        ec = killer()
        if ec == 0:
            print(f"SURVIVOR {mid}")
            survivors.append(mid)
        else:
            print(f"KILLED {mid} ec={ec}")
            killed.append(mid)
    except Exception as e:
        print(f"ERROR {mid}: {e}")
        survivors.append(mid + ":error")
    finally:
        shutil.move(str(bak), str(path))


def main() -> int:
    H = lambda: run_node(HELPERS)
    L = lambda: run_node(LAYER)
    F = lambda: run_node(FLOWS)
    E_BP = lambda: run_e2e("FullyQualifiedName~e2e_s51_04_breakpoint_sheet_at_599")
    E_OV = lambda: run_e2e("FullyQualifiedName~e2e_s51_04_overflow_and_rtl_and_toast_phone")
    E_HIST = lambda: run_e2e("FullyQualifiedName~e2e_s51_04_history_back_close_and_forward_no_reopen")
    E_Q = lambda: run_e2e("FullyQualifiedName~e2e_s51_04_history_queue_handoff")
    E_BUSY = lambda: run_e2e("FullyQualifiedName~e2e_s51_04_history_busy_back_repushes")
    E_RELOAD = lambda: run_e2e("FullyQualifiedName~e2e_s51_04_reload_does_not_reopen_layer")
    E_F4 = lambda: run_e2e("FullyQualifiedName~e2e_s51_04_f4_uses_cp_layer_not_prompt")
    E_BTN = lambda: run_e2e("FullyQualifiedName~e2e_s51_04_history_button_close_then_back_no_dead_entry")

    # --- C10/C11 helpers (10) ---
    kill("M-MONEY-GROUPING", CP, "if (groups[g].length !== 3) return false;", "if (groups[g].length !== 3) return true;", H)
    kill("M-MONEY-DIGITS", CP, 'if (!isDigit(ch) && !isSep(ch)) return { ok: false, reason: "format" };', 'if (!isDigit(ch) && !isSep(ch) && ch !== " ") return { ok: false, reason: "format" };', H)
    kill("M-MONEY-LEADING-ZERO", CP, 'if (digits.length > 1 && digits[0] === "0") return { ok: false, reason: "leadingZero" };', "/* mut */", H)
    kill("M-MONEY-15", CP, 'if (digits.length > 15) return { ok: false, reason: "tooLong" };', 'if (digits.length > 16) return { ok: false, reason: "tooLong" };', H)
    kill("M-MONEY-REASON", CP, 'if (trimmed === "") return { ok: false, reason: "empty" };', 'if (trimmed === "") return { ok: false, reason: "format" };', H)
    kill("M-MONEY-ZERO-POSITIVE", CP, "if (opts.positive && n === 0) return { ok: false, reason: \"zero\" };", "/* mut */", H)
    kill("M-INT-LEADING-ZERO", CP, "return { ok: true, value: n };\n  }\n\n  // Exact .NET", 'if (digits.length > 1 && digits[0] === "0") return { ok: false, reason: "leadingZero" };\n    return { ok: true, value: n };\n  }\n\n  // Exact .NET', H)
    kill("M-INT-SEPARATOR", CP, "if (!isDigit(ch)) return { ok: false, reason: \"format\" };\n      digits += digitToAscii(ch);", "if (!isDigit(ch) && !isSep(ch)) return { ok: false, reason: \"format\" };\n      if (isSep(ch)) continue;\n      digits += digitToAscii(ch);", H)
    kill("M-JALALI-LEAP", CP, "return !!(leapBytes[byteIndex] & (1 << bit));", "return false;", H)
    kill("M-JALALI-ESFAND", CP, "if (month <= 6) return 31;", "if (month <= 6) return 30;", H)

    # --- layer (jsdom) ---
    kill("M-XSS-TEXT", CP, "h.appendChild(textNode(title || \"\"));", "h.innerHTML = title || \"\";", L)
    kill("M-ESC-NOOP", CP, 'if (ev.key === "Escape") {', 'if (ev.key === "Escape" && false) {', L)
    kill("M-ENTER-DANGER-CONFIRMS", CP, 'if (t && t.getAttribute && t.getAttribute("data-cp") === "cancel") {\n          ev.preventDefault();\n          closeActive("cancel");\n          return;\n        }', "/* mut enter always primary */", L)
    kill("M-FOCUS-DANGER-PRIMARY", CP, 'var focusTarget =\n          tone === "danger"\n            ? panel.querySelector(\'[data-cp="cancel"]\')\n            : panel.querySelector(\'[data-cp="primary"]\');', 'var focusTarget = panel.querySelector(\'[data-cp="primary"]\');', L)
    kill("M-FOCUS-ALERT-OK", CP, "var focusBtn = panel.querySelector('[data-cp=\"primary\"]');\n        if (focusBtn) focusBtn.focus();", "/* mut no alert focus */", L)
    kill("M-SCRIM-NOCLOSE", CP, 'if (active && !active.busy) closeActive("cancel");', "/* mut scrim noop */", L)
    kill("M-BUSY-DOUBLE", CP, "setBusy(layer, true);\n    clearServerError();", "clearServerError();", L)
    kill("M-BUSY-CLOSE-PATHS", CP, "if (layer.busy && !opts.force) return;", "/* mut busy close ok */", L)
    kill("M-BUSY-ARIA", CP, 'primary.setAttribute("aria-busy", "true");', "/* mut */", L)
    kill("M-BUSY-TIMEOUT", CP, "var ms = pendingTimeoutMs();", "var ms = 60 * 60 * 1000;", L)
    kill("M-ERR-ENGLISH", CP, "return FALLBACK_ERR;", "return raw || FALLBACK_ERR;", L)
    kill("M-ERR-PERSIAN-PASS", CP, "if (isPersianText(raw)) return raw;", "if (false) return raw;", L)
    kill("M-ERR-STAY-OPEN", CP, "setBusy(layer, false);\n          var msg = err && err.message != null ? err.message : String(err || \"\");\n          if (err && err.name === \"AbortError\") msg = TIMEOUT_MSG;\n          setServerError(msg);\n          throw err;", "setBusy(layer, false);\n          closeActive(\"cancel\", { force: true });\n          throw err;", L)
    kill("M-ONE-LAYER-QUEUE", CP, "if (active || pendingDrop) {\n      queue.push(fn);\n      return;\n    }", "/* mut no queue */", L)
    kill("M-TOAST-HISTORY", CP, "function cpToast(options) {\n    options = options || {};\n    ensureDom();\n    hideToast();", "function cpToast(options) {\n    options = options || {};\n    try { history.pushState({t:1},\"\",location.href); } catch (_) {}\n    ensureDom();\n    hideToast();", L)
    kill("M-TOAST-REPLACE", CP, "function cpToast(options) {\n    options = options || {};\n    ensureDom();\n    hideToast();", "function cpToast(options) {\n    options = options || {};\n    ensureDom();\n    /* mut no hideToast */", L)
    kill("M-TOAST-LIFETIME", CP, "toastTimer = setTimeout(function () { hideToast(); }, 4000);", "toastTimer = setTimeout(function () { hideToast(); }, 60000);", L)
    kill("M-TOAST-A11Y-SAFE", CP, 'role: "status",\n      "aria-live": "polite",', '/* mut no a11y */', L)
    kill("M-KEY-LISTENER-STACK", CP, "if (!keyListenerBound) {\n      keyListenerBound = true;\n      doc.addEventListener(\"keydown\", onDocKeyDown, true);\n    }", "doc.addEventListener(\"keydown\", onDocKeyDown, true);", L)
    kill("M-ERR-IN-LAYER", CP, "setServerError(msg);\n          throw err;", "try { if (typeof showError === 'function') showError(msg); } catch(_){}\n          throw err;", L)

    # stubs N8
    kill("M-N8-PROMPT", CP, "function cpPrompt() {\n    return Promise.resolve(null);\n  }", "function cpPrompt() {\n    try { history.pushState({p:1},\"\",location.href); } catch(_){}\n    return Promise.resolve(null);\n  }", L)

    # --- CSS / Chromium ---
    kill("M-BP-600", IDX, "@media (min-width: 600px)", "@media (min-width: 768px)", E_BP)
    kill("M-BP-SHEET-ALL", IDX, "bottom: auto; left: 50%; right: auto; top: 50%;", "bottom: 0; left: 0; right: 0; top: auto; transform: none;", E_BP)
    kill(
        "M-RTL-PRIMARY-SIDE",
        IDX,
        "/* dir=rtl: first footer child (primary) sits on the inline-start (right) side */\n    .cp-footer { display: flex; flex-direction: row; gap: 8px; margin-top: 12px; flex-wrap: wrap; }",
        ".cp-footer { display: flex; flex-direction: row-reverse; gap: 8px; margin-top: 12px; flex-wrap: wrap; }",
        E_OV,
    )
    kill("M-OVERFLOW-390", IDX, ".cp-title { margin: 0; font-size: 1.1rem; text-align: right; flex: 1; overflow-wrap: anywhere; word-break: break-word; }", ".cp-title { margin: 0; font-size: 1.1rem; text-align: right; flex: 1; white-space: nowrap; }", E_OV)
    kill("M-TOAST-POSITION", IDX, "left: 16px; right: 16px; bottom: calc(16px + env(safe-area-inset-bottom, 0px));", "top: 8px; left: 16px; right: 16px; bottom: auto;", E_OV)

    # --- history Chromium ---
    kill("M-HIST-PUSH", CP, 'global.history.pushState({ cpLayer: id }, "", currentUrl());', "/* mut no push */", E_HIST)
    kill("M-HIST-BACK-LEAVE", CP, 'closeActive("cancel", { fromPop: true });', 'closeActive("cancel", { fromPop: true }); try { history.back(); } catch(_){}', E_HIST)
    kill("M-HIST-FORWARD-REOPEN", CP, "if (token && closedTokens[token]) {", "if (false && token && closedTokens[token]) {", E_HIST)
    kill("M-HIST-FLAG-RACE", CP, "if (pendingDrop && (!token || token !== pendingDrop.token)) {\n      pendingDrop.done();\n    }", "var ignoreNextPop = !!pendingDrop; if (ignoreNextPop) { pendingDrop.done(); return; }", E_BTN)
    kill("M-HIST-QUEUE-HANDOFF", CP, "if (active || pendingDrop) {\n      queue.push(fn);\n      return;\n    }", "if (active) {\n      queue.push(fn);\n      return;\n    }", E_Q)
    kill("M-HIST-BUSY-BACK", CP, "pushLayerHistory(active.historyId);\n        return;", 'closeActive("cancel", { fromPop: true });\n        return;', E_BUSY)
    kill("M-HIST-RELOAD-REOPEN", CP, "if (global.history && global.history.state && global.history.state.cpLayer) {\n      global.history.replaceState({}, \"\", currentUrl());\n    }", "/* mut keep state */", E_RELOAD)
    kill("M-HIST-DEAD-ENTRY", CP, "awaitDrop(histId).then(finish);", "finish();", E_BTN)
    kill("M-PAIR-HISTORY", CP, "pushLayerHistory(id);", "/* mut alert no hist - first push only */", E_HIST)

    # --- app flows ---
    kill("M-F4-FILTER-FREE", APP, 't.status === "Free" &&', "true &&", F)
    kill("M-F4-FILTER-KIND", APP, "t.groupKind === srcKind &&", "true &&", F)
    kill("M-F4-FILTER-NULLKIND", APP, "if (srcKind == null) return [];", "/* mut */", F)
    kill("M-F4-FILTER-SELF", APP, "t.id !== sourceTile.id", "true", F)
    kill("M-F4-WARNING", APP, 'warning: tile.currentGameTitleId ? "بازی برداشته می‌شود" : undefined,', 'warning: "بازی برداشته می‌شود",', F)
    kill("M-F4-PRESELECT", APP, "primaryDisabled = true;\n            values[f.name || \"target\"] = null;", "primaryDisabled = false;\n            values[f.name || \"target\"] = f.items[0].id;", F)
    # empty state: force primary to remain
    kill("M-F4-EMPTY-STATE", CP, "if (emptyOnlyCancel) {\n          foot = buildFooter(null, options.cancelLabel || \"انصراف\", function () {}, function () {\n            closeActive(\"cancel\");\n          }, { cancelOnly: true });", "if (emptyOnlyCancel) {\n          foot = buildFooter(options.confirmLabel || \"جابه‌جا کن\", options.cancelLabel || \"انصراف\", function () {}, function () {\n            closeActive(\"cancel\");\n          }, { primaryDisabled: true });", F)
    kill("M-F4-FAULT-SYNC", APP, "faultChk.checked = values.markSourceBroken;", "/* mut no sync */", F)
    kill("M-PAIR-ERROR-LINE", APP, "await cpAlert({", 'showError("code " + String(res.code ?? ""));\n    await cpAlert({', F)
    kill("M-PAIR-FAIL", APP, "} catch (_) {\n    /* api() already paints #error */\n  }", '} catch (_) {\n    await cpAlert({ title: "کد جفت‌سازی", body: "x", tone: "info", okLabel: "بستن" });\n  }', F)
    kill("M-CONF-NOT-ADDED", APP, 'document.getElementById("pauseBtn").onclick = async () => {\n  await api(`/api/operator/sessions/${selectedSessionId}/pause`, { method: "POST" });\n  await refreshGrid();\n};', 'document.getElementById("pauseBtn").onclick = async () => {\n  await cpConfirm({ title: "؟", confirmLabel: "ok", cancelLabel: "انصراف", tone: "danger", onConfirm: async () => {\n    await api(`/api/operator/sessions/${selectedSessionId}/pause`, { method: "POST" });\n    await refreshGrid();\n  }});\n};', F)
    kill("M-DEL-ID", APP, "const deleteId = ss14MgrSelectedId;", "const deleteId = (ss14MgrTitles && ss14MgrTitles[0] && ss14MgrTitles[0].id) || ss14MgrSelectedId;", F)
    kill("M-CONF-COPY", APP, 'title: "لغو صورتحساب؟",', 'title: "لغو؟",', F)
    kill("M-CONF-ROUTE", APP, "`/api/operator/sessions/${selectedSessionId}/bill/cancel`", "`/api/operator/sessions/${selectedSessionId}/bill/confirm`", F)
    kill("M-CANCEL-SENDS", APP, "document.getElementById(\"cancelBillBtn\").onclick = async () => {\n  const ok = await cpConfirm({\n    title: \"لغو صورتحساب؟\",\n    body: \"این صورتحساب باز لغو می‌شود.\",\n    confirmLabel: \"لغو صورتحساب\",\n    cancelLabel: \"انصراف\",\n    tone: \"danger\",\n    onConfirm: async () => {\n      await api(`/api/operator/sessions/${selectedSessionId}/bill/cancel`, { method: \"POST\" });\n      selectedSessionId = null;\n      document.getElementById(\"bill\").classList.add(\"hidden\");\n      await refreshGrid();\n    },\n  });\n  if (!ok) return;\n};", "document.getElementById(\"cancelBillBtn\").onclick = async () => {\n  const ok = await cpConfirm({\n    title: \"لغو صورتحساب؟\",\n    body: \"این صورتحساب باز لغو می‌شود.\",\n    confirmLabel: \"لغو صورتحساب\",\n    cancelLabel: \"انصراف\",\n    tone: \"danger\",\n    onConfirm: async () => {\n      await api(`/api/operator/sessions/${selectedSessionId}/bill/cancel`, { method: \"POST\" });\n      selectedSessionId = null;\n      document.getElementById(\"bill\").classList.add(\"hidden\");\n      await refreshGrid();\n    },\n  });\n  await api(`/api/operator/sessions/${selectedSessionId}/bill/cancel`, { method: \"POST\" });\n};", F)
    kill("M-REJ-CONFIRM-FIRST", APP, "rejectBtn.onclick = async () => {\n      await cpConfirm({\n        title: \"رد پرداخت کارت‌به‌کارت؟\",", "rejectBtn.onclick = async () => {\n      await runPendingListAction(rejectBtn, \"c2c\", row.id, async (signal) => {\n        await api(`/api/operator/payments/${row.id}/reject`, { method: \"POST\", signal });\n      }, refreshPendingC2c);\n      await cpConfirm({\n        title: \"رد پرداخت کارت‌به‌کارت؟\",", F)
    kill("M-F4-PROMPT", APP, "await cpForm({", "window.prompt(\"شناسه ایستگاه\");\n  await cpForm({", E_F4)
    kill("M-SHOWERROR-N9", APP, "if (typeof cpLayer !== \"undefined\" && cpLayer.active && cpLayer.active.busy) {\n    cpLayer.active.setServerError(msg);\n    return;\n  }", "/* mut no route */", F)

    # Confirm missing ×5 — mutate each trigger to skip confirm
    kill("M-CONF-MISSING-CANCEL", APP, 'document.getElementById("cancelBillBtn").onclick = async () => {\n  const ok = await cpConfirm({', 'document.getElementById("cancelBillBtn").onclick = async () => {\n  const ok = true; if (false) await cpConfirm({', F)
    kill("M-CONF-MISSING-FORCE", APP, "const ok = await cpConfirm({\n    title: `خروج اجباری ${wrapFsi(name)}؟`,", "const ok = true; if (false) await cpConfirm({\n    title: `خروج اجباری ${wrapFsi(name)}؟`,", F)
    kill("M-CONF-MISSING-DEL", APP, "await cpConfirm({\n    title: titleText,", "if (false) await cpConfirm({\n    title: titleText,", F)
    kill("M-CONF-MISSING-C2C", APP, "rejectBtn.onclick = async () => {\n      await cpConfirm({\n        title: \"رد پرداخت کارت‌به‌کارت؟\",", "rejectBtn.onclick = async () => {\n      await runPendingListAction(rejectBtn, \"c2c\", row.id, async (signal) => {\n        await api(`/api/operator/payments/${row.id}/reject`, { method: \"POST\", signal });\n        await refreshPendingC2c();\n      }, refreshPendingC2c);\n      return;\n      await cpConfirm({\n        title: \"رد پرداخت کارت‌به‌کارت؟\",", F)
    kill("M-CONF-MISSING-WALLET", APP, "no.onclick = async () => {\n      await cpConfirm({\n        title: \"رد شارژ کیف پول؟\",", "no.onclick = async () => {\n      await runPendingListAction(no, \"topup\", row.id, async (signal) => {\n        await api(`/api/operator/members/wallet/pending/${row.id}/reject`, { method: \"POST\", signal });\n        await refreshPendingWalletTopups();\n      }, refreshPendingWalletTopups);\n      return;\n      await cpConfirm({\n        title: \"رد شارژ کیف پول؟\",", F)

    kill("M-CONF-NAME", APP, "const name = stationDisplayName(tile);", 'const name = tile && tile.id != null ? String(tile.id) : "";', F)
    kill("M-REJ-TIMEOUT-LAYER", CP, "if (err && err.name === \"AbortError\") msg = TIMEOUT_MSG;", 'if (err && err.name === "AbortError") msg = "aborted";', F)
    kill("M-REJ-GUARD-KEPT", APP, "await runPendingListAction(\n            rejectBtn,\n            \"c2c\",\n            row.id,\n            async (signal) => {\n              await api(`/api/operator/payments/${row.id}/reject`, { method: \"POST\", signal });", "await (async () => {\n              await api(`/api/operator/payments/${row.id}/reject`, { method: \"POST\" });", F)
    kill("M-F4-PAYLOAD", APP, "targetStationId: String(targetStationId),", "targetStationId: String(values.targetStationId || tile.id),", F)
    kill("M-F4-SUCCESS", APP, 'document.getElementById("sessionActions").classList.add("hidden");', "/* mut no hide */", F)
    kill("M-F4-TARGET-ERROR", APP, "if (e && F4_TARGET_ERROR_CODES.has(e.code) && sheetApi) {", "if (false && e && F4_TARGET_ERROR_CODES.has(e.code) && sheetApi) {", F)
    kill("M-F4-ORDER-ROW", CP, "f.items.forEach(function (item, idx) {", "f.items.slice().reverse().forEach(function (item, idx) {", F)
    kill("M-PAIR-CONTENT", APP, 'title: "کد جفت‌سازی",', 'title: "pairing",', F)
    kill("M-PAIR-STAYS", CP, "function cpAlert(options) {", "function cpAlert(options) { setTimeout(function(){ if (active) closeActive('cancel',{force:true}); }, 100);", L)
    kill("M-ENTER-FIELD-SUBMIT", CP, 'if (t && (t.tagName === "INPUT" || t.tagName === "BUTTON" || t.getAttribute("role") === "radio")) {\n        if (t.getAttribute && t.getAttribute("data-cp") === "cancel") return;\n        ev.preventDefault();\n        activatePrimary();\n      }', "/* mut no enter submit */", L)
    kill("M-FOCUS-TRAP", CP, "if (ev.key === \"Tab\") {\n      trapFocus(ev);\n    }", "/* mut no trap */", E_OV)
    kill("M-FOCUS-RESTORE", CP, "if (opener && typeof opener.focus === \"function\") {\n        try { opener.focus(); } catch (_) {}\n      }", "/* mut no restore */", L)
    kill("M-SCROLL-LOCK", CP, "doc.documentElement.style.overflow = \"hidden\";\n    doc.body.style.overflow = \"hidden\";", "/* mut no lock */", E_OV)
    kill("M-HIST-CYCLES", CP, "closedTokens[histId] = true;", "/* mut leak */", E_BTN)
    kill("M-F4-SESSION-ERROR", APP, "} finally {\n            await refreshGrid();\n          }", "} finally {\n            /* mut skip refresh on session err */\n          }", F)
    kill("M-CONF-CANCEL-STATE", APP, "if (!ok) return;\n};\n\ndocument.getElementById(\"loadInvoiceBtn\")", "selectedSessionId = null; document.getElementById(\"bill\").classList.add(\"hidden\");\n};\n\ndocument.getElementById(\"loadInvoiceBtn\")", F)
    kill("M-CONF-SUCCESS-REFRESH", APP, "document.getElementById(\"sessionActions\").classList.add(\"hidden\");\n      await refreshGrid();\n    },\n  });\n  if (!ok) return;\n};\n\ndocument.getElementById(\"resumeBtn\")", "/* mut no refresh */\n    },\n  });\n  if (!ok) return;\n};\n\ndocument.getElementById(\"resumeBtn\")", F)
    kill("M-N6-TOAST", CP, "function dismissErrorToastOnUserAction() {\n    if (toastEl && toastEl.getAttribute(\"data-tone\") === \"error\") {\n      hideToast();\n    }\n  }", "function dismissErrorToastOnUserAction() { /* mut sticky forever */ }", L)

    print("====")
    print(f"killed={len(killed)} survivors={len(survivors)}")
    for s in survivors:
        print("SURVIVOR", s)
    # working tree clean for product files
    subprocess.run(["git", "checkout", "--", str(CP), str(APP), str(IDX)], check=False)
    return 0 if not survivors else 1


if __name__ == "__main__":
    sys.exit(main())
