using Aureole.Core.Colors;
using Aureole.Core.Configuration;
using Aureole.Core.Devices;
using Aureole.Core.Effects;
using Aureole.Core.Rendering;
using Xunit;

namespace Aureole.Tests;

public class RendererTests
{
    private static readonly DeviceProfile Device = KnownDevices.BiostarB850MT2EDJ;
    private static readonly FrameRenderer Renderer = new(Device);

    private static Rgb[] RenderLamps(Settings settings, double phase, int[]? order = null)
    {
        order ??= SettingsValidator.ActiveOrder(settings, Device);
        var slots = new Rgb[order.Length];
        var lamps = new Rgb[Device.Format.LampCount];
        Renderer.RenderSlots(slots, settings, phase);
        FrameRenderer.MapToLamps(lamps, slots, order);
        return lamps;
    }

    private static Rgb Sample(Effect effect, double position, double phase, Settings? settings = null)
    {
        settings ??= new Settings(effect, Brightness: 100);
        var options = new EffectOptions(
            ColorF.FromRgb(HexColor.Parse(settings.Hex)),
            ColorF.FromRgb(HexColor.Parse(settings.SecondaryHex)),
            settings.CustomColors,
            settings.MeteorCount,
            settings.HueBlend);
        var sample = EffectCatalog.Get(effect).Sample(position, phase, options);
        return OutputColor.Scale(sample.Color, sample.Intensity * settings.Brightness / 100.0, Device.ChannelBudget);
    }

    private static Rgb ScaleHex(string hex, int brightness) =>
        OutputColor.Scale(ColorF.FromRgb(HexColor.Parse(hex)), brightness / 100.0, Device.ChannelBudget);

    [Fact]
    public void EveryEffectIsRegistered()
    {
        Assert.All(Enum.GetValues<Effect>(), effect => Assert.Equal(effect, EffectCatalog.Get(effect).Id));
    }

    [Theory]
    [MemberData(nameof(AllEffects))]
    public void RenderStaysWithinBudgetAndOnlyLightsActiveLamps(Effect effect)
    {
        foreach (var layout in Enum.GetValues<LayoutKind>())
        {
            var settings = new Settings(effect, Layout: layout, Brightness: 100, CustomColors: true, Hex: "FFFFFF");
            var active = SettingsValidator.ActiveOrder(settings, Device).ToHashSet();

            for (int i = 0; i < 100; i++)
            {
                var lamps = RenderLamps(settings, i * 0.08);
                Assert.All(lamps, c => Assert.True(OutputColor.IsWithinBudget(c, Device.ChannelBudget)));
                for (int id = 0; id < lamps.Length; id++)
                    if (!active.Contains(id)) Assert.Equal(Rgb.Black, lamps[id]);
            }
        }
    }

    public static TheoryData<Effect> AllEffects() => new(Enum.GetValues<Effect>());

    [Theory]
    [InlineData("FF0000", 255, 0, 0)]
    [InlineData("00FF00", 0, 255, 0)]
    [InlineData("0000FF", 0, 0, 255)]
    [InlineData("FFFFFF", 96, 96, 96)]
    [InlineData("8B0000", 139, 0, 0)]
    public void StaticColorIsNormalizedToBudget(string hex, int r, int g, int b)
    {
        var lamps = RenderLamps(new Settings(Effect.Static, Brightness: 100, Hex: hex), 0);
        foreach (int id in Device.GetLayout(LayoutKind.Ring20).DefaultOrder())
            Assert.Equal(new Rgb((byte)r, (byte)g, (byte)b), lamps[id]);
    }

    [Theory]
    [InlineData("FFFFFF")]
    [InlineData("00FFFF")]
    [InlineData("55C9EF")]
    [InlineData("C296FF")]
    [InlineData("FF0000")]
    [InlineData("00FF00")]
    [InlineData("0000FF")]
    public void BrightnessIsMonotonic(string hex)
    {
        for (int level = 1; level <= 100; level++)
        {
            var dimmer = ScaleHex(hex, level - 1);
            var brighter = ScaleHex(hex, level);
            Assert.True(brighter.R >= dimmer.R && brighter.G >= dimmer.G && brighter.B >= dimmer.B);
            Assert.True(OutputColor.IsWithinBudget(brighter, Device.ChannelBudget));
        }

        Assert.NotEqual(ScaleHex(hex, 60), ScaleHex(hex, 100));
        Assert.Equal(Rgb.Black, ScaleHex(hex, 0));
    }

