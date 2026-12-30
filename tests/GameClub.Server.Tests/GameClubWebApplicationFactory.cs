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
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System.Net;

namespace GameClub.Server.Tests;

public class GameClubWebApplicationFactory : WebApplicationFactory<Program>
{
    private static int _nextFactoryId;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, GameClubWebApplicationFactory> LiveFactories = new();
    private static readonly object ProcessTemplateGate = new();
    private static string? ProcessLevelTemplateGameClubTestDatabase;
    private static bool ProcessLevelTemplateCaptured;

    private readonly int _factoryId = System.Threading.Interlocked.Increment(ref _nextFactoryId);
    private readonly GameClubPrefixedTestDatabase _ownedDatabase = new();
    private bool _hostStorageInitialized;
    private bool _removedFromLive;
    private bool _restoredGameClubTestDatabaseEnv;

    public GameClubWebApplicationFactory()
    {
        // Default MinValue so non-restart tests are never fenced by real wall-clock process start
        // (tests that need a restart fence set ProcessStartedUtc explicitly).
        ProcessStartClock = new MutableKioskServerProcessStartClock(DateTime.MinValue);
        LiveFactories[_factoryId] = this;
    }

    public TestMutableClock Clock { get; } = new(DateTimeOffset.UtcNow);

    /// <summary>Process-start fence for LastSeen connectivity (mutable for restart tests).</summary>
    public MutableKioskServerProcessStartClock ProcessStartClock { get; }

    /// <summary>When set, registers harness PC special-band times on the test host only.</summary>
    public PcSpecialBandHarnessOptions? HarnessPcSpecialBand { get; set; }

    /// <summary>When set, all requests appear to come from this remote address (loopback tests).</summary>
    public IPAddress? SimulatedRemoteIpAddress { get; set; }

    /// <summary>Overrides the PostgreSQL connection string for this host only.</summary>
    public string? ConnectionStringOverride { get; set; }

    /// <summary>Makes <c>SELECT 1</c> fail so GET /api/local/server-status returns dbOk=false.</summary>
    public bool FailSelectOneProbe { get; set; }

    /// <summary>
    /// When false (default), the test host does not run periodic dead-PC sweeps.
    /// Enable only in tests that assert on the hosted background timer.
    /// </summary>
    public bool DeadPcBackgroundSweepEnabled { get; set; }

    /// <summary>When true, bootstrap does not drop the database (B-8 restart parity).</summary>
    public bool PreserveDatabaseOnBootstrap { get; set; }

    public string ConnectionString { get; private set; } = "";

    /// <summary>
    /// When overridden by a prefixed-database fixture, supplies the connection string without mutating
    /// <c>GAMECLUB_TEST_DATABASE</c>.
    /// </summary>
    protected virtual string? DedicatedConnectionString => null;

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

