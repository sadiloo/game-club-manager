using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Playwright;
using Npgsql;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class BrandLogoWebE2eTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string PanelOrigin = "http://panel.test";
    private const string LockupSrc = "/operator/brand/checkpoint-lockup-stacked-light.svg";
    private const string MarkSrc = "/operator/brand/checkpoint-mark-light.svg";
    private const string FaviconIcoHref = "/operator/brand/favicon.ico";
    private const string FaviconSvgHref = "/operator/brand/checkpoint-mark-small.svg";
    private const double LockupAspect = 745.0 / 677.0;

    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private OperatorPanelPlaywrightHelper? _panel;

    public async Task InitializeAsync()
    {
        await BrowserInstallGate.EnsureChromiumAsync();
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        _panel = new OperatorPanelPlaywrightHelper(factory, _browser);
    }

    public async Task DisposeAsync()
    {
        if (_panel is not null)
        {
            await _panel.DisposeAsync();
        }

        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
    }

    [Fact]
    public async Task login_shows_decoded_stacked_lockup_above_heading()
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(1280, 720);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.WaitForSelectorAsync("#login:not(.hidden)");
        var img = page.Locator("#loginBrandLockup");
        await page.WaitForSelectorAsync("#loginBrandLockup");
        Assert.True(await img.IsVisibleAsync());
        await WaitDecodedAsync(page, "#loginBrandLockup");

        var src = await img.GetAttributeAsync("src");
        Assert.Equal(LockupSrc, src);
        await AssertLockupGeometryAsync(page, "#loginBrandLockup");
        await AssertSrcSha256Async(src!, BrandLogoWebStaticAssetTests.LockupSha256);
        await AssertLockupAboveHeadingAsync(page, "#loginBrandLockup", "#login h1");
        Assert.Equal(0, await page.Locator("#login svg").CountAsync());
        Assert.Equal("ورود اپراتور", (await page.Locator("#login h1").InnerTextAsync()).Trim());
        Assert.True(await page.Locator("#username").IsVisibleAsync());
        Assert.True(await page.Locator("#pin").IsVisibleAsync());
        Assert.True(await page.Locator("#loginBtn").IsVisibleAsync());
    }

    [Fact]
    public async Task login_still_reaches_hall_grid_after_brand_lockup()
    {
        var page = await _panel!.LoginAsync();
        await page.WaitForSelectorAsync("#grid .tile");
        Assert.True(await page.Locator("#app:not(.hidden)").IsVisibleAsync());
    }

    [Fact]
    public async Task hall_header_shows_36px_icon_only_mark_next_to_salon()
    {
        var page = await _panel!.LoginAsync();
        var mark = page.Locator("#appHeaderMark");
        await page.WaitForSelectorAsync("#appHeaderMark");
        Assert.True(await mark.IsVisibleAsync());
        await WaitDecodedAsync(page, "#appHeaderMark");
        Assert.Equal(MarkSrc, await mark.GetAttributeAsync("src"));
        await AssertMarkGeometryAsync(page, "#appHeaderMark");
        await AssertSrcSha256Async(MarkSrc, BrandLogoWebStaticAssetTests.MarkLightSha256);
        Assert.Equal("سالن", (await page.Locator("#appHeader h1").InnerTextAsync()).Trim());
        await AssertMarkGroupedWithSalonAsync(page);
        Assert.Equal(0, await page.Locator("#appHeader svg").CountAsync());
        await AssertNoVisibleLockupAndLoginHiddenAsync(page);

        await page.ClickAsync("#logoutBtn");
        await page.WaitForSelectorAsync("#login:not(.hidden)");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        await AssertNoVisibleLockupAndLoginHiddenAsync(page);
        Assert.True(await page.Locator("#appHeaderMark").IsVisibleAsync());
    }

    [Fact]
    public async Task favicon_links_resolve_under_operator_brand()
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        var ico = page.Locator($"link[rel='icon'][href='{FaviconIcoHref}']");
        var svg = page.Locator($"link[rel='icon'][href='{FaviconSvgHref}']");
        Assert.Equal(1, await ico.CountAsync());
        Assert.Equal(1, await svg.CountAsync());
        Assert.Equal("image/svg+xml", await svg.GetAttributeAsync("type"));

        using var client = factory.CreateClient();
        await AssertClientFileAsync(client, FaviconIcoHref, BrandLogoWebStaticAssetTests.FaviconSha256);
        await AssertClientFileAsync(client, FaviconSvgHref, BrandLogoWebStaticAssetTests.MarkSmallSha256);

        var root = await client.GetAsync("/favicon.ico");
        Assert.Equal(HttpStatusCode.Unauthorized, root.StatusCode);
    }

    [Fact]
    public async Task brand_image_requests_are_200_not_401()
    {
        var page = await _panel!.NewPanelPageAsync();
        var log = new List<(string Url, int Status, string Type)>();
        page.Response += (_, response) =>
        {
            log.Add((response.Url, response.Status, response.Headers.TryGetValue("content-type", out var ct) ? ct : ""));
        };

        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.WaitForSelectorAsync("#loginBrandLockup");
        await WaitDecodedAsync(page, "#loginBrandLockup");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        await WaitDecodedAsync(page, "#appHeaderMark");

        var scoped = log.Where(IsBrandOrIconRequest).ToList();
        Assert.NotEmpty(scoped);
        foreach (var hit in scoped)
        {
            Assert.Equal(200, hit.Status);
            Assert.StartsWith("image/", hit.Type, StringComparison.OrdinalIgnoreCase);
        }

        var rootFavicon = log.Where(h => IsRootFavicon(h.Url)).ToList();
        // ADJ-W2: record whether Chromium requested baseline root /favicon.ico.
        Assert.True(rootFavicon.All(h => h.Status is 401 or 200 or 404) || rootFavicon.Count == 0);
        _ = rootFavicon.Count;
    }

    [Fact]
    public async Task first_run_setup_shows_decoded_stacked_lockup_above_title()
    {
        await using var host = await ZeroUserPanelHost.StartAsync(System.Net.IPAddress.Loopback);
        await using var panel = new OperatorPanelPlaywrightHelper(host.Factory, _browser!);
        var page = await panel.NewPanelPageAsync();
        await page.SetViewportSizeAsync(1280, 720);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.WaitForSelectorAsync("#firstRunSetup:not(.hidden)");
        var img = page.Locator("#firstRunBrandLockup");
        await page.WaitForSelectorAsync("#firstRunBrandLockup");
        Assert.True(await img.IsVisibleAsync());
        await WaitDecodedAsync(page, "#firstRunBrandLockup");
        Assert.Equal(LockupSrc, await img.GetAttributeAsync("src"));
        await AssertLockupGeometryAsync(page, "#firstRunBrandLockup");
        await AssertSrcSha256Async(LockupSrc, BrandLogoWebStaticAssetTests.LockupSha256, host.Factory);
        await AssertLockupAboveHeadingAsync(page, "#firstRunBrandLockup", "#firstRunSetupTitle");
        Assert.Equal("تنظیمات اولیهٔ حساب‌ها و رمزها", (await page.Locator("#firstRunSetupTitle").InnerTextAsync()).Trim());
        Assert.True(await page.Locator("#setupSubmitBtn").IsVisibleAsync());
        Assert.Equal(0, await page.Locator("#firstRunSetup svg").CountAsync());

        var order = await page.EvaluateAsync<bool>(
            @"() => {
                const root = document.getElementById('firstRunSetup');
                const img = document.getElementById('firstRunBrandLockup');
                const title = document.getElementById('firstRunSetupTitle');
                return !!(root && img && title && root.firstElementChild === img && img.nextElementSibling === title);
            }");
        Assert.True(order);
    }

    [Fact]
    public async Task first_run_lan_only_shows_stacked_lockup_at_220px()
    {
        await using var host = await ZeroUserPanelHost.StartAsync(System.Net.IPAddress.Parse("203.0.113.10"));
        await using var panel = new OperatorPanelPlaywrightHelper(host.Factory, _browser!);
        var page = await panel.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.WaitForSelectorAsync("#firstRunLanOnly:not(.hidden)");
        await page.WaitForSelectorAsync("#firstRunLanLockup");
        Assert.Equal(0, await page.Locator("#firstRunLanOnly svg").CountAsync());
        Assert.True(await page.Locator("#firstRunSetup").IsHiddenAsync());
        await WaitDecodedAsync(page, "#firstRunLanLockup");
        Assert.Equal("/operator/brand/checkpoint-lockup-stacked-light.svg", await page.Locator("#firstRunLanLockup").GetAttributeAsync("src"));
        await AssertLockupGeometryAsync(page, "#firstRunLanLockup");
    }

    [Fact]
    public async Task default_operator_path_shows_login_lockup_and_favicon_links()
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/");
        await page.WaitForSelectorAsync("#loginBrandLockup");
        await WaitDecodedAsync(page, "#loginBrandLockup");
        Assert.Equal(1, await page.Locator($"link[rel='icon'][href='{FaviconIcoHref}']").CountAsync());
        Assert.Equal(1, await page.Locator($"link[rel='icon'][href='{FaviconSvgHref}']").CountAsync());
    }

    private static bool IsRootFavicon(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return url.EndsWith("/favicon.ico", StringComparison.OrdinalIgnoreCase)
                && !url.Contains("/operator/brand/", StringComparison.OrdinalIgnoreCase);
        }

        return uri.AbsolutePath.Equals("/favicon.ico", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsBrandOrIconRequest((string Url, int Status, string Type) hit)
    {
        if (IsRootFavicon(hit.Url))
        {
            return false;
        }

        if (hit.Url.Contains("/operator/brand/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return hit.Type.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task WaitDecodedAsync(IPage page, string selector)
    {
        await page.WaitForFunctionAsync(
            @"sel => {
                const img = document.querySelector(sel);
                return !!(img && img.complete && img.naturalWidth > 0);
            }",
            selector);
    }

    private static async Task AssertLockupGeometryAsync(IPage page, string selector)
    {
        var metrics = await ReadImgMetricsAsync(page, selector);
        Assert.True(metrics.NaturalWidth > 0);
        Assert.True(metrics.NaturalHeight > 0);
        var aspect = metrics.NaturalWidth / metrics.NaturalHeight;
        Assert.InRange(aspect, LockupAspect * 0.99, LockupAspect * 1.01);
        Assert.InRange(metrics.Width, 219.0, 221.0);
        var renderedAspect = metrics.Width / metrics.Height;
        Assert.InRange(renderedAspect, LockupAspect * 0.99, LockupAspect * 1.01);
    }

    private static async Task AssertMarkGeometryAsync(IPage page, string selector)
    {
        var metrics = await ReadImgMetricsAsync(page, selector);
        Assert.True(metrics.NaturalWidth > 0);
        Assert.True(metrics.NaturalHeight > 0);
        var aspect = metrics.NaturalWidth / metrics.NaturalHeight;
        Assert.InRange(aspect, 0.99, 1.01);
        Assert.InRange(metrics.Width, 35.5, 36.5);
        Assert.InRange(metrics.Height, 35.5, 36.5);
    }

    private static async Task AssertLockupAboveHeadingAsync(IPage page, string imgSelector, string headingSelector)
    {
        var above = await page.EvaluateAsync<bool>(
            @"pair => {
                const img = document.querySelector(pair.img);
                const heading = document.querySelector(pair.heading);
                if (!img || !heading) return false;
                const ir = img.getBoundingClientRect();
                const hr = heading.getBoundingClientRect();
                return ir.bottom <= hr.top + 0.5;
            }",
            new { img = imgSelector, heading = headingSelector });
        Assert.True(above);
    }

    private static async Task AssertMarkGroupedWithSalonAsync(IPage page)
    {
        var geo = await page.EvaluateAsync<HeaderGeo>(
            @"() => {
                const mark = document.getElementById('appHeaderMark');
                const heading = document.querySelector('#appHeader h1');
                const header = document.getElementById('appHeader');
                const logout = document.getElementById('logoutBtn');
                const mr = mark.getBoundingClientRect();
                const hr = heading.getBoundingClientRect();
                const gap = Math.min(Math.abs(mr.left - hr.right), Math.abs(hr.left - mr.right));
                const headerMid = header.getBoundingClientRect().left + header.getBoundingClientRect().width / 2;
                const markMid = mr.left + mr.width / 2;
                let logoutVisible = false;
                let logoutMid = headerMid;
                if (logout && header.contains(logout)) {
                  const lr = logout.getBoundingClientRect();
                  const st = getComputedStyle(logout);
                  logoutVisible = st.display !== 'none' && st.visibility !== 'hidden' && lr.width > 0;
                  logoutMid = lr.left + lr.width / 2;
                }
                return { gap, markMid, logoutMid, headerMid, logoutVisible };
            }");
        Assert.True(geo.Gap <= 12.0, $"mark/heading gap {geo.Gap}");
        if (geo.LogoutVisible)
        {
            Assert.True(
                (geo.MarkMid - geo.HeaderMid) * (geo.LogoutMid - geo.HeaderMid) >= 0,
                "desktop logout lives in sidebar footer, not opposite mark in header");
        }
    }

    private static async Task AssertNoVisibleLockupAndLoginHiddenAsync(IPage page)
    {
        var loginDisplay = await page.EvaluateAsync<string>(
            "() => getComputedStyle(document.getElementById('login')).display");
        Assert.Equal("none", loginDisplay);

        var visibleLockups = await page.EvaluateAsync<string[]>(
            @"() => {
                const bad = [];
                for (const img of document.querySelectorAll('img')) {
                    const rect = img.getBoundingClientRect();
                    const visible = typeof img.checkVisibility === 'function'
                        ? img.checkVisibility()
                        : rect.width > 0 && rect.height > 0;
                    const src = img.getAttribute('src') || '';
                    if (visible && rect.width > 0 && rect.height > 0 && src.includes('lockup')) {
                        bad.push(src);
                    }
                }
                return bad;
            }");
        Assert.Empty(visibleLockups);
    }

    private async Task AssertSrcSha256Async(string src, string expectedSha, GameClubWebApplicationFactory? host = null)
    {
        using var client = (host ?? factory).CreateClient();
        await AssertClientFileAsync(client, src, expectedSha);
    }

    private static async Task AssertClientFileAsync(HttpClient client, string path, string expectedSha)
    {
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        Assert.Equal(expectedSha, sha);
    }

    private static async Task<ImgMetrics> ReadImgMetricsAsync(IPage page, string selector)
        => await page.EvaluateAsync<ImgMetrics>(
            @"sel => {
                const img = document.querySelector(sel);
                const rect = img.getBoundingClientRect();
                return {
                    naturalWidth: img.naturalWidth,
                    naturalHeight: img.naturalHeight,
                    width: rect.width,
                    height: rect.height
                };
            }",
            selector);

    private sealed class ImgMetrics
    {
        public double NaturalWidth { get; set; }
        public double NaturalHeight { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
    }

    private sealed class HeaderGeo
    {
        public double Gap { get; set; }
        public double MarkMid { get; set; }
        public double LogoutMid { get; set; }
        public double HeaderMid { get; set; }
        public bool LogoutVisible { get; set; }
    }

    private sealed class ZeroUserPanelHost : IAsyncDisposable
    {
        public GameClubWebApplicationFactory Factory { get; }

        private ZeroUserPanelHost(GameClubWebApplicationFactory factory) => Factory = factory;

        public static async Task<ZeroUserPanelHost> StartAsync(System.Net.IPAddress remoteIp)
        {
            var factory = new GameClubWebApplicationFactory { SimulatedRemoteIpAddress = remoteIp };
            using var boot = factory.CreateClient();
            await using var conn = new NpgsqlConnection(factory.ConnectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand("TRUNCATE operator_users RESTART IDENTITY CASCADE", conn);
            await cmd.ExecuteNonQueryAsync();
            return new ZeroUserPanelHost(factory);
        }

        public async ValueTask DisposeAsync() => await Factory.DisposeAsync();
    }
}
