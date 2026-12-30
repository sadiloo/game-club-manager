using GameClub.Server.Data;
using GameClub.Server.Kiosk;
using GameClub.Server.Time;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GameClub.Server.Tests;

public sealed class KioskLastSeenConnectivityTests
{
    [Fact]
    public void is_connected_false_when_last_seen_before_process_start_even_within_15s()
    {
        var start = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
        var lastSeen = start.AddSeconds(-5);
        var now = start.AddSeconds(3);
        Assert.False(KioskLastSeenConnectivity.IsConnected(lastSeen, now, start));
    }

    [Fact]
    public void is_connected_true_when_last_seen_at_or_after_start_and_within_15s()
    {
        var start = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
        Assert.True(KioskLastSeenConnectivity.IsConnected(start.AddSeconds(1), start.AddSeconds(10), start));
        // M-02 boundary: seen == now−15 s and ≥ start → connected (requires now−15 ≥ start).
        var now = start.AddSeconds(60);
        Assert.True(KioskLastSeenConnectivity.IsConnected(now.AddSeconds(-15), now, start));
    }

    [Fact]
    public void is_connected_false_when_last_seen_older_than_15s_even_after_start()
    {
        var start = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
        var now = start.AddSeconds(60);
        Assert.False(KioskLastSeenConnectivity.IsConnected(now.AddSeconds(-15.001), now, start));
        Assert.True(KioskLastSeenConnectivity.IsConnected(now.AddSeconds(-15), now, start));
    }

    [Fact]
    public void effective_last_contact_null_when_before_process_start()
    {
        var start = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
        Assert.Null(KioskLastSeenConnectivity.EffectiveLastContactUtc(start.AddSeconds(-1), start));
        Assert.Equal(start.AddSeconds(2), KioskLastSeenConnectivity.EffectiveLastContactUtc(start.AddSeconds(2), start));
    }

    [Fact]
    public void process_start_clock_captures_once_not_per_read()
    {
        var clock = new TestMutableClock(new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero));
        var startClock = new KioskServerProcessStartClock(clock);
        var t0 = startClock.ProcessStartedUtc;
        clock.SetUtc(clock.UtcNow.AddSeconds(60));
        Assert.Equal(t0, startClock.ProcessStartedUtc);

        var lastSeen = t0.AddSeconds(50);
        var now = t0.AddSeconds(55);
        Assert.True(KioskLastSeenConnectivity.IsConnected(lastSeen, now, startClock.ProcessStartedUtc));
    }

    /// <summary>
    /// M-04: exercises <see cref="ServerApplication"/> DI registration without replacing
    /// <see cref="IKioskServerProcessStartClock"/> (only <see cref="IClock"/> is faked).
    /// </summary>
    [Fact]
    public void m04_server_application_registers_process_start_clock_as_singleton()
    {
        var fakeClock = new TestMutableClock(new DateTimeOffset(2026, 12, 20, 15, 0, 0, TimeSpan.Zero));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Development",
        });
        ServerApplication.ConfigureBuilder(builder);
        // RunAsync normally registers AppDbContext; stub it so Build() validates without Postgres.
        builder.Services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql("Host=127.0.0.1;Database=gameclub_test_m04_di_unused;Username=x;Password=x"));
        builder.Services.RemoveAll<IClock>();
        builder.Services.AddSingleton<IClock>(fakeClock);

        using var app = builder.Build();

        IKioskServerProcessStartClock clock1;
        DateTime started1;
        using (var scope1 = app.Services.CreateScope())
        {
            clock1 = scope1.ServiceProvider.GetRequiredService<IKioskServerProcessStartClock>();
            started1 = clock1.ProcessStartedUtc;
            Assert.Equal(fakeClock.UtcNow.UtcDateTime, started1);
        }

        fakeClock.SetUtc(fakeClock.UtcNow.AddSeconds(60));

        using (var scope2 = app.Services.CreateScope())
        {
            var clock2 = scope2.ServiceProvider.GetRequiredService<IKioskServerProcessStartClock>();
            Assert.True(ReferenceEquals(clock1, clock2));
            Assert.Equal(started1, clock2.ProcessStartedUtc);
        }
    }
}