    /// <summary>
    /// ADJ-1 helper: Manager cookie client from the most recent live factory (RegisterConsole defaults PATCH).
    /// </summary>
    internal static async Task<HttpClient> CreateLiveManagerClientAsync()
    {
        if (LiveFactories.IsEmpty)
        {
            throw new InvalidOperationException("No live GameClubWebApplicationFactory for RegisterConsole defaults PATCH.");
        }

        var factory = LiveFactories.OrderByDescending(kv => kv.Key).First().Value;
        return await factory.CreateOperatorClientAsync("manager", "1234");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var dedicated = DedicatedConnectionString;
        if (!string.IsNullOrWhiteSpace(ConnectionStringOverride))
        {
            ConnectionString = ConnectionStringOverride;
        }
        else if (!string.IsNullOrWhiteSpace(dedicated))
        {
            ConnectionString = dedicated;
        }
        else
        {
            ConnectionString = GameClubPrefixedTestDatabase.ResolveDedicatedConnectionStringOrCreate(_ownedDatabase);
        }

        GameClubPrefixedTestDatabase.EnsureConnectionAllowed(ConnectionString);
        // ServerApplication prefers GAMECLUB_TEST_DATABASE over ConnectionStrings:Default (src unchanged).
        // Point the env at the minted DB so the host and factory use the same database.
        // Capture the process-level admin/template first so Dispose can restore it — otherwise a late
        // Migrate/TestHost against the rewritten env recreates the dropped minted DB (CI leftover race).
        CaptureProcessLevelTemplateGameClubTestDatabase();
        Environment.SetEnvironmentVariable("GAMECLUB_TEST_DATABASE", ConnectionString);
        Environment.SetEnvironmentVariable("GAMECLUB_API_KEY", "dev-key");
        Environment.SetEnvironmentVariable("DeadPc__SweepIntervalSeconds", "1");

        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting($"{DeadPcSweepOptions.SectionName}:SweepIntervalSeconds", "1");
        builder.UseSetting("OperatorSessionSecret", "test-operator-secret");
        // Existing HTTP tests jump IClock by days; keep those sessions alive.
        // Expiry tests opt into the production 12h default or a short override.
        builder.UseSetting("OperatorSessionLifetime", "3650.00:00:00");
        if (KioskLeaseBuildTrace)
        {
            builder.UseSetting($"{KioskOptions.SectionName}:LeaseBuildTrace", "true");
        }

        builder.ConfigureServices(services =>
        {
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
            services.RemoveAll<IKioskServerProcessStartClock>();
            services.AddSingleton<IKioskServerProcessStartClock>(ProcessStartClock);
            services.AddSingleton(_ => this);
            services.AddSingleton<IStartupFilter, KioskLoginStallStartupFilter>();
            services.RemoveAll<IHostedService>();
            services.AddHostedService<TestDeadPcSweepBackgroundService>();
            SaveTitleSecondSaveFaultInjectionRegistration.Register(services);
            KioskProfileInsertRaceInjectionRegistration.Register(services);
            services.AddSingleton<IStartupFilter>(new MutableRemoteIpStartupFilter());
            services.AddSingleton<IncomeMonthDayBuildBarrierGate>();
            services.RemoveAll<IIncomeMonthDayTableBuildCoordinator>();
            services.AddSingleton<IIncomeMonthDayTableBuildCoordinator, IncomeMonthDayBuildBarrierCoordinator>();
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
        if (!_hostStorageInitialized)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options;
            if (!PreserveDatabaseOnBootstrap)
            {
                var dbName = new Npgsql.NpgsqlConnectionStringBuilder(ConnectionString).Database;
                TestDatabaseGuard.EnsureDeletableDatabaseName(dbName);
                using (var bootstrap = new AppDbContext(options))
                {
                    bootstrap.Database.EnsureDeleted();
                }
            }
        }

        var host = base.CreateHost(builder);
        if (!_hostStorageInitialized)
        {
            SeedDatabase(host);
            _hostStorageInitialized = true;
        }

        return host;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (!_removedFromLive)
            {
                LiveFactories.TryRemove(_factoryId, out _);
                _removedFromLive = true;
            }

            // Stop the host while the minted DB still exists (clean pool shutdown), restore the
            // process template env, then DROP. Dropping before base.Dispose left GAMECLUB_TEST_DATABASE
            // pointing at the dropped name; Migrator.Create (Exists → false) then recreated it —
            // the Kiosk OOP / LiveDatabaseMigration leftover race seen on ubuntu net10.
            try
            {
                base.Dispose(true);
            }
            finally
            {
                RestoreGameClubTestDatabaseEnvIfOwning();
                _ownedDatabase.Dispose();
            }

            return;
        }

        base.Dispose(false);
    }

    private static void CaptureProcessLevelTemplateGameClubTestDatabase()
    {
        lock (ProcessTemplateGate)
        {
            if (ProcessLevelTemplateCaptured)
            {
                return;
            }

            ProcessLevelTemplateCaptured = true;
            var raw = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
            if (string.IsNullOrWhiteSpace(raw))
            {
                ProcessLevelTemplateGameClubTestDatabase = raw;
                return;
            }

            try
            {
                var db = new Npgsql.NpgsqlConnectionStringBuilder(raw).Database;
                if (!GameClubPrefixedTestDatabase.IsMintedGameClubTestDatabaseName(db ?? ""))
                {
                    ProcessLevelTemplateGameClubTestDatabase = raw;
                    return;
                }

                // Env already rewrote to a minted DB (nested factory): keep host/port as admin template.
                var admin = new Npgsql.NpgsqlConnectionStringBuilder(raw) { Database = "postgres" };
                ProcessLevelTemplateGameClubTestDatabase = admin.ConnectionString;
            }
            catch (ArgumentException)
            {
                ProcessLevelTemplateGameClubTestDatabase = raw;
            }
        }
    }

    private void RestoreGameClubTestDatabaseEnvIfOwning()
    {
        if (_restoredGameClubTestDatabaseEnv)
        {
            return;
        }

        _restoredGameClubTestDatabaseEnv = true;
        if (string.IsNullOrEmpty(ConnectionString))
        {
            return;
        }

        var current = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        if (!string.Equals(current, ConnectionString, StringComparison.Ordinal))
        {
            // A newer factory owns the env rewrite; do not clobber it.
            return;
        }

        Environment.SetEnvironmentVariable(
            "GAMECLUB_TEST_DATABASE",
            ProcessLevelTemplateGameClubTestDatabase);
    }

