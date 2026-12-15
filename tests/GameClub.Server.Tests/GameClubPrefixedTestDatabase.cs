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
            // Live factories still own their minted DB — DisposeLeakedFactories must dispose them first.
            if (GameClubWebApplicationFactory.IsDatabaseOwnedByLiveFactory(name))
            {
                continue;
            }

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
                if (!GameClubWebApplicationFactory.IsDatabaseOwnedByLiveFactory(name))
                {
                    LiveMintedNames.TryRemove(name, out _);
                }
            }
        }
    }

    public void Dispose()
    {
        if (_databaseName is null || _adminBuilder is null)
        {
            return;
        }

        var dropped = false;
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
            dropped = true;
        }
        catch (Exception ex)
        {
            // Catch policy unchanged (FU-1): log only; keep tracking so assembly teardown can retry.
            Console.Error.WriteLine(
                $"test-db: failed to drop database \"{_databaseName}\": {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            if (dropped && _trackedLive && _databaseName is not null)
            {
                LiveMintedNames.TryRemove(_databaseName, out _);
                _trackedLive = false;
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

    public static void RunSuiteLeftoverCheck(
        TextWriter? output = null,
        bool? failLoudOverride = null,
        bool throwOnLeftover = false)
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
            var message = "Leftover gameclub_test_* databases after suite: " + string.Join(", ", leftovers);
            Console.Error.WriteLine(message);
            if (throwOnLeftover)
            {
                // Collection/assembly fixture Dispose: xUnit records Collection Cleanup Failure → exit ≠ 0.
                throw new InvalidOperationException(message);
            }

            // ProcessExit backup only — FailFast prints but cannot redden vstest (results already finalized).
            Environment.FailFast(message);
        }
    }

    private static void WriteLeftoverLine(string line, TextWriter output)
    {
        output.WriteLine(line);
        Console.Error.WriteLine(line);
        TryWriteLeftoverMarker(Path.Combine(AppContext.BaseDirectory, "LEFTOVER_GAMECLUB_TEST_DATABASES.txt"), line, overwrite: true);
        TryWriteLeftoverMarker(
            Path.Combine(Path.GetTempPath(), "LEFTOVER_GAMECLUB_TEST_DATABASES.txt"),
            line,
            overwrite: false);
    }

    private static void TryWriteLeftoverMarker(string path, string line, bool overwrite)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                return;
            }

            if (overwrite)
            {
                File.WriteAllText(path, line + Environment.NewLine);
            }
            else
            {
                File.AppendAllText(path, line + Environment.NewLine);
            }
        }
        catch (IOException)
        {
            // Installer/published layouts may tear down BaseDirectory during collection cleanup.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

internal static class TestDatabaseGuard
{
    public static void EnsureDeletableDatabaseName(string? databaseName)
        => GameClubPrefixedTestDatabase.EnsureAllowedTestDatabaseName(databaseName);
}

/// <summary>
/// Guaranteed suite teardown (not zzz collection order): ModuleInitializer + ALC Unloading + ProcessExit.
/// Disposes leaked factories, drops tracked DBs, then fail-loud leftover check.
/// </summary>
internal sealed class GameClubTestDatabaseAssemblyTeardown : IDisposable
{
    private static readonly GameClubTestDatabaseAssemblyTeardown Instance = CreateAndRegister();
    private int _disposed;

    private GameClubTestDatabaseAssemblyTeardown()
    {
    }

    [ModuleInitializer]
    internal static void Touch() => _ = Instance;

    private static GameClubTestDatabaseAssemblyTeardown CreateAndRegister()
    {
        var teardown = new GameClubTestDatabaseAssemblyTeardown();
        System.Runtime.Loader.AssemblyLoadContext.Default.Unloading += _ => teardown.Dispose();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => teardown.Dispose();
        return teardown;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        RunSuiteTeardown();
    }

    internal static void RunSuiteTeardown(bool? failLoudOverride = null, bool throwOnLeftover = false)
    {
        // Undisposed factories (e.g. PcSpecialBandHarnessTests locals) leak otherwise.
        GameClubWebApplicationFactory.DisposeLeakedFactoriesForSuiteTeardown();
        NpgsqlConnection.ClearAllPools();
        GameClubPrefixedTestDatabase.DropTrackedMintedDatabasesForSuiteTeardown();
        GameClubPrefixedTestDatabase.RunSuiteLeftoverCheck(Console.Out, failLoudOverride, throwOnLeftover);
    }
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

        // Force assembly teardown registration (ALC Unloading + ProcessExit).
        GameClubTestDatabaseAssemblyTeardown.Touch();
    }
}
