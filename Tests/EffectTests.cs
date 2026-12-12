using Aureole.Core.Colors;
using Aureole.Core.Effects;
using Xunit;

namespace Aureole.Tests;

public class EffectTests
{
    // Intentional hard edge or per-lamp randomness at the seam.
    private static readonly HashSet<Effect> SeamExempt = [Effect.Police, Effect.Fill, Effect.Twinkle, Effect.Sparkle, Effect.TrebleSparkle];

    private static readonly EffectOptions DefaultOptions = new(new ColorF(1, 0, 0), new ColorF(0, 0, 1), false, 2, false);
    private static readonly EffectOptions CustomOptions = new(new ColorF(1, 0.5, 0), new ColorF(0, 1, 1), true, 1, true);
    private static readonly EffectOptions MusicOptions = DefaultOptions with { Audio = Aureole.Core.Audio.AudioLevels.Demo(3.1) };
    private static readonly EffectOptions PaletteOptions = DefaultOptions with { Palette = PaletteLibrary.BuiltIn.Single(p => p.Name == "Pastel").Colors };

    public static TheoryData<Effect> AllEffects() => new(Enum.GetValues<Effect>());

    private static IEnumerable<double> Phases() =>
        Enumerable.Range(-50, 400).Select(i => i * 0.137).Append(12_345.678);

    [Fact]
    public void CatalogMatchesEnumExactlyOnce()
    {
        Assert.Equal(Enum.GetValues<Effect>().Order(), EffectCatalog.All.Select(e => e.Id).Order());
        Assert.All(EffectCatalog.All, e => Assert.False(string.IsNullOrWhiteSpace(e.Info.Name)));
        Assert.Equal(EffectCatalog.All.Count, EffectCatalog.All.Select(e => e.Info.Name).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(AllEffects))]
    public void SamplesAreFiniteAndInRange(Effect id)
    {
        var effect = EffectCatalog.Get(id);
        foreach (var options in new[] { DefaultOptions, CustomOptions, PaletteOptions, MusicOptions, MusicOptions with { Audio = Aureole.Core.Audio.AudioLevels.Silence } })
        foreach (double phase in Phases())
        for (int slot = 0; slot < 24; slot++)
        {
            var s = effect.Sample((slot + 0.5) / 24, phase, options);
            Assert.InRange(s.Intensity, 0, 1);
            foreach (double channel in new[] { s.Color.R, s.Color.G, s.Color.B })
                Assert.InRange(channel, -1e-9, 1 + 1e-9);
        }
    }

    [Theory]
    [MemberData(nameof(AllEffects))]
    public void SamplesAreDeterministic(Effect id)
    {
        var effect = EffectCatalog.Get(id);
        Assert.Equal(effect.Sample(0.3, 7.7, CustomOptions), effect.Sample(0.3, 7.7, CustomOptions));
    }

    [Theory]
    [MemberData(nameof(AllEffects))]
    public void RingSeamIsContinuous(Effect id)
    {
        if (SeamExempt.Contains(id)) return;

        var effect = EffectCatalog.Get(id);
        foreach (var options in new[] { DefaultOptions, PaletteOptions, MusicOptions })
        foreach (double phase in Phases().Take(120))
        {
            var start = effect.Sample(1e-9, phase, options);
            var end = effect.Sample(1 - 1e-9, phase, options);
            Assert.InRange(Math.Abs(start.Intensity - end.Intensity), 0, 0.02);
            Assert.InRange(Math.Abs(start.Color.R * start.Intensity - end.Color.R * end.Intensity), 0, 0.02);
            Assert.InRange(Math.Abs(start.Color.G * start.Intensity - end.Color.G * end.Intensity), 0, 0.02);
            Assert.InRange(Math.Abs(start.Color.B * start.Intensity - end.Color.B * end.Intensity), 0, 0.02);
        }
    }

    [Fact]
    public void StrobeStaysBelowThreeFlashesPerSecond()
    {
        double flashesPerSecond = EffectCatalog.Get(Effect.Strobe).BaseRate(5) * 1.5;
        Assert.True(flashesPerSecond <= 3);
    }

    [Fact]
    public void OnlyStaticIsConstant()
    {
        Assert.Equal([Effect.Static], EffectCatalog.All.Where(e => e.IsConstant).Select(e => e.Id));
    }

    [Fact]
    public void PeriodicNoiseHasNoSeam()
    {
        for (int i = 0; i < 50; i++)
            Assert.Equal(Noise.Periodic(0, 8, i * 0.31), Noise.Periodic(8, 8, i * 0.31), 12);
    }

    [Fact]
    public void OnlyMeteorUsesTheMeteorCount()
    {
        var users = EffectCatalog.All.Where(effect => effect.UsesMeteorCount).Select(effect => effect.Id);
        Assert.Equal([Effect.Meteor], users);
    }

    [Fact]
    public void SingleColorEffectsIgnoreTheSecondaryColor()
    {
        Assert.False(EffectCatalog.Get(Effect.Static).UsesSecondaryColor);
        Assert.False(EffectCatalog.Get(Effect.Breathing).UsesSecondaryColor);
        Assert.True(EffectCatalog.Get(Effect.Aurora).UsesSecondaryColor);
    }
}
