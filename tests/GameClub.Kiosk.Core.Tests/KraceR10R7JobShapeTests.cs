using System.Text.RegularExpressions;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>
/// K-RACE r10 F5: pin the krace-r7-flake job/script shape to CI's net48 firewall phase.
/// Reads files from the repo; does not execute Windows integration.
/// </summary>
public sealed class KraceR10R7JobShapeTests
{
    private static string RepoRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "GameClub.slnx")))
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }

            throw new InvalidOperationException("KRACE_R10_F5_REPO_ROOT_MISSING");
        }
    }

    private static string Read(string relative)
    {
        var path = Path.Combine(RepoRoot, relative);
        Assert.True(File.Exists(path), "KRACE_R10_F5_FILE_MISSING " + relative);
        return File.ReadAllText(path);
    }

    [Fact]
    public void r7_flake_script_and_workflow_match_ci_firewall_phase_shape()
    {
        Console.WriteLine("KRACE_R10_F5_BODY_START");

        var script = Read("specs/002-k-race-monotonic-offer/r7-flake/run-r7-flake.ps1");
        var workflow = Read(".github/workflows/k-race-repro.yml");

        Console.WriteLine(
            "KRACE_R10_F5_BEFORE_ASSERT scriptLen=" + script.Length
            + " workflowLen=" + workflow.Length);

        // Measured test invocation (testArgs), not the prerequisite builds, must be net48.
        Assert.True(
            Regex.IsMatch(
                script,
                @"(?s)\$testArgs\s*=\s*@\([\s\S]*?""-f"",\s*""net48""",
                RegexOptions.CultureInvariant),
            "KRACE_R10_F5_NOT_NET48");
        Assert.False(
            Regex.IsMatch(
                script,
                @"(?s)\$testArgs\s*=\s*@\([\s\S]*?""-f"",\s*""net10\.0""",
                RegexOptions.CultureInvariant),
            "KRACE_R10_F5_STILL_NET10");

        Assert.True(
            script.Contains("Set-CiRunnerInternetExtraAllow", StringComparison.Ordinal)
            || script.Contains("CHECKPOINT_INTERNET_EXTRA_ALLOW", StringComparison.Ordinal),
            "KRACE_R10_F5_NO_EXTRA_ALLOW");

        Assert.True(
            script.Contains("GameClub.Server.TestHost", StringComparison.Ordinal)
            && (script.Contains("Start-CiGameClubTestHost", StringComparison.Ordinal)
                || script.Contains("Start-R7TestHost", StringComparison.Ordinal)
                || script.Contains("Start-Process", StringComparison.Ordinal)),
            "KRACE_R10_F5_NO_TESTHOST");

        Assert.True(
            script.Contains("ci-firewall-restore.ps1", StringComparison.Ordinal),
            "KRACE_R10_F5_NO_RESTORE");

        Assert.True(
            script.Contains("SETUP_FAILED", StringComparison.Ordinal),
            "KRACE_R10_F5_NO_SETUP_FAILED_MARKER");

        Assert.True(
            script.Contains("--list-tests", StringComparison.Ordinal),
            "KRACE_R10_F5_NO_LIST_TESTS");

        // Workflow must restore firewall in an always() step (like ci.yml).
        Assert.True(
            Regex.IsMatch(
                workflow,
                @"krace-r7-flake[\s\S]*?ci-firewall-restore\.ps1[\s\S]*?-Restore",
                RegexOptions.CultureInvariant),
            "KRACE_R10_F5_WORKFLOW_NO_RESTORE");

        Assert.True(
            Regex.IsMatch(
                workflow,
                @"krace-r7-flake:[\s\S]*?if:\s*always\(\)[\s\S]*?ci-firewall-restore\.ps1",
                RegexOptions.CultureInvariant),
            "KRACE_R10_F5_WORKFLOW_RESTORE_NOT_ALWAYS");

        Console.WriteLine("KRACE_R10_F5_BODY_END");
    }
}
