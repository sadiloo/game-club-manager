using System.Text;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace GameClub.Server.Tests;

/// <summary>S51-02 middleware behavioural/response tests (DefaultHttpContext; no DB host required).</summary>
public sealed class S51_02_ApiExceptionMiddlewareTests
{
    private const string Fallback = "کار انجام نشد. دوباره تلاش کنید.";
    private const string EnglishLeak = "ENGLISH_BILLING_INTERNAL_DETAIL_DO_NOT_LEAK";

    [Theory]
    [MemberData(nameof(BillingCodes))]
    public async Task billing_exception_on_operator_returns_400_catalog_persian_never_ex_message(
        string code,
        string expectedMessage)
    {
        var collector = new TestLogCollector();
        var middleware = CreateMiddleware(
            _ => throw new BillingException(code, EnglishLeak),
            collector);

        var ctx = OperatorContext("/api/operator/members/settings/level-ladder");
        await middleware.InvokeAsync(ctx);

        Assert.Equal(StatusCodes.Status400BadRequest, ctx.Response.StatusCode);
        var root = await ReadJsonAsync(ctx);
        Assert.Equal(code, root.GetProperty("code").GetString());
        Assert.Equal(code, root.GetProperty("error").GetString());
        Assert.Equal(expectedMessage, root.GetProperty("message").GetString());
        Assert.DoesNotContain(EnglishLeak, root.GetProperty("message").GetString()!);
        Assert.DoesNotContain(EnglishLeak, await ReadRawAsync(ctx));
    }

    public static IEnumerable<object[]> BillingCodes()
    {
        foreach (var code in new[]
                 {
                     BillingErrors.InvalidTariff,
                     BillingErrors.TariffNotFound,
                     BillingErrors.InvalidMoney,
                     BillingErrors.InvalidTime,
                     BillingErrors.InvalidDate,
                     BillingErrors.InvalidSession,
                     BillingErrors.PcPause,
                     BillingErrors.InvalidAccount,
                     BillingErrors.InvalidPayment,
                     BillingErrors.InvalidInvoice,
                     BillingErrors.InvalidPolicy,
                     BillingErrors.InvalidLevel,
                     BillingErrors.InvalidTopUp,
                     BillingErrors.NotEligible,
                     BillingErrors.OutsideWindow,
                 })
        {
            yield return new object[] { code, BillingExceptionUserMessages.ForCode(code) };
        }
    }

    [Fact]
    public async Task request_aborted_operation_canceled_is_rethrown_without_error_log_or_500()
    {
        var collector = new TestLogCollector();
        var middleware = CreateMiddleware(_ => throw new OperationCanceledException("aborted"), collector);
        var ctx = OperatorContext("/api/operator/probe");
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        ctx.RequestAborted = cts.Token;

        await Assert.ThrowsAsync<OperationCanceledException>(() => middleware.InvokeAsync(ctx));

        Assert.DoesNotContain(collector.Entries, e => e.Level == LogLevel.Error);
        Assert.NotEqual(StatusCodes.Status500InternalServerError, ctx.Response.StatusCode);
    }