    /// <summary>
    /// ADJ-3/ADJ-4: database name from the captured process-level template connection string, if any.
    /// Returns null when unset, unparsable, or Database=postgres (admin rewrite).
    /// </summary>
    internal static string? TryGetCapturedProcessLevelTemplateDatabaseName()
    {
        lock (ProcessTemplateGate)
        {
            if (string.IsNullOrWhiteSpace(ProcessLevelTemplateGameClubTestDatabase))
            {
                return null;
            }

            try
            {
                var db = new Npgsql.NpgsqlConnectionStringBuilder(ProcessLevelTemplateGameClubTestDatabase).Database;
                if (string.IsNullOrEmpty(db)
                    || string.Equals(db, "postgres", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                return db;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }

    /// <summary>Drops DBs for factories that tests constructed but never disposed (allow-list cleanup).</summary>
    internal static void DisposeLeakedFactoriesForSuiteTeardown()
    {
        // Snapshot: Dispose removes from LiveFactories mid-enumeration.
        foreach (var factory in LiveFactories.Values.ToArray())
        {
            try
            {
                factory.Dispose();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(
                    "test-db: leaked factory dispose failed: " + ex.GetType().Name + ": " + ex.Message);
            }
        }
    }

    /// <summary>True when a live (not yet disposed) factory still owns this minted database name.</summary>
    internal static bool IsDatabaseOwnedByLiveFactory(string databaseName)
    {
        if (string.IsNullOrEmpty(databaseName))
        {
            return false;
        }

        foreach (var factory in LiveFactories.Values)
        {
            if (string.IsNullOrEmpty(factory.ConnectionString))
            {
                continue;
            }

            try
            {
                var owned = new Npgsql.NpgsqlConnectionStringBuilder(factory.ConnectionString).Database;
                if (string.Equals(owned, databaseName, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            catch (ArgumentException)
            {
            }
        }

        return false;
    }

    private static void SeedDatabase(IHost host)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.Migrate();
        DatabaseSeed.EnsureAsync(db, scope.ServiceProvider.GetService<IConfiguration>(), allowDefaultDevelopmentUsers: true).GetAwaiter().GetResult();
        Program.ApplyAuditImmutabilityAsync(db).GetAwaiter().GetResult();
    }
}

internal static class S3TestHelpers
{
    internal static DateTimeOffset ResetUtc { get; } = TestTimes.T(2026, 6, 3, 14, 0).ToUniversalTime();

    public const string TruncateSql = """
        TRUNCATE wallet_topup_corrections, invoice_member_effects, loyalty_hour_ledger, wallet_ledger, pending_wallet_topups, customer_members, branch_member_settings, branch_cafe_settings, branch_rounding, close_records, shifts, invoice_catalog_lines, open_sale_lines, open_sales, catalog_items, catalog_categories RESTART IDENTITY CASCADE;
        TRUNCATE kiosk_free_uses, kiosk_heartbeats, kiosk_devices, kiosk_pairing_codes, kiosk_lease_signing_keys, customer_credentials, game_catalog_entries, game_catalog_categories, station_kiosk_profiles RESTART IDENTITY CASCADE;
        TRUNCATE game_rate_lines, game_titles RESTART IDENTITY CASCADE;
        DO $truncate$
        BEGIN
          IF to_regclass('public.station_internet_state') IS NOT NULL THEN
            EXECUTE 'TRUNCATE station_internet_state RESTART IDENTITY CASCADE';
          END IF;
        END
        $truncate$;
        TRUNCATE session_commands, rejected_card_to_card, payment_lines, pending_bills, audit_log, checkpoints, pause_intervals, play_segments, invoices, sessions, customers, rate_card_snapshot, stations, destination_cards RESTART IDENTITY CASCADE;
        TRUNCATE panel_login_ip_lock_settings RESTART IDENTITY CASCADE;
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
        factory.SimulatedRemoteIpAddress = null;
        factory.DeadPcBackgroundSweepEnabled = false;
        // Prevent ProcessStartedUtc leakage across tests that share a collection factory.
        factory.ProcessStartClock.ProcessStartedUtc = DateTime.MinValue;
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync(TruncateSql);
        await DatabaseSeed.EnsureAsync(db, allowDefaultDevelopmentUsers: true);
        await LiveDatabaseReset.RestorePs5ConsoleTableRateLinesAsync(db);
        factory.Clock.SetUtc(ResetUtc);
        await EnsureCatalogCategoryTwoForTestsAsync(db);
        scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>().ClearAllForTests();
        scope.ServiceProvider.GetRequiredService<PanelLoginClientIpPolicyState>().Apply(PanelLoginClientIpThresholds.FromDefaults());
        await scope.ServiceProvider.GetRequiredService<PanelLoginIpLockSettingsService>().EnsureLoadedAsync(default);
        await EnsureOwnerUserForTestsAsync(db);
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
        // ADJ-1 / Issue #13: defaults PATCH is Manager/Owner-only — use a live factory manager client.
        _ = op;
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        var patch = await mgr.PatchAsJsonAsync(
            $"/api/operator/stations/{id}/defaults",
            new { playerCount = defaultPlayers, mode = "Offline" });
        patch.EnsureSuccessStatusCode();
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
