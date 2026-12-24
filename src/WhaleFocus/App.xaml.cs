using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using WhaleFocus.Services;

namespace WhaleFocus;

public partial class App : Application
{
    private const string MutexName = @"Local\WhaleFocus.SingleInstance";
    private const string WakeEventName = @"Local\WhaleFocus.Wake";

    private Mutex? _mutex;
    private EventWaitHandle? _wakeEvent;
    private RegisteredWaitHandle? _wakeRegistration;
    private MainWindow? _window;
    private bool _ownsMutex;
    private bool _fatalDialogShown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        var args = e.Args;
        var demoMode = args.Any(a => string.Equals(a, "--demo", StringComparison.OrdinalIgnoreCase));
        string? autoTestDirectory = null;
        string? previewDirectory = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--autotest", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                autoTestDirectory = Path.GetFullPath(args[++i]);
                demoMode = true;
            }
            else if (args[i].StartsWith("--autotest=", StringComparison.OrdinalIgnoreCase))
            {
                autoTestDirectory = Path.GetFullPath(args[i]["--autotest=".Length..]);
                demoMode = true;
            }
            else if (string.Equals(args[i], "--preview", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                previewDirectory = Path.GetFullPath(args[++i]);
            }
            else if (args[i].StartsWith("--preview=", StringComparison.OrdinalIgnoreCase))
            {
                previewDirectory = Path.GetFullPath(args[i]["--preview=".Length..]);
            }
        }

        try
        {
            // Test-only hook: lets our smoke tests run beside an installed copy that is still open.
            // Normal launches leave the environment variable unset and keep the shared instance.
            var testInstance = Environment.GetEnvironmentVariable("WHALEFOCUS_TEST_INSTANCE");
            var mutexName = MutexName;
            var wakeEventName = WakeEventName;
            if (!string.IsNullOrWhiteSpace(testInstance))
            {
                mutexName += "." + testInstance;
                wakeEventName += "." + testInstance;
            }

            _mutex = new Mutex(initiallyOwned: true, mutexName, out var createdNew);
            _ownsMutex = createdNew;
            if (!createdNew)
            {
                SignalExistingInstance(wakeEventName);
                Shutdown(0);
                return;
            }

            _wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, wakeEventName);
            _wakeRegistration = ThreadPool.RegisterWaitForSingleObject(
                _wakeEvent,
                (_, _) => Dispatcher.BeginInvoke(new Action(() =>
                {
                    _window?.ShowFromTray();
                    _window?.Activate();
                })),
                null,
                Timeout.Infinite,
                executeOnlyOnce: false);

            _window = new MainWindow(demoMode, autoTestDirectory, previewDirectory);
            MainWindow = _window;
            _window.Show();
        }
        catch (Exception ex)
        {
            WriteCrashLog(ex);
            ShowFatalMessage("鲸鱼专注启动失败：\n" + ex.Message);
            Shutdown(1);
        }
    }

    private static void SignalExistingInstance(string wakeEventName)
    {
        try
        {
            using var wake = EventWaitHandle.OpenExisting(wakeEventName);
            wake.Set();
        }
        catch
        {
            // The other instance may still be starting or leaving; closing quietly is fine.
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteCrashLog(e.Exception);
        e.Handled = true;
        if (!_fatalDialogShown)
        {
            _fatalDialogShown = true;
            MessageBox.Show(
                "遇到了一点小问题，已写入日志，计时会继续尽量运行。\n\n" + e.Exception.Message,
                "鲸鱼专注",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void ShowFatalMessage(string message)
    {
        if (_fatalDialogShown) return;
        _fatalDialogShown = true;
        MessageBox.Show(message, "鲸鱼专注", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private static void WriteCrashLog(Exception ex)
    {
        try
        {
            var dir = StoragePaths.DataDirectory;
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "error.log");
            File.AppendAllText(path, $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch
        {
            // Logging must never mask the original problem.
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _wakeRegistration?.Unregister(null);
        _wakeEvent?.Dispose();
        _window?.DisposeResources();

        if (_mutex is not null)
        {
            if (_ownsMutex)
            {
                try { _mutex.ReleaseMutex(); }
                catch (ApplicationException) { /* already released */ }
            }
            _mutex.Dispose();
        }

        base.OnExit(e);
    }
}
