#if NET48
using System;
using System.IO;
using System.Security;
using GameClub.Shell.Shell;

namespace GameClub.Shell.Windows.IntegrationTests.Fakes;

internal sealed class ThrowingAutostartStore : IAutostartStore
{
    private readonly Func<Exception>? _onGet;
    private readonly Func<Exception>? _onSet;
    private readonly Func<Exception>? _onDelete;
    private readonly Func<Exception>? _onIsOptedOut;
    private readonly Func<Exception>? _onSetOptedOut;
    private readonly AutostartRegistry.MemoryAutostartStore _inner = new();
    private readonly Func<Exception>? _onReReadAfterSet;

    internal ThrowingAutostartStore(
        Func<Exception>? onGet = null,
        Func<Exception>? onSet = null,
        Func<Exception>? onDelete = null,
        Func<Exception>? onIsOptedOut = null,
        Func<Exception>? onSetOptedOut = null,
        Func<Exception>? onReReadAfterSet = null)
    {
        _onGet = onGet;
        _onSet = onSet;
        _onDelete = onDelete;
        _onIsOptedOut = onIsOptedOut;
        _onSetOptedOut = onSetOptedOut;
        _onReReadAfterSet = onReReadAfterSet;
    }

    private int _getCount;

    public string? GetRunValue()
    {
        _getCount++;
        if (_onReReadAfterSet is not null && _getCount > 1)
        {
            throw _onReReadAfterSet();
        }

        if (_onGet is not null)
        {
            throw _onGet();
        }

        return _inner.GetRunValue();
    }

    public void SetRunValue(string value)
    {
        if (_onSet is not null)
        {
            throw _onSet();
        }

        _inner.SetRunValue(value);
    }

    public void DeleteRunValue()
    {
        if (_onDelete is not null)
        {
            throw _onDelete();
        }

        _inner.DeleteRunValue();
    }

    public bool IsOptedOut()
    {
        if (_onIsOptedOut is not null)
        {
            throw _onIsOptedOut();
        }

        return _inner.IsOptedOut();
    }

    public void SetOptedOut(bool optedOut)
    {
        if (_onSetOptedOut is not null)
        {
            throw _onSetOptedOut();
        }

        _inner.SetOptedOut(optedOut);
    }

    internal static UnauthorizedAccessException Uae() => new("test");
    internal static SecurityException Sec() => new("test");
    internal static IOException Io() => new("test");
}
#endif
