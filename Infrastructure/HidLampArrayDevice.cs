using Biostar.Core.Devices;
using Biostar.Core.Session;
using HidSharp;

namespace Biostar.Infrastructure;

/// <summary>A HID LampArray interface opened through the standard Windows HID driver.</summary>
public sealed class HidLampArrayDevice : ILampArrayDevice, IDisposable
{
    private readonly HidStream stream;

    private HidLampArrayDevice(HidStream stream) => this.stream = stream;

    /// <summary>Finds exactly one interface matching the profile and checks its attributes before returning it.</summary>
    public static HidLampArrayDevice Open(DeviceProfile profile)
    {
        var matches = DeviceList.Local.GetHidDevices(profile.VendorId, profile.ProductId)
            .Where(d => d.DevicePath.Contains(profile.HidInterface, StringComparison.OrdinalIgnoreCase)
                        && d.GetMaxFeatureReportLength() == profile.Format.FeatureReportLength)
            .ToArray();
        if (matches.Length != 1)
            throw new PreflightException($"Expected one LampArray interface for {profile.DisplayName} ({profile.UsbId}), found {matches.Length}.");

        var device = new HidLampArrayDevice(matches[0].Open());
        try
        {
            var report = new byte[profile.Format.FeatureReportLength];
            report[0] = profile.Format.AttributesReportId;
            device.stream.GetFeature(report);
            if (!LampArrayAttributes.Parse(report, profile.Format).Matches(profile.Format))
                throw new PreflightException("Unexpected LampArray descriptor.");
            return device;
        }
        catch
        {
            device.Dispose();
            throw;
        }
    }

    public void SendFeatureReport(byte[] report) => stream.SetFeature(report);

    public void Dispose() => stream.Dispose();
}
