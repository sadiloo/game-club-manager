#if NET10_0_OR_GREATER
using GameClub.Server;
using GameClub.Server.Data;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GameClub.Kiosk.Windows.IntegrationTests.Server;

/// <summary>Unique Postgres DB for one OOP TestHost run (migrate once, drop after stop).</summary>
internal sealed class OutOfProcessTestDatabase : IAsyncDisposable
{
    private readonly string _databaseName;
    private bool _disposed;

    private OutOfProcessTestDatabase(string connectionString, string databaseName)
    {
        ConnectionString = connectionString;
        _databaseName = databaseName;
    }

    public string ConnectionString { get; }

    public static async Task<OutOfProcessTestDatabase> CreateAndMigrateAsync(CancellationToken ct = default)
    {
        var template = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        if (string.IsNullOrWhiteSpace(template))
        {
            throw new InvalidOperationException("GAMECLUB_TEST_DATABASE is not set.");
        }

        var builder = new NpgsqlConnectionStringBuilder(template);
        var databaseName = $"gameclub_test_oop_{Guid.NewGuid():N}";
        builder.Database = databaseName;
        var admin = new NpgsqlConnectionStringBuilder(template) { Database = "postgres" }.ConnectionString;
        await using (var conn = new NpgsqlConnection(admin))
        {
            await conn.OpenAsync(ct);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE \"{databaseName.Replace("\"", "\"\"")}\"";
            await cmd.ExecuteNonQueryAsync(ct);
        }

        var connectionString = builder.ConnectionString;
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
        await using (var db = new AppDbContext(options))
        {
            await db.Database.MigrateAsync(ct);
            await DatabaseSeed.EnsureAsync(db);
        }

        return new OutOfProcessTestDatabase(connectionString, databaseName);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            var admin = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "postgres" }.ConnectionString;
            await using var conn = new NpgsqlConnection(admin);
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DROP DATABASE IF EXISTS \"{_databaseName.Replace("\"", "\"\"")}\" WITH (FORCE)";
            await cmd.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"OOP_TEST_DB_DROP_FAILED {_databaseName} {ex.Message}");
        }
    }
}
#endif