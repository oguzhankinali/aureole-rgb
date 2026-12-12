using Aureole.Core.Devices;
using Xunit;

namespace Aureole.Tests;

public sealed class DeviceProfileJsonTests
{
    private const string Valid = """
        {
          "displayName": "Test board", "vendorId": "1234", "productId": "0xABCD", "hidInterface": "mi_00",
          "family": "GenericLampArray",
          "lampCount": 64, "minUpdateIntervalUs": 20000, "featureReportLength": 51, "multiUpdateBatch": 8, "channelBudget": 288,
          "transmitIds": [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15],
          "layouts": [ { "kind": "Ring20", "description": "ring", "spacing": "even", "ids": [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15] } ]
        }
        """;

    [Fact]
    public void ValidProfileIsReadAndNeverMarkedVerified()
    {
        var profile = DeviceProfileJson.Parse(Valid);

        Assert.Equal("1234:ABCD", profile.UsbId);
        Assert.Equal(ControllerFamily.GenericLampArray, profile.Family);
        Assert.Equal(64, profile.Format.LampCount);
        Assert.Equal(16, profile.TransmitIds.Length);
        Assert.Equal(16, profile.GetLayout(LayoutKind.Ring20).Count);
        Assert.False(profile.Verified);
    }

    [Fact]
    public void DocumentedExampleFileIsValid()
    {
        var profile = DeviceProfileJson.Parse(File.ReadAllText("device-profile.example.json"));

        Assert.Equal("1234:ABCD", profile.UsbId);
    }

    [Fact]
    public void ByLampIdSpacingAndSecondLayoutAreSupported()
    {
        string json = Valid.Replace("\"layouts\": [", "\"layouts\": [ { \"kind\": \"Legacy24\", \"description\": \"all\", \"spacing\": \"byLampId\", \"ids\": [0,1,2,3,4,5,6,7] },");

        var profile = DeviceProfileJson.Parse(json);

        Assert.True(profile.HasLayout(LayoutKind.Legacy24));
        Assert.True(profile.HasLayout(LayoutKind.Ring20));
    }

    [Theory]
    [InlineData("\"lampCount\": 64", "\"lampCount\": 0")]
    [InlineData("\"vendorId\": \"1234\"", "\"vendorId\": \"ZZZZ\"")]
    [InlineData("\"productId\": \"0xABCD\"", "\"productId\": \"10000\"")]
    [InlineData("\"family\": \"GenericLampArray\"", "\"family\": \"Mystery\"")]
    [InlineData("\"multiUpdateBatch\": 8", "\"multiUpdateBatch\": 9")]
    [InlineData("\"channelBudget\": 288", "\"channelBudget\": 1000")]
    [InlineData("\"spacing\": \"even\"", "\"spacing\": \"stretched\"")]
    [InlineData("\"kind\": \"Ring20\"", "\"kind\": \"Spiral\"")]
    [InlineData("\"displayName\": \"Test board\", ", "")]
    [InlineData("\"transmitIds\": [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15]", "\"transmitIds\": [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14]")]
    [InlineData("\"transmitIds\": [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15]", "\"transmitIds\": [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,14]")]
    [InlineData("\"transmitIds\": [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15]", "\"transmitIds\": [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,64]")]
    public void InvalidValuesAreRejected(string original, string replacement)
    {
        Assert.Contains(original, Valid);

        Assert.Throws<FormatException>(() => DeviceProfileJson.Parse(Valid.Replace(original, replacement)));
    }

    [Fact]
    public void LayoutIdsMustBeSentByTheDevice()
    {
        string json = Valid.Replace("\"ids\": [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15]", "\"ids\": [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,20]");

        Assert.Throws<FormatException>(() => DeviceProfileJson.Parse(json));
    }

    [Fact]
    public void ARing20LayoutIsRequired()
    {
        Assert.Throws<FormatException>(() => DeviceProfileJson.Parse(Valid.Replace("Ring20", "Legacy24")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    public void NonProfileTextIsRejected(string text)
    {
        Assert.Throws<FormatException>(() => DeviceProfileJson.Parse(text));
    }

    [Fact]
    public void CatalogKeepsBuiltInProfilesAndAddsNewOnes()
    {
        var catalog = new DeviceCatalog();
        var added = DeviceProfileJson.Parse(Valid);
        var clash = added with { VendorId = KnownDevices.BiostarB850MT2EDJ.VendorId, ProductId = KnownDevices.BiostarB850MT2EDJ.ProductId };

        Assert.True(catalog.TryAdd(added));
        Assert.False(catalog.TryAdd(clash));
        Assert.Same(added, catalog.Find(0x1234, 0xABCD));
        Assert.Same(KnownDevices.BiostarB850MT2EDJ, catalog.Find(0x04FB, 0xA072));
        Assert.Null(catalog.Find(0x1, 0x2));
    }
}
