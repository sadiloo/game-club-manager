using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.ServiceProcess;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GameClub.Shell.Shell;

public enum TrayIconState
{
    Green,
    Yellow,
    Red,
}

public interface IServiceControllerSeam
{
    bool ServiceExists { get; }
    ServiceControllerStatus Status { get; }
    DateTime? ProcessStartLocalTime { get; }
    void Start();
    void Stop();
    bool WaitForStatus(ServiceControllerStatus status, TimeSpan timeout);
}

public interface IShellNotificationSeam
{
    void ShowUnexpectedStop(bool noAnswer);
    int UnexpectedStopCount { get; }
    int NoAnswerStopCount { get; }
    void ResetCounts();
    void ShowBalloon(string title, string text);
    string? LastUnexpectedStopTitle { get; }
    string? LastUnexpectedStopBody { get; }
}

public interface IHttpProbeSeam
{
    bool TryGetOperatorOk(out int statusCode);

    bool TryGetOperatorOk(out int statusCode, int timeoutMilliseconds);

    bool TryGetPanelOk(out int statusCode);

    bool TryGetPanelOk(out int statusCode, int timeoutMilliseconds);
}

public sealed class ProductionServiceControllerSeam : IServiceControllerSeam
{
    public bool ServiceExists
    {
        get
        {
            try
            {
                using var sc = new ServiceController(ShellPaths.ServiceName);
                _ = sc.Status;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public ServiceControllerStatus Status
    {
        get
        {
            using var sc = new ServiceController(ShellPaths.ServiceName);
            sc.Refresh();
            return sc.Status;
        }
    }

    public DateTime? ProcessStartLocalTime
    {
        get
        {
            try
            {
                using var sc = new ServiceController(ShellPaths.ServiceName);
                if (sc.Status != ServiceControllerStatus.Running)
                {
                    return null;
                }

                var pid = ShellNative.GetServiceProcessId(sc.ServiceName);
                if (pid <= 0)
                {
                    return null;
                }

                return ShellNative.GetProcessStartTime(pid);
            }
            catch
            {
                return null;
            }
        }
    }

    public void Start()
    {
        using var sc = new ServiceController(ShellPaths.ServiceName);
        sc.Start();
    }

    public void Stop()
    {
        using var sc = new ServiceController(ShellPaths.ServiceName);
        sc.Stop();
    }

    public bool WaitForStatus(ServiceControllerStatus status, TimeSpan timeout)
    {
        using var sc = new ServiceController(ShellPaths.ServiceName);
        try
        {
            sc.WaitForStatus(status, timeout);
            return sc.Status == status;
        }
        catch
        {
            return false;
        }
    }
}

public sealed class ProductionNotificationSeam : IShellNotificationSeam
{
    public int UnexpectedStopCount { get; private set; }
    public int NoAnswerStopCount { get; private set; }
    public string? LastUnexpectedStopTitle { get; private set; }
    public string? LastUnexpectedStopBody { get; private set; }

    public void ShowUnexpectedStop(bool noAnswer)
    {
        if (noAnswer)
        {
            NoAnswerStopCount++;
            LastUnexpectedStopTitle = "سرور پاسخ نمی‌دهد";
            LastUnexpectedStopBody = "از منوی کنار ساعت «توقف سرور» و بعد «شروع سرور» را بزنید.";
            try
            {
                ShellTrayHost.CurrentNotifyIcon?.ShowBalloonTip(
                    5000,
                    "\u200f" + LastUnexpectedStopTitle,
                    "\u200f" + LastUnexpectedStopBody,
                    System.Windows.Forms.ToolTipIcon.Warning);
            }
            catch
            {
            }

            return;
        }

        UnexpectedStopCount++;
        LastUnexpectedStopTitle = "سرور چک‌پوینت متوقف شد";
        LastUnexpectedStopBody = "از منوی کنار ساعت «شروع سرور» را بزنید.";
        try
        {
            ShellTrayHost.CurrentNotifyIcon?.ShowBalloonTip(
                5000,
                "\u200f" + LastUnexpectedStopTitle,
                "\u200f" + LastUnexpectedStopBody,
                System.Windows.Forms.ToolTipIcon.Warning);
        }
        catch
        {
        }
    }

    public void ResetCounts()
    {
        UnexpectedStopCount = 0;
        NoAnswerStopCount = 0;
    }

    public void ShowBalloon(string title, string text)
    {
        try
        {
            ShellTrayHost.CurrentNotifyIcon?.ShowBalloonTip(5000, "\u200f" + title, "\u200f" + text, System.Windows.Forms.ToolTipIcon.Info);
        }
        catch
        {
        }
    }
}

public sealed class ProductionHttpProbeSeam : IHttpProbeSeam
{
    public bool TryGetOperatorOk(out int statusCode) =>
        TryGetOperatorOk(out statusCode, HttpProbeRequestTimeoutPolicy.StandardMilliseconds);

    public bool TryGetPanelOk(out int statusCode) =>
        TryGetPanelOk(out statusCode, HttpProbeRequestTimeoutPolicy.StandardMilliseconds);

    public bool TryGetOperatorOk(out int statusCode, int timeoutMilliseconds)
    {
        statusCode = 0;
        try
        {
            var request = System.Net.WebRequest.Create(ShellSeams.ResolveHttpProbeUrl());
            HttpProbeRequestTimeoutPolicy.Apply(request, timeoutMilliseconds);
            using var response = (System.Net.HttpWebResponse)request.GetResponse();
            statusCode = (int)response.StatusCode;
            return statusCode is >= 200 and < 300;
        }
        catch (System.Net.WebException ex) when (ex.Response is System.Net.HttpWebResponse errorResponse)
        {
            statusCode = (int)errorResponse.StatusCode;
            return false;
        }
        catch
        {
            return false;
        }
    }

    public bool TryGetPanelOk(out int statusCode, int timeoutMilliseconds)
    {
        statusCode = 0;
        try
        {
            var request = System.Net.WebRequest.Create(ShellSeams.ResolvePanelUrl());
            HttpProbeRequestTimeoutPolicy.Apply(request, timeoutMilliseconds);
            using var response = (System.Net.HttpWebResponse)request.GetResponse();
            statusCode = (int)response.StatusCode;
            return statusCode is >= 200 and < 300;
        }
        catch (System.Net.WebException ex) when (ex.Response is System.Net.HttpWebResponse errorResponse)
        {
            statusCode = (int)errorResponse.StatusCode;
            return false;
        }
        catch
        {
            return false;
        }
    }
}

public readonly record struct ShellMessageBoxRequest(
    string Text,
    string Caption,
    MessageBoxButtons Buttons,
    MessageBoxIcon Icon,
    MessageBoxDefaultButton DefaultButton);

public static class ShellSeams
{
    public static IServiceControllerSeam Service { get; set; } = new ProductionServiceControllerSeam();
    public static IShellNotificationSeam Notifications { get; set; } = new ProductionNotificationSeam();
    public static IHttpProbeSeam HttpProbe { get; set; } = new ProductionHttpProbeSeam();
    public static Func<int>? ReadOpenSessionCount { get; set; }
    public static Func<LocalServerStatusDto?>? ReadLocalStatus { get; set; }
    public static bool TrayStopInProgress { get; private set; }

    internal static bool TrayStopObserved { get; set; }

    public static Action<bool, string, string>? TrayStopInProgressTrace { get; set; }

    public static Action<int>? OnPollerTickTrace { get; set; }

    public static Func<ProcessStartInfo, Process?>? StartElevatedProcess { get; set; }

    public static void SetTrayStopInProgress(bool value, string caller)
    {
        TrayStopInProgress = value;
        if (value)
        {
            TrayStopObserved = false;
        }

        TrayStopInProgressTrace?.Invoke(value, caller, Environment.StackTrace);
    }
    public static Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;
    public static Func<TimeSpan> SystemUptime { get; set; } = () => TimeSpan.FromMilliseconds(Environment.TickCount & int.MaxValue);
    public static Func<string, bool>? MaintenanceFlagExists { get; set; }
    public static Func<ShellMessageBoxRequest, DialogResult>? MessageBoxHandler { get; set; }
    public static ShellMessageBoxRequest? LastMessageBoxRequest { get; set; }
    public static Action? BeforeBuildSnapshot { get; set; }

    /// <summary>
    /// Test seam: awaited immediately after EnsureCoreWebView2Async returns, before the _closed abort.
    /// Must be async (not a blocking Action) so the STA dispatcher can run Close while the gate is held.
    /// </summary>
    public static Func<Task>? AfterEnsureCoreWebView2Async { get; set; }

    /// <summary>
    /// Test seam: awaited immediately after ShowInitialLoadingPlaceholderAsync returns, before the _closed abort.
    /// Must be async (not a blocking Action) so the STA dispatcher can run Close while the gate is held.
    /// </summary>
    public static Func<Task>? AfterShowInitialLoadingPlaceholderAsync { get; set; }

    /// <summary>
    /// Test seam: awaited in <c>RecreatePanelWebViewAsync</c> immediately after
    /// <c>CoreWebView2Environment.CreateAsync</c> returns, before the post-create <c>_closed</c> abort
    /// and before re-subscribing <c>BrowserProcessExited</c>.
    /// Must be async so the STA dispatcher can run Close while the gate is held.
    /// </summary>
    public static Func<Task>? AfterRecreateCreateEnvironmentAsync { get; set; }

    /// <summary>
    /// Test seam: awaited in <c>RecreatePanelWebViewAsync</c> after <c>EnsureCoreWebView2Async</c>
    /// and the null-core check, before the post-ensure <c>_closed</c> abort and Wire.
    /// Must be async so the STA dispatcher can run Close while the gate is held.
    /// </summary>
    public static Func<Task>? AfterRecreateEnsureCoreWebView2Async { get; set; }

    public static Action? OnTickEntered { get; set; }
    public static Action? OnTickSkippedReentrant { get; set; }

    public static string? PanelNavigationUrlOverride { get; set; }

    public static string? PanelOriginOverride
    {
        get => ShellPaths.AllowedPanelOriginOverride;
        set => ShellPaths.AllowedPanelOriginOverride = value;
    }

    public static string? HttpProbeUrlOverride { get; set; }

    public static string ResolvePanelUrl() => PanelNavigationUrlOverride ?? ShellPaths.PanelUrl;

    public static string ResolveHttpProbeUrl() => HttpProbeUrlOverride ?? ResolvePanelUrl();

    public static DialogResult ShowMessageBox(
        string text,
        string caption,
        MessageBoxButtons buttons,
        MessageBoxIcon icon,
        MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
    {
        var request = new ShellMessageBoxRequest(text, caption, buttons, icon, defaultButton);
        LastMessageBoxRequest = request;
        if (MessageBoxHandler is not null)
        {
            return MessageBoxHandler(request);
        }

        return MessageBox.Show(
            text,
            caption,
            buttons,
            icon,
            defaultButton,
            MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
    }

    public static Action<string>? ShellLogWrite { get; set; }

    public static Action<string, string, ToolTipIcon>? BalloonShownForTests { get; set; }

    internal static void WriteShellLog(string message)
    {
        var write = ShellLogWrite ?? ShellFileLog.Write;
        write(message);
    }

    internal static void ShowAutostartRegistryFailureBalloon()
    {
        var text = ShellAutostartCopy.BalloonLine1
                   + ShellAutostartCopy.BalloonLineSeparator
                   + ShellAutostartCopy.BalloonLine2;
        NotifyBalloonTip(5000, ShellAutostartCopy.BalloonTitle, text, ToolTipIcon.Warning);
    }

    internal static void NotifyBalloonTip(int timeoutMs, string title, string text, ToolTipIcon icon)
    {
        var prefixedTitle = "\u200f" + title;
        var prefixedText = "\u200f" + text;
        try
        {
            if (BalloonShownForTests is not null)
            {
                try
                {
                    BalloonShownForTests(prefixedTitle, prefixedText, icon);
                }
                catch
                {
                }
            }

            ShellTrayHost.CurrentNotifyIcon?.ShowBalloonTip(timeoutMs, prefixedTitle, prefixedText, icon);
        }
        catch
        {
        }
    }
}
