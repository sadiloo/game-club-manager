using System;

namespace GameClub.Shell.Shell;

/// <summary>
/// Non-blank loading/placeholder document shown immediately after WebView2 init,
/// before the first <c>/operator/</c> panel navigation (never <c>about:blank</c>).
/// </summary>
public static class ShellPanelLoadingHtml
{
    public const string DocumentMarker = "gcm-shell-panel-loading";

    public static string BuildHtml()
    {
        return
            "<!DOCTYPE html><html lang=\"fa\" dir=\"rtl\" data-shell-panel-loading=\"1\" id=\""
            + DocumentMarker
            + "\"><head><meta charset=\"utf-8\"/><title>Loading</title>"
            + "<style>html,body{margin:0;height:100%;background:#111;color:#ddd;"
            + "font-family:Tahoma,sans-serif;display:flex;align-items:center;justify-content:center}</style>"
            + "</head><body><p>در حال بارگذاری پنل…</p></body></html>";
    }

    public static string BuildDataUri()
    {
        return "data:text/html;charset=utf-8," + Uri.EscapeDataString(BuildHtml());
    }

    public static bool IsLoadingDataUri(string? uri)
    {
        if (uri is null || uri.Length == 0)
        {
            return false;
        }

        if (!uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return uri.IndexOf(DocumentMarker, StringComparison.Ordinal) >= 0;
    }
}
