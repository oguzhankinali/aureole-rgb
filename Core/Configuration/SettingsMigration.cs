using Aureole.Core.Devices;

namespace Aureole.Core.Configuration;

public static class SettingsMigration
{
    /// <summary>
    /// v1.2 stored a single 24-ID order. It is kept as the legacy order and the new 20-slot layout
    /// becomes active with its default order.
    /// </summary>
    public static Settings FromV12(Settings old, DeviceProfile profile)
    {
        var legacyOrder = profile.GetLayout(LayoutKind.Legacy24).ValidateOrder(old.Order);
        var migrated = old with
        {
            Layout = LayoutKind.Ring20,
            Order = null,
            LegacyOrder = legacyOrder,
            SchemaVersion = Settings.CurrentSchemaVersion
        };
        SettingsValidator.Validate(migrated, profile);
        return migrated;
    }
}
