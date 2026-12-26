using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using GameClub.Shell.ServerControl;
using GameClub.Shell.Shell;

namespace GameClub.Shell;

public partial class App : System.Windows.Application
{
    private const string MutexName = @"Local\CheckpointShell";
    private Mutex? _mutex;
    private IDisposable? _showWait;

    public static int RunWithArgs(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

        if (args.Length >= 2 && string.Equals(args[0], "--server-control", StringComparison.OrdinalIgnoreCase))
        {
            return ServerControlProgram.Run(args[1]);
        }

        var app = new App();
        app.DispatcherUnhandledException += OnDispatcherUnhandledException;
        app.InitializeComponent();
        if (!app.TryBecomeSingleInstance())
        {
            return 0;
        }

        app.Run();
        return 0;
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var detail = e.ExceptionObject is Exception ex ? ex.ToString() : Convert.ToString(e.ExceptionObject);
        ShellFileLog.Write("UNHANDLED_EXCEPTION " + detail);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ShellFileLog.Write("UNHANDLED_EXCEPTION " + e.Exception.ToString());
    }

    private bool TryBecomeSingleInstance()
    {
        var createdNew = false;
        _mutex = new Mutex(true, MutexName, out createdNew);
        if (createdNew)
        {
            Startup += (_, _) =>
            {
                MainWindow = new MainWindow();
                MainWindow.Show();
                _showWait = NativeMessaging.StartShowWait(OnShowRequested);
            };
            Exit += (_, _) => DisposeShowWait();
            return true;
        }

        NativeMessaging.SignalExistingInstance();
        return false;
    }

    private void OnShowRequested()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            (MainWindow as MainWindow)?.ShowFromTray();
        }));
    }

    private void DisposeShowWait()
    {
        _showWait?.Dispose();
        _showWait = null;
    }
}
