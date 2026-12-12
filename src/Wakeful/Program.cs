using Wakeful.Input;
using Wakeful.Platform;
using Wakeful.Power;
using Wakeful.Settings;
using Wakeful.Tray;

namespace Wakeful;

internal static class Program
{
    // installer/wakeful.iss uses this name to find and close a running copy. Keep them the same.
    private const string InstanceName = "Wakeful.SingleInstance";

    [STAThread] // WinForms requires a single-threaded apartment.
    private static void Main()
    {
        using var instance = new SingleInstance(InstanceName);
        if (!instance.IsFirst)
        {
            instance.AskFirstToShowSettings();
            return;
        }

        // Send UI errors to the crash handler below instead of WinForms' own error window.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        ApplicationConfiguration.Initialize();

        var log = new FileLog(FileLog.DefaultFolder);
        var store = new SettingsStore(SettingsStore.DefaultPath, message => log.Write("Warning: " + message));
        var controller = new AppController(
            new PowerService(), new InputService(), store, TimeProvider.System, log.Write);
        HookExitPaths(controller, log);

        var startup = new StartupRegistry(Environment.ProcessPath!);
        using var tray = new TrayApplicationContext(controller, startup);
        instance.Listen(tray.RequestShowSettings, tray.RequestExit);
        Application.Run(tray);

        controller.Release(); // Normal exit.
    }

    /// <summary>
    /// Releases the keep-awake request on crashes and early exits. If the process is killed
    /// outright no code runs, but Windows drops the request itself when the thread ends.
    /// </summary>
    private static void HookExitPaths(AppController controller, FileLog log)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            controller.Release();
            log.Write($"Error: unexpected crash. {e.ExceptionObject}");
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => controller.Release();
    }
}
