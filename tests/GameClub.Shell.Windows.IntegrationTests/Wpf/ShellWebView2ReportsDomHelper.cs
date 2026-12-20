#if NET48
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using GameClub.Shell;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

internal static class ShellWebView2ReportsDomHelper
{
    internal static void EnsureWebView2RuntimePresent()
    {
        try
        {
            var v = CoreWebView2Environment.GetAvailableBrowserVersionString();
            if (string.IsNullOrWhiteSpace(v))
            {
                throw new InvalidOperationException("WebView2 runtime required");
            }
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException("WebView2 runtime required", ex);
        }
    }

    internal static string UnquoteWebViewScriptString(string raw)
    {
        if (string.IsNullOrEmpty(raw) || raw == "null")
        {
            return "";
        }

        try
        {
            return JsonSerializer.Deserialize<string>(raw) ?? "";
        }
        catch (JsonException)
        {
            return raw.Trim('"');
        }
    }

    internal static async Task<WebView2> WaitForPanelWebViewAsync(MainWindow window, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        while (DateTime.UtcNow < deadline)
        {
            var wv = window.FindName("PanelWebView") as WebView2;
            if (wv?.CoreWebView2 is not null)
            {
                return wv;
            }

            await Task.Delay(50).ConfigureAwait(true);
        }

        throw new InvalidOperationException("Panel WebView2 did not become ready");
    }

    internal static async Task WaitForOperatorDocumentAsync(CoreWebView2 core, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        var lastHref = "";
        var lastReadyState = "";
        while (DateTime.UtcNow < deadline)
        {
            var snap = UnquoteWebViewScriptString(
                await core.ExecuteScriptAsync(
                        "JSON.stringify({href: location.href || '', path: location.pathname || '', ready: document.readyState || ''})")
                    .ConfigureAwait(true));
            try
            {
                using var doc = JsonDocument.Parse(snap);
                lastHref = doc.RootElement.GetProperty("href").GetString() ?? "";
                lastReadyState = doc.RootElement.GetProperty("ready").GetString() ?? "";
                var path = doc.RootElement.GetProperty("path").GetString() ?? "";
                if (path.StartsWith("/operator/", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(lastReadyState, "complete", StringComparison.Ordinal))
                {
                    var hasLogin = UnquoteWebViewScriptString(
                        await core.ExecuteScriptAsync(
                                "document.getElementById('loginBtn') ? '1' : (document.getElementById('app') ? '1' : '0')")
                            .ConfigureAwait(true));
                    if (hasLogin == "1")
                    {
                        return;
                    }
                }
            }
            catch (JsonException)
            {
                lastHref = snap;
                lastReadyState = "";
            }

            await Task.Delay(50).ConfigureAwait(true);
        }

        throw new InvalidOperationException(
            "Operator document did not become ready"
            + " href=" + lastHref
            + " readyState=" + lastReadyState);
    }

    internal static async Task InstallDocumentCreatedProbeAsync(CoreWebView2 core)
    {
        await core.AddScriptToExecuteOnDocumentCreatedAsync(
                GameClub.Shell.Windows.IntegrationTests.Shell.ShellWebView2ReportsOracle.BuildDocumentCreatedProbeScript())
            .ConfigureAwait(true);
    }

    /// <summary>
    /// R4: wipe shared WebView2 profile cookies/storage so the next navigation shows a logged-out login screen.
    /// </summary>
    internal static async Task ClearBrowserSessionAsync(CoreWebView2 core)
    {
        core.CookieManager.DeleteAllCookies();
        await core.ExecuteScriptAsync(
                @"(() => {
  try { localStorage.clear(); } catch (e) {}
  try { sessionStorage.clear(); } catch (e) {}
  return 'cleared';
})()")
            .ConfigureAwait(true);
    }

