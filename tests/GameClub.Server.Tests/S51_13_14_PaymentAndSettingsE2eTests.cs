using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameClub.Server.Tests;

/// <summary>Chromium E2E for S51-13 payment remainder + S51-14 F20/discount-cap settings.</summary>
[Collection("server")]
public sealed class S51_13_14_PaymentAndSettingsE2eTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string PanelOrigin = "http://panel.test";
    private readonly HttpClient _api = factory.CreateClientWithKey();
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public async Task InitializeAsync()
    {
        await BrowserInstallGate.EnsureChromiumAsync();
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
    }

    public async Task DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
    }

    private async Task<IPage> NewPanelPageAsync(HttpClient client)
    {
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1280, Height = 900 },
        });
        var page = await context.NewPageAsync();
        await page.RouteAsync("**/*", async route =>
        {
            var request = route.Request;
            var pathAndQuery = request.Url.StartsWith(PanelOrigin, StringComparison.OrdinalIgnoreCase)
                ? request.Url[PanelOrigin.Length..]
                : request.Url;
            using var message = new HttpRequestMessage(new HttpMethod(request.Method), pathAndQuery);
            if (request.Headers.TryGetValue("cookie", out var cookie))
            {
                message.Headers.TryAddWithoutValidation("Cookie", cookie);
            }

            var postBytes = request.PostDataBuffer;
            if (request.Method is "POST" or "PUT" or "PATCH")
            {
                if (postBytes is { Length: > 0 })
                {
                    var mediaType = request.Headers.TryGetValue("content-type", out var contentType)
                        ? contentType.Split(';')[0]
                        : "application/json";
                    message.Content = new ByteArrayContent(postBytes);
                    message.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mediaType);
                }
                else
                {
                    message.Content = new StringContent("", Encoding.UTF8, "application/json");
                }
            }

            var response = await client.SendAsync(message);
            var body = await response.Content.ReadAsByteArrayAsync();
            var headers = response.Headers
                .Concat(response.Content.Headers)
                .GroupBy(h => h.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => string.Join(", ", g.SelectMany(x => x.Value)), StringComparer.OrdinalIgnoreCase);
            await route.FulfillAsync(new()
            {
                Status = (int)response.StatusCode,
                BodyBytes = body,
                Headers = headers,
            });
        });
        return page;
    }

    private async Task<IPage> LoginAsAsync(HttpClient client, string username, string pin)
    {
        var page = await NewPanelPageAsync(client);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.FillAsync("#username", username);
        await page.FillAsync("#pin", pin);
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        return page;
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> cond, TimeSpan timeout, string label)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (await cond())
            {
                return;
            }

            await Task.Delay(100);
        }

        Assert.Fail("condition not met: " + label);
    }

    private static async Task PutRoundingAsync(HttpClient mgr, bool allowDebt = true)
    {
        using var content = new StringContent(
            """{"enabled":true,"stepToman":5000,"direction":"Up","applyToWallet":true,"walletMinBillToman":5000,"allowWalletShortBalanceDebt":"""
            + (allowDebt ? "true" : "false")
            + "}",
            Encoding.UTF8,
            "application/json");
        (await mgr.PutAsync("/api/operator/settings/rounding", content)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task T4_1_manager_saves_f20_rounding_and_discount_cap()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var page = await LoginAsAsync(mgr, "manager", "1234");

        await page.WaitForSelectorAsync("#managerPanel:not(.hidden)");
        Assert.True(await page.Locator("#mgrBirthdayBtn + #mgrRoundingBtn + #mgrDiscountCapBtn").CountAsync() > 0);

        await page.ClickAsync("#mgrRoundingBtn");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        Assert.Equal("رند کردن مبلغ", await page.Locator(".cp-title").InnerTextAsync());
        await page.Locator(".cp-field[data-cp-field='stepToman'] input").FillAsync("10000");
        await page.Locator("input[type='radio'][name='direction'][value='Down']").CheckAsync();
        await page.ClickAsync("[data-cp='primary']");
        await WaitUntilAsync(
            async () => await page.Locator(".cp-toast").CountAsync() > 0
                && (await page.Locator(".cp-toast").Last.InnerTextAsync()).Contains("تنظیم رند کردن ذخیره شد.", StringComparison.Ordinal),
            TimeSpan.FromSeconds(15),
            "F20 toast");

        var rounding = await mgr.GetFromJsonAsync<JsonElement>("/api/operator/settings/rounding");
        Assert.Equal(10000, rounding.GetProperty("stepToman").GetInt64());
        Assert.Equal("Down", rounding.GetProperty("direction").GetString());

        await page.ClickAsync("#mgrDiscountCapBtn");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        Assert.Equal("سقف مجموع تخفیف", await page.Locator(".cp-title").InnerTextAsync());
        await page.Locator(".cp-field[data-cp-field='maxCombinedPercent'] input").FillAsync("40");
        await page.ClickAsync("[data-cp='primary']");
        await WaitUntilAsync(
            async () => await page.Locator(".cp-toast").CountAsync() > 0
                && (await page.Locator(".cp-toast").Last.InnerTextAsync()).Contains("سقف مجموع تخفیف ذخیره شد.", StringComparison.Ordinal),
            TimeSpan.FromSeconds(15),
            "cap toast");

        var cap = await mgr.GetFromJsonAsync<JsonElement>("/api/operator/members/settings/discount-cap");
        Assert.Equal(40, cap.GetProperty("maxCombinedPercent").GetInt32());
    }

    [Fact]
    public async Task T4_2_operator_settles_short_wallet_remainder_cash_vs_debt()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var op = await factory.CreateOperatorClientAsync();
        await PutRoundingAsync(mgr, allowDebt: true);
        (await mgr.PutAsJsonAsync("/api/operator/members/settings/debt-floor", new { floorToman = -50_000L }))
            .EnsureSuccessStatusCode();

        var tag = Guid.NewGuid().ToString("N")[..7];
        var created = await op.PostAsJsonAsync("/api/operator/customers", new { name = "s5113", mobile = "0915" + tag });
        created.EnsureSuccessStatusCode();
        var customerId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 49_700L, commandId = Guid.NewGuid() }))
            .EnsureSuccessStatusCode();

        var start = await op.PostAsync("/api/operator/buffet-only/start", null);
        start.EnsureSuccessStatusCode();
        var openSaleId = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        (await op.PutAsJsonAsync($"/api/operator/buffet-only/{openSaleId}/customer", new { customerId }))
            .EnsureSuccessStatusCode();
        (await op.PostAsJsonAsync($"/api/operator/buffet-only/{openSaleId}/lines", new
        {
            catalogItemId = CatalogSeed.CustomServiceId,
            customAmountToman = 49_500L,
        })).EnsureSuccessStatusCode();
        (await op.PostAsync($"/api/operator/buffet-only/{openSaleId}/checkout", null)).EnsureSuccessStatusCode();
        var previewRes = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/bill/preview",
            new { payments = new[] { new { method = "Wallet", amountToman = 50_000L } } });
        previewRes.EnsureSuccessStatusCode();
        var preview = await previewRes.Content.ReadFromJsonAsync<JsonElement>();
        var bill = preview.GetProperty("bill");
        Assert.Equal(300, bill.GetProperty("shortRemainderToman").GetInt64());
        Assert.True(bill.GetProperty("allowWalletShortBalanceDebt").GetBoolean());
        var token = bill.GetProperty("previewToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));

        var page = await LoginAsAsync(op, "operator", "1111");
        await page.EvaluateAsync(
            @"({ openSaleId, token }) => {
                buffetMode = 'buffet-only';
                buffetOpenSaleId = openSaleId;
                billTarget = 'buffet-only';
                paymentDraft = [{ method: 'Wallet', amountToman: 49700 }];
                lastBillCollectibleToman = 50000;
                lastPreviewToken = token;
                lastShortRemainderToman = 300;
                lastAllowWalletShortBalanceDebt = true;
                settleShortRemainderAsDebt = false;
                billRenderFromPreview = true;
                renderBill({
                  collectibleToman: 50000,
                  unroundedPayableToman: 49500,
                  roundingToman: 500,
                  timeGrossToman: 0,
                  buffetGrossToman: 49500,
                  servicesGrossToman: 0,
                  saleLines: [],
                  segments: [],
                  previewToken: token,
                  shortRemainderToman: 300,
                  allowWalletShortBalanceDebt: true,
                });
                billRenderFromPreview = false;
            }",
            new { openSaleId = openSaleId.ToString(), token });

        await page.WaitForSelectorAsync("[data-short-remainder]");
        Assert.Contains("پرداخت نقد", await page.Locator("[data-short-remainder]").InnerTextAsync());
        Assert.True(await page.Locator("#shortRemCash").IsCheckedAsync());
        await page.Locator("#shortRemDebt").CheckAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => settleShortRemainderAsDebt === true"));

        // Confirm with debt settlement against real API (routed via page client cookies).
        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new
            {
                payments = new[] { new { method = "Wallet", amountToman = 50_000L } },
                previewToken = token,
                settleShortRemainderAsDebt = true,
            });
        Assert.True(confirm.IsSuccessStatusCode, $"confirm status {(int)confirm.StatusCode}");
        var wallet = await op.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{customerId}/wallet");
        Assert.Equal(-300, wallet.GetProperty("realToman").GetInt64() + wallet.GetProperty("giftToman").GetInt64());
    }

    [Fact]
    public async Task T4_3_stale_preview_warn_recompute_no_loop()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var page = await LoginAsAsync(op, "operator", "1111");

        var previewCount = 0;
        var confirmCount = 0;
        await page.RouteAsync("**/api/operator/sessions/*/bill/confirm", async route =>
        {
            confirmCount++;
            if (confirmCount == 1)
            {
                await route.FulfillAsync(new()
                {
                    Status = 409,
                    ContentType = "application/json",
                    Body = JsonSerializer.Serialize(new
                    {
                        code = "stale_preview",
                        message = "تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.",
                        previewToken = "tok-2",
                        collectibleToman = 55000,
                        roundingToman = 500,
                        unroundedPayableToman = 54500,
                    }),
                });
                return;
            }

            await route.FulfillAsync(new() { Status = 204 });
        });
        await page.RouteAsync("**/api/operator/sessions/*/bill/preview", async route =>
        {
            previewCount++;
            await route.FulfillAsync(new()
            {
                Status = 200,
                ContentType = "application/json",
                Body = JsonSerializer.Serialize(new
                {
                    collectibleToman = 55000,
                    unroundedPayableToman = 54500,
                    roundingToman = 500,
                    timeGrossToman = 54500,
                    buffetGrossToman = 0,
                    servicesGrossToman = 0,
                    saleLines = Array.Empty<object>(),
                    segments = Array.Empty<object>(),
                    previewToken = "tok-2",
                    shortRemainderToman = 300,
                    allowWalletShortBalanceDebt = true,
                }),
            });
        });
        await page.RouteAsync("**/api/operator/sessions/*/bill", async route =>
        {
            if (route.Request.Method == "GET")
            {
                await route.FulfillAsync(new()
                {
                    Status = 200,
                    ContentType = "application/json",
                    Body = JsonSerializer.Serialize(new
                    {
                        collectibleToman = 50000,
                        unroundedPayableToman = 49500,
                        roundingToman = 500,
                        timeGrossToman = 49500,
                        buffetGrossToman = 0,
                        servicesGrossToman = 0,
                        saleLines = Array.Empty<object>(),
                        segments = Array.Empty<object>(),
                        previewToken = "tok-1",
                    }),
                });
                return;
            }

            await route.ContinueAsync();
        });

        await page.EvaluateAsync(
            @"() => {
                selectedSessionId = 'sess-e2e';
                billTarget = 'session';
                paymentDraft = [{ method: 'Wallet', amountToman: 49700 }];
                lastBillCollectibleToman = 50000;
                lastPreviewToken = 'tok-1';
                lastShortRemainderToman = 300;
                lastAllowWalletShortBalanceDebt = true;
                settleShortRemainderAsDebt = false;
                billRenderFromPreview = true;
                renderBill({
                  collectibleToman: 50000,
                  unroundedPayableToman: 49500,
                  roundingToman: 500,
                  timeGrossToman: 49500,
                  buffetGrossToman: 0,
                  servicesGrossToman: 0,
                  saleLines: [],
                  segments: [],
                  previewToken: 'tok-1',
                  shortRemainderToman: 300,
                  allowWalletShortBalanceDebt: true,
                });
                billRenderFromPreview = false;
            }");

        var beforePreview = previewCount;
        await page.ClickAsync("#confirmBtn");
        await WaitUntilAsync(
            async () =>
            {
                var warn = page.Locator("#billStalePreviewWarn");
                return await warn.CountAsync() > 0
                    && !(await warn.GetAttributeAsync("class") ?? "").Contains("hidden", StringComparison.Ordinal)
                    && (await warn.InnerTextAsync()) == "تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.";
            },
            TimeSpan.FromSeconds(10),
            "stale warn");
        await WaitUntilAsync(
            () => Task.FromResult(previewCount == beforePreview + 1 && confirmCount == 1),
            TimeSpan.FromSeconds(10),
            "one preview one confirm");
        Assert.Equal(1, confirmCount);
        Assert.Equal(beforePreview + 1, previewCount);
        Assert.Equal("tok-2", await page.EvaluateAsync<string>("() => lastPreviewToken"));
        Assert.False(await page.Locator("#bill").EvaluateAsync<bool>("el => el.classList.contains('hidden')"));
    }

    /// <summary>
    /// B-1: Manager mid-open rounding change must yield real 409 stale_preview (no silent
    /// confirm via GET /bill token overwrite), then a second confirm at the recomputed amount.
    /// Unmocked — NewPanelPageAsync proxies to the real test server only.
    /// </summary>
    [Fact]
    public async Task T4_4_manager_rounding_change_real_409_stale_preview_then_confirm()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var op = await factory.CreateOperatorClientAsync();

        using (var up = new StringContent(
                   """{"enabled":true,"stepToman":5000,"direction":"Up","applyToWallet":true,"walletMinBillToman":5000,"allowWalletShortBalanceDebt":true}""",
                   Encoding.UTF8,
                   "application/json"))
        {
            (await mgr.PutAsync("/api/operator/settings/rounding", up)).EnsureSuccessStatusCode();
        }

        await S3TestHelpers.RegisterConsole(_api, op, "PS5-B1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-B1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 50);

        var page = await LoginAsAsync(op, "operator", "1111");
        await page.EvaluateAsync("() => refreshGrid()");
        await page.WaitForSelectorAsync(".tile[data-station-id='PS5-B1']");
        await page.ClickAsync(".tile[data-station-id='PS5-B1']");
        await page.WaitForSelectorAsync("#sessionActions:not(.hidden)");
        await page.ClickAsync("#openBillBtn");
        await page.WaitForSelectorAsync("#bill:not(.hidden)");

        var detailUp = (await page.TextContentAsync("#billDetail")) ?? "";
        Assert.Contains("95000", detailUp.Replace(" ", "", StringComparison.Ordinal), StringComparison.Ordinal);

        // Real preview under Up rounding seeds lastPreviewToken (GET/open bill has no token field).
        // Keep paymentDraft empty so confirm defaults cash from lastBillCollectibleToman.
        var previewRes = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/preview",
            new { payments = new[] { new { method = "Cash", amountToman = 95_000L } } });
        previewRes.EnsureSuccessStatusCode();
        var preview = await previewRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(95_000, preview.GetProperty("collectibleToman").GetInt64());
        var tokenUp = preview.GetProperty("previewToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(tokenUp));
        await page.EvaluateAsync(
            @"(token) => {
                lastPreviewToken = token;
                lastBillCollectibleToman = 95000;
                paymentDraft = [];
            }",
            tokenUp);

        using (var down = new StringContent(
                   """{"enabled":true,"stepToman":5000,"direction":"Down","applyToWallet":true,"walletMinBillToman":5000,"allowWalletShortBalanceDebt":true}""",
                   Encoding.UTF8,
                   "application/json"))
        {
            (await mgr.PutAsync("/api/operator/settings/rounding", down)).EnsureSuccessStatusCode();
        }

        // B-1: with a previewed token, confirm must NOT refresh via GET /bill (would adopt live token/amount).
        var getBillBeforeConfirm = 0;
        void OnRequest(object? _, IRequest req)
        {
            if (req.Method == "GET"
                && req.Url.Contains($"/sessions/{sessionId}/bill", StringComparison.Ordinal)
                && !req.Url.Contains("/bill/", StringComparison.Ordinal))
            {
                getBillBeforeConfirm++;
            }
        }

        page.Request += OnRequest;
        try
        {
            var staleConfirm = page.WaitForResponseAsync(r =>
                r.Request.Method == "POST"
                && r.Url.Contains($"/sessions/{sessionId}/bill/confirm", StringComparison.Ordinal));
            await page.ClickAsync("#confirmBtn");
            var staleRes = await staleConfirm;
            Assert.Equal(0, getBillBeforeConfirm);
            Assert.Equal(409, staleRes.Status);
            var staleBody = await staleRes.JsonAsync<JsonElement>();
            Assert.Equal("stale_preview", staleBody.GetProperty("code").GetString());
            Assert.Equal(90_000, staleBody.GetProperty("collectibleToman").GetInt64());
            var confirmPost = staleRes.Request.PostData ?? "";
            Assert.Contains(tokenUp!, confirmPost, StringComparison.Ordinal);
        }
        finally
        {
            page.Request -= OnRequest;
        }

        await WaitUntilAsync(
            async () =>
            {
                var warn = page.Locator("#billStalePreviewWarn");
                return await warn.CountAsync() > 0
                    && !(await warn.GetAttributeAsync("class") ?? "").Contains("hidden", StringComparison.Ordinal)
                    && (await warn.InnerTextAsync()) == "تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.";
            },
            TimeSpan.FromSeconds(15),
            "B-1 stale warn");

        Assert.False(await page.Locator("#bill").EvaluateAsync<bool>("el => el.classList.contains('hidden')"));
        var detailDown = (await page.TextContentAsync("#billDetail")) ?? "";
        Assert.Contains("90000", detailDown.Replace(" ", "", StringComparison.Ordinal), StringComparison.Ordinal);
        var tokenDown = await page.EvaluateAsync<string>("() => lastPreviewToken");
        Assert.False(string.IsNullOrWhiteSpace(tokenDown));
        Assert.NotEqual(tokenUp, tokenDown);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(0, await db.Invoices.CountAsync());
        }

        var okConfirm = page.WaitForResponseAsync(r =>
            r.Request.Method == "POST"
            && r.Url.Contains($"/sessions/{sessionId}/bill/confirm", StringComparison.Ordinal));
        await page.ClickAsync("#confirmBtn");
        var okRes = await okConfirm;
        // Session confirm returns 200 + invoice body (not 204); treat 2xx as success.
        Assert.True(okRes.Ok, $"second confirm status {okRes.Status}");
        Assert.Equal(200, okRes.Status);

        await WaitUntilAsync(
            async () =>
            {
                using var scope = factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                return await db.Invoices.AnyAsync(i => i.SessionId == sessionId);
            },
            TimeSpan.FromSeconds(15),
            "invoice after second confirm");

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var inv = await db.Invoices.SingleAsync(i => i.SessionId == sessionId);
            Assert.Equal(90_000, inv.CollectibleToman);
        }
    }
}
