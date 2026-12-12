namespace Biostar.Core.Devices;

/// <summary>Device profiles verified on real hardware.</summary>
public static class KnownDevices
{
    private static readonly int[] B850Ring20 =
        [22, 0, 1, 67, 78, 87, 96, 105, 114, 122, 130, 138, 146, 154, 162, 170, 178, 186, 194, 202];

    // The original 24 candidate IDs, also the fixed on-wire order (3 packets x 8).
    private static readonly int[] B850Legacy24 =
        [0, 1, 2, 22, 66, 67, 74, 78, 87, 96, 105, 106, 114, 122, 130, 138, 146, 154, 162, 170, 178, 186, 194, 202];

    /// <summary>BIOSTAR B850MT2-E DJ, ENE "BIOSTAR MSFT 6K7732" (USB 04FB:A072), BIOS B85CQ206.</summary>
    public static DeviceProfile BiostarB850MT2EDJ { get; } = new(
        DisplayName: "BIOSTAR B850MT2-E DJ",
        VendorId: 0x04FB,
        ProductId: 0xA072,
        HidInterface: "mi_02",
        Family: ControllerFamily.Ene6K7732,
        Format: new LampArrayFormat(LampCount: 220, MinUpdateIntervalUs: 20_000, FeatureReportLength: 51, MultiUpdateBatch: 8),
        TransmitIds: B850Legacy24,
        Layouts:
        [
            SlotLayout.Evenly(LayoutKind.Ring20, "20-slot optical profile", B850Ring20),
            SlotLayout.ByLampId(LayoutKind.Legacy24, "24-slot legacy geometry", B850Legacy24, 220)
        ],
        ChannelBudget: 288);

    public static IReadOnlyList<DeviceProfile> All { get; } = [BiostarB850MT2EDJ];

    public static DeviceProfile? Find(int vendorId, int productId) =>
        All.FirstOrDefault(profile => profile.VendorId == vendorId && profile.ProductId == productId);
}
