using GameClub.Billing;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GameClub.Server;

public sealed class ApiKeyMiddleware(RequestDelegate next, IConfiguration config)
{
    public const string HeaderName = "X-Api-Key";

    public async Task InvokeAsync(HttpContext context)
    {
        if (HttpMethods.IsOptions(context.Request.Method))
        {
            await next(context);
            return;
        }

        if (context.Request.Path.StartsWithSegments("/swagger")
            || context.Request.Path.StartsWithSegments("/operator")
            || context.Request.Path.StartsWithSegments("/api/operator/auth/login")
            || context.Request.Path.StartsWithSegments("/api/operator/auth/logout")
            || context.Request.Path.Equals("/api/operator/setup/status", StringComparison.OrdinalIgnoreCase)
            || context.Request.Path.Equals("/api/operator/setup", StringComparison.OrdinalIgnoreCase)
            || context.Request.Path.StartsWithSegments("/api/local")
            || context.Request.Path.StartsWithSegments("/api/kiosk")
            || context.Request.Path.StartsWithSegments("/hubs/kiosk"))
        {
            await next(context);
            return;
        }

        if (context.Request.Path.StartsWithSegments("/api/operator")
            && context.Items["OperatorAuthenticated"] is true)
        {
            await next(context);
            return;
        }

        if (context.Request.Path.StartsWithSegments("/hubs/operator")
            && context.Items["OperatorAuthenticated"] is true)
        {
            await next(context);
            return;
        }

        var expected = config["GAMECLUB_API_KEY"] ?? config["ApiKey"] ?? "dev-key";
        if (!context.Request.Headers.TryGetValue(HeaderName, out var provided) || provided != expected)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Unauthorized");
            return;
        }

        await next(context);
    }
}

public sealed class ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ApiException ex)
        {
            var message = MapOperatorMessage(context.Request.Path, ex.Code, ex.Message);
            await WriteJsonErrorAsync(context, ex.Status, ex.Code, message, ex.Extras);
        }
        catch (BillingException ex)
        {
            if (!IsOperatorApi(context.Request.Path) || IsOperatorAuth(context.Request.Path))
            {
                throw;
            }

            logger.LogWarning(
                "BillingException {BillingCode} on {Method} {Path}",
                ex.Code,
                context.Request.Method,
                context.Request.Path);
            var userMessage = IsMoneySliceLater(ex.Code)
                ? ex.Message
                : BillingExceptionUserMessages.ForCode(ex.Code);
            await WriteJsonErrorAsync(context, StatusCodes.Status400BadRequest, ex.Code, userMessage, null);
        }
        catch (DbUpdateException ex) when (PostgresErrors.IsActiveSessionUniqueViolation(ex))
        {
            await WriteConflictAsync(context, "station_busy");
        }
        catch (DbUpdateException ex) when (PostgresErrors.IsOpenPauseUniqueViolation(ex))
        {
            await WriteConflictAsync(context, "already_paused");
        }
        catch (DbUpdateException ex) when (PostgresErrors.IsInvoiceSessionUniqueViolation(ex))
        {
            await WriteConflictAsync(context, "closed");
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (IOException) when (context.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (BadHttpRequestException) when (context.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (context.Response.HasStarted)
            {
                throw;
            }

            logger.LogError(
                ex,
                "Unhandled exception processing {Method} {Path}",
                context.Request.Method,
                context.Request.Path);
            await WriteJsonErrorAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "internal_error",
                BillingExceptionUserMessages.Fallback,
                null);
        }
    }

    private static async Task WriteConflictAsync(HttpContext context, string code)
    {
        await WriteJsonErrorAsync(
            context,
            StatusCodes.Status409Conflict,
            code,
            BillingExceptionUserMessages.ForCode(code),
            null);
    }

    private static string MapOperatorMessage(PathString path, string code, string thrownMessage)
    {
        if (IsOperatorApi(path) && !IsOperatorAuth(path))
        {
            if (IsMoneySliceLater(code))
            {
                return thrownMessage;
            }

            return BillingExceptionUserMessages.ForCode(code);
        }

        return thrownMessage;
    }

    /// <summary>
    /// Money-slice-later codes keep thrown message this slice (not catalog / not approved-later copy).
    /// </summary>
    private static bool IsMoneySliceLater(string code)
        => code is "payment_invalid"
            or "wallet_requires_member"
            or "invalid_amount"
            or "prepaid_exists"
            or "below_minimum"
            or "invalid_minutes";

    private static bool IsOperatorApi(PathString path)
        => path.StartsWithSegments("/api/operator", StringComparison.OrdinalIgnoreCase);

    private static bool IsOperatorAuth(PathString path)
        => path.StartsWithSegments("/api/operator/auth", StringComparison.OrdinalIgnoreCase);

    private static async Task WriteJsonErrorAsync(
        HttpContext context,
        int status,
        string code,
        string message,
        IReadOnlyDictionary<string, object>? extras)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        var payload = new Dictionary<string, object?>
        {
            ["error"] = code,
            ["code"] = code,
            ["message"] = message,
        };
        if (extras is not null)
        {
            foreach (var (key, value) in extras)
            {
                payload[key] = value;
            }
        }

        if (status == StatusCodes.Status429TooManyRequests
            && extras is not null
            && extras.TryGetValue("retryAfterSeconds", out var retryObj)
            && retryObj is int retrySeconds
            && retrySeconds > 0)
        {
            context.Response.Headers.RetryAfter = retrySeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }
}
