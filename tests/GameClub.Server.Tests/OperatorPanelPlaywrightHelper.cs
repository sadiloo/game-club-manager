using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Playwright;

namespace GameClub.Server.Tests;

/// <summary>
/// Playwright routing for the operator panel. ADJ-1: the factory client does not own cookies;
/// Chromium's per-context jar holds <c>gameclub_operator</c>.
/// </summary>
internal sealed class OperatorPanelPlaywrightHelper : IAsyncDisposable
{
    public const string PanelOrigin = "http://panel.test";

    private readonly GameClubWebApplicationFactory _factory;
    private readonly IBrowser _browser;
    private readonly List<HttpClient> _clients = [];
    private readonly List<IBrowserContext> _contexts = [];

    public OperatorPanelPlaywrightHelper(GameClubWebApplicationFactory factory, IBrowser browser)
    {
        _factory = factory;
        _browser = browser;
    }

    public async Task<IPage> LoginAsync(string username = "operator", string pin = "1111")
    {
        var page = await NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.FillAsync("#username", username);
        await page.FillAsync("#pin", pin);
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        return page;
    }

    public async Task<IPage> NewPanelPageAsync()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        _clients.Add(client);
        var context = await _browser.NewContextAsync();
        _contexts.Add(context);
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
                    message.Content = new StringContent("", System.Text.Encoding.UTF8, "application/json");
                }
            }

            var response = await client.SendAsync(message);
            var body = await response.Content.ReadAsByteArrayAsync();
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var header in response.Headers.Concat(response.Content.Headers))
            {
                if (string.Equals(header.Key, "Set-Cookie", StringComparison.OrdinalIgnoreCase))
                {
                    headers[header.Key] = string.Join("\n", header.Value);
                    continue;
                }

                headers[header.Key] = string.Join(", ", header.Value);
            }

            await route.FulfillAsync(new()
            {
                Status = (int)response.StatusCode,
                BodyBytes = body,
                Headers = headers,
            });
        });
        return page;
    }

    public static async Task RefreshGridAsync(IPage page)
        => await page.EvaluateAsync("() => refreshGrid()");

    public static async Task RefreshManualSettleAsync(IPage page)
        => await page.EvaluateAsync("() => refreshManualSettle()");

    public static async Task RefreshPendingC2cAsync(IPage page)
        => await page.EvaluateAsync("() => refreshPendingC2c()");

    public static async Task ConfirmConsoleGamePickerAsync(IPage page)
    {
        await page.WaitForSelectorAsync("#ss14GamePicker:not(.hidden)");
        await page.ClickAsync("#ss14GameOkBtn");
        await page.WaitForFunctionAsync("() => document.getElementById('ss14GamePicker').classList.contains('hidden')");
    }

    public static async Task OpenConsoleBillAsync(IPage page, string stationId)
    {
        await page.ClickAsync($".tile[data-station-id='{stationId}']");
        await page.WaitForSelectorAsync("#sessionActions:not(.hidden)");
        await page.ClickAsync("#openBillBtn");
        await page.WaitForSelectorAsync("#bill:not(.hidden)");
    }

    public static async Task AddCashLineAsync(IPage page, string amount)
        => await AddMoneyLineAsync(page, "#addCashLineBtn", amount);

    public static async Task AddCardLineAsync(IPage page, string amount)
        => await AddMoneyLineAsync(page, "#addCardLineBtn", amount);

    public static async Task AddC2cLineAsync(IPage page, string amount, string destinationCardId, string reference)
    {
        await page.ClickAsync("#addC2cLineBtn");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        await page.FillAsync(".cp-panel [data-cp-field='amountToman'] input", amount);
        var destSelect = page.Locator(".cp-panel [data-cp-field='destinationCardId'] select");
        await page.WaitForFunctionAsync(
            "() => document.querySelectorAll(\".cp-panel [data-cp-field='destinationCardId'] select option\").length > 1");
        await destSelect.SelectOptionAsync(destinationCardId);
        await page.FillAsync(".cp-panel [data-cp-field='reference'] input", reference);
        await page.ClickAsync(".cp-panel [data-cp='primary']");
        await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
    }

    public static async Task ConfirmBillAsync(IPage page)
    {
        await page.ClickAsync("#confirmBtn");
        await page.WaitForFunctionAsync("() => document.getElementById('bill').classList.contains('hidden')");
    }

    public static async Task CancelBillAsync(IPage page)
    {
        await page.ClickAsync("#cancelBillBtn");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        await page.ClickAsync(".cp-panel [data-cp='primary']");
        await page.WaitForFunctionAsync("() => document.getElementById('bill').classList.contains('hidden')");
    }

    public static async Task WaitForBillDetailContainsAsync(IPage page, string expected)
    {
        await page.WaitForFunctionAsync(
            "expected => (document.getElementById('billDetail')?.textContent || '').replace(/\\s+/g, '').includes(expected)",
            expected);
    }

    public static async Task WaitForTileStatusAsync(IPage page, string stationId, string status)
    {
        await page.WaitForFunctionAsync(
            @"([stationId, status]) => {
                const tile = document.querySelector(`.tile[data-station-id='${stationId}']`);
                return tile && tile.dataset.status === status;
            }",
            new[] { stationId, status });
    }

    public static async Task<string> TileTextAsync(IPage page, string stationId)
        => (await page.TextContentAsync($".tile[data-station-id='{stationId}']")) ?? "";

    public static string Normalize(string? text)
        => (text ?? "").Replace(" ", "", StringComparison.Ordinal).Replace("\u00a0", "", StringComparison.Ordinal);

    public async ValueTask DisposeAsync()
    {
        foreach (var context in _contexts)
        {
            await context.DisposeAsync();
        }

        foreach (var client in _clients)
        {
            client.Dispose();
        }
    }

    private static async Task AddMoneyLineAsync(IPage page, string buttonSelector, string amount)
    {
        await page.ClickAsync(buttonSelector);
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        await page.FillAsync(".cp-panel [data-cp-field='amountToman'] input", amount);
        await page.ClickAsync(".cp-panel [data-cp='primary']");
        await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
    }
}