    [Fact]
    public void CustomMeteorUsesOnlyThePrimaryColor()
    {
        var lamps = RenderLamps(new Settings(Effect.Meteor, Brightness: 100, Hex: "FF0000", CustomColors: true), 0);
        Assert.Contains(lamps, c => c.R > 0);
        Assert.All(lamps, c => Assert.True(c.G == 0 && c.B == 0));
    }

    [Fact]
    public void BreathingIsUniformAndReachesPeak()
    {
        var settings = new Settings(Effect.Breathing, Brightness: 100, Hex: "FFFFFF");
        var ids = Device.GetLayout(LayoutKind.Ring20).DefaultOrder();

        var peak = RenderLamps(settings, Math.PI);
        Assert.All(ids, id => Assert.Equal(new Rgb(96, 96, 96), peak[id]));

        var levels = new HashSet<byte>();
        for (int degree = 0; degree <= 360; degree++)
            levels.Add(RenderLamps(settings, degree * Math.PI / 180)[ids[0]].R);
        Assert.True(levels.Count > 60);
    }

    [Fact]
    public void SpeedAndReverseChangesDoNotJump()
    {
        var clock = new AnimationClock();
        var settings = new Settings(Effect.Rainbow, Speed: 1);
        clock.Advance(0, settings);
        clock.Advance(10, settings);
        double before = clock.Phase;

        var faster = settings with { Speed = 5, Reverse = true };
        clock.Advance(0, faster);
        Assert.Equal(before, clock.Phase);

        clock.Advance(0.02, faster);
        Assert.Equal(before - 0.02 * (0.45 + 0.19 * 5), clock.Phase, 10);
    }

    [Fact]
    public void BreathingRateChangesContinuously()
    {
        var clock = new AnimationClock();
        var settings = new Settings(Effect.Breathing, Speed: 1);
        clock.Advance(0, settings);
        clock.Advance(2, settings);
        double before = clock.Phase;

        clock.Advance(0, settings with { Speed = 5 });
        Assert.Equal(before, clock.Phase);

        clock.Advance(0.02, settings with { Speed = 5 });
        Assert.Equal(before + 0.02 * (0.6 + 0.45 * 5), clock.Phase, 10);
    }

    [Fact]
    public void SlotOrderPermutesColors()
    {
        var order = Device.GetLayout(LayoutKind.Ring20).DefaultOrder();
        var reversed = order.Reverse().ToArray();
        var settings = new Settings(Effect.Rainbow);

        var a = RenderLamps(settings, 1, order);
        var b = RenderLamps(settings, 1, reversed);
        for (int i = 0; i < order.Length; i++)
            Assert.Equal(a[order[i]], b[reversed[i]]);
    }

    [Fact]
    public void MeteorIsContinuousAcrossTheSeam()
    {
        Assert.InRange(Math.Abs(MeteorEffect.Envelope(1 - 1e-7) - MeteorEffect.Envelope(1e-7)), 0, 1e-5);
    }

    [Fact]
    public void ScannerIsContinuousAcrossTheSeam()
    {
        for (int i = 0; i < 80; i++)
            Assert.Equal(Sample(Effect.Scanner, 0, i * 0.1), Sample(Effect.Scanner, 1, i * 0.1));
    }

    [Fact]
    public void HueBlendAvoidsGrayMidpoint()
    {
        var settings = new Settings(Effect.Rainbow, Brightness: 100, Hex: "FF0000", SecondaryHex: "00FFFF", CustomColors: true, HueBlend: true);
        var c = Sample(Effect.Rainbow, 0.25, 0, settings);
        Assert.True(Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) > 20);
    }

    [Fact]
    public void HexIsNormalized()
    {
        Assert.Equal("8B0000", HexColor.Normalize(" #8b0000 "));
        Assert.Throws<ArgumentException>(() => HexColor.Normalize("123"));
    }
}
