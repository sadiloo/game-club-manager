#if NET10_0_OR_GREATER
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using GameClub.Server.Testing;
namespace GameClub.Kiosk.Windows.IntegrationTests.Server;

/// <summary>Supervise a live GameClub.Server.TestHost process for transport-outage tests (CI subprocess or windows-2022 job).</summary>
internal sealed class OutOfProcessLiveServer : IAsyncDisposable
{
    private Process? _process;
    private readonly string _repoRoot;
    private readonly string _hostDll;
    private readonly string _hostArgs;
    private bool _ownsProcess;

    private OutOfProcessLiveServer(string repoRoot, string hostDll, string hostArgs, Process process, bool ownsProcess)
    {
        _repoRoot = repoRoot;
        _hostDll = hostDll;
        _hostArgs = hostArgs;
        _process = process;
        _ownsProcess = ownsProcess;
    }

    public string BaseUrl { get; private set; } = "";

    public int? ProcessId => _process?.Id;

    public static OutOfProcessLiveServer AttachExisting(int processId, string baseUrl)
    {
        var proc = Process.GetProcessById(processId);
        var dll = Environment.GetEnvironmentVariable("GAMECLUB_SERVER_DLL") ?? "";
        var hostArgs = ResolveHostArgsFromEnvironment();
        var root = ResolveRepoRoot();
        PcBandHarnessDiagnostics.LogLiveTestServerStart("live_server_attach", hostArgs);
        return new OutOfProcessLiveServer(root, dll, hostArgs, proc, ownsProcess: false) { BaseUrl = baseUrl.TrimEnd('/') };
    }

    public static async Task<OutOfProcessLiveServer> StartNewAsync(
        OutOfProcessTestDatabase oopDatabase,
        string? pcBandHostArgs = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(oopDatabase);
        var root = ResolveRepoRoot();
        var dll = ResolveTestHostDll(root);
        var baseUrl = Environment.GetEnvironmentVariable("CHECKPOINT_SERVER_URL")?.TrimEnd('/')
            ?? $"http://127.0.0.1:{ReserveLoopbackHttpPort()}";
        var hostArgs = string.IsNullOrWhiteSpace(pcBandHostArgs)
            ? PcSpecialBandHarnessEnv.DayBandHostArgs()
            : pcBandHostArgs.Trim();
        var instance = new OutOfProcessLiveServer(root, dll, hostArgs, null!, ownsProcess: true)
        {
            BaseUrl = baseUrl,
            OopConnectionString = oopDatabase.ConnectionString,
        };
        await instance.LaunchAndWaitReadyAsync(ct);
        return instance;
    }

    internal string? OopConnectionString { get; init; }

    public bool IsOwnedProcess(int pid) => _ownsProcess && _process is not null && _process.Id == pid;

