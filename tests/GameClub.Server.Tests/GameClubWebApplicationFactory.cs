using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Kiosk;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using GameClub.Server.Testing;
using GameClub.Server.Time;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Net;

namespace GameClub.Server.Tests;

public class GameClubWebApplicationFactory : WebApplicationFactory<Program>
{
    private bool _dropGeneratedDatabaseOnDispose;
    private string? _generatedDatabaseName;
    public TestMutableClock Clock { get; } = new(DateTimeOffset.UtcNow);

    /// <summary>When set, registers harness PC special-band times on the test host only.</summary>
    public PcSpecialBandHarnessOptions? HarnessPcSpecialBand { get; set; }

    /// <summary>When set, all requests appear to come from this remote address (loopback tests).</summary>
    public IPAddress? SimulatedRemoteIpAddress { get; set; }

    /// <summary>Overrides the PostgreSQL connection string for this host only.</summary>
    public string? ConnectionStringOverride { get; set; }

    /// <summary>
    /// When set, copies GAMECLUB_* host/user but uses a unique database name so EnsureDeleted cannot drop the CI live DB.
    /// </summary>
    public bool IsolateDatabaseFromEnvironment { get; set; }

    /// <summary>Makes <c>SELECT 1</c> fail so GET /api/local/server-status returns dbOk=false.</summary>
    public bool FailSelectOneProbe { get; set; }

    /// <summary>
    /// When false (default), the test host does not run periodic dead-PC sweeps.
    /// Enable only in tests that assert on the hosted background timer.
    /// </summary>
    public bool DeadPcBackgroundSweepEnabled { get; set; }

    public string ConnectionString { get; private set; } = "";

    public TestLogCollector LogCollector { get; } = new();

    /// <summary>When true, KioskLeaseService emits LEASE_BUILD diagnostic lines (test harness only).</summary>
    public bool KioskLeaseBuildTrace { get; set; }

    /// <summary>When set, <see cref="SaveTitleSecondSaveFaultInterceptor"/> faults the second SaveChanges in the request.</summary>
    internal SaveTitleSaveFaultGate? SaveTitleSaveFaultGate { get; set; }

    internal KioskProfileInsertRaceGate? ProfileInsertRaceGate { get; set; }

    internal KioskLoginStallGate? LoginStallGate { get; set; }

    public HttpClient CreateClientWithKey()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyMiddleware.HeaderName, "dev-key");
        return client;
    }

    public async Task<HttpClient> CreateOperatorClientAsync(string username = "operator", string pin = "1111")
    {
        var client = CreateClient();
        var login = await client.PostAsJsonAsync("/api/operator/auth/login", new { username, pin });
        login.EnsureSuccessStatusCode();
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (ConnectionStringOverride is not null)
        {
            ConnectionString = ConnectionStringOverride;
        }
        else
        {
            var configured = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE")
                ?? Environment.GetEnvironmentVariable("GAMECLUB_DATABASE");
            if (!string.IsNullOrWhiteSpace(configured) && IsolateDatabaseFromEnvironment)
            {
                var npg = new NpgsqlConnectionStringBuilder(configured);
                _generatedDatabaseName = $"gameclub_test_wiki_{Guid.NewGuid():N}";
                npg.Database = _generatedDatabaseName;
                _dropGeneratedDatabaseOnDispose = true;
                ConnectionString = npg.ConnectionString;
            }
            else if (!string.IsNullOrWhiteSpace(configured))
            {
                ConnectionString = configured;
            }
            else
            {
                _generatedDatabaseName = $"gameclub_test_pr51r3_{Guid.NewGuid():N}";
                _dropGeneratedDatabaseOnDispose = true;
                ConnectionString =
                    $"Host=localhost;Database={_generatedDatabaseName};Username=gameclub;Password=gameclub";
            }
        }

        Environment.SetEnvironmentVariable("GAMECLUB_DATABASE", ConnectionString);
        Environment.SetEnvironmentVariable("GAMECLUB_API_KEY", "dev-key");
        Environment.SetEnvironmentVariable("DeadPc__SweepIntervalSeconds", "1");

        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting($"{DeadPcSweepOptions.SectionName}:SweepIntervalSeconds", "1");
        builder.UseSetting("OperatorSessionSecret", "test-operator-secret");
        if (KioskLeaseBuildTrace)
        {
            builder.UseSetting($"{KioskOptions.SectionName}:LeaseBuildTrace", "true");
        }

        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IStartupFilter, UnhandledExceptionTestStartupFilter>();
            if (HarnessPcSpecialBand is { Enabled: true } band)
            {
                services.Configure<PcSpecialBandHarnessOptions>(options =>
                {
                    options.Enabled = true;
                    options.PcNormalStart = band.PcNormalStart;
                    options.PcNormalEnd = band.PcNormalEnd;
                    options.PcVipStart = band.PcVipStart;
                    options.PcVipEnd = band.PcVipEnd;
                });
            }
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
            services.AddSingleton(_ => this);
            services.AddSingleton(LogCollector);
            services.AddSingleton<ILoggerProvider, TestLogCollectorProvider>();
            services.AddSingleton<IStartupFilter, KioskLoginStallStartupFilter>();
            services.RemoveAll<IHostedService>();
            services.AddHostedService<TestDeadPcSweepBackgroundService>();
            SaveTitleSecondSaveFaultInjectionRegistration.Register(services);
            KioskProfileInsertRaceInjectionRegistration.Register(services);
            if (SimulatedRemoteIpAddress is not null)
            {
                services.AddSingleton<IStartupFilter>(new NonLoopbackRemoteIpStartupFilter(SimulatedRemoteIpAddress));
            }
        });

        if (FailSelectOneProbe)
        {
            builder.ConfigureTestServices(services =>
            {
                services.TryAddSingleton<SelectOneFaultInterceptor>();
                services.TryAddEnumerable(
                    ServiceDescriptor.Singleton<IDbContextOptionsConfiguration<AppDbContext>, SelectOneFaultDbContextOptions>());
            });
        }
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options;
        using (var bootstrap = new AppDbContext(options))
        {
            bootstrap.Database.EnsureDeleted();
        }

        var host = base.CreateHost(builder);
        SeedDatabase(host);
        return host;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _dropGeneratedDatabaseOnDispose && !string.IsNullOrWhiteSpace(_generatedDatabaseName))
        {
            try
            {
                var admin = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "postgres" }.ConnectionString;
                using var conn = new NpgsqlConnection(admin);
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"DROP DATABASE IF EXISTS \"{_generatedDatabaseName}\" WITH (FORCE)";
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"TEST_DB_DROP_FAILED {_generatedDatabaseName} {ex.Message}");
            }
        }

        base.Dispose(disposing);
    }

    private static void SeedDatabase(IHost host)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.Migrate();
        DatabaseSeed.EnsureAsync(db).GetAwaiter().GetResult();
        Program.ApplyAuditImmutabilityAsync(db).GetAwaiter().GetResult();
    }
}

