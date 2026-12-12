using System.ComponentModel;
using Aureole.Core.Devices;
using Aureole.Studio.Localization;

namespace Aureole.Studio;

/// <summary>One line in the detected-devices list.</summary>
public sealed class DeviceRow(DetectedDevice device) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsSupported => device.Profile != null;

    public string Text => $"{device.Name}  ({device.UsbId})  —  " + (device.Profile is { } profile
        ? Localizer.Instance.Format("devices.supported", profile.DisplayName)
        : Localizer.Instance["devices.unsupported"]);

    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Text)));
}
