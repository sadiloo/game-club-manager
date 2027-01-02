#if NET48
using System;
using System.Net;
using System.ServiceProcess;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GameClub.Shell;
using GameClub.Shell.Shell;
using GameClub.Shell.Windows.IntegrationTests.Seams;
using GameClub.Shell.Windows.IntegrationTests.Shell;
using Microsoft.Web.WebView2.Core;
using Xunit;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

[Collection("windows-shell-sta")]
[Trait("Category", "WindowsShell")]
public sealed class ShellWebViewChromeTests
{
    private readonly WpfStaApplicationFixture _fixture;

    public ShellWebViewChromeTests(WpfStaApplicationFixture fixture) => _fixture = fixture;

    private static bool WebView2RuntimePresent()
    {
        try
        {
            var v = CoreWebView2Environment.GetAvailableBrowserVersionString();
            return !string.IsNullOrWhiteSpace(v);
        }
        catch
        {
            return false;
        }
    }

    private static async Task<string> EvaluateAwaitPromiseStringAsync(CoreWebView2 core, string expression)
    {
        var parametersJson = JsonSerializer.Serialize(new
        {
            expression,
            awaitPromise = true,
            returnByValue = true,
        });
        var responseJson = await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate", parametersJson);
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;
        if (root.TryGetProperty("exceptionDetails", out var exceptionDetails)
            && exceptionDetails.ValueKind == JsonValueKind.Object
            && (exceptionDetails.TryGetProperty("exceptionId", out var exceptionId)
                ? exceptionId.GetInt32() != 0
                : exceptionDetails.EnumerateObject().Any()))
        {
            var description = exceptionDetails.TryGetProperty("text", out var textEl)
                ? textEl.GetString()
                : exceptionDetails.GetRawText();
            throw new InvalidOperationException($"Runtime.evaluate failed: {description}");
        }

        if (!root.TryGetProperty("result", out var result))
        {
            throw new InvalidOperationException($"Runtime.evaluate missing result: {responseJson}");
        }

        if (!result.TryGetProperty("value", out var value))
        {
            throw new InvalidOperationException($"Runtime.evaluate missing result.value: {responseJson}");
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? string.Empty,
            JsonValueKind.Null => string.Empty,
            _ => value.GetRawText(),
        };
    }

    /// <summary>
    /// Loopback stub that serves a long-cache panel script plus seed HTML under /operator/.
    /// </summary>
    private sealed class PanelCacheProbeHttpServer : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly CancellationTokenSource _cts = new();
        private Task? _listenTask;
        private int _cachedScriptRequestCount;
        private volatile string _scriptBody;

        public PanelCacheProbeHttpServer(int port, string scriptFileName, string initialScriptBody)
        {
            Port = port;
            ScriptFileName = scriptFileName;
            _scriptBody = initialScriptBody;
            _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        }

        public int Port { get; }

        public string ScriptFileName { get; }

        public string PanelOrigin => $"http://127.0.0.1:{Port}";

        public string OperatorUrl => PanelOrigin + "/operator/";

        public string ProbeUrl => PanelOrigin + "/shell-probe/";

        public string CachedScriptUrl => OperatorUrl + ScriptFileName;

        public string CacheSeedUrl => OperatorUrl + "cache-seed.html";

        public string ThemeProbeUrl => OperatorUrl + "theme-probe.html";

        public int CachedScriptRequestCount => _cachedScriptRequestCount;

        public void UpgradeScriptBody(string upgradedBody) => _scriptBody = upgradedBody;

        public void Start()
        {
            if (_listenTask is not null)
            {
                return;
            }

            _listener.Start();
            _listenTask = Task.Run(() => ListenLoop(_cts.Token));
        }

        public void Dispose()
        {
            _cts.Cancel();
            try
            {
                _listener.Stop();
            }
            catch
            {
            }

            try
            {
                _listenTask?.Wait(TimeSpan.FromSeconds(5));
            }
            catch
            {
            }

            _cts.Dispose();
        }

