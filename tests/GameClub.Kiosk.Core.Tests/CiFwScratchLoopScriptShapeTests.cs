using System;
using System.IO;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class CiFwScratchLoopScriptShapeTests
{
    [Fact]
    public void fw_scratch_loop_iteration_script_labels_setup_failed_and_waits_for_postgres()
    {
        var path = FindRepoFile("scripts/windows/ci-fw-scratch-loop-iteration.ps1");
        var text = File.ReadAllText(path);
        Assert.Contains("SETUP_FAILED", text, StringComparison.Ordinal);
        Assert.Contains("Wait-CiHarnessPostgresPortReady", text, StringComparison.Ordinal);
        Assert.Contains("FW_LOOP_PASS", text, StringComparison.Ordinal);
        Assert.Contains("FW_LOOP_HANG", text, StringComparison.Ordinal);
        Assert.Contains("ensure-ci-postgres-55432.ps1", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ci_integration_firewall_phase_bounds_hangs_and_cleans_testhost()
    {
        var integration = File.ReadAllText(FindRepoFile("scripts/windows/ci-integration.ps1"));
        Assert.Contains("--blame-hang", integration, StringComparison.Ordinal);
        Assert.Contains("dotnet-test-pc-internet-firewall", integration, StringComparison.Ordinal);
        Assert.Contains("Stop-OrphanedGameClubTestHosts", integration, StringComparison.Ordinal);
        Assert.Contains("CI_PHASE_PROGRESS", integration, StringComparison.Ordinal);
        var stopScript = File.ReadAllText(FindRepoFile("scripts/windows/ci-gameclub-testhost-stop.ps1"));
        Assert.Contains("CI_TESTHOST_ORPHAN_KILL", stopScript, StringComparison.Ordinal);
        var wpf = File.ReadAllText(FindRepoFile("scripts/windows/ci-integration-wpf-stability.ps1"));
        Assert.Contains("ci-gameclub-testhost-stop.ps1", wpf, StringComparison.Ordinal);
        Assert.Contains("wpf-stability-pre-build", wpf, StringComparison.Ordinal);
    }

    private static string FindRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(relative);
    }
}
