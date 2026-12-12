namespace Aureole.Core.Devices;

/// <summary>How the controller's state can be inspected around a session.</summary>
public enum ControllerFamily
{
    /// <summary>Plain HID LampArray device; no extra state checks are available.</summary>
    GenericLampArray,

    /// <summary>ENE 6K7732 controller with a read-only WinUSB register interface.</summary>
    Ene6K7732
}

/// <summary>Byte layout of the HID LampArray reports used by a device.</summary>
public sealed record LampArrayFormat(
    int LampCount,
    int MinUpdateIntervalUs,
    int FeatureReportLength,
    int MultiUpdateBatch,
    byte AttributesReportId = 1,
    byte MultiUpdateReportId = 4,
    byte RangeUpdateReportId = 5,
    byte ControlReportId = 6);

/// <summary>
/// Everything the app needs to know about one supported lighting controller. <paramref name="Verified"/> is true only
/// for built-in profiles that were tested on real hardware.
/// </summary>
public sealed record DeviceProfile(
    string DisplayName,
    ushort VendorId,
    ushort ProductId,
    string HidInterface,
    ControllerFamily Family,
    LampArrayFormat Format,
    int[] TransmitIds,
    IReadOnlyList<SlotLayout> Layouts,
    int ChannelBudget,
    bool Verified = true)
{
    public string UsbId => $"{VendorId:X4}:{ProductId:X4}";

    public SlotLayout GetLayout(LayoutKind kind) =>
        Layouts.FirstOrDefault(layout => layout.Kind == kind)
        ?? throw new ArgumentException($"Layout {kind} is not defined for {DisplayName}.");

    public bool HasLayout(LayoutKind kind) => Layouts.Any(layout => layout.Kind == kind);
}
