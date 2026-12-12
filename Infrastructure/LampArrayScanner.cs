using Aureole.Core.Devices;
using HidSharp;

namespace Aureole.Infrastructure;

/// <summary>
/// Lists devices that describe themselves as HID LampArray (usage page 0x59, usage 0x01). Read-only:
/// it only reads each interface's report descriptor and never opens a device for writing.
/// </summary>
public static class LampArrayScanner
{
    private const uint LightingPage = 0x59;
    private const uint LampArrayUsage = 0x01;

    public static IReadOnlyList<DetectedDevice> Scan()
    {
        var found = new Dictionary<(int Vendor, int Product), DetectedDevice>();
        foreach (var device in DeviceList.Local.GetHidDevices())
        {
            if (!DescribesLampArray(device)) continue;

            found.TryAdd((device.VendorID, device.ProductID), new DetectedDevice(device.VendorID, device.ProductID, NameOf(device)));
        }

        return found.Values.OrderBy(d => d.Name).ToArray();
    }

    private static bool DescribesLampArray(HidDevice device)
    {
        try
        {
            return device.GetReportDescriptor().DeviceItems
                .SelectMany(item => item.Usages.GetAllValues())
                .Any(usage => usage >> 16 == LightingPage && (usage & 0xFFFF) == LampArrayUsage);
        }
        catch (Exception)
        {
            return false; // Some interfaces refuse descriptor access; they are not lighting devices we can use.
        }
    }

    private static string NameOf(HidDevice device)
    {
        try { return device.GetProductName(); }
        catch (Exception) { return "Unknown device"; }
    }
}
