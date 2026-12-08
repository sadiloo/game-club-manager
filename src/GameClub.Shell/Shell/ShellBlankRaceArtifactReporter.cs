using System;

namespace GameClub.Shell.Shell;

/// <summary>
/// CI race artifact archiving: never mask an original test failure from cleanup.
/// </summary>
internal static class ShellBlankRaceArtifactReporter
{
    internal const string InfraPrefix = "SHELL-BLANK-RACE-ARTIFACT-INFRA:";

    internal const string NotePrefix = "SHELL-BLANK-RACE-ARTIFACT-NOTE:";

    /// <summary>
    /// When <paramref name="testAlreadyFailed"/> is true, writes a secondary note only.
    /// Otherwise throws so the run is classified as infrastructure failure.
    /// </summary>
    internal static void ReportArchiveFailure(bool testAlreadyFailed, string detail)
    {
        if (string.IsNullOrWhiteSpace(detail))
        {
            return;
        }

        if (testAlreadyFailed)
        {
            Console.Error.WriteLine($"{NotePrefix} {detail}");
            return;
        }

        throw new InvalidOperationException($"{InfraPrefix} {detail}");
    }
}
