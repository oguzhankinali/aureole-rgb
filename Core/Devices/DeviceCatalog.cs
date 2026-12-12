namespace Aureole.Core.Devices;

/// <summary>The device profiles Aureole knows: the built-in verified ones plus any loaded from files.</summary>
public sealed class DeviceCatalog
{
    private readonly List<DeviceProfile> profiles = [.. KnownDevices.All];

    public IReadOnlyList<DeviceProfile> Profiles => profiles;

    /// <summary>Adds a profile unless another one already uses the same USB ID. Built-in profiles always win.</summary>
    public bool TryAdd(DeviceProfile profile)
    {
        if (Find(profile.VendorId, profile.ProductId) != null) return false;
        profiles.Add(profile);
        return true;
    }

    public DeviceProfile? Find(int vendorId, int productId) =>
        profiles.FirstOrDefault(profile => profile.VendorId == vendorId && profile.ProductId == productId);

    public DeviceProfile? Find(DetectedDevice device) => Find(device.VendorId, device.ProductId);
}
