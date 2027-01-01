using GameClub.Server.Data;
using GameClub.Server.Hosting;
using GameClub.Server.Hubs;
using GameClub.Server.Kiosk;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using GameClub.Server.Setup;
using GameClub.Server.Testing;
using GameClub.Server.Time;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GameClub.Server;

public static class ServerApplication
{
    internal static void RefuseLiveCheckpointTestDatabase(string? isolatedTestCs)
    {
        if (string.IsNullOrWhiteSpace(isolatedTestCs))
        {
            return;
        }

        var isolatedDb = new Npgsql.NpgsqlConnectionStringBuilder(isolatedTestCs).Database;
        if (string.Equals(isolatedDb, "checkpoint", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Refusing to use the live checkpoint database as GAMECLUB_TEST_DATABASE.");
        }
    }

    /// <summary>
    /// Default manager/operator PINs (1234/1111) are allowed only in Development or on an isolated test database whose
    /// name starts with gameclub_test_ (R10f: the underscore is required; plain gameclub_test is refused). An installed server (Production, no GAMECLUB_TEST_DATABASE) never gets them.
    /// </summary>
    internal static bool AllowDefaultDevelopmentUsers(bool isDevelopment, string? isolatedTestCs)
    {
        if (isDevelopment)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(isolatedTestCs))
        {
            return false;
        }

        var db = new Npgsql.NpgsqlConnectionStringBuilder(isolatedTestCs).Database;
        return db is not null && db.StartsWith("gameclub_test_", StringComparison.Ordinal);
    }

