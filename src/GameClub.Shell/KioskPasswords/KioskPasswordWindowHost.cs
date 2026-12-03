using System;
using System.Windows;

namespace GameClub.Shell.KioskPasswords;

internal static class KioskPasswordWindowHost
{
    private static KioskPasswordsWindow? _instance;

    public static void ShowOrActivate(Window? owner = null)
    {
        if (_instance is { IsLoaded: true })
        {
            if (owner is not null)
            {
                _instance.Owner = owner;
            }

            if (_instance.WindowState == WindowState.Minimized)
            {
                _instance.WindowState = WindowState.Normal;
            }

            _instance.Activate();
            _instance.Focus();
            return;
        }

        _instance = new KioskPasswordsWindow();
        if (owner is { IsLoaded: true })
        {
            _instance.Owner = owner;
            _instance.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }

        _instance.Closed += (sender, _) =>
        {
            if (ReferenceEquals(_instance, sender))
            {
                _instance = null;
            }
        };
        _instance.Show();
    }

    internal static KioskPasswordsWindow? CurrentForTests => _instance;
}