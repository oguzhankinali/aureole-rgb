using System.Text.Json;
using Biostar.Core.Colors;
using Biostar.Core.Configuration;
using Biostar.Core.Devices;
using Biostar.Core.Effects;
using Xunit;

namespace Biostar.Tests;

public class PaletteTests
{
    private static readonly DeviceProfile Device = KnownDevices.BiostarB850MT2EDJ;
    private static readonly ColorF Red = new(1, 0, 0);
    private static readonly ColorF Blue = new(0, 0, 1);

    [Fact]
    public void BuiltInPalettesHaveUniqueNamesAndValidColors()
    {
        Assert.Equal(PaletteLibrary.BuiltIn.Count, PaletteLibrary.BuiltIn.Select(p => p.Name).Distinct().Count());
        Assert.DoesNotContain(PaletteLibrary.BuiltIn, p => p.Name == PaletteLibrary.CustomKey || p.Name == PaletteLibrary.EffectDefaultKey);
        Assert.All(PaletteLibrary.BuiltIn, p =>
        {
            Assert.InRange(p.Colors.Length, 2, 8);
            Assert.All(p.Colors, c => Assert.True(c.R is >= 0 and <= 1 && c.G is >= 0 and <= 1 && c.B is >= 0 and <= 1));
        });
    }

    [Fact]
    public void EffectDefaultResolvesToNull()
    {
        Assert.Null(PaletteLibrary.Resolve(new Settings()));
    }

    [Fact]
    public void CustomPaletteResolvesInOrder()
    {
        var colors = PaletteLibrary.Resolve(new Settings(Palette: PaletteLibrary.CustomKey, CustomPalette: ["FF0000", "0000FF"]))!;
        Assert.Equal([Red, Blue], colors);
    }

    [Theory]
    [InlineData("Nope", null)]
    [InlineData(PaletteLibrary.CustomKey, null)]
    [InlineData(PaletteLibrary.CustomKey, new[] { "FF0000" })]
    [InlineData(PaletteLibrary.CustomKey, new[] { "FF0000", "00FF00", "0000FF", "FFFFFF", "000000", "123456" })]
    [InlineData(PaletteLibrary.CustomKey, new[] { "FF0000", "XYZ" })]
    public void InvalidPaletteSettingsAreRejected(string key, string[]? custom)
    {
        Assert.Throws<ArgumentException>(() => SettingsValidator.Validate(new Settings(Palette: key, CustomPalette: custom), Device));
    }

    [Fact]
    public void SettingsWithoutPaletteFieldsStillLoad()
    {
        const string json = "{\"Effect\":1,\"Speed\":3,\"Brightness\":70,\"Hex\":\"FF0000\",\"Fps\":50,\"SchemaVersion\":3}";
        var settings = JsonSerializer.Deserialize<Settings>(json)!;

        SettingsValidator.Validate(settings, Device);
        Assert.Equal(PaletteLibrary.EffectDefaultKey, settings.Palette);
        Assert.Null(settings.CustomPalette);
    }

    [Fact]
    public void CustomColorsTakePrecedenceOverPalette()
    {
        var options = new EffectOptions(Red, Blue, UseCustomColors: true, 2, false, Palette: [new(0, 1, 0)]);
        Assert.Equal(Red, Palettes.Primary(options, new ColorF(1, 1, 1)));
        Assert.Equal((Red, Blue), Palettes.Pair(options, new ColorF(1, 1, 1), new ColorF(1, 1, 1)));
    }

    [Fact]
    public void PaletteReplacesEffectDefaults()
    {
        ColorF green = new(0, 1, 0), white = new(1, 1, 1);
        var options = new EffectOptions(Red, Blue, UseCustomColors: false, 2, false, Palette: [green, Blue, white]);

        Assert.Equal(green, Palettes.Primary(options, Red));
        Assert.Equal((green, Blue), Palettes.Pair(options, Red, Red));
        Assert.Equal(green, Palettes.Themed(Palettes.Rainbow, 0, options));
        Assert.Equal([green, Blue, white, green], Enumerable.Range(0, 4).Select(i => Palettes.Step(options, i)));
        Assert.Equal(white, Palettes.Step(options, -1));
    }

    [Fact]
    public void PaletteChangesRenderedFrame()
    {
        var renderer = new Biostar.Core.Rendering.FrameRenderer(Device);
        var plain = new Rgb[20];
        var themed = new Rgb[20];
        renderer.RenderSlots(plain, new Settings(Effect.Rainbow), 1);
        renderer.RenderSlots(themed, new Settings(Effect.Rainbow, Palette: "Ocean"), 1);
        Assert.NotEqual(plain, themed);
    }
}
