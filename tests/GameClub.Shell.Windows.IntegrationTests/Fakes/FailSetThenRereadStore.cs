#if NET48
using System;
using System.IO;
using System.Security;
using GameClub.Shell.Shell;

namespace GameClub.Shell.Windows.IntegrationTests.Fakes;

/// <summary>First read succeeds; set throws; every read after a failed set throws (T1.8 case c).</summary>
internal sealed class FailSetThenRereadStore : IAutostartStore
{
    private int _setAttempts;

    public string? GetRunValue()
    {
        if (_setAttempts > 0)
        {
            throw new UnauthorizedAccessException("reread");
        }

        return null;
    }

    public void SetRunValue(string value)
    {
        _setAttempts++;
        throw new UnauthorizedAccessException("set");
    }

    public void DeleteRunValue() => throw new UnauthorizedAccessException("delete");

    public bool IsOptedOut() => false;

    public void SetOptedOut(bool optedOut)
    {
        if (optedOut)
        {
            throw new SecurityException("optout");
        }
    }
}
#endif
