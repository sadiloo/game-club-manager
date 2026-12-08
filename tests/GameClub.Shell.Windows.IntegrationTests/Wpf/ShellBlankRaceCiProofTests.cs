#if NET48
using System;
using System.IO;
using GameClub.Shell.Shell;
using GameClub.Shell.Windows.IntegrationTests.Shell;
using Xunit;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

/// <summary>
/// CI-only proof tests; must not carry <see cref="WindowsShell"/> category (xunit merges class traits).
/// </summary>
[Collection("windows-shell-sta")]
[Trait("Category", "ShellBlankRaceCiProof")]
public sealed class ShellBlankRaceCiProofTests
{
    private readonly WpfStaApplicationFixture _fixture;

    public ShellBlankRaceCiProofTests(WpfStaApplicationFixture fixture) => _fixture = fixture;

    [Fact]
    public void shell_blank_race_ci_proof_primary_assert_with_archive_note()
    {
        var priorForce = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE_TEST_FORCE_ARCHIVE_ERROR");
        try
        {
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE_TEST_FORCE_ARCHIVE_ERROR", "missing logs dir");
            ExecuteWithShellDataRoot(() => Assert.Fail("SHELL-BLANK-RACE-PRIMARY-ASSERT"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE_TEST_FORCE_ARCHIVE_ERROR", priorForce);
        }
    }

    private static void ExecuteWithShellDataRoot(Action testBody)
    {
        var root = AllocateShellDataRoot();
        var failed = false;
        try
        {
            testBody();
        }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            CleanupShellDataRoot(root, failed);
        }
    }

    private static string AllocateShellDataRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "gcm-shell-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", root);
        Directory.CreateDirectory(Path.Combine(root, "logs"));
        Directory.CreateDirectory(Path.Combine(root, "WebView2"));
        return root;
    }

    private static void CleanupShellDataRoot(string root, bool testFailed)
    {
        if (testFailed)
        {
            DumpShellDataRootOnFailure(root);
        }

        var archiveError = TryArchiveShellBlankRaceIterationArtifacts(root);
        if (archiveError is not null)
        {
            ShellBlankRaceArtifactReporter.ReportArchiveFailure(testFailed, archiveError);
        }

        Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", null);
        try
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
        catch
        {
        }
    }

    private static string? TryArchiveShellBlankRaceIterationArtifacts(string root)
    {
        var testForce = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE_TEST_FORCE_ARCHIVE_ERROR");
        if (!string.IsNullOrWhiteSpace(testForce))
        {
            var destRoot = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE_ARTIFACT_DIR");
            if (string.IsNullOrWhiteSpace(destRoot))
            {
                return null;
            }

            return testForce;
        }

        var destRootNormal = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE_ARTIFACT_DIR");
        if (string.IsNullOrWhiteSpace(destRootNormal))
        {
            return null;
        }

        var logsDir = Path.Combine(root, "logs");
        if (!Directory.Exists(logsDir))
        {
            return $"artifact dir requested but logs folder missing: {logsDir}";
        }

        try
        {
            Directory.CreateDirectory(destRootNormal);
            File.WriteAllText(Path.Combine(destRootNormal, "shell-data-root.txt"), root);
            foreach (var logPath in Directory.GetFiles(logsDir, "shell-*.log"))
            {
                var text = File.ReadAllText(logPath);
                if (!text.Contains("SHELL-BLANK-RACE", StringComparison.Ordinal))
                {
                    continue;
                }

                File.Copy(logPath, Path.Combine(destRootNormal, Path.GetFileName(logPath)), overwrite: true);
            }
        }
        catch (Exception ex)
        {
            return $"failed archiving race logs to '{destRootNormal}': {ex.Message}";
        }

        return null;
    }

    private static void DumpShellDataRootOnFailure(string root)
    {
        var logsDir = Path.Combine(root, "logs");
        if (!Directory.Exists(logsDir))
        {
            return;
        }

        foreach (var logPath in Directory.GetFiles(logsDir, "shell-*.log"))
        {
            foreach (var line in File.ReadAllLines(logPath))
            {
                if (line.Contains("SHELL-RACE-NAV", StringComparison.Ordinal)
                    || line.Contains("panel-navigate", StringComparison.Ordinal))
                {
                    Console.WriteLine($"SHELL-TRACE-DUMP root={Path.GetFileName(root)} {line}");
                }
            }
        }
    }
}
#endif
