using System;
using System.IO;
using System.Security;
using GameClub.Shell.Shell;

namespace GameClub.Shell.Tests;

internal sealed class ThrowingAutostartStore : IAutostartStore
{
    private readonly Func<Exception>? _onGet;
    private readonly Func<Exception>? _onSet;
    private readonly Func<Exception>? _onDelete;
    private readonly Func<Exception>? _onIsOptedOut;
    private readonly Func<Exception>? _onSetOptedOut;
    private readonly AutostartRegistry.MemoryAutostartStore _inner = new();

    internal ThrowingAutostartStore(
        Func<Exception>? onGet = null,
        Func<Exception>? onSet = null,
        Func<Exception>? onDelete = null,
        Func<Exception>? onIsOptedOut = null,
        Func<Exception>? onSetOptedOut = null)
    {
        _onGet = onGet;
        _onSet = onSet;
        _onDelete = onDelete;
        _onIsOptedOut = onIsOptedOut;
        _onSetOptedOut = onSetOptedOut;
    }

    public string? GetRunValue()
    {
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

    internal static Exception Uae() => new UnauthorizedAccessException("test");
    internal static Exception Sec() => new SecurityException("test");
    internal static Exception Io() => new IOException("test");
}
