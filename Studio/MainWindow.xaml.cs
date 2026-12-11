using System.ComponentModel;
using System.Windows;

namespace Biostar.Studio;

public partial class MainWindow : Window
{
    private readonly MainViewModel viewModel = new();
    private bool closing;
    private bool allowClose;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = viewModel;
        Closing += OnClosing;
        StateChanged += (_, _) => viewModel.Gallery.IsActive = WindowState != WindowState.Minimized;
    }

    /// <summary>Delays closing until the session has handed lighting back to the controller.</summary>
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (allowClose) return;
        e.Cancel = true;
        if (closing) return;
        closing = true;

        if (!await viewModel.Shutdown())
        {
            MessageBox.Show(
                "The hardware operation did not finish. Lighting restoration is NOT confirmed. Check your lights and use Recovery after closing if needed.",
                "BIOSTAR RGB Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        allowClose = true;
        Close();
    }
}
