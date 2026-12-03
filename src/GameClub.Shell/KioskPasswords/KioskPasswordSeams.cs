using System;
using System.Net.Http;

namespace GameClub.Shell.KioskPasswords;

internal static class KioskPasswordSeams
{
    public static Func<bool> IsServerRunning { get; set; } = () => true;

    public static Func<HttpMessageHandler>? CreateHttpHandlerForTests { get; set; }
}