    [Fact]
    public async Task unhandled_exception_returns_500_internal_error_generic_persian_no_leak()
    {
        var collector = new TestLogCollector();
        const string secret = "diagnostic fault stack leak";
        var middleware = CreateMiddleware(_ => throw new InvalidOperationException(secret), collector);
        var ctx = OperatorContext("/api/operator/_test/unhandled");

        await middleware.InvokeAsync(ctx);

        Assert.Equal(StatusCodes.Status500InternalServerError, ctx.Response.StatusCode);
        Assert.Equal("application/json", ctx.Response.ContentType);
        var raw = await ReadRawAsync(ctx);
        Assert.DoesNotContain(secret, raw, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("stack", raw, StringComparison.OrdinalIgnoreCase);
        var root = JsonDocument.Parse(raw).RootElement;
        Assert.Equal("internal_error", root.GetProperty("code").GetString());
        Assert.Equal("internal_error", root.GetProperty("error").GetString());
        Assert.Equal(Fallback, root.GetProperty("message").GetString());
        Assert.Contains(collector.Entries, e => e.Level == LogLevel.Error && e.Exception is not null);
    }

    [Fact]
    public async Task operator_api_exception_json_keeps_error_key()
    {
        var middleware = CreateMiddleware(
            _ => throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "ENGLISH_FORBIDDEN"),
            new TestLogCollector());
        var ctx = OperatorContext("/api/operator/reports/x");
        await middleware.InvokeAsync(ctx);

        var root = await ReadJsonAsync(ctx);
        Assert.True(root.TryGetProperty("error", out var err));
        Assert.Equal("forbidden", err.GetString());
        Assert.Equal("forbidden", root.GetProperty("code").GetString());
        Assert.Equal(BillingExceptionUserMessages.ForCode("forbidden"), root.GetProperty("message").GetString());
        Assert.Equal("application/json", ctx.Response.ContentType);
        Assert.DoesNotContain("problem+json", ctx.Response.ContentType ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task operator_auth_api_exception_message_not_remapped_by_catalog()
    {
        const string authMessage = "Invalid username or PIN.";
        var middleware = CreateMiddleware(
            _ => throw new ApiException(StatusCodes.Status401Unauthorized, "invalid_login", authMessage),
            new TestLogCollector());
        var ctx = OperatorContext("/api/operator/auth/login");
        await middleware.InvokeAsync(ctx);

        Assert.Equal(StatusCodes.Status401Unauthorized, ctx.Response.StatusCode);
        var root = await ReadJsonAsync(ctx);
        Assert.Equal("invalid_login", root.GetProperty("code").GetString());
        Assert.Equal("invalid_login", root.GetProperty("error").GetString());
        Assert.Equal(authMessage, root.GetProperty("message").GetString());
        Assert.NotEqual(authMessage, BillingExceptionUserMessages.ForCode("invalid_login"));
    }

    [Theory]
    [InlineData(PostgresErrors.ActiveSessionIndexName, "station_busy")]
    [InlineData(PostgresErrors.OpenPauseIndexName, "already_paused")]
    [InlineData("IX_invoices_SessionId", "closed")]
    public async Task dbupdate_conflict_returns_409_catalog_persian(string constraint, string code)
    {
        var middleware = CreateMiddleware(
            _ => throw WrapUnique(constraint),
            new TestLogCollector());
        var ctx = OperatorContext("/api/operator/sessions/x");
        await middleware.InvokeAsync(ctx);

        Assert.Equal(StatusCodes.Status409Conflict, ctx.Response.StatusCode);
        var root = await ReadJsonAsync(ctx);
        Assert.Equal(code, root.GetProperty("code").GetString());
        Assert.Equal(code, root.GetProperty("error").GetString());
        Assert.Equal(BillingExceptionUserMessages.ForCode(code), root.GetProperty("message").GetString());
        Assert.Matches(@"[\u0600-\u06FF]", root.GetProperty("message").GetString()!);
        Assert.DoesNotContain("Station already", root.GetProperty("message").GetString()!, StringComparison.Ordinal);
        Assert.DoesNotContain("Session is already", root.GetProperty("message").GetString()!, StringComparison.Ordinal);
        Assert.DoesNotContain("Session is closed", root.GetProperty("message").GetString()!, StringComparison.Ordinal);
    }

    /// <summary>
    /// Money-slice-later codes must keep thrown message (not catalog, not approved-later text).
    /// </summary>
    [Theory]
    [MemberData(nameof(MoneySliceLaterCases))]
    public async Task money_slice_later_api_exception_keeps_thrown_message(
        string code,
        int status,
        string thrownMessage,
        string oldCatalogSentence,
        string approvedLaterSentence)
    {
        var middleware = CreateMiddleware(
            _ => throw new ApiException(status, code, thrownMessage),
            new TestLogCollector());
        var ctx = OperatorContext("/api/operator/sessions/demo/bill");
        await middleware.InvokeAsync(ctx);

        Assert.Equal(status, ctx.Response.StatusCode);
        var root = await ReadJsonAsync(ctx);
        Assert.Equal(code, root.GetProperty("code").GetString());
        Assert.Equal(code, root.GetProperty("error").GetString());
        Assert.Equal(thrownMessage, root.GetProperty("message").GetString());
        Assert.NotEqual(oldCatalogSentence, root.GetProperty("message").GetString());
        Assert.NotEqual(approvedLaterSentence, root.GetProperty("message").GetString());
        Assert.NotEqual(Fallback, root.GetProperty("message").GetString());
    }

    [Theory]
    [MemberData(nameof(MoneySliceLaterCases))]
    public async Task money_slice_later_billing_exception_keeps_thrown_message(
        string code,
        int status,
        string thrownMessage,
        string oldCatalogSentence,
        string approvedLaterSentence)
    {
        _ = status; // BillingException path is always 400
        var middleware = CreateMiddleware(
            _ => throw new BillingException(code, thrownMessage),
            new TestLogCollector());
        var ctx = OperatorContext("/api/operator/sessions/demo/bill");
        await middleware.InvokeAsync(ctx);

        Assert.Equal(StatusCodes.Status400BadRequest, ctx.Response.StatusCode);
        var root = await ReadJsonAsync(ctx);
        Assert.Equal(code, root.GetProperty("code").GetString());
        Assert.Equal(code, root.GetProperty("error").GetString());
        Assert.Equal(thrownMessage, root.GetProperty("message").GetString());
        Assert.NotEqual(oldCatalogSentence, root.GetProperty("message").GetString());
        Assert.NotEqual(approvedLaterSentence, root.GetProperty("message").GetString());
        Assert.NotEqual(Fallback, root.GetProperty("message").GetString());
    }

    public static IEnumerable<object[]> MoneySliceLaterCases()
    {
        // code, status, thrown (main today), old catalog (PR #51), approved later (Ui/Ux table)
        yield return new object[]
        {
            "payment_invalid", 400, "At least one positive payment line is required.",
            "جمع پرداخت غیرنقدی از مبلغ قابل پرداخت بیشتر است.",
            "مبلغ‌های پرداخت درست نیست. مبلغ‌ها و روش پرداخت را بررسی کنید.",
        };
        yield return new object[]
        {
            "wallet_requires_member", 400, "Wallet payment requires a linked member.",
            "پرداخت کیف پول به عضو پیوسته نیاز دارد.",
            "برای پرداخت با کیف پول، اول عضو را انتخاب کنید.",
        };
        yield return new object[]
        {
            "invalid_amount", 400, "Prepaid amount must be positive.",
            "مبلغ رزرو باید مثبت باشد.",
            "مبلغ باید بیشتر از صفر باشد.",
        };
        yield return new object[]
        {
            "prepaid_exists", 409, "Session already has prepaid booking.",
            "برای این جلسه رزرو ثبت شده است.",
            "این جلسه از قبل رزرو دارد.",
        };
        yield return new object[]
        {
            "below_minimum", 400, "Amount is below the tariff minimum play time.",
            "مبلغ کمتر از حداقل زمان بازی تعرفه است.",
            "این مبلغ از حداقل زمان بازی تعرفه کمتر است.",
        };
        yield return new object[]
        {
            "invalid_minutes", 400, "Prepaid minutes must be positive.",
            "دقیقهٔ رزرو باید مثبت باشد.",
            "دقیقه باید بیشتر از صفر باشد.",
        };
    }

    [Theory]
    [MemberData(nameof(SweepCodes))]
    public async Task operator_api_exception_uses_catalog_keeps_status_and_code(string code, int status, string english)
    {
        var middleware = CreateMiddleware(
            _ => throw new ApiException(status, code, english),
            new TestLogCollector());
        var ctx = OperatorContext("/api/operator/sessions/demo");
        await middleware.InvokeAsync(ctx);

        Assert.Equal(status, ctx.Response.StatusCode);
        var root = await ReadJsonAsync(ctx);
        Assert.Equal(code, root.GetProperty("code").GetString());
        Assert.Equal(code, root.GetProperty("error").GetString());
        var expected = BillingExceptionUserMessages.ForCode(code);
        Assert.Equal(expected, root.GetProperty("message").GetString());
        Assert.NotEqual(english, root.GetProperty("message").GetString());
        Assert.Matches(@"[\u0600-\u06FF]", root.GetProperty("message").GetString()!);
    }

    public static IEnumerable<object[]> SweepCodes()
    {
        // In-scope sweep list (non-Kiosk ApiException codes minus auth-only and money-slice-later).
        var money = new HashSet<string>(StringComparer.Ordinal)
        {
            "payment_invalid", "wallet_requires_member", "invalid_amount",
            "prepaid_exists", "below_minimum", "invalid_minutes",
        };
        var auth = new HashSet<string>(StringComparer.Ordinal) { "invalid_login", "login_locked" };
        var root = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "GameClub.Server"));
        var codes = new SortedSet<string>(StringComparer.Ordinal);
        var codePat = new System.Text.RegularExpressions.Regex(
            @"(?:throw\s+)?new ApiException\(\s*[^,\n]+,\s*""([^""]+)""\s*,",
            System.Text.RegularExpressions.RegexOptions.Multiline);
        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (rel.StartsWith("Kiosk/", StringComparison.Ordinal))
            {
                continue;
            }

            var text = File.ReadAllText(file);
            foreach (System.Text.RegularExpressions.Match m in codePat.Matches(text))
            {
                codes.Add(m.Groups[1].Value);
            }
        }

        foreach (var code in codes)
        {
            if (money.Contains(code) || auth.Contains(code))
            {
                continue;
            }

            // Stable non-auth status for mapping asserts; middleware must preserve whatever status is thrown.
            var status = code is "not_found" or "game_tariff_not_found"
                ? StatusCodes.Status404NotFound
                : code is "forbidden" or "self_unlock_forbidden" or "unauthorized" or "auth"
                    ? StatusCodes.Status403Forbidden
                    : StatusCodes.Status400BadRequest;
            if (code is "station_busy" or "already_paused" or "closed" or "session_busy" or "stale_version"
                or "awaiting_payment" or "inactive" or "shift_open" or "no_open_shift")
            {
                status = StatusCodes.Status409Conflict;
            }

            yield return new object[] { code, status, "ENGLISH_SWEEP_" + code };
        }
    }

    private static ApiExceptionMiddleware CreateMiddleware(RequestDelegate next, TestLogCollector collector)
    {
        using var factory = LoggerFactory.Create(b => b.AddProvider(new TestLogCollectorProvider(collector)));
        var logger = factory.CreateLogger<ApiExceptionMiddleware>();
        return new ApiExceptionMiddleware(next, logger);
    }

    private static DefaultHttpContext OperatorContext(string path)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "GET";
        ctx.Request.Path = path;
        ctx.Response.Body = new MemoryStream();
        return ctx;
    }

    private static async Task<string> ReadRawAsync(HttpContext ctx)
    {
        ctx.Response.Body.Position = 0;
        using var reader = new StreamReader(ctx.Response.Body, Encoding.UTF8, leaveOpen: true);
        return await reader.ReadToEndAsync();
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpContext ctx)
    {
        var raw = await ReadRawAsync(ctx);
        return JsonDocument.Parse(raw).RootElement.Clone();
    }

    private static DbUpdateException WrapUnique(string constraintName)
    {
        var pg = new PostgresException(
            messageText: "test fault",
            severity: "ERROR",
            invariantSeverity: "ERROR",
            sqlState: PostgresErrorCodes.UniqueViolation,
            constraintName: constraintName);
        return new DbUpdateException("injected postgres fault", pg);
    }
}

internal sealed class TestLogCollector
{
    public List<TestLogEntry> Entries { get; } = new();
}

internal sealed record TestLogEntry(LogLevel Level, string Category, string Message, Exception? Exception);

internal sealed class TestLogCollectorProvider(TestLogCollector collector) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new TestLogger(categoryName, collector);

    public void Dispose()
    {
    }

    private sealed class TestLogger(string category, TestLogCollector collector) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            collector.Entries.Add(new TestLogEntry(logLevel, category, formatter(state, exception), exception));
        }
    }
}