internal static class S3TestHelpers
{
    public const string TruncateSql = """
        TRUNCATE wallet_topup_corrections, invoice_member_effects, loyalty_hour_ledger, wallet_ledger, pending_wallet_topups, customer_members, branch_member_settings, branch_cafe_settings, close_records, shifts, invoice_catalog_lines, open_sale_lines, open_sales, catalog_items, catalog_categories RESTART IDENTITY CASCADE;
        TRUNCATE kiosk_heartbeats, kiosk_devices, kiosk_pairing_codes, kiosk_lease_signing_keys, customer_credentials, game_catalog_entries, game_catalog_categories, station_kiosk_profiles RESTART IDENTITY CASCADE;
        TRUNCATE game_rate_lines, game_titles RESTART IDENTITY CASCADE;
        DO $truncate$
        BEGIN
          IF to_regclass('public.station_internet_state') IS NOT NULL THEN
            EXECUTE 'TRUNCATE station_internet_state RESTART IDENTITY CASCADE';
          END IF;
        END
        $truncate$;
        TRUNCATE session_commands, rejected_card_to_card, payment_lines, pending_bills, audit_log, checkpoints, pause_intervals, play_segments, invoices, sessions, customers, rate_card_snapshot, stations, destination_cards RESTART IDENTITY CASCADE;
        TRUNCATE operator_users RESTART IDENTITY CASCADE;
        SELECT setval('invoice_number_seq', 1, false);
        UPDATE invoice_number_sequence SET "NextNumber" = 1;
        DELETE FROM rate_lines WHERE "GroupId" IN ('pc-normal', 'pc-vip') AND "PlayMode" = 'Offline';
        UPDATE rate_lines SET "HourlyToman" = 80000
          WHERE "GroupId" = 'pc-normal' AND "IsSpecialBand" = false AND "PlayMode" = 'Online' AND "PlayerCount" IS NULL;
        UPDATE rate_lines SET "HourlyToman" = 100000
          WHERE "GroupId" = 'pc-normal' AND "IsSpecialBand" = true AND "PlayMode" = 'Online' AND "PlayerCount" IS NULL;
        UPDATE rate_lines SET "HourlyToman" = 110000
          WHERE "GroupId" = 'pc-vip' AND "IsSpecialBand" = false AND "PlayMode" = 'Online' AND "PlayerCount" IS NULL;
        UPDATE rate_lines SET "HourlyToman" = 130000
          WHERE "GroupId" = 'pc-vip' AND "IsSpecialBand" = true AND "PlayMode" = 'Online' AND "PlayerCount" IS NULL;
        """;

    public static async Task ResetAsync(GameClubWebApplicationFactory factory)
    {
        factory.DeadPcBackgroundSweepEnabled = false;
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync(TruncateSql);
        await DatabaseSeed.EnsureAsync(db);
        await ResetBranchRoundingDefaultsAsync(db);
        await EnsureCatalogCategoryTwoForTestsAsync(db);
        await EnsureOwnerUserForTestsAsync(db);
    }

