using Aureole.Core.Colors;
using Aureole.Core.Configuration;
using Aureole.Core.Devices;
using Aureole.Core.Effects;
using Aureole.Core.Rendering;
using Aureole.Core.Screen;
using Xunit;

namespace Aureole.Tests;

public sealed class ScreenSyncTests
{
    private static readonly DeviceProfile Device = KnownDevices.BiostarB850MT2EDJ;

    /// <summary>A BGRA image with the given colors for its left and right halves.</summary>
    private static byte[] TwoHalves(int width, int height, (byte R, byte G, byte B) left, (byte R, byte G, byte B) right)
    {
        var pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var color = x < width / 2 ? left : right;
                int offset = (y * width + x) * 4;
                pixels[offset] = color.B;
                pixels[offset + 1] = color.G;
                pixels[offset + 2] = color.R;
            }

        return pixels;
    }

    [Fact]
    public void SectorsFollowTheScreenHalves()
    {
        var sectors = ScreenAnalyzer.Sectors(TwoHalves(64, 36, (255, 0, 0), (0, 0, 255)), 64, 36, 64 * 4);

        // Sector 6 points right (90 degrees clockwise from the top), sector 18 points left.
        Assert.True(sectors[6].B > 0.95 && sectors[6].R < 0.05, "right side should be blue");
        Assert.True(sectors[18].R > 0.95 && sectors[18].B < 0.05, "left side should be red");
        Assert.Equal(ScreenColors.SectorCount, sectors.Length);
    }

    [Fact]
    public void ABufferThatIsTooSmallIsRejected()
    {
        Assert.Throws<ArgumentException>(() => ScreenAnalyzer.Sectors(new byte[10], 64, 36, 64 * 4));
    }

    [Fact]
    public void SamplingReturnsEachSectorAtItsCenterAndBlendsAtTheSeam()
    {
        var sectors = Enumerable.Range(0, ScreenColors.SectorCount).Select(i => new ColorF(i / 23.0, 0, 0)).ToArray();
        var screen = new ScreenColors(sectors);

        Assert.Equal(sectors[5].R, screen.Sample(5.5 / ScreenColors.SectorCount).R, 6);
        Assert.Equal((sectors[23].R + sectors[0].R) / 2, screen.Sample(0).R, 6);
        Assert.Equal(screen.Sample(0.3).R, screen.Sample(1.3).R, 6);
    }

    [Fact]
    public void WithoutDataTheScreenIsBlack()
    {
        Assert.False(default(ScreenColors).HasData);
        Assert.Equal(default, default(ScreenColors).Sample(0.4));
    }

    [Fact]
    public void SmootherSnapsOnFirstUpdateThenEasesTowardTheTarget()
    {
        var smoother = new ScreenSmoother(timeConstantSeconds: 0.2);
        var black = new ColorF[ScreenColors.SectorCount];
        var white = Enumerable.Repeat(new ColorF(1, 1, 1), ScreenColors.SectorCount).ToArray();

        Assert.Equal(0, smoother.Update(black, 0)[0].R);
        double after = smoother.Update(white, 0.2)[0].R;

        Assert.Equal(1 - Math.Exp(-1), after, 6);
        Assert.True(smoother.Update(white, 5)[0].R > 0.99);
    }

    [Fact]
    public void OnlyTheScreenEffectReadsTheScreen()
    {
        Assert.True(EffectCatalog.UsesScreen(Effect.ScreenSync));
        Assert.False(EffectCatalog.UsesAudio(Effect.ScreenSync));
        Assert.False(EffectCatalog.UsesScreen(Effect.BeatFlash));
        Assert.False(EffectCatalog.Get(Effect.ScreenSync).UsesSpeed);
        Assert.True(EffectCatalog.Get(Effect.Rainbow).UsesSpeed);
    }

    [Fact]
    public void RendererShowsTheScreenColorsOnTheRing()
    {
        var red = new ScreenColors(Enumerable.Repeat(new ColorF(1, 0, 0), ScreenColors.SectorCount).ToArray());
        var slots = new Rgb[Device.GetLayout(LayoutKind.Ring20).Count];

        new FrameRenderer(Device).RenderSlots(slots, new Settings(Effect.ScreenSync, Brightness: 100), 0, screen: red);

        Assert.All(slots, slot => Assert.True(slot.R > 200 && slot.G == 0 && slot.B == 0));
    }

    [Fact]
    public void RendererStaysDarkWhenNoScreenDataArrives()
    {
        var slots = new Rgb[Device.GetLayout(LayoutKind.Ring20).Count];

        new FrameRenderer(Device).RenderSlots(slots, new Settings(Effect.ScreenSync, Brightness: 100), 0);

        Assert.All(slots, slot => Assert.Equal(new Rgb(0, 0, 0), slot));
    }
}
