namespace Aureole.Core.Devices;

/// <summary>A lighting device found on this PC, with or without a profile that Studio can drive.</summary>
public sealed record DetectedDevice(int VendorId, int ProductId, string Name)
{
    public string UsbId => $"{VendorId:X4}:{ProductId:X4}";

    /// <summary>The profile Studio can drive this device with, or null when it is only detected.</summary>
    public DeviceProfile? Profile => KnownDevices.Find(VendorId, ProductId);
}
