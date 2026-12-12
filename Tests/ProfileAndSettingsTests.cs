using System.Text.Json;
using Aureole.Core.Configuration;
using Aureole.Core.Devices;
using Aureole.Core.Effects;
using Aureole.Core.Session;
using Xunit;

namespace Aureole.Tests;

public class ProfileAndSettingsTests
{
    private static readonly DeviceProfile Device = KnownDevices.BiostarB850MT2EDJ;

    [Theory]
    [InlineData(LayoutKind.Ring20, 20)]
    [InlineData(LayoutKind.Legacy24, 24)]
    public void LayoutIdsAreDistinctAndInRange(LayoutKind kind, int count)
    {
        var ids = Device.GetLayout(kind).DefaultOrder();
        Assert.Equal(count, ids.Distinct().Count());
        Assert.All(ids, id => Assert.InRange(id, 0, Device.Format.LampCount - 1));
    }

    [Fact]
    public void EveryLayoutIdIsTransmitted()
    {
        foreach (var layout in Device.Layouts)
            Assert.Subset(Device.TransmitIds.ToHashSet(), layout.DefaultOrder().ToHashSet());
    }

    [Fact]
    public void TransmitIdsFillWholeBatches()
    {
        Assert.Equal(0, Device.TransmitIds.Length % Device.Format.MultiUpdateBatch);
        Assert.Equal(Device.TransmitIds.Length, Device.TransmitIds.Distinct().Count());
    }

    [Fact]
    public void DuplicateOrderIsRejected()
    {
        var order = Device.GetLayout(LayoutKind.Ring20).DefaultOrder();
        order[0] = order[1];
        Assert.Throws<ArgumentException>(() => Device.GetLayout(LayoutKind.Ring20).ValidateOrder(order));
    }

    [Fact]
    public void InvalidSettingsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => SettingsValidator.Validate(new Settings(Speed: 6), Device));
        Assert.Throws<ArgumentException>(() => SettingsValidator.Validate(new Settings(Fps: 60), Device));
        Assert.Throws<ArgumentException>(() => SettingsValidator.Validate(new Settings(Effect: (Effect)99), Device));
        Assert.Throws<ArgumentException>(() => SettingsValidator.Validate(new Settings(Hex: "XYZ"), Device));
    }

    [Fact]
    public void V12MigrationKeepsValuesAndOldOrder()
    {
        var oldOrder = Device.GetLayout(LayoutKind.Legacy24).DefaultOrder().Reverse().ToArray();
        var migrated = SettingsMigration.FromV12(new Settings(Effect.Chase, Brightness: 61, Order: oldOrder, Hex: "ABCDEF"), Device);

        Assert.Equal(61, migrated.Brightness);
        Assert.Equal(Effect.Chase, migrated.Effect);
        Assert.Equal("ABCDEF", migrated.Hex);
        Assert.Null(migrated.Order);
        Assert.Equal(oldOrder, migrated.LegacyOrder);
        Assert.Equal(LayoutKind.Ring20, migrated.Layout);
    }

    [Fact]
    public void RealV12JsonMigrates()
    {
        const string json = "{\"Effect\":5,\"Speed\":4,\"Brightness\":60,\"Hex\":\"55C9EF\",\"Fps\":50,\"Reverse\":false,\"Order\":null,\"CustomColors\":false,\"SecondaryHex\":\"C296FF\"}";
        var migrated = SettingsMigration.FromV12(JsonSerializer.Deserialize<Settings>(json)!, Device);

        Assert.Equal(60, migrated.Brightness);
        Assert.Equal(2, migrated.MeteorCount);
        Assert.Equal(LayoutKind.Ring20, migrated.Layout);
        Assert.Equal(24, migrated.LegacyOrder!.Length);
    }

    [Fact]
    public void SettingsWithoutTrayOptionsLoadWithSafeDefaults()
    {
        const string json = "{\"Effect\":5,\"Speed\":4,\"Brightness\":60,\"Hex\":\"55C9EF\",\"Fps\":50,\"SchemaVersion\":3}";
        var settings = JsonSerializer.Deserialize<Settings>(json)!;

        Assert.False(settings.CloseToTray);
        Assert.False(settings.StartMinimized);
        Assert.False(settings.StartLightingOnLaunch);
        Assert.False(settings.ResumeAfterSleep);
        SettingsValidator.Validate(settings, Device);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("en", true)]
    [InlineData("tr", true)]
    [InlineData("de", false)]
    public void OnlyKnownLanguagesAreValid(string language, bool valid)
    {
        var settings = new Settings(Language: language);
        if (valid) SettingsValidator.Validate(settings, Device);
        else Assert.Throws<ArgumentException>(() => SettingsValidator.Validate(settings, Device));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void BeatSensitivityMustBeInRange(int value, bool valid)
    {
        var settings = new Settings(BeatSensitivity: value);
        if (valid) SettingsValidator.Validate(settings, Device);
        else Assert.Throws<ArgumentException>(() => SettingsValidator.Validate(settings, Device));
    }

    [Fact]
    public void DetectedDeviceIsSupportedOnlyWhenAProfileExists()
    {
        var board = new DetectedDevice(0x04FB, 0xA072, "BIOSTAR MSFT 6K7732");
        var other = new DetectedDevice(0x1234, 0x5678, "Some lamp array");

        var catalog = new DeviceCatalog();

        Assert.Same(Device, catalog.Find(board));
        Assert.Null(catalog.Find(other));
        Assert.Equal("04FB:A072", board.UsbId);
    }

    [Fact]
    public void AttributesReportIsParsed()
    {
        var report = new byte[Device.Format.FeatureReportLength];
        report[0] = Device.Format.AttributesReportId;
        report[1] = 220;
        BitConverter.GetBytes(20_000u).CopyTo(report, 19);

        var attributes = LampArrayAttributes.Parse(report, Device.Format);
        Assert.Equal(220, attributes.LampCount);
        Assert.True(attributes.Matches(Device.Format));
    }
}
