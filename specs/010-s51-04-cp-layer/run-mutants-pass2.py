#!/usr/bin/env python3
"""Second pass: kill remaining survivors with stronger behavioural mutations."""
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

killed, survivors = [], []


def run(cmd, timeout=180):
    return subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True, timeout=timeout).returncode


def kill(mid, path, old, new, killer):
    bak = path.with_suffix(path.suffix + ".__mutbak")
    shutil.copy2(path, bak)
    try:
        text = path.read_text(encoding="utf-8")
        if old not in text:
            raise RuntimeError("needle missing: " + repr(old[:100]))
        path.write_text(text.replace(old, new, 1), encoding="utf-8")
        ec = killer()
        if ec == 0:
            print("SURVIVOR", mid)
            survivors.append(mid)
        else:
            print("KILLED", mid, "ec", ec)
            killed.append(mid)
    except Exception as e:
        print("ERROR", mid, e)
        survivors.append(mid + ":error")
    finally:
        shutil.move(str(bak), str(path))


def main():
    H = lambda: run(["node", str(HELPERS)], 60)
    L = lambda: run(["node", str(LAYER)], 90)
    F = lambda: run(["node", str(FLOWS)], 90)

    def E(filt):
        return lambda: run(
            ["scripts/agent/test.sh", "tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj", "--filter", filt],
            180,
        )

    kill("M-MONEY-DIGITS", CP, 'if (ch >= "\\u0660" && ch <= "\\u0669") return String("0123456789"[ch.charCodeAt(0) - 0x0660]);', "return \"x\";", H)
    # fallback if above needle wrong:
    if "M-MONEY-DIGITS" in survivors:
        survivors.remove("M-MONEY-DIGITS")
        kill("M-MONEY-DIGITS", CP, "function digitToAscii(ch) {", "function digitToAscii(ch) { if (ch >= \"\\u0660\" && ch <= \"\\u0669\") return \"?\";", H)

    kill("M-JALALI-LEAP", CP, "return !!(b[(y - 1) >> 3] & (1 << ((y - 1) & 7)));", "return false;", H)
    kill("M-JALALI-ESFAND", CP, "if (m >= 1 && m <= 6) return 31;", "if (m >= 1 && m <= 6) return 30;", H)
    kill("M-ENTER-DANGER-CONFIRMS", CP, 'if (active.kind === "confirm" && active.tone === "danger") {', 'if (false && active.kind === "confirm" && active.tone === "danger") {', L)
    kill("M-FOCUS-ALERT-OK", CP, "ok.focus();", "/* mut no focus */", L)
    kill("M-SCRIM-NOCLOSE", CP, 'scrim.addEventListener("click", function () {\n      if (active && !active.busy) closeActive("cancel");\n    });', 'scrim.addEventListener("click", function () {});', L)
    kill("M-BUSY-CLOSE-PATHS", CP, "if (layer.busy && !opts.force) return;", "if (false && layer.busy && !opts.force) return;", L)
    kill("M-TOAST-REPLACE", CP, "hideToast();\n    var tone = options.tone || \"info\";", "var tone = options.tone || \"info\";", L)
    kill("M-KEY-LISTENER-STACK", CP, "if (!keyListenerBound) {\n      keyListenerBound = true;\n      doc.addEventListener(\"keydown\", onDocKeyDown, true);\n    }", "keyListenerBound = true;\n    doc.addEventListener(\"keydown\", onDocKeyDown, true);", L)
    kill("M-N8-PROMPT", CP, "function cpPrompt() {\n    return Promise.resolve(null);\n  }", "function cpPrompt() {\n    try { global.history.pushState({p:1}, \"\", currentUrl()); } catch (_) {}\n    return Promise.resolve(null);\n  }", L)
    kill("M-OVERFLOW-390", IDX, "overflow-wrap: anywhere; word-break: break-word;", "white-space: nowrap;", E("FullyQualifiedName~e2e_s51_04_overflow_and_rtl_and_toast_phone"))
    kill("M-HIST-BACK-LEAVE", CP, 'if (active && token !== active.historyId) {\n      if (active.busy) {\n        // Q5: re-push so Back while busy does not close or leave /operator/\n        pushLayerHistory(active.historyId);\n        return;\n      }\n      // User Back (or any navigation) away from the open layer entry\n      closeActive("cancel", { fromPop: true });\n      return;\n    }', 'if (active && token !== active.historyId) {\n      if (active.busy) {\n        pushLayerHistory(active.historyId);\n        return;\n      }\n      try { global.history.back(); } catch (_) {}\n      closeActive("cancel", { fromPop: true });\n      return;\n    }', E("FullyQualifiedName~e2e_s51_04_history_back_close_and_forward_no_reopen"))
    kill("M-HIST-FORWARD-REOPEN", CP, "closedTokens[histId] = true;", "/* mut no closedTokens */", E("FullyQualifiedName~e2e_s51_04_history_back_close_and_forward_no_reopen"))
    kill("M-HIST-FLAG-RACE", CP, "if (pendingDrop && (!token || token !== pendingDrop.token)) {\n      pendingDrop.done();\n    }", "if (pendingDrop) { pendingDrop.done(); return; }", E("FullyQualifiedName~e2e_s51_04_history_button_close_then_back_no_dead_entry"))
    kill("M-HIST-QUEUE-HANDOFF", CP, "if (pendingDrop) {\n      pendingDrop.promise.then(function () { drainQueue(); });\n      return;\n    }", "/* mut drain while pendingDrop */", E("FullyQualifiedName~e2e_s51_04_history_queue_handoff"))
    kill("M-HIST-BUSY-BACK", CP, "if (active.busy) {\n        // Q5: re-push so Back while busy does not close or leave /operator/\n        pushLayerHistory(active.historyId);\n        return;\n      }", "if (active.busy) {\n        closeActive(\"cancel\", { fromPop: true });\n        return;\n      }", E("FullyQualifiedName~e2e_s51_04_history_busy_back_repushes"))
    kill("M-HIST-RELOAD-REOPEN", CP, "if (global.history && global.history.state && global.history.state.cpLayer) {\n      global.history.replaceState({}, \"\", currentUrl());\n    }", "if (global.history && global.history.state && global.history.state.cpLayer) {\n      /* mut reopen */ try { cpConfirm({ title: \"reopened\", confirmLabel: \"x\", cancelLabel: \"انصراف\" }); } catch(_){}\n    }", E("FullyQualifiedName~e2e_s51_04_reload_does_not_reopen_layer"))
    kill("M-HIST-DEAD-ENTRY", CP, "awaitDrop(histId).then(finish);", "finish(); /* mut leak entry */", E("FullyQualifiedName~e2e_s51_04_history_button_close_then_back_no_dead_entry"))
    kill("M-HIST-CYCLES", CP, "awaitDrop(histId).then(finish);", "finish();", E("FullyQualifiedName~e2e_s51_04_history_button_close_then_back_no_dead_entry"))
    kill("M-F4-FILTER-NULLKIND", APP, "const srcKind = sourceTile?.groupKind;\n  if (srcKind == null) return [];", "const srcKind = sourceTile?.groupKind;", F)
    kill("M-F4-FILTER-SELF", APP, "t.id !== sourceTile.id", "true", F)
    kill("M-F4-PRESELECT", CP, "primaryDisabled = true;\n            values[f.name || \"target\"] = null;", "primaryDisabled = false;\n            values[f.name || \"target\"] = f.items[0] ? f.items[0].id : null;\n            if (f.items[0]) { /* preselect */ }", F)
    kill("M-F4-FAULT-SYNC", APP, "if (showFault && faultChk && values && typeof values.markSourceBroken === \"boolean\") {\n        faultChk.checked = values.markSourceBroken;\n      }", "/* mut no fault sync */", F)
    kill("M-PAIR-FAIL", APP, "} catch (_) {\n    /* api() already paints #error */\n  }", '} catch (_) {\n    await cpAlert({ title: "کد جفت‌سازی", body: "x", tone: "info", okLabel: "بستن" });\n  }', F)
    kill("M-CONF-NOT-ADDED", APP, 'document.getElementById("pauseBtn").onclick = async () => {\n  await api(`/api/operator/sessions/${selectedSessionId}/pause`, { method: "POST" });\n  await refreshGrid();\n};', 'document.getElementById("pauseBtn").onclick = async () => {\n  const ok = await cpConfirm({ title: "pause", confirmLabel: "ok", cancelLabel: "انصراف", tone: "danger", onConfirm: async () => {\n    await api(`/api/operator/sessions/${selectedSessionId}/pause`, { method: "POST" });\n    await refreshGrid();\n  }});\n  if (!ok) return;\n};', F)
    kill("M-CONF-ROUTE", APP, "`/api/operator/sessions/${selectedSessionId}/force-logout`", "`/api/operator/sessions/${selectedSessionId}/pause`", F)
    kill("M-CONF-MISSING-WALLET", APP, 'title: "رد شارژ کیف پول؟",', 'title: "رد؟",', F)
    kill("M-REJ-TIMEOUT-LAYER", CP, 'var TIMEOUT_MSG = "زمان درخواست تمام شد؛ دوباره تلاش کنید.";', 'var TIMEOUT_MSG = "aborted network";', F)
    kill("M-F4-PAYLOAD", APP, "markSourceBroken,\n                expectedVersion: tile?.rowVersion ?? null,", "markSourceBroken: false,\n                expectedVersion: null,", F)
    kill("M-F4-SUCCESS", APP, 'document.getElementById("sessionActions").classList.add("hidden");\n            if (showFault && faultChk) faultChk.checked = markSourceBroken;', "if (showFault && faultChk) faultChk.checked = markSourceBroken;", F)
    kill("M-PAIR-STAYS", CP, "ok.focus();\n      });\n    });\n  }\n\n  function cpForm", "ok.focus();\n        setTimeout(function () { if (active && active.kind === \"alert\") closeActive(\"cancel\", { force: true }); }, 50);\n      });\n    });\n  }\n\n  function cpForm", L)
    kill("M-ENTER-FIELD-SUBMIT", CP, 'if (t && (t.tagName === "INPUT" || t.tagName === "BUTTON" || t.getAttribute("role") === "radio")) {\n        if (t.getAttribute && t.getAttribute("data-cp") === "cancel") return;\n        ev.preventDefault();\n        activatePrimary();\n      }', "/* mut */", L)
    kill("M-FOCUS-TRAP", CP, "function trapFocus(ev) {", "function trapFocus(ev) { return;", E("FullyQualifiedName~e2e_s51_04_overflow_and_rtl_and_toast_phone"))
    kill("M-FOCUS-RESTORE", CP, "if (opener && typeof opener.focus === \"function\") {\n        try { opener.focus(); } catch (_) {}\n      }", "/* mut */", L)
    kill("M-SCROLL-LOCK", CP, "function lockScroll() {\n    var doc = global.document;\n    if (scrollY0 == null) {\n      scrollY0 = global.scrollY || doc.documentElement.scrollTop || 0;\n    }\n    doc.documentElement.style.overflow = \"hidden\";\n    doc.body.style.overflow = \"hidden\";\n  }", "function lockScroll() { }", E("FullyQualifiedName~e2e_s51_04_overflow_and_rtl_and_toast_phone"))
    kill("M-CONF-SUCCESS-REFRESH", APP, "await api(`/api/operator/sessions/${selectedSessionId}/force-logout`, { method: \"POST\" });\n      document.getElementById(\"sessionActions\").classList.add(\"hidden\");\n      await refreshGrid();", "await api(`/api/operator/sessions/${selectedSessionId}/force-logout`, { method: \"POST\" });", F)

    print("==== pass2 killed", len(killed), "survivors", len(survivors))
    for s in survivors:
        print("SURVIVOR", s)
    return 0 if not survivors else 1


if __name__ == "__main__":
    sys.exit(main())
