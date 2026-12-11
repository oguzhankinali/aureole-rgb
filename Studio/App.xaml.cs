using System.Windows;

namespace Biostar.Studio;

public partial class App : Application
{
    private const string MinimizedArgument = "--minimized";
    private const string InstanceName = @"Local\BiostarRgbStudio_App";
    private const string ShowEventName = @"Local\BiostarRgbStudio_Show";

    private Mutex? instanceMutex;
    private EventWaitHandle? showEvent;
    private RegisteredWaitHandle? showWait;
    private MainWindow? window;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        instanceMutex = new Mutex(initiallyOwned: true, InstanceName, out bool firstInstance);
        showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        if (!firstInstance)
        {
            // Another instance owns the lights; ask it to show its window instead.
            showEvent.Set();
            Shutdown();
            return;
        }

        showWait = ThreadPool.RegisterWaitForSingleObject(
            showEvent, (_, _) => Dispatcher.InvokeAsync(() => window?.ShowFromTray()), null, Timeout.Infinite, executeOnlyOnce: false);

        window = new MainWindow();
        if (!e.Args.Contains(MinimizedArgument) && !window.StartsMinimized) window.ShowFromTray();

        SessionEnding += (_, _) => window.PrepareForSessionEnd();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        showWait?.Unregister(null);
        showEvent?.Dispose();
        instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
