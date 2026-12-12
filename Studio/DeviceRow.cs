using System.ComponentModel;
using Aureole.Core.Devices;
using Aureole.Studio.Localization;

namespace Aureole.Studio;

/// <summary>One line in the detected-devices list.</summary>
public sealed class DeviceRow(DetectedDevice device, DeviceCatalog catalog) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private DeviceProfile? Profile => catalog.Find(device);

    public bool IsSupported => Profile != null;

    public string Text => $"{device.Name}  ({device.UsbId})  —  " + Describe();

    private string Describe() => Profile switch
    {
        null => Localizer.Instance["devices.unsupported"],
        { Verified: true } profile => Localizer.Instance.Format("devices.supported", profile.DisplayName),
        var profile => Localizer.Instance.Format("devices.community", profile.DisplayName)
    };

    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Text)));
}
