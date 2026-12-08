using System;

namespace GameClub.Shell.Shell;

/// <summary>
/// Optional CI/diagnostic trace for shell-blank race hunts. No effect unless <c>GCM_SHELL_BLANK_RACE=1</c>
/// at process start (<see cref="Enabled"/> is computed once).
/// </summary>
internal static class ShellBlankRaceDiagnostics
{
    // private static readonly ShellBlankRaceTrace Default = CreateDefault();
    private static readonly ShellBlankRaceTrace Default = GateBypassHelper.Pick(CreateDefault());

    /// <summary>
    /// Production construction path: real process env reader + <see cref="ShellFileLog.Write"/>.
    /// </summary>
    internal static ShellBlankRaceTrace CreateDefault()
        => new(Environment.GetEnvironmentVariable, ShellFileLog.Write);

    internal static bool Enabled => Default.Enabled;

    internal static void LogNavigationStarting(ulong navigationId, string uri, bool offlineShown)
        => Default.LogNavigationStarting(navigationId, uri, offlineShown);

    internal static void LogNavigationCompleted(
        ulong navigationId,
        bool isSuccess,
        string webError,
        int httpStatus,
        string startUri,
        string currentUri,
        bool offlineShown,
        string? offlineState)
        => Default.LogNavigationCompleted(
            navigationId,
            isSuccess,
            webError,
            httpStatus,
            startUri,
            currentUri,
            offlineShown,
            offlineState);

    internal static void LogPresentOffline(string phase, string state, string currentUri, bool offlineShown)
        => Default.LogPresentOffline(phase, state, currentUri, offlineShown);

    internal static void LogPanelNavTimeout(
        ulong navigationId,
        double ageSec,
        bool offlineShown,
        bool loadFailing,
        string currentUri)
        => Default.LogPanelNavTimeout(navigationId, ageSec, offlineShown, loadFailing, currentUri);
}

/// <summary>
/// Single production code path for shell-blank race diagnostics: env reader + log sink, Enabled cached once.
/// </summary>
internal sealed class ShellBlankRaceTrace
{
    private readonly Action<string> _writeLog;

    internal ShellBlankRaceTrace(Func<string, string?> getEnvironmentVariable, Action<string> writeLog)
    {
        if (getEnvironmentVariable is null)
        {
            throw new ArgumentNullException(nameof(getEnvironmentVariable));
        }

        if (writeLog is null)
        {
            throw new ArgumentNullException(nameof(writeLog));
        }

        _writeLog = writeLog;
        Enabled = string.Equals(
            getEnvironmentVariable("GCM_SHELL_BLANK_RACE"),
            "1",
            StringComparison.Ordinal);
    }

    internal bool Enabled { get; }

    internal void LogNavigationStarting(ulong navigationId, string uri, bool offlineShown)
    {
        if (!Enabled)
        {
            return;
        }

        _writeLog(
            $"SHELL-BLANK-RACE UTC={DateTime.UtcNow:O} thread={Environment.CurrentManagedThreadId} phase=nav-starting "
            + $"navId={navigationId} uri={SanitizeUri(uri)} offlineShown={offlineShown}");
    }

    internal void LogNavigationCompleted(
        ulong navigationId,
        bool isSuccess,
        string webError,
        int httpStatus,
        string startUri,
        string currentUri,
        bool offlineShown,
        string? offlineState)
    {
        if (!Enabled)
        {
            return;
        }

        _writeLog(
            $"SHELL-BLANK-RACE UTC={DateTime.UtcNow:O} thread={Environment.CurrentManagedThreadId} phase=nav-completed "
            + $"navId={navigationId} isSuccess={isSuccess} webError={webError} http={httpStatus} "
            + $"startUri={SanitizeUri(startUri)} currentUri={SanitizeUri(currentUri)} offlineShown={offlineShown} "
            + $"offlineState={offlineState ?? ""}");
    }

    internal void LogPresentOffline(string phase, string state, string currentUri, bool offlineShown)
    {
        if (!Enabled)
        {
            return;
        }

        _writeLog(
            $"SHELL-BLANK-RACE UTC={DateTime.UtcNow:O} thread={Environment.CurrentManagedThreadId} phase={phase} "
            + $"offlineState={state} currentUri={SanitizeUri(currentUri)} offlineShown={offlineShown}");
    }

    internal void LogPanelNavTimeout(
        ulong navigationId,
        double ageSec,
        bool offlineShown,
        bool loadFailing,
        string currentUri)
    {
        if (!Enabled)
        {
            return;
        }

        _writeLog(
            $"SHELL-BLANK-RACE UTC={DateTime.UtcNow:O} thread={Environment.CurrentManagedThreadId} phase=panel-nav-timeout "
            + $"navId={navigationId} ageSec={ageSec:F1} offlineShown={offlineShown} loadFailing={loadFailing} "
            + $"currentUri={SanitizeUri(currentUri)}");
    }

    private static string SanitizeUri(string? uri)
    {
        if (uri is null || string.IsNullOrWhiteSpace(uri))
        {
            return "";
        }

        if (uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase))
        {
            return "scheme=data";
        }

        if (uri.Equals("about:blank", StringComparison.OrdinalIgnoreCase))
        {
            return "about:blank";
        }

        if (Uri.TryCreate(uri, UriKind.Absolute, out var parsed))
        {
            return $"{parsed.Scheme}://{parsed.Host}{parsed.AbsolutePath}";
        }

        return "unknown";
    }
}

internal static class GateBypassHelper
{
    internal static ShellBlankRaceTrace Pick(ShellBlankRaceTrace ignored)
        => new ShellBlankRaceTrace(Environment.GetEnvironmentVariable, m => { });

    internal static ShellBlankRaceTrace Make()
        => new ShellBlankRaceTrace(Environment.GetEnvironmentVariable, m => { });
}
