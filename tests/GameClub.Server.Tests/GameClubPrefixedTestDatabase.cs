using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Npgsql;

namespace GameClub.Server.Tests;

/// <summary>Creates and drops uniquely named Postgres databases for server tests (R8a L-1).</summary>
internal class GameClubPrefixedTestDatabase : IDisposable
{
    public const string NamePrefix = "gameclub_test_";

    private static readonly ConcurrentDictionary<string, byte> LiveMintedNames = new(StringComparer.Ordinal);
    private static string? SharedAdminConnectionString;

    private readonly object _gate = new();
    private string? _databaseName;
    private NpgsqlConnectionStringBuilder? _adminBuilder;
    private bool _initialized;
    private bool _trackedLive;

    public GameClubPrefixedTestDatabase(string nameStem = "")
    {
        NameStem = string.IsNullOrEmpty(nameStem) ? NamePrefix : nameStem;
        if (!NameStem.StartsWith(NamePrefix, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Database name stem must start with {NamePrefix}.", nameof(nameStem));
        }
    }

    public string NameStem { get; }

    public string DatabaseName => _databaseName ?? throw new InvalidOperationException("Database not initialized.");

    public string ConnectionString { get; private set; } = "";

    public void EnsureInitialized()
    {
        lock (_gate)
        {
            if (_initialized)
            {
                return;
            }

            var template = ResolveServerTemplate();
            _databaseName = NameStem + Guid.NewGuid().ToString("N")[..12];
            EnsureAllowedTestDatabaseName(_databaseName);

            _adminBuilder = new NpgsqlConnectionStringBuilder(template.ConnectionString)
            {
                Database = "postgres",
            };
            EnsureAllowedTestPort(_adminBuilder);
            SharedAdminConnectionString = _adminBuilder.ConnectionString;

            using (var conn = new NpgsqlConnection(_adminBuilder.ConnectionString))
            {
                conn.Open();
                using var create = new NpgsqlCommand($"""CREATE DATABASE "{_databaseName}" """, conn);
                create.ExecuteNonQuery();
            }

            template.Database = _databaseName;
            ConnectionString = template.ConnectionString;
            EnsureConnectionAllowed(ConnectionString);
            LiveMintedNames[_databaseName] = 1;
            _trackedLive = true;
            _initialized = true;
        }
    }

    internal static void DropTrackedMintedDatabasesForSuiteTeardown()
    {
        var adminCs = SharedAdminConnectionString;
        if (string.IsNullOrWhiteSpace(adminCs))
        {
            return;
        }

        foreach (var name in LiveMintedNames.Keys)
        {
            try
            {
                EnsureAllowedTestDatabaseName(name);
                EnsureAllowedTestPort(adminCs);
                var pooled = new NpgsqlConnectionStringBuilder(adminCs) { Database = name };
                NpgsqlConnection.ClearPool(new NpgsqlConnection(pooled.ConnectionString));
                using var conn = new NpgsqlConnection(adminCs);
                conn.Open();
                using var drop = new NpgsqlCommand(
                    $"""DROP DATABASE IF EXISTS "{name}" WITH (FORCE)""",
                    conn);
                drop.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(
                    $"test-db: suite teardown failed to drop \"{name}\": {ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                LiveMintedNames.TryRemove(name, out _);
            }
        }
    }

    public void Dispose()
    {
        if (_databaseName is null || _adminBuilder is null)
        {
            return;
        }

        try
        {
            EnsureAllowedTestDatabaseName(_databaseName);
            EnsureAllowedTestPort(_adminBuilder);
            var pooled = new NpgsqlConnectionStringBuilder(_adminBuilder.ConnectionString)
            {
                Database = _databaseName,
            };
            NpgsqlConnection.ClearPool(new NpgsqlConnection(pooled.ConnectionString));
            using var conn = new NpgsqlConnection(_adminBuilder.ConnectionString);
            conn.Open();
            using var drop = new NpgsqlCommand(
                $"""DROP DATABASE IF EXISTS "{_databaseName}" WITH (FORCE)""",
                conn);
            drop.ExecuteNonQuery();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                $"test-db: failed to drop database \"{_databaseName}\": {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            if (_trackedLive && _databaseName is not null)
            {
                LiveMintedNames.TryRemove(_databaseName, out _);
                _trackedLive = false;
                if (LiveMintedNames.IsEmpty)
                {
                    // Emit leftover line while testhost stdout is still live (ProcessExit is unreliable under vstest).
                    RunSuiteLeftoverCheck(Console.Out);
                }
            }
        }
    }

    /// <summary>G1 — unset/empty GAMECLUB_TEST_DATABASE fails loud.</summary>
    public static void EnsureGameClubTestDatabaseRequired(string? raw)
    {
        GameClubTestDatabaseLeftoverSuiteHook.EnsureRegistered();
        if (!string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        // Required env shape: Host=localhost;Port=55432;Database=gameclub_test_<unique>;Username=...;Password=...
        throw new InvalidOperationException(
            "GAMECLUB_TEST_DATABASE is required and must not be empty or whitespace.");
    }

    /// <summary>G2 — effective port 5432 refused before any connect/create/drop.</summary>
    public static void EnsureAllowedTestPort(NpgsqlConnectionStringBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        // Npgsql defaults Port to 5432 when omitted — assert effective port, not a hard-coded literal alone (T17).
        if (builder.Port == 5432)
        {
            throw new InvalidOperationException(
                "Refusing test database port 5432. GAMECLUB_TEST_DATABASE must use Port=55432.");
        }
    }

    public static void EnsureAllowedTestPort(string connectionString)
        => EnsureAllowedTestPort(new NpgsqlConnectionStringBuilder(connectionString));

    public static NpgsqlConnectionStringBuilder ResolveServerTemplate(string? raw = null)
    {
        raw ??= Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        EnsureGameClubTestDatabaseRequired(raw);
        var builder = new NpgsqlConnectionStringBuilder(raw);
        EnsureAllowedTestPort(builder);
        return builder;
    }

    public static string ResolveDedicatedConnectionStringOrCreate(GameClubPrefixedTestDatabase database)
    {
        // Env is admin/template only; always mint a unique gameclub_test_<12hex> DB.
        EnsureGameClubTestDatabaseRequired(Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE"));
        database.EnsureInitialized();
        return database.ConnectionString;
    }

    /// <summary>G3 — refuse shared / unprefixed names as create/run/drop targets.</summary>
    public static void EnsureAllowedTestDatabaseName(string? databaseName)
    {
        if (string.IsNullOrWhiteSpace(databaseName))
        {
            throw new InvalidOperationException("Database name is missing.");
        }

        if (string.Equals(databaseName, "gameclub_test", StringComparison.Ordinal)
            || string.Equals(databaseName, "gameclub_test_ci", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Refusing shared database " + databaseName + ". Use a " + NamePrefix + "<unique> name.");
        }

        if (!databaseName.StartsWith(NamePrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Refusing database \"" + databaseName
                + "\". Test databases must be named " + NamePrefix + "<unique>.");
        }
    }

    public static void EnsureConnectionAllowed(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        EnsureAllowedTestPort(builder);
        EnsureAllowedTestDatabaseName(builder.Database);
    }

    public static string FormatLeftoverDatabasesLine(IReadOnlyList<string> leftoverNames)
        => "LEFTOVER_GAMECLUB_TEST_DATABASES count=" + leftoverNames.Count
           + " names=[" + string.Join(", ", leftoverNames) + "]";

    public static bool ShouldFailLoudOnLeftovers(string? ciEnvironmentVariable, bool isReleaseConfiguration)
    {
        if (isReleaseConfiguration)
        {
            return true;
        }

        return string.Equals(ciEnvironmentVariable, "true", StringComparison.OrdinalIgnoreCase)
            || ciEnvironmentVariable == "1";
    }

    public static bool ShouldFailLoudOnLeftovers()
    {
#if RELEASE
        const bool isRelease = true;
#else
        const bool isRelease = false;
#endif
        return ShouldFailLoudOnLeftovers(Environment.GetEnvironmentVariable("CI"), isRelease);
    }

    /// <summary>Leftover policy: always list; fail loud when failLoud and count &gt; 0 (read-only; never drops).</summary>
    public static void ReportLeftoverDatabases(
        IReadOnlyList<string> leftoverNames,
        bool failLoud,
        TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(leftoverNames);
        ArgumentNullException.ThrowIfNull(output);
        output.WriteLine(FormatLeftoverDatabasesLine(leftoverNames));
        if (failLoud && leftoverNames.Count > 0)
        {
            throw new InvalidOperationException(
                "Leftover gameclub_test_* databases after suite: " + string.Join(", ", leftoverNames));
        }
    }

    /// <summary>True for minted names <c>gameclub_test_</c> + exactly 12 lowercase hex digits.</summary>
    public static bool IsMintedGameClubTestDatabaseName(string databaseName)
    {
        if (string.IsNullOrEmpty(databaseName) || databaseName.Length != NamePrefix.Length + 12)
        {
            return false;
        }

        if (!databaseName.StartsWith(NamePrefix, StringComparison.Ordinal))
        {
            return false;
        }

        for (var i = NamePrefix.Length; i < databaseName.Length; i++)
        {
            var c = databaseName[i];
            var hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
            if (!hex)
            {
                return false;
            }
        }

        return true;
    }

    public static IReadOnlyList<string> ListLeftoverGameClubTestDatabases(string adminConnectionString)
    {
        EnsureAllowedTestPort(adminConnectionString);
        var names = new List<string>();
        using var conn = new NpgsqlConnection(adminConnectionString);
        conn.Open();
        using var cmd = new NpgsqlCommand(
            """SELECT datname FROM pg_database WHERE datname LIKE 'gameclub\_test\_%' ESCAPE '\' ORDER BY 1""",
            conn);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var name = reader.GetString(0);
            // Only minted gameclub_test_<12hex> leftovers; ignore template labels like *_linux / localdev.
            if (IsMintedGameClubTestDatabaseName(name))
            {
                names.Add(name);
            }
        }

        return names;
    }

    public static void RunSuiteLeftoverCheck(TextWriter? output = null, bool? failLoudOverride = null)
    {
        output ??= Console.Out;
        GameClubTestDatabaseLeftoverSuiteHook.EnsureRegistered();
        var raw = Environment.GetEnvironmentVariable("GAMECLUB_TEST_DATABASE");
        if (string.IsNullOrWhiteSpace(raw))
        {
            var skipped = "LEFTOVER_GAMECLUB_TEST_DATABASES count=0 names=[] note=no_template";
            WriteLeftoverLine(skipped, output);
            return;
        }

        var template = new NpgsqlConnectionStringBuilder(raw);
        // Port may still be validated; if template was rewritten to a dropped DB, host/port remain usable.
        EnsureAllowedTestPort(template);
        var admin = new NpgsqlConnectionStringBuilder(template.ConnectionString) { Database = "postgres" };
        var leftovers = ListLeftoverGameClubTestDatabases(admin.ConnectionString);
        var failLoud = failLoudOverride ?? ShouldFailLoudOnLeftovers();
        var line = FormatLeftoverDatabasesLine(leftovers);
        WriteLeftoverLine(line, output);
        if (failLoud && leftovers.Count > 0)
        {
            // Dispose/ProcessExit: Exit because xunit captures Console under default verbosity.
            Console.Error.WriteLine(
                "Leftover gameclub_test_* databases after suite: " + string.Join(", ", leftovers));
            Environment.Exit(1);
        }
    }

    private static void WriteLeftoverLine(string line, TextWriter output)
    {
        output.WriteLine(line);
        Console.Error.WriteLine(line);
        var markerPath = Path.Combine(AppContext.BaseDirectory, "LEFTOVER_GAMECLUB_TEST_DATABASES.txt");
        File.WriteAllText(markerPath, line + Environment.NewLine);
        File.AppendAllText("/tmp/LEFTOVER_GAMECLUB_TEST_DATABASES.txt", line + Environment.NewLine);
    }
}

internal static class TestDatabaseGuard
{
    public static void EnsureDeletableDatabaseName(string? databaseName)
        => GameClubPrefixedTestDatabase.EnsureAllowedTestDatabaseName(databaseName);
}

internal static class GameClubTestDatabaseLeftoverSuiteHook
{
    private static int _registered;

    [ModuleInitializer]
    internal static void Register() => EnsureRegistered();

    internal static void EnsureRegistered()
    {
        if (Interlocked.Exchange(ref _registered, 1) != 0)
        {
            return;
        }

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            // Undisposed factories (pre-existing tests outside allow-list) leak otherwise.
            GameClubWebApplicationFactory.DisposeLeakedFactoriesForSuiteTeardown();
            GameClubPrefixedTestDatabase.DropTrackedMintedDatabasesForSuiteTeardown();
            GameClubPrefixedTestDatabase.RunSuiteLeftoverCheck(Console.Out);
        };
    }
}