    public static async Task RunAsync(string[] args, Action<WebApplicationBuilder>? configureBuilder = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        WindowsServiceHosting.ConfigureServerJson(builder);
        WindowsServiceHosting.UseWindowsServiceWhenApplicable(builder);
        WindowsServiceHosting.ConfigureServiceFileLogging(builder);
        ConfigureBuilder(builder);
        configureBuilder?.Invoke(builder);

        var connectionString = builder.Configuration.GetConnectionString("Default")
            ?? Environment.GetEnvironmentVariable("GAMECLUB_DATABASE")
            ?? "Host=localhost;Database=gameclub;Username=postgres;Password=postgres";

        var isolatedTestCs = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        RefuseLiveCheckpointTestDatabase(isolatedTestCs);
        if (!string.IsNullOrWhiteSpace(isolatedTestCs))
        {
            connectionString = new Npgsql.NpgsqlConnectionStringBuilder(isolatedTestCs).ConnectionString;
        }

        if (!builder.Environment.IsDevelopment())
        {
            var operatorSecret = builder.Configuration["OperatorSessionSecret"];
            if (string.IsNullOrWhiteSpace(operatorSecret) || operatorSecret == "dev-operator-secret")
            {
                throw new InvalidOperationException(
                    "OperatorSessionSecret must be set to a non-default value when not running in Development.");
            }
        }

        _ = OperatorAuthService.ResolveSessionLifetime(builder.Configuration["OperatorSessionLifetime"]);

        builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

        var app = builder.Build();

        var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
        var runtimeStatus = app.Services.GetRequiredService<ServerRuntimeStatus>();
        lifetime.ApplicationStarted.Register(() =>
        {
            runtimeStatus.ApplicationStartedAtUtc = DateTimeOffset.UtcNow;
        });

        app.UseMiddleware<ApiExceptionMiddleware>();
        app.UseMiddleware<OperatorSessionMiddleware>();
        app.UseMiddleware<OperatorAuthorizationMiddleware>();
        app.UseMiddleware<KioskDeviceAuthMiddleware>();
        app.UseMiddleware<ApiKeyMiddleware>();
        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = file =>
            {
                // The panel uses stable URLs across upgrades, including same-version repairs.
                if (file.Context.Request.Path.StartsWithSegments("/operator"))
                {
                    file.Context.Response.Headers.CacheControl = "no-store";
                }
            },
        });
        app.UseSwagger();
        app.MapControllers();
        app.MapHub<OperatorHub>("/hubs/operator");
        app.MapHub<KioskHub>("/hubs/kiosk");

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.MigrateAsync();
            await DatabaseSeed.EnsureAsync(
                db,
                builder.Configuration,
                allowDefaultDevelopmentUsers: AllowDefaultDevelopmentUsers(builder.Environment.IsDevelopment(), isolatedTestCs));
            await BackupSettingsService.ImportSidecarIfUnsetAsync(db, builder.Configuration);
            await Program.ApplyAuditImmutabilityAsync(db);
        }

        await app.RunAsync();
    }

    public static void ConfigureBuilder(WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<ServerRuntimeStatus>();
        builder.Services.AddScoped<ServerStatusService>();
        builder.Services.AddControllers()
            .ConfigureApiBehaviorOptions(options =>
            {
                var defaultFactory = options.InvalidModelStateResponseFactory;
                options.InvalidModelStateResponseFactory = context =>
                {
                    var path = context.HttpContext.Request.Path;
                    if (path.StartsWithSegments("/api/operator/game-titles", StringComparison.OrdinalIgnoreCase))
                    {
                        return new JsonResult(new
                        {
                            error = "invalid_body",
                            code = "invalid_body",
                            message = "درخواست نامعتبر است.",
                        })
                        {
                            StatusCode = StatusCodes.Status400BadRequest,
                        };
                    }

                    return defaultFactory(context);
                };
            });
        builder.Services.AddSignalR();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        builder.Services.AddSingleton<IOperatorPanelNotifier, OperatorPanelNotifier>();
        builder.Services.AddSingleton<IClock, SystemClock>();
        builder.Services.AddSingleton<IKioskServerProcessStartClock, KioskServerProcessStartClock>();
        builder.Services.AddOptions<PcSpecialBandHarnessOptions>();
        builder.Services.AddOptions<ManualSettleLockOptions>();
        builder.Services.AddScoped<OperatorContext>();
        builder.Services.AddScoped<AuditActorContext>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<OperatorPolicies>();
        builder.Services.Configure<DeadPcSweepOptions>(builder.Configuration.GetSection(DeadPcSweepOptions.SectionName));
        builder.Services.Configure<KioskOptions>(builder.Configuration.GetSection(KioskOptions.SectionName));
        builder.Services.AddScoped<RateConfigService>();
        builder.Services.AddScoped<AuditService>();
        builder.Services.AddScoped<StationService>();
        builder.Services.AddScoped<GameTariffService>();
        builder.Services.AddScoped<SessionBilling>();
        builder.Services.AddScoped<SessionCloser>();
        builder.Services.AddScoped<StationInternetStateService>();
        builder.Services.AddScoped<SessionService>();
        builder.Services.AddScoped<BillCalculator>();
        builder.Services.AddScoped<OperatorBillService>();
        builder.Services.AddScoped<OperatorGridService>();
        builder.Services.AddScoped<OperatorInvoiceService>();
        builder.Services.AddScoped<ManualSettleQueueService>();
        builder.Services.AddSingleton<PanelLoginClientIpPolicyState>();
        builder.Services.AddSingleton<LoginAttemptTracker>();
        builder.Services.AddScoped<PanelLoginIpLockSettingsService>();
        builder.Services.AddScoped<RoundingSettingsService>();
        builder.Services.AddScoped<PanelLoginLockAdminService>();
        builder.Services.AddHostedService<PanelLoginIpLockSettingsBootstrap>();
        builder.Services.AddSingleton<OperatorSessionRevocationStore>();
        builder.Services.AddScoped<OperatorAuthService>();
        builder.Services.AddScoped<OperatorChangePasswordService>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<OperatorUserService>();
        builder.Services.AddScoped<OperatorUserAdminService>();
        builder.Services.AddScoped<OperatorStationAdminService>();
        builder.Services.AddScoped<ConsoleTableRateAdminService>();
        builder.Services.AddScoped<SessionTransferPreviewService>();
        builder.Services.AddScoped<StationStartQuoteService>();
        builder.Services.AddScoped<GameClub.Server.Setup.FirstRunSetupService>();
        builder.Services.AddSingleton<IBackupFilesystemProbe, RealBackupFilesystemProbe>();
        builder.Services.AddScoped<BackupSettingsService>();
        builder.Services.AddScoped<DestinationCardService>();
        builder.Services.AddScoped<OperatorCatalogService>();
        builder.Services.AddScoped<OperatorBuffetSaleService>();
        builder.Services.AddScoped<OperatorCustomerService>();
        builder.Services.AddScoped<OperatorMemberContext>();
        builder.Services.AddScoped<OperatorMemberWalletService>();
        builder.Services.AddScoped<OperatorMemberBillingService>();
        builder.Services.AddScoped<OperatorPrepaidService>();
        builder.Services.AddScoped<OperatorShiftGate>();
        builder.Services.AddScoped<OperatorShiftCloseService>();
        builder.Services.AddScoped<OperatorReportingService>();
        builder.Services.AddSingleton<IncomeMonthDayTableBuildCoordinator>();
        builder.Services.AddSingleton<IIncomeMonthDayTableBuildCoordinator>(sp =>
            sp.GetRequiredService<IncomeMonthDayTableBuildCoordinator>());
        builder.Services.AddScoped<IncomeMonthDayPending>();
        builder.Services.AddScoped<IncomeMonthDayTable>();
        builder.Services.AddScoped<IDeadPcMonitor, DeadPcMonitor>();
        builder.Services.AddHostedService<DeadPcSweepBackgroundService>();
        builder.Services.AddSingleton<IKioskLeaseSigner, KioskLeaseSigner>();
        builder.Services.AddScoped<KioskPairingService>();
        builder.Services.AddScoped<KioskCustomerAuthService>();
        builder.Services.AddScoped<KioskProfileService>();
        builder.Services.AddScoped<KioskLeaseService>();
        builder.Services.AddScoped<KioskDisplayService>();
        builder.Services.AddScoped<KioskCheckpointCoordinator>();
        builder.Services.AddScoped<KioskSessionService>();
        builder.Services.AddScoped<KioskReconcileService>();
        builder.Services.AddScoped<GameCatalogService>();
        builder.Services.AddScoped<KioskPcPrepaidService>();
        builder.Services.AddScoped<KioskFundingGuard>();
        builder.Services.AddSingleton<KioskSetupLockTracker>();
        builder.Services.AddScoped<KioskCredentialService>();
        builder.Services.AddScoped<KioskOperatorLockService>();
        builder.Services.AddScoped<KioskFreeUseReportService>();
        builder.Services.Configure<InstallServerOptions>(builder.Configuration.GetSection(InstallServerOptions.SectionName));
    }
}
