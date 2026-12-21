#if NET48
using System;
using System.Text.Json;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

/// <summary>
/// Pure offline-page sample predicate for PlanA waits (Issue #81 / AC-1).
/// Empty, whitespace, "null", non-JSON, and non-offline objects are "not yet" (false) — never throw.
/// </summary>
internal static class PanelOfflineSampleParse
{
    internal const string OfflineTitleNeedle = "پنل در دسترس نیست";

    /// <summary>
    /// Returns true only when <paramref name="sample"/> is a JSON object with
    /// protocol <c>data:</c>, offline attribute <c>1</c>, and a title containing
    /// <see cref="OfflineTitleNeedle"/>. Empty samples return false (M-02).
    /// </summary>
    public static bool TryParseOfflineSample(string? sample)
    {
        if (sample is null || string.IsNullOrWhiteSpace(sample))
        {
            return false;
        }

        var text = sample;
        var trimmed = text.TrimStart();
        if (trimmed.Length == 0 || trimmed[0] != '{')
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var root = doc.RootElement;
            if (!root.TryGetProperty("protocol", out var protocolEl)
                || !root.TryGetProperty("offline", out var offlineEl)
                || !root.TryGetProperty("title", out var titleEl))
            {
                return false;
            }

            var protocol = protocolEl.GetString() ?? "";
            var offline = offlineEl.ValueKind == JsonValueKind.Null
                ? null
                : offlineEl.GetString();
            var title = titleEl.GetString() ?? "";

            return protocol == "data:"
                && offline == "1"
                && title.Contains(OfflineTitleNeedle, StringComparison.Ordinal);
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
#endif
