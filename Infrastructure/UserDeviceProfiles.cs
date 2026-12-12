using Aureole.Core.Devices;

namespace Aureole.Infrastructure;

/// <summary>Loads device profiles that users or contributors saved as JSON files in a folder.</summary>
public static class UserDeviceProfiles
{
    public static DeviceCatalog Load(string directory, Action<string> log)
    {
        var catalog = new DeviceCatalog();
        if (!Directory.Exists(directory)) return catalog;

        foreach (string path in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.OrdinalIgnoreCase))
        {
            string name = Path.GetFileName(path);
            try
            {
                var profile = DeviceProfileJson.Parse(File.ReadAllText(path));
                log(catalog.TryAdd(profile)
                    ? $"Device profile {name}: loaded {profile.DisplayName} ({profile.UsbId}), not verified."
                    : $"Device profile {name}: ignored, {profile.UsbId} already has a profile.");
            }
            catch (Exception error) when (error is FormatException or IOException or UnauthorizedAccessException)
            {
                log($"Device profile {name}: rejected. {error.Message}");
            }
        }

        return catalog;
    }
}