    /// <summary>
    /// Post-login ready when <c>#app</c> is visible, <c>#login</c> is hidden, server status chip is populated
    /// (runs after <c>refreshCafeSettingsUi</c>), and <c>#reportsPanel</c> matches Manager vs Operator role.
    /// </summary>
    internal static string BuildLoginHydratedSnapshotScript(string username)
    {
        var userJson = JsonSerializer.Serialize(username);
        return $@"
(() => {{
  const expectMgr = {userJson} === 'manager';
  const app = document.getElementById('app');
  const login = document.getElementById('login');
  const chip = document.getElementById('serverStatusChip');
  const reports = document.getElementById('reportsPanel');
  if (!app || !login || !reports) {{
    return JSON.stringify({{ ready: false, reason: 'missing-dom' }});
  }}
  if (app.classList.contains('hidden')) {{
    return JSON.stringify({{ ready: false, reason: 'app-hidden' }});
  }}
  if (!login.classList.contains('hidden')) {{
    return JSON.stringify({{ ready: false, reason: 'login-visible' }});
  }}
  const chipText = ((chip && chip.textContent) || '').trim();
  if (!chipText) {{
    return JSON.stringify({{ ready: false, reason: 'chip-empty' }});
  }}
  const reportsHidden = reports.classList.contains('hidden');
  if (expectMgr && reportsHidden) {{
    return JSON.stringify({{ ready: false, reason: 'reports-still-hidden' }});
  }}
  if (!expectMgr && !reportsHidden) {{
    return JSON.stringify({{ ready: false, reason: 'reports-still-visible' }});
  }}
  return JSON.stringify({{
    ready: true,
    reason: 'ok',
    reportsHidden,
    chipText,
  }});
}})()
";
    }

