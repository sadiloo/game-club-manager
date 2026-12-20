using GameClub.Server.Data;
using GameClub.Server.Time;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Kiosk;

public sealed class KioskDeviceAuthMiddleware(RequestDelegate next)
{
    public const string DeviceIdHeader = "X-Device-Id";
    public const string DeviceKeyHeader = "X-Device-Key";

    public async Task InvokeAsync(
        HttpContext context,
        AppDbContext db,
        IClock clock,
        IKioskServerProcessStartClock processStart)
    {
        if (!context.Request.Path.StartsWithSegments("/api/kiosk")
            && !context.Request.Path.StartsWithSegments("/hubs/kiosk"))
        {
            await next(context);
            return;
        }

        if (context.Request.Path.StartsWithSegments("/api/kiosk/pair")
            && HttpMethods.IsPost(context.Request.Method))
        {
            await next(context);
            return;
        }

        if (context.Request.Path.StartsWithSegments("/api/kiosk/setup"))
        {
            await next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue(DeviceIdHeader, out var deviceIdRaw)
            || !Guid.TryParse(deviceIdRaw, out var deviceId)
            || !context.Request.Headers.TryGetValue(DeviceKeyHeader, out var deviceKey))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { code = "device_auth", message = "Device credentials required." });
            return;
        }

        var hash = KioskCrypto.HashDeviceKey(deviceKey!);
        var device = await db.KioskDevices.AsNoTracking().FirstOrDefaultAsync(d => d.Id == deviceId && !d.IsRevoked);
        if (device is null || !string.Equals(device.DeviceKeyHash, hash, StringComparison.Ordinal))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { code = "device_auth", message = "Invalid device credentials." });
            return;
        }

        context.Items["KioskDeviceId"] = deviceId;
        context.Items["KioskStationId"] = device.StationId;

        var contactUtc = clock.UtcNow.UtcDateTime;
        var lastSeen = device.LastSeenUtc;
        var processStartedUtc = processStart.ProcessStartedUtc;
        if (lastSeen is null
            || (contactUtc - lastSeen.Value).TotalSeconds >= 30
            || lastSeen.Value < processStartedUtc)
        {
            await db.KioskDevices
                .Where(d => d.Id == deviceId)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.LastSeenUtc, contactUtc));
        }

        await next(context);
    }
}
