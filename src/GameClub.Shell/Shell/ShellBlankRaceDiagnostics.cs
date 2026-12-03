using System;

namespace GameClub.Shell.Shell;

/// <summary>
/// Optional CI/diagnostic trace for shell-blank race hunts. No effect unless <c>GCM_SHELL_BLANK_RACE=1</c>.
/// </summary>
internal static class ShellBlankRaceDiagnostics
{
    internal static bool IsEnabledForTests => IsEnabledCore();

    internal static void LogNavigationStarting(ulong navigationId, string uri, bool offlineShown)
    {
        if (!IsEnabledCore())
        {
            return;
        }

        ShellFileLog.Write(
            $"SHELL-BLANK-RACE UTC={DateTime.UtcNow:O} thread={Environment.CurrentManagedThreadId} phase=nav-starting "
            + $"navId={navigationId} uri={SanitizeUri(uri)} offlineShown={offlineShown}");
    }

    internal static void LogNavigationCompleted(
        ulong navigationId,
        bool isSuccess,
        string webError,
        int httpStatus,
        string startUri,
        string currentUri,
        bool offlineShown,
        string? offlineState)
    {
        if (!IsEnabledCore())
        {
            return;
        }

        ShellFileLog.Write(
            $"SHELL-BLANK-RACE UTC={DateTime.UtcNow:O} thread={Environment.CurrentManagedThreadId} phase=nav-completed "
            + $"navId={navigationId} isSuccess={isSuccess} webError={webError} http={httpStatus} "
            + $"startUri={SanitizeUri(startUri)} currentUri={SanitizeUri(currentUri)} offlineShown={offlineShown} "
            + $"offlineState={offlineState ?? ""}");
    }

    internal static void LogPresentOffline(string phase, string state, string currentUri, bool offlineShown)
    {
        if (!IsEnabledCore())
        {
            return;
        }

        ShellFileLog.Write(
            $"SHELL-BLANK-RACE UTC={DateTime.UtcNow:O} thread={Environment.CurrentManagedThreadId} phase={phase} "
            + $"offlineState={state} currentUri={SanitizeUri(currentUri)} offlineShown={offlineShown}");
    }

    internal static void LogPanelNavTimeout(
        ulong navigationId,
        double ageSec,
        bool offlineShown,
        bool loadFailing,
        string currentUri)
    {
        if (!IsEnabledCore())
        {
            return;
        }

        ShellFileLog.Write(
            $"SHELL-BLANK-RACE UTC={DateTime.UtcNow:O} thread={Environment.CurrentManagedThreadId} phase=panel-nav-timeout "
            + $"navId={navigationId} ageSec={ageSec:F1} offlineShown={offlineShown} loadFailing={loadFailing} "
            + $"currentUri={SanitizeUri(currentUri)}");
    }

    private static bool IsEnabledCore()
    {
        var raw = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE");
        return string.Equals(raw, "1", StringComparison.Ordinal);
    }

    private static string SanitizeUri(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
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