using System;

namespace GameClub.Shell.KioskPasswords;

internal static class KioskPasswordWindowHost
{
    private static KioskPasswordsWindow? _instance;

    public static void ShowOrActivate(Action? openWindow = null)
    {
        if (_instance is { IsLoaded: true })
        {
            _instance.Activate();
            _instance.Focus();
            return;
        }

        _instance = new KioskPasswordsWindow();
        _instance.Closed += (_, _) => _instance = null;
        _instance.Show();
        openWindow?.Invoke();
    }

    internal static KioskPasswordsWindow? CurrentForTests => _instance;
}