    internal static async Task LoginAsync(CoreWebView2 core, string username, string pin, TimeSpan timeout)
    {
        var userJson = JsonSerializer.Serialize(username);
        var pinJson = JsonSerializer.Serialize(pin);
        await core.ExecuteScriptAsync(
                $@"(() => {{
  const u = document.getElementById('username');
  const p = document.getElementById('pin');
  const b = document.getElementById('loginBtn');
  if (!u || !p || !b) throw new Error('login controls missing');
  u.value = {userJson};
  p.value = {pinJson};
  b.click();
}})()")
            .ConfigureAwait(true);

        var deadline = DateTime.UtcNow.Add(timeout);
        string lastReason = "not-polled";
        while (DateTime.UtcNow < deadline)
        {
            using var snap = await EvalJsonAsync(core, BuildLoginHydratedSnapshotScript(username))
                .ConfigureAwait(true);
            if (snap.RootElement.TryGetProperty("ready", out var ready) && ready.GetBoolean())
            {
                return;
            }

            lastReason = snap.RootElement.TryGetProperty("reason", out var reason)
                ? reason.GetString() ?? "unknown"
                : "unknown";
            await Task.Delay(50).ConfigureAwait(true);
        }

        throw new InvalidOperationException(
            $"Login as {username} did not finish role UI hydration (last={lastReason})");
    }

    internal static async Task<JsonDocument> EvalJsonAsync(CoreWebView2 core, string iifeReturningJsonString)
    {
        var raw = UnquoteWebViewScriptString(
            await core.ExecuteScriptAsync(iifeReturningJsonString).ConfigureAwait(true));
        return JsonDocument.Parse(string.IsNullOrWhiteSpace(raw) ? "{}" : raw);
    }

    internal static async Task PollUntilAsync(Func<Task<bool>> condition, TimeSpan timeout, string timeoutMessage)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        while (DateTime.UtcNow < deadline)
        {
            if (await condition().ConfigureAwait(true))
            {
                return;
            }

            await Task.Delay(50).ConfigureAwait(true);
        }

        throw new TimeoutException(timeoutMessage);
    }

    internal static async Task SetJalaliInputsAndClickAsync(
        CoreWebView2 core,
        int jy,
        int jm,
        int? jd,
        string buttonId)
    {
        var jdJs = jd is int day ? day.ToString() : "null";
        await core.ExecuteScriptAsync(
                $@"(() => {{
  document.getElementById('repJy').value = '{jy}';
  document.getElementById('repJm').value = '{jm}';
  if ({jdJs} !== null) document.getElementById('repJd').value = String({jdJs});
  document.getElementById('{buttonId}').click();
}})()")
            .ConfigureAwait(true);
    }

    internal static async Task ClickAsync(CoreWebView2 core, string elementId)
    {
        await core.ExecuteScriptAsync(
                $@"(() => {{
  const el = document.getElementById('{elementId}');
  if (!el) throw new Error('missing #{elementId}');
  el.click();
}})()")
            .ConfigureAwait(true);
    }

    internal static string BuildReportsOutSnapshotScript()
    {
        return """
(() => {
  const host = document.getElementById('reportsOut');
  if (!host) return JSON.stringify({ missing: true });
  const tables = [...host.querySelectorAll('table')].map((t) => {
    const titleEl = t.previousElementSibling;
    const title = titleEl && titleEl.tagName === 'H3' ? (titleEl.textContent || '') : '';
    const headers = [...t.querySelectorAll('thead th')].map((th) => th.textContent || '');
    const rows = [...t.querySelectorAll('tbody tr')].map((tr) =>
      [...tr.querySelectorAll('td')].map((td) => td.textContent || ''));
    return { title, dir: t.getAttribute('dir') || '', headers, rows };
  });
  const wrap = host.querySelector('.im11a-income-month-wrap');
  let month = null;
  if (wrap) {
    const h3 = wrap.querySelector('h3');
    const table = wrap.querySelector('table');
    month = {
      heading: h3 ? (h3.textContent || '') : '',
      dir: table ? (table.getAttribute('dir') || '') : '',
      headers: table ? [...table.querySelectorAll('thead th')].map((th) => th.textContent || '') : [],
      rows: table
        ? [...table.querySelectorAll('tbody tr')].map((tr) =>
            [...tr.querySelectorAll('td')].map((td) => td.textContent || ''))
        : [],
    };
  }
  return JSON.stringify({
    missing: false,
    htmlLen: host.innerHTML.length,
    text: host.innerText || '',
    tables,
    month,
  });
})()
""";
    }

    internal static string BuildReportsPanelStateScript()
    {
        return """
(() => {
  const panel = document.getElementById('reportsPanel');
  if (!panel) return JSON.stringify({ missing: true });
  const style = window.getComputedStyle(panel);
  const heading = (panel.querySelector('h2') || {}).textContent || '';
  const ids = ['dailyIncomeBtn','monthlyIncomeBtn','repJy','repJm','repJd','reportsOut'];
  const interactive = {};
  for (const id of ids) {
    const el = document.getElementById(id);
    interactive[id] = !!(el && !el.disabled);
  }
  return JSON.stringify({
    missing: false,
    hiddenClass: panel.classList.contains('hidden'),
    display: style.display,
    heading,
    interactive
  });
})()
""";
    }

    internal static string BuildClosePreviewSnapshotScript()
    {
        return """
(() => {
  const host = document.getElementById('closePreviewSummary');
  if (!host) return JSON.stringify({ missing: true });
  const lines = [...host.querySelectorAll('p.muted')].map((p) => ({
    id: p.id || '',
    text: p.textContent || '',
  }));
  return JSON.stringify({ missing: false, lines });
})()
""";
    }

    /// <summary>
    /// Starts a same-origin fetch and stores completion on <c>window.__gcmFetchResult</c>.
    /// <see cref="CoreWebView2.ExecuteScriptAsync"/> does not await Promises (R2-2) — poll the window slot.
    /// </summary>
    internal static string BuildOperatorFetchStartScript(string path)
    {
        var pathJson = JsonSerializer.Serialize(path);
        return $@"
(() => {{
  window.__gcmFetchResult = {{ done: false }};
  fetch({pathJson}, {{ credentials: 'same-origin' }})
    .then((r) => {{ window.__gcmFetchResult = {{ done: true, status: r.status }}; }})
    .catch((e) => {{ window.__gcmFetchResult = {{ done: true, error: String(e) }}; }});
  return 'started';
}})()
";
    }

    internal static string BuildOperatorFetchResultSnapshotScript()
    {
        return """
(() => {
  const r = window.__gcmFetchResult;
  if (!r) return JSON.stringify({ done: false, missing: true });
  return JSON.stringify(r);
})()
""";
    }

    internal static async Task<JsonDocument> FetchStatusViaWindowPollAsync(
        CoreWebView2 core,
        string path,
        TimeSpan timeout)
    {
        await core.ExecuteScriptAsync(BuildOperatorFetchStartScript(path)).ConfigureAwait(true);
        await PollUntilAsync(
                async () =>
                {
                    using var snap = await EvalJsonAsync(core, BuildOperatorFetchResultSnapshotScript())
                        .ConfigureAwait(true);
                    return snap.RootElement.TryGetProperty("done", out var done) && done.GetBoolean();
                },
                timeout,
                "fetch status poll timed out for " + path)
            .ConfigureAwait(true);

        var result = await EvalJsonAsync(core, BuildOperatorFetchResultSnapshotScript()).ConfigureAwait(true);
        if (result.RootElement.TryGetProperty("error", out var err)
            && err.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(err.GetString()))
        {
            throw new InvalidOperationException("fetch error: " + err.GetString());
        }

        return result;
    }
}
#endif