    private static async Task ResetBranchRoundingDefaultsAsync(AppDbContext db)
    {
        var rounding = await db.BranchRounding.SingleAsync();
        rounding.RoundingEnabled = true;
        rounding.StepToman = 5_000;
        rounding.Direction = "Up";
        rounding.ApplyToWallet = true;
        rounding.WalletMinBillToman = 5_000;
        rounding.AllowWalletShortBalanceDebt = true;
        await db.SaveChangesAsync();
    }

    /// <summary>Test fixture only — Owner role for brief correction_exceeds_balance checks.</summary>
    private static async Task EnsureOwnerUserForTestsAsync(AppDbContext db)
    {
        if (await db.OperatorUsers.AnyAsync(u => u.Username == "owner"))
        {
            return;
        }

        try
        {
            var owner = new OperatorUserEntity { Id = Guid.NewGuid(), Username = "owner", Role = UserRole.Owner };
            owner.PinHash = OperatorAuthService.HashPin(owner, "5678");
            db.OperatorUsers.Add(owner);
            await db.SaveChangesAsync();
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException ex)
            when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
        }
    }

    /// <summary>Test fixture only — category id 2 for operator catalog PUT (freeze PC-5 / case 8).</summary>
    private static async Task EnsureCatalogCategoryTwoForTestsAsync(AppDbContext db)
    {
        if (await db.GameCatalogCategories.AnyAsync(c => c.Id == 2))
        {
            return;
        }

        db.GameCatalogCategories.Add(new GameCatalogCategoryEntity { Id = 2, Name = "اختصاصی", SortOrder = 2 });
        await db.SaveChangesAsync();
    }

    public static async Task FinishPcPaymentAsync(GameClubWebApplicationFactory factory, Guid sessionId, long amountToman)
    {
        var op = await factory.CreateOperatorClientAsync();
        await ConfirmCashAsync(op, sessionId, amountToman);
    }

    public static async Task EnableShiftsAsync(HttpClient manager, bool enabled = true)
    {
        var response = await manager.PutAsJsonAsync("/api/operator/shift/settings", new { shiftsEnabled = enabled });
        response.EnsureSuccessStatusCode();
    }

    public static async Task OpenShiftAsync(HttpClient op, long openingFloatToman = 0)
    {
        var response = await op.PostAsJsonAsync("/api/operator/shift/open", new { openingFloatToman = openingFloatToman });
        response.EnsureSuccessStatusCode();
    }

    public static async Task ConfirmCashAsync(HttpClient op, Guid sessionId, long amountToman)
    {
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Cash", amountToman = amountToman } } });
        response.EnsureSuccessStatusCode();
    }

    public static void AssertMoney(JsonElement body, long unrounded, long collectible)
    {
        Assert.Equal(unrounded, body.GetProperty("unroundedPayableToman").GetInt64());
        Assert.Equal(collectible, body.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(collectible - unrounded, body.GetProperty("roundingToman").GetInt64());
    }

    public static DateTimeOffset T(int y, int m, int d, int h, int min, int s = 0)
        => GameClub.Billing.TehranTime.At(y, m, d, h, min, s);

    public static async Task RegisterConsole(HttpClient client, HttpClient op, string id, int defaultPlayers = 1)
    {
        var response = await client.PostAsJsonAsync("/api/stations", new { id, name = id, groupId = GameClub.Billing.GameTimerReference.Ps5GroupId });
        response.EnsureSuccessStatusCode();
        await op.PatchAsJsonAsync($"/api/operator/stations/{id}/defaults", new { playerCount = defaultPlayers, mode = "Offline" });
    }

    public static async Task RegisterPc(HttpClient client, string id, string groupId)
    {
        var response = await client.PostAsJsonAsync("/api/stations", new { id, name = id, groupId });
        response.EnsureSuccessStatusCode();
    }

    public static async Task<Guid> StartSession(HttpClient client, string stationId, int playerCount = 1)
    {
        var response = await client.PostAsJsonAsync("/api/sessions", new { stationId, playerCount });
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("id").GetGuid();
    }

    public static Task CheckpointAsync(HttpClient client, Guid sessionId, DateTimeOffset at)
        => client.PostAsJsonAsync($"/api/sessions/{sessionId}/checkpoints", new { at });

    public static Task<HttpResponseMessage> TransferAsync(
        HttpClient op,
        Guid sessionId,
        string targetStationId,
        bool markSourceBroken = false,
        uint? expectedVersion = null,
        Guid? commandId = null)
        => op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/transfer",
            new
            {
                targetStationId,
                markSourceBroken,
                expectedVersion,
                commandId = commandId ?? Guid.NewGuid(),
            });
}

internal static class TestTimes
{
    public static DateTimeOffset T(int year, int month, int day, int hour, int minute, int second = 0)
        => GameClub.Billing.TehranTime.At(year, month, day, hour, minute, second);
}

internal static class HttpClientExtensions
{
    public static Task<HttpResponseMessage> PatchAsJsonAsync<T>(this HttpClient client, string url, T body)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, url)
        {
            Content = JsonContent.Create(body),
        };
        return client.SendAsync(request);
    }

    public static Task<HttpResponseMessage> PutAsJsonAsync<T>(this HttpClient client, string url, T body)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body) };
        return client.SendAsync(request);
    }
}
