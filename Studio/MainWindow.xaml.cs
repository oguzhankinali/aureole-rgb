using System.ComponentModel;
using System.Windows;
using Aureole.Studio.Localization;

namespace Aureole.Studio;

public partial class MainWindow : Window
{
    private static readonly TimeSpan SessionEndTimeout = TimeSpan.FromSeconds(5);

    private readonly MainViewModel viewModel = new();
    private readonly TrayIcon tray;
    private bool closing;
    private bool allowClose;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = viewModel;
        SourceInitialized += (_, _) => DarkTitleBar.Apply(this);
        Closing += OnClosing;
        StateChanged += (_, _) => UpdateGalleryActivity();
        IsVisibleChanged += (_, _) => UpdateGalleryActivity();

        tray = new TrayIcon(
            open: ShowFromTray,
            startLighting: () => viewModel.Start.Execute(null),
            stopLighting: () => viewModel.Stop.Execute(null),
            exit: ExitApplication);
        viewModel.SessionStateChanged += UpdateTrayTexts;
        Localizer.Instance.PropertyChanged += (_, _) => UpdateTrayTexts();
        UpdateTrayTexts();

        UpdateGalleryActivity();
        viewModel.StartOnLaunchIfEnabled();
    }

    public bool StartsMinimized => viewModel.StartsMinimized;

    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    /// <summary>Hands the lights back synchronously; Windows will not wait for an asynchronous close.</summary>
    public void PrepareForSessionEnd()
    {
        viewModel.StopHardwareAndWait(SessionEndTimeout);
        allowClose = true;
    }

    private void ExitApplication()
    {
        viewModel.CloseToTray = false;
        Close();
    }

    private void UpdateTrayTexts()
    {
        var text = Localizer.Instance;
        tray.SetMenuTexts(text["tray.open"], text["tray.start"], text["tray.stop"], text["tray.exit"]);
        tray.Text = viewModel.IsRunning ? text["tray.on"] : "Aureole";
    }

    /// <summary>The previews only animate while they can be seen: window shown, not minimized, Effects tab open.</summary>
    private void UpdateGalleryActivity() =>
        viewModel.Gallery.IsActive = IsVisible && WindowState != WindowState.Minimized && Tabs.SelectedIndex == 0;

    private void OnTabChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (e.OriginalSource == Tabs) UpdateGalleryActivity();
    }

    /// <summary>Hides to the tray when asked to; otherwise delays closing until lighting is handed back.</summary>
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (allowClose) return;
        e.Cancel = true;

        if (viewModel.CloseToTray)
        {
            Hide();
            return;
        }

        if (closing) return;
        closing = true;

        if (!await viewModel.Shutdown())
        {
            MessageBox.Show(
                "The hardware operation did not finish. Lighting restoration is NOT confirmed. Check your lights and use Recovery after closing if needed.",
                "Aureole", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        tray.Dispose();
        allowClose = true;
        // Close() cannot be called while this Closing event is still being processed.
        _ = Dispatcher.BeginInvoke(Close);
    }
}
