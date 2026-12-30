using System;
using System.Collections.Concurrent;
using System.Threading;

namespace GameClub.Shell.Shell;

internal static class NativeMessaging
{
    public const string ShowEventName = @"Local\CheckpointShell.Show";

#if !NETFRAMEWORK
    private static readonly ConcurrentDictionary<string, EventWaitHandle> LinuxNamedEvents = new(StringComparer.Ordinal);
#endif

    public static void SignalExistingInstance()
    {
        SignalExistingInstance(ShowEventName);
    }

    public static void SignalExistingInstance(string eventName)
    {
        EventWaitHandle? handle = null;
        var ownsHandle = false;
        try
        {
            handle = OpenShowEvent(eventName, create: false);
#if NETFRAMEWORK
            ownsHandle = true;
#else
            ownsHandle = OperatingSystem.IsWindows();
#endif
            handle.Set();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            if (ownsHandle)
            {
                handle?.Dispose();
            }
        }
    }

    public static IDisposable StartShowWait(Action onShow)
    {
        return StartShowWait(ShowEventName, onShow);
    }

    public static IDisposable StartShowWait(string eventName, Action onShow)
    {
        if (onShow is null)
        {
            throw new ArgumentNullException(nameof(onShow));
        }

        return new ShowWait(eventName, onShow);
    }

    private static EventWaitHandle OpenShowEvent(string eventName, bool create)
    {
#if NETFRAMEWORK
        return create
            ? new EventWaitHandle(false, EventResetMode.AutoReset, eventName)
            : EventWaitHandle.OpenExisting(eventName);
#else
        if (OperatingSystem.IsWindows())
        {
            return create
                ? new EventWaitHandle(false, EventResetMode.AutoReset, eventName)
                : EventWaitHandle.OpenExisting(eventName);
        }

        if (create)
        {
            return LinuxNamedEvents.GetOrAdd(
                eventName,
                _ => new EventWaitHandle(false, EventResetMode.AutoReset));
        }

        if (LinuxNamedEvents.TryGetValue(eventName, out var existing))
        {
            return existing;
        }

        throw new WaitHandleCannotBeOpenedException();
#endif
    }

    private sealed class ShowWait : IDisposable
    {
        private readonly Action _onShow;
        private readonly EventWaitHandle _handle;
        private readonly RegisteredWaitHandle _registered;
        private readonly bool _ownsHandle;
        private int _disposed;

        public ShowWait(string eventName, Action onShow)
        {
            _onShow = onShow;
            _handle = OpenShowEvent(eventName, create: true);
#if NETFRAMEWORK
            _ownsHandle = true;
#else
            _ownsHandle = OperatingSystem.IsWindows();
#endif
            _registered = ThreadPool.RegisterWaitForSingleObject(
                _handle,
                OnSignaled,
                null,
                Timeout.Infinite,
                false);
        }

        private void OnSignaled(object? state, bool timedOut)
        {
            if (timedOut || Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            _onShow();
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            _registered.Unregister(null);
            if (_ownsHandle)
            {
                _handle.Dispose();
            }
        }
    }
}