    public void Stop()
    {
        if (_process is null || _process.HasExited)
        {
            return;
        }

        var pid = _process.Id;
        KioskLiveServerRegistry.LogServerKill(pid, "out_of_process_live_server_stop");
        try
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit(15_000);
        }
        catch
        {
            // process may already be gone
        }
        finally
        {
            KioskLiveServerRegistry.Unregister(pid);
        }
    }

    public async Task RelaunchAsync(CancellationToken ct = default)
    {
        Stop();
        _process = null;
        await Task.Delay(TimeSpan.FromSeconds(3), ct);
        _ownsProcess = true;
        await LaunchAndWaitReadyAsync(ct);
    }

    /// <summary>Record relaunched server PID for windows ci-integration.ps1 cleanup (net48 follow-on).</summary>
    public void RecordCiLiveServerPidForIntegrationCleanup()
    {
        var pid = ProcessId;
        if (pid.HasValue && pid.Value > 0)
        {
            KioskLiveServerRegistry.HandOverToCiIntegration(
                pid.Value,
                "live_server B-7/z_disconnect relaunch handed to CI net48 phase");
            Environment.SetEnvironmentVariable("GAMECLUB_SERVER_PID", pid.Value.ToString());
        }
        else
        {
            KioskLiveServerRegistry.SyncPidFileForCi();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_ownsProcess && _process is not null && !_process.HasExited)
        {
            Stop();
        }

        _process?.Dispose();
        await Task.CompletedTask;
    }

    private async Task LaunchAndWaitReadyAsync(CancellationToken ct)
    {
        var logDir = Environment.GetEnvironmentVariable("CI_KIOSK_LOG_DIR");
        string outLog;
        string errLog;
        var pidPlaceholder = Guid.NewGuid().ToString("N");
        if (!string.IsNullOrWhiteSpace(logDir))
        {
            Directory.CreateDirectory(logDir);
            outLog = Path.Combine(logDir, $"server-relaunch-{pidPlaceholder}-out.log");
            errLog = Path.Combine(logDir, $"server-relaunch-{pidPlaceholder}-err.log");
        }
        else
        {
            outLog = Path.Combine(Path.GetTempPath(), $"gcm-server-out-{pidPlaceholder}.log");
            errLog = Path.Combine(Path.GetTempPath(), $"gcm-server-err-{pidPlaceholder}.log");
        }
        var execArgs = string.IsNullOrWhiteSpace(_hostArgs)
            ? $"exec \"{_hostDll}\""
            : $"exec \"{_hostDll}\" {_hostArgs}";
        var psi = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = execArgs,
            WorkingDirectory = _repoRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        CopyServerEnvironment(psi);
        psi.Environment["ASPNETCORE_URLS"] = BaseUrl;
        PcBandHarnessDiagnostics.LogLiveTestServerStart("live_server_start", _hostArgs);
        _process = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start GameClub.Server.TestHost.");
        if (!string.IsNullOrWhiteSpace(logDir))
        {
            var pid = _process.Id;
            outLog = Path.Combine(logDir, $"server-relaunch-{pid}-out.log");
            errLog = Path.Combine(logDir, $"server-relaunch-{pid}-err.log");
        }

        KioskLiveServerRegistry.RegisterOwned(_process.Id, $"dll={_hostDll} args={_hostArgs}");
        Environment.SetEnvironmentVariable("GAMECLUB_SERVER_DLL", _hostDll);
        Environment.SetEnvironmentVariable("GAMECLUB_SERVER_HOST_ARGS", _hostArgs);

        var hostStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        BeginStreamingProcessLog(_process, outLog, errLog, line =>
        {
            if (line.Contains("LEASE_KEY_FINGERPRINT", StringComparison.Ordinal)
                || line.StartsWith("pc_band=", StringComparison.Ordinal))
            {
                hostStarted.TrySetResult();
            }
        });

        var apiKey = psi.Environment["GAMECLUB_API_KEY"];
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        http.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
        var deadline = DateTime.UtcNow.AddMinutes(2);
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            if (_process.HasExited)
            {
                throw new InvalidOperationException(
                    $"GameClub.Server.TestHost exited before becoming ready at {BaseUrl} (dll={_hostDll}).");
            }

            try
            {
                var response = await http.GetAsync($"{BaseUrl}/api/stations", ct);
                if (response.IsSuccessStatusCode && hostStarted.Task.IsCompleted)
                {
                    if (_process is not null)
                    {
                        Environment.SetEnvironmentVariable("GAMECLUB_SERVER_PID", _process.Id.ToString());
                    }

                    return;
                }
            }
            catch
            {
                // retry until deadline
            }

            if (!hostStarted.Task.IsCompleted)
            {
                await Task.WhenAny(hostStarted.Task, Task.Delay(TimeSpan.FromMilliseconds(200), ct));
            }
            else
            {
                await Task.Delay(TimeSpan.FromMilliseconds(200), ct);
            }
        }

        throw new InvalidOperationException($"GameClub.Server.TestHost did not become ready at {BaseUrl} (dll={_hostDll}).");
    }

    internal static int ReserveLoopbackHttpPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        if (port is 5432 or 5433)
        {
            throw new InvalidOperationException(
                $"Reserved HTTP port {port} overlaps the CI PostgreSQL listener; choose another loopback port.");
        }

        return port;
    }

    private static void BeginStreamingProcessLog(
        Process process,
        string outLog,
        string errLog,
        Action<string>? onStdoutLine = null)
    {
        var outWriter = new StreamWriter(outLog, append: true) { AutoFlush = true };
        var errWriter = new StreamWriter(errLog, append: true) { AutoFlush = true };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                return;
            }

            outWriter.WriteLine(e.Data);
            onStdoutLine?.Invoke(e.Data);
            if (e.Data.StartsWith("LEASE_BUILD", StringComparison.Ordinal))
            {
                Console.WriteLine(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                errWriter.WriteLine(e.Data);
            }
        };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
    }

    private void CopyServerEnvironment(ProcessStartInfo psi)
    {
        psi.Environment["Kiosk__LeaseBuildTrace"] = "true";

        if (!string.IsNullOrWhiteSpace(OopConnectionString))
        {
            psi.Environment["GAMECLUB_DATABASE"] = OopConnectionString;
        }

        foreach (var key in new[] { "GAMECLUB_API_KEY", "OperatorSessionSecret", "ASPNETCORE_ENVIRONMENT", "CI_KIOSK_LOG_DIR" })
        {
            var value = Environment.GetEnvironmentVariable(key);
            if (!string.IsNullOrWhiteSpace(value))
            {
                psi.Environment[key] = value;
            }
        }

        if (!psi.Environment.ContainsKey("GAMECLUB_API_KEY")
            || string.IsNullOrWhiteSpace(psi.Environment["GAMECLUB_API_KEY"]))
        {
            psi.Environment["GAMECLUB_API_KEY"] =
                Environment.GetEnvironmentVariable("GAMECLUB_API_KEY") ?? "dev-key";
        }

        if (!psi.Environment.ContainsKey("ASPNETCORE_ENVIRONMENT")
            || string.IsNullOrWhiteSpace(psi.Environment["ASPNETCORE_ENVIRONMENT"]))
        {
            psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        }

        if (!psi.Environment.ContainsKey("OperatorSessionSecret")
            || string.IsNullOrWhiteSpace(psi.Environment["OperatorSessionSecret"]))
        {
            psi.Environment["OperatorSessionSecret"] = "ci-operator-secret-r11";
        }

        if (!psi.Environment.ContainsKey("GAMECLUB_DATABASE")
            || string.IsNullOrWhiteSpace(psi.Environment["GAMECLUB_DATABASE"]))
        {
            throw new InvalidOperationException(
                "OOP TestHost requires an explicit GAMECLUB_DATABASE on ProcessStartInfo (OutOfProcessTestDatabase).");
        }
    }

    private static string ResolveRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 10; i++)
        {
            if (File.Exists(Path.Combine(dir, "GameClub.slnx")))
            {
                return dir;
            }

            dir = Path.GetDirectoryName(dir) ?? dir;
        }

        throw new InvalidOperationException("Could not locate repository root for GameClub.Server.TestHost.");
    }

    private static string ResolveTestHostDll(string repoRoot)
    {
        var fromEnv = Environment.GetEnvironmentVariable("GAMECLUB_SERVER_DLL");
        if (!string.IsNullOrWhiteSpace(fromEnv) && File.Exists(fromEnv))
        {
            return fromEnv;
        }

        var candidates = new[]
        {
            Path.Combine(repoRoot, "tests/GameClub.Server.TestHost/bin/Release/net10.0/GameClub.Server.TestHost.dll"),
            Path.Combine(repoRoot, "tests/GameClub.Server.TestHost/bin/Debug/net10.0/GameClub.Server.TestHost.dll"),
        };
        foreach (var path in candidates)
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new InvalidOperationException("GameClub.Server.TestHost.dll not found; build the test host before running live outage tests.");
    }

    private static string ResolveHostArgsFromEnvironment()
    {
        var fromEnv = Environment.GetEnvironmentVariable("GAMECLUB_SERVER_HOST_ARGS");
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            return fromEnv.Trim();
        }

        return PcSpecialBandHarnessEnv.DayBandHostArgs();
    }
}
#endif