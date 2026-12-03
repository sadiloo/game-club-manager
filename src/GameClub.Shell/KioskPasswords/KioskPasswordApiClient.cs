using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GameClub.Shell.KioskPasswords;

public sealed class KioskPasswordApiClient : IDisposable
{
    private HttpClientHandler? _handler;
    private HttpClient _http;

    public KioskPasswordApiClient()
        : this(KioskPasswordSeams.CreateHttpHandlerForTests?.Invoke())
    {
    }

    public KioskPasswordApiClient(HttpMessageHandler? handler)
    {
        if (handler is null)
        {
            _handler = new HttpClientHandler { UseCookies = true, CookieContainer = new System.Net.CookieContainer() };
            _http = CreateClient(_handler);
            return;
        }

        if (handler is HttpClientHandler named)
        {
            _handler = named;
        }

        _http = CreateClient(handler);
    }

    private static HttpClient CreateClient(HttpMessageHandler handler)
        => new(handler, disposeHandler: false) { BaseAddress = new Uri("http://127.0.0.1:5000/") };

    internal int CookieCountForTests => _handler?.CookieContainer.Count ?? 0;

    public void DiscardCookie()
    {
        if (_handler is not null)
        {
            _handler.CookieContainer = new System.Net.CookieContainer();
        }
    }

    public void RecreateHttpClient()
    {
        _http.Dispose();
        _handler?.Dispose();
        _handler = new HttpClientHandler { UseCookies = true, CookieContainer = new System.Net.CookieContainer() };
        _http = CreateClient(_handler);
    }

    public async Task<HttpResponseMessage> PostLoginAsync(string username, string pin, CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(new { username, pin });
        return await _http.PostAsync(
            "api/operator/auth/login",
            new StringContent(body, Encoding.UTF8, "application/json"),
            ct);
    }

    public async Task<HttpResponseMessage> GetCredentialsAsync(CancellationToken ct)
        => await _http.GetAsync("api/operator/kiosk-credentials", ct);

    public async Task<HttpResponseMessage> PutCredentialAsync(string rolePath, string jsonBody, CancellationToken ct)
        => await _http.PutAsync(
            $"api/operator/kiosk-credentials/{rolePath}",
            new StringContent(jsonBody, Encoding.UTF8, "application/json"),
            ct);

    public void Dispose()
    {
        _http.Dispose();
        _handler?.Dispose();
    }
}