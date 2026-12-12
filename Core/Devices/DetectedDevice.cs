namespace Aureole.Core.Devices;

/// <summary>A lighting device found on this PC. Whether Aureole can drive it is decided by the <see cref="DeviceCatalog"/>.</summary>
public sealed record DetectedDevice(int VendorId, int ProductId, string Name)
{
    public string UsbId => $"{VendorId:X4}:{ProductId:X4}";
}
