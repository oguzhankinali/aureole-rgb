namespace Biostar.Studio;
public partial class MainWindow : System.Windows.Window {
 private bool closing,allowClose;
 public MainWindow(){InitializeComponent();DataContext=new MainViewModel();Closing+=OnClosing;}
 private void PrimaryClick(object sender,System.Windows.RoutedEventArgs e){if(sender is System.Windows.Controls.Button b && b.Tag is string hex)((MainViewModel)DataContext).Hex=hex;}
 private void SecondaryClick(object sender,System.Windows.RoutedEventArgs e){if(sender is System.Windows.Controls.Button b && b.Tag is string hex)((MainViewModel)DataContext).SecondaryHex=hex;}
 private async void OnClosing(object? sender,System.ComponentModel.CancelEventArgs e){if(allowClose)return;e.Cancel=true;if(closing)return;closing=true;bool completed=await ((MainViewModel)DataContext).Shutdown();if(!completed)System.Windows.MessageBox.Show("The hardware operation did not finish. BIOS lighting restoration is NOT confirmed. Check your lights and use Recovery after closing if needed.","BIOSTAR RGB Studio",System.Windows.MessageBoxButton.OK,System.Windows.MessageBoxImage.Warning);allowClose=true;Close();}
}