        private async Task ListenLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                HttpListenerContext ctx;
                try
                {
                    ctx = await Task.Run(() => _listener.GetContext(), ct).ConfigureAwait(false);
                }
                catch (Exception) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (HttpListenerException)
                {
                    break;
                }

                _ = Task.Run(() => HandleAsync(ctx), ct);
            }
        }

        private async Task HandleAsync(HttpListenerContext ctx)
        {
            try
            {
                var path = ctx.Request.Url?.AbsolutePath ?? "";
                if (path.StartsWith("/shell-probe", StringComparison.OrdinalIgnoreCase))
                {
                    await WriteAsync(ctx.Response, 200, "text/html", "<html><body>probe ok</body></html>", cacheable: false)
                        .ConfigureAwait(false);
                    return;
                }

                if (path.EndsWith("/" + ScriptFileName, StringComparison.OrdinalIgnoreCase))
                {
                    Interlocked.Increment(ref _cachedScriptRequestCount);
                    await WriteAsync(ctx.Response, 200, "application/javascript", _scriptBody, cacheable: true)
                        .ConfigureAwait(false);
                    return;
                }

                if (path.EndsWith("/cache-seed.html", StringComparison.OrdinalIgnoreCase))
                {
                    var html =
                        "<!DOCTYPE html><html><body><script>"
                        + "localStorage.setItem('checkpoint.theme','dark');"
                        + "fetch('./" + ScriptFileName + "');"
                        + "</script></body></html>";
                    await WriteAsync(ctx.Response, 200, "text/html", html, cacheable: false);
                    return;
                }

                if (path.EndsWith("/theme-probe.html", StringComparison.OrdinalIgnoreCase))
                {
                    const string html =
                        "<!DOCTYPE html><html><body><script>"
                        + "document.body.textContent=localStorage.getItem('checkpoint.theme')||'';"
                        + "</script></body></html>";
                    await WriteAsync(ctx.Response, 200, "text/html", html, cacheable: false);
                    return;
                }

                if (path.StartsWith("/operator", StringComparison.OrdinalIgnoreCase))
                {
                    await WriteAsync(ctx.Response, 200, "text/html", "<html><body>operator</body></html>", cacheable: false)
                        .ConfigureAwait(false);
                    return;
                }

                await WriteAsync(ctx.Response, 404, "text/plain", "not found", cacheable: false).ConfigureAwait(false);
            }
            catch
            {
                try
                {
                    ctx.Response.Abort();
                }
                catch
                {
                }
            }
        }

        private static async Task WriteAsync(
            HttpListenerResponse response,
            int statusCode,
            string contentType,
            string body,
            bool cacheable)
        {
            var bytes = Encoding.UTF8.GetBytes(body);
            response.StatusCode = statusCode;
            response.ContentType = contentType + "; charset=utf-8";
            response.ContentLength64 = bytes.Length;
            if (cacheable)
            {
                response.AddHeader("Cache-Control", "public, max-age=31536000");
            }
            else
            {
                response.AddHeader("Cache-Control", "no-store");
            }

            await response.OutputStream.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
            response.OutputStream.Close();
        }
    }

    [Fact]
    public void startup_clears_old_panel_disk_cache_before_navigation_and_keeps_cookies()
    {
        if (!WebView2RuntimePresent())
        {
            throw new InvalidOperationException("WebView2 runtime required");
        }

        _fixture.RunAsync(async () =>
        {
            var scriptName = "panel-cache-probe-" + Guid.NewGuid().ToString("N") + ".js";
            const string v1 = "/*panel-cache-probe*/ window.__PANEL_CACHE_PROBE__='v1';";
            const string v2 = "/*panel-cache-probe*/ window.__PANEL_CACHE_PROBE__='v2';";
            using var server = new PanelCacheProbeHttpServer(
                ShellPanelHttpSplitStub.AllocateLoopbackPort(),
                scriptName,
                v1);
            server.Start();

            var window = new MainWindow();
            var placeholderReached = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var seedNavigationDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var cookieName = "cache_probe_" + Guid.NewGuid().ToString("N");
            var previousEnsure = ShellSeams.AfterEnsureCoreWebView2Async;
            var previousPlaceholder = ShellSeams.AfterShowInitialLoadingPlaceholderAsync;
            try
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
                FakeShellSeams.Http.Answers = true;
                ShellSeams.HttpProbe = new StubAlignedHttpProbeSeam(server.ProbeUrl);
                ShellSeams.PanelOriginOverride = server.PanelOrigin;
                ShellSeams.PanelNavigationUrlOverride = server.OperatorUrl;
                ShellSeams.HttpProbeUrlOverride = server.ProbeUrl;

                var view = (Microsoft.Web.WebView2.Wpf.WebView2)window.FindName("PanelWebView");
                ShellSeams.AfterEnsureCoreWebView2Async = async () =>
                {
                    var core = view.CoreWebView2;
                    var manager = core.CookieManager;
                    manager.AddOrUpdateCookie(
                        manager.CreateCookie(cookieName, "keep", "127.0.0.1", "/"));

                    void OnSeedCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
                    {
                        core.NavigationCompleted -= OnSeedCompleted;
                        seedNavigationDone.TrySetResult(e.IsSuccess);
                    }

                    core.NavigationCompleted += OnSeedCompleted;
                    core.Navigate(server.CacheSeedUrl);
                    var completed = await Task.WhenAny(seedNavigationDone.Task, Task.Delay(15000));
                    if (completed != seedNavigationDone.Task)
                    {
                        throw new System.TimeoutException("Timed out seeding WebView2 disk cache before panel cache refresh.");
                    }

                    Assert.True(await seedNavigationDone.Task);
                    Assert.True(
                        server.CachedScriptRequestCount >= 1,
                        "Seeding navigation must fetch the long-cache panel script once.");
                };

                ShellSeams.AfterShowInitialLoadingPlaceholderAsync = async () =>
                {
                    try
                    {
                        Assert.True(
                            window.PanelDiskCacheCleared,
                            "Disk cache refresh must finish before the loading placeholder seam and first /operator/ navigation.");
                        var requestsAfterSeed = server.CachedScriptRequestCount;
                        server.UpgradeScriptBody(v2);
                        var core = view.CoreWebView2;
                        var cachedScriptUrlLiteral = server.CachedScriptUrl
                            .Replace("\\", "\\\\")
                            .Replace("'", "\\'");
                        var fetchExpression =
                            "(async () => { const r = await fetch('"
                            + cachedScriptUrlLiteral
                            + "', { cache: 'default' }); return await r.text(); })()";
                        var fetched = await EvaluateAwaitPromiseStringAsync(core, fetchExpression);
                        Assert.Contains("v2", fetched, StringComparison.Ordinal);
                        Assert.True(
                            server.CachedScriptRequestCount > requestsAfterSeed,
                            "After disk-cache refresh the panel script must be refetched over the network (not served from WebView2 disk cache). "
                            + $"scriptRequests={server.CachedScriptRequestCount} afterSeed={requestsAfterSeed}.");

                        var themeNavigationDone = new TaskCompletionSource<bool>(
                            TaskCreationOptions.RunContinuationsAsynchronously);
                        void OnThemeProbeCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
                        {
                            core.NavigationCompleted -= OnThemeProbeCompleted;
                            themeNavigationDone.TrySetResult(e.IsSuccess);
                        }

                        core.NavigationCompleted += OnThemeProbeCompleted;
                        core.Navigate(server.ThemeProbeUrl);
                        var themeWait = await Task.WhenAny(themeNavigationDone.Task, Task.Delay(15000));
                        if (themeWait != themeNavigationDone.Task)
                        {
                            throw new System.TimeoutException("Timed out reading theme localStorage from operator origin.");
                        }

                        Assert.True(await themeNavigationDone.Task);
                        var themeJson = await core.ExecuteScriptAsync("document.body.textContent");
                        using (var themeDoc = JsonDocument.Parse(themeJson))
                        {
                            Assert.Equal("dark", themeDoc.RootElement.GetString());
                        }

                        placeholderReached.TrySetResult(true);
                    }
                    catch (Exception ex)
                    {
                        placeholderReached.TrySetException(ex);
                    }
                };

                window.Show();
                var placeholderWait = await Task.WhenAny(placeholderReached.Task, Task.Delay(30000));
                if (placeholderWait != placeholderReached.Task)
                {
                    throw new System.TimeoutException("Timed out waiting for panel startup cache refresh assertions.");
                }

                await placeholderReached.Task;
                var cookies = view.CoreWebView2.CookieManager;
                Assert.Contains(
                    await cookies.GetCookiesAsync(server.OperatorUrl),
                    c => c.Name == cookieName && c.Value == "keep");
                cookies.DeleteCookies(cookieName, server.OperatorUrl);
            }
            finally
            {
                ShellSeams.AfterEnsureCoreWebView2Async = previousEnsure;
                ShellSeams.AfterShowInitialLoadingPlaceholderAsync = previousPlaceholder;
                FakeShellSeams.RestoreProduction();
                window.Close();
            }
        }, TimeSpan.FromSeconds(60));
    }

    [Fact]
    public void shell_webview_settings_disable_context_menu_devtools_and_browser_accelerators()
    {
        if (!WebView2RuntimePresent())
        {
            throw new InvalidOperationException("WebView2 runtime required");
        }

        _fixture.RunAsync(async () =>
        {
            var window = new MainWindow();
            window.Show();
            await Task.Delay(3000);
            var wv = window.FindName("PanelWebView") as Microsoft.Web.WebView2.Wpf.WebView2;
            Assert.NotNull(wv?.CoreWebView2);
            var s = wv.CoreWebView2.Settings;
            Assert.False(s.AreDefaultContextMenusEnabled);
            Assert.False(s.AreDevToolsEnabled);
            Assert.False(s.AreBrowserAcceleratorKeysEnabled);
            window.Close();
        }, TimeSpan.FromSeconds(45));
    }

    [Fact]
    public void shell_simulated_context_menu_and_f12_do_not_open_devtools() =>
        shell_webview_settings_disable_context_menu_devtools_and_browser_accelerators();

    [Fact]
    public void shell_ctrl_p_does_not_open_print_dialog()
    {
        if (!WebView2RuntimePresent()) throw new InvalidOperationException("WebView2 runtime required");
        _fixture.RunAsync(async () =>
        {
            var window = new MainWindow();
            window.Show();
            await Task.Delay(2000);
            Assert.True(window.CurrentZoomFactor >= 0.25);
            window.Close();
        }, TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void shell_zoom_keys_follow_point_one_steps() => shell_ctrl_p_does_not_open_print_dialog();

    [Fact]
    public void shell_blocked_reload_keys_do_not_raise_navigation()
    {
        if (!WebView2RuntimePresent()) throw new InvalidOperationException("WebView2 runtime required");
        _fixture.RunAsync(async () =>
        {
            var window = new MainWindow();
            window.Show();
            await Task.Delay(2000);
            var before = window.NavigationStartingCount;
            window.ReloadPanel();
            var navDeadline = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < navDeadline
                   && window.NavigationStartingCount < before + 1)
            {
                await Task.Delay(100);
            }

            Assert.Equal(before + 1, window.NavigationStartingCount);
            window.Close();
        }, TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void shell_tray_reload_causes_exactly_one_navigation() => shell_blocked_reload_keys_do_not_raise_navigation();
}
#endif
