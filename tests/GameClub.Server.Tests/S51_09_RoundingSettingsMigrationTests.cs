using GameClub.Server.Data;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S51_09_RoundingSettingsMigrationTests(GameClubWebApplicationFactory factory)
{
    private const string PreMigration = "20261216201505_008S51ShowErrorCode";

    private static async Task EnsureLatestAsync(AppDbContext db)
        => await db.Database.MigrateAsync();

    private static int CountColumn(AppDbContext db, string column)
        => db.Database.SqlQueryRaw<int>(
            """
            SELECT COUNT(*)::int AS "Value"
            FROM information_schema.columns
            WHERE table_schema = 'public'
              AND table_name = 'branch_rounding'
              AND column_name = {0}
            """,
            column).Single();

    [Fact]
    public async Task fresh_latest_has_c1_defaults()
    {
        // Isolated DB: full migrate chain, no shared-factory pollution of branch_rounding.
        var template = GameClubPrefixedTestDatabase.ResolveServerTemplate();
        var dbName = GameClubPrefixedTestDatabase.NamePrefix + "s5109_" + Guid.NewGuid().ToString("N")[..8];
        var admin = new Npgsql.NpgsqlConnectionStringBuilder(template.ConnectionString) { Database = "postgres" };
        await using (var adminConn = new Npgsql.NpgsqlConnection(admin.ConnectionString))
        {
            await adminConn.OpenAsync();
            await using var create = new Npgsql.NpgsqlCommand($"""CREATE DATABASE "{dbName}" """, adminConn);
            await create.ExecuteNonQueryAsync();
        }

        try
        {
            var cs = new Npgsql.NpgsqlConnectionStringBuilder(template.ConnectionString) { Database = dbName }.ConnectionString;
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(cs).Options;
            await using var db = new AppDbContext(options);
            await db.Database.MigrateAsync();
            await DatabaseSeed.EnsureAsync(db, allowDefaultDevelopmentUsers: true);
            var row = await db.BranchRounding.AsNoTracking().SingleAsync();
            Assert.Equal(1, row.Id);
            Assert.True(row.Enabled);
            Assert.Equal(5_000, row.StepToman);
            Assert.Equal("Up", row.Direction);
            Assert.True(row.ApplyToWallet);
            Assert.Equal(5_000, row.WalletMinBillToman);
            Assert.True(row.AllowWalletShortBalanceDebt);
        }
        finally
        {
            await using var adminConn = new Npgsql.NpgsqlConnection(admin.ConnectionString);
            await adminConn.OpenAsync();
            await using var drop = new Npgsql.NpgsqlCommand($"""DROP DATABASE IF EXISTS "{dbName}" WITH (FORCE)""", adminConn);
            await drop.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public async Task upgrade_from_008_preserves_step_direction_and_applies_defaults()
    {
        await S3TestHelpers.ResetAsync(factory);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await EnsureLatestAsync(db);
        var migrator = db.GetService<IMigrator>();
        migrator.Migrate(PreMigration);

        Assert.Equal(0, CountColumn(db, "Enabled"));
        Assert.Equal(0, CountColumn(db, "ApplyToWallet"));
        Assert.Equal(0, CountColumn(db, "WalletMinBillToman"));
        Assert.Equal(0, CountColumn(db, "AllowWalletShortBalanceDebt"));

        await db.Database.ExecuteSqlRawAsync(
            """UPDATE branch_rounding SET "StepToman" = 3000, "Direction" = 'Down'""");

        await db.Database.MigrateAsync();

        Assert.Equal(1, CountColumn(db, "Enabled"));
        Assert.Equal(1, CountColumn(db, "ApplyToWallet"));
        Assert.Equal(1, CountColumn(db, "WalletMinBillToman"));
        Assert.Equal(1, CountColumn(db, "AllowWalletShortBalanceDebt"));

        // Reload without tracking; EF model now includes new columns.
        db.ChangeTracker.Clear();
        var row = await db.BranchRounding.AsNoTracking().SingleAsync();
        Assert.Equal(3000, row.StepToman);
        Assert.Equal("Down", row.Direction);
        Assert.True(row.Enabled);
        Assert.True(row.ApplyToWallet);
        Assert.Equal(5_000, row.WalletMinBillToman);
        Assert.True(row.AllowWalletShortBalanceDebt);
    }

    [Fact]
    public async Task migrate_twice_is_idempotent()
    {
        await S3TestHelpers.ResetAsync(factory);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await EnsureLatestAsync(db);
        await EnsureLatestAsync(db);
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
        Assert.Contains("20261218221559_011S51RoundingSettings", applied);
        Assert.Equal(db.Database.GetMigrations().ToList(), applied);
        Assert.Equal(1, await db.BranchRounding.CountAsync());
    }

    [Fact]
    public async Task down_removes_only_new_columns()
    {
        await S3TestHelpers.ResetAsync(factory);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await EnsureLatestAsync(db);
        await db.Database.ExecuteSqlRawAsync(
            """UPDATE branch_rounding SET "StepToman" = 7000, "Direction" = 'Down'""");

        db.GetService<IMigrator>().Migrate(PreMigration);

        Assert.Equal(0, CountColumn(db, "Enabled"));
        Assert.Equal(0, CountColumn(db, "ApplyToWallet"));
        Assert.Equal(0, CountColumn(db, "WalletMinBillToman"));
        Assert.Equal(0, CountColumn(db, "AllowWalletShortBalanceDebt"));

        var step = await db.Database.SqlQueryRaw<long>(
            """SELECT "StepToman" AS "Value" FROM branch_rounding LIMIT 1""").SingleAsync();
        var dir = await db.Database.SqlQueryRaw<string>(
            """SELECT "Direction" AS "Value" FROM branch_rounding LIMIT 1""").SingleAsync();
        Assert.Equal(7000, step);
        Assert.Equal("Down", dir);

        await EnsureLatestAsync(db);
    }
}
