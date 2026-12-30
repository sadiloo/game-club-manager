using System.Windows;
using GameClub.Kiosk.Core.Setup;
using KioskVisualTheme = GameClub.Kiosk.Core.Setup.KioskVisualTheme;

namespace GameClub.Kiosk.Themes;

/// <summary>
/// Swaps merged theme dictionaries (§0.4). Default is dark; no user toggle in MVP-B.
/// </summary>
public static class KioskThemeResources
{
    private static KioskVisualTheme _current = KioskVisualTheme.Dark;

    public static event EventHandler? ThemeChanged;

    public static KioskVisualTheme Current
    {
        get => _current;
        set
        {
            if (_current == value)
            {
                return;
            }

            _current = value;
            ApplyToApplicationResources();
            ThemeChanged?.Invoke(null, EventArgs.Empty);
        }
    }

    public static void ApplyInstallDefault()
    {
        _current = new KioskThemePreferences().LoadOrDefault();
        ApplyToApplicationResources();
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    public static void ToggleAndPersist()
    {
        _current = KioskThemeStrings.TargetThemeAfterToggle(_current);
        new KioskThemePreferences().Save(_current);
        ApplyToApplicationResources();
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    public static Uri BrandMarkPackUri(string relativePath)
    {
        return new Uri("pack://application:,,,/GameClub.Kiosk;component/" + relativePath, UriKind.Absolute);
    }

    public static void ApplyToApplicationResources()
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        var source = _current == KioskVisualTheme.Dark ? "Themes/Dark.xaml" : "Themes/Light.xaml";
        var theme = new ResourceDictionary { Source = BrandMarkPackUri(source) };
        for (var i = app.Resources.MergedDictionaries.Count - 1; i >= 0; i--)
        {
            var existing = app.Resources.MergedDictionaries[i].Source?.OriginalString ?? string.Empty;
            if (existing.EndsWith("Themes/Dark.xaml", StringComparison.OrdinalIgnoreCase)
                || existing.EndsWith("Themes/Light.xaml", StringComparison.OrdinalIgnoreCase)
                || existing.IndexOf("Themes/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                app.Resources.MergedDictionaries.RemoveAt(i);
            }
        }

        app.Resources.MergedDictionaries.Add(theme);
    }
}
