using System;
using System.IO;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class ShellBlankRaceArtifactReporterTests
{
    [Fact]
    public void archive_failure_after_test_failure_writes_note_only()
    {
        var err = CaptureStderr(() =>
            ShellBlankRaceArtifactReporter.ReportArchiveFailure(testAlreadyFailed: true, "missing logs dir"));
        Assert.Contains(ShellBlankRaceArtifactReporter.NotePrefix, err, StringComparison.Ordinal);
        Assert.DoesNotContain(ShellBlankRaceArtifactReporter.InfraPrefix, err, StringComparison.Ordinal);
    }

    [Fact]
    public void archive_failure_without_prior_test_failure_throws_infra()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            ShellBlankRaceArtifactReporter.ReportArchiveFailure(testAlreadyFailed: false, "missing logs dir"));
        Assert.StartsWith(ShellBlankRaceArtifactReporter.InfraPrefix, ex.Message, StringComparison.Ordinal);
    }

    private static string CaptureStderr(Action action)
    {
        var prior = Console.Error;
        try
        {
            using var writer = new StringWriter();
            Console.SetError(writer);
            action();
            return writer.ToString();
        }
        finally
        {
            Console.SetError(prior);
        }
    }
}
