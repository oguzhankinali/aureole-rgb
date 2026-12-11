using Biostar.Core.Colors;

namespace Biostar.Core.Effects;

// Effects that paint smooth color fields across the whole ring.

public sealed class RainbowEffect : EffectBase
{
    public override Effect Id => Effect.Rainbow;
    public override EffectInfo Info { get; } = new("Rainbow", EffectCategory.Wave, "The full spectrum rotating around the ring.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options) =>
        new(Palettes.Themed(Palettes.Rainbow, position - phase * 0.22, options), 1);
}

/// <summary>Two soft Gaussian light bands drifting in opposite directions.</summary>
public sealed class AuroraEffect : EffectBase
{
    public override Effect Id => Effect.Aurora;
    public override EffectInfo Info { get; } = new("Aurora", EffectCategory.Wave, "Two soft green-violet curtains drifting past each other.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double w1 = Math.Exp(-Math.Pow(Wave.RingDistance(position, phase * 0.10) / 0.24, 2));
        double w2 = Math.Exp(-Math.Pow(Wave.RingDistance(position, 0.52 - phase * 0.14) / 0.22, 2));
        var a = Palettes.Themed(Palettes.Aurora, position * 0.8 + phase * 0.08, options);
        var b = Palettes.Themed(Palettes.Aurora, position * 0.7 - phase * 0.07 + 0.4, options);
        double norm = Math.Max(1, w1 + w2);

        var color = new ColorF(
            (a.R * w1 + b.R * w2) / norm,
            (a.G * w1 + b.G * w2) / norm,
            (a.B * w1 + b.B * w2) / norm);
        return new(color, 1);
    }
}

public sealed class OceanEffect : EffectBase
{
    public override Effect Id => Effect.Ocean;
    public override EffectInfo Info { get; } = new("Ocean", EffectCategory.Wave, "Overlapping blue waves with bright crests.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double swell = 0.5 + 0.5 * Math.Sin(2 * Math.PI * (position * 2 - phase * 0.25));
        double ripple = 0.5 + 0.5 * Math.Sin(2 * Math.PI * (position * 3 + phase * 0.17));
        double height = swell * 0.6 + ripple * 0.4;
        return new(Palettes.Themed(Palettes.Ocean, height * 0.75, options), 0.45 + 0.55 * height);
    }
}

/// <summary>Three sine waves of different frequency interfering, mapped onto the palette.</summary>
public sealed class PlasmaEffect : EffectBase
{
    public override Effect Id => Effect.Plasma;
    public override EffectInfo Info { get; } = new("Plasma", EffectCategory.Wave, "Restless, constantly reshaping color blobs.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double v = Math.Sin(2 * Math.PI * (position + phase * 0.13))
                   + Math.Sin(2 * Math.PI * (position * 2 - phase * 0.21))
                   + Math.Sin(2 * Math.PI * (position * 3 + phase * 0.07));
        return new(Palettes.Themed(Palettes.Rainbow, v / 6 + phase * 0.04, options), 1);
    }
}

public sealed class FireEffect : EffectBase
{
    public override Effect Id => Effect.Fire;
    public override EffectInfo Info { get; } = new("Fire", EffectCategory.Wave, "Flickering embers; custom colors blend secondary (cool) to primary (hot).");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double flames = Noise.Periodic(position * 8, 8, phase * 1.4);
        double flicker = Noise.Periodic(position * 8 + 3.5, 8, phase * 3.1);
        double heat = 0.6 * flames + 0.4 * flicker;
        var color = options.UseCustomColors
            ? Palettes.Blend(options.Secondary, options.Primary, heat, options)
            : Palettes.Ramp(Palettes.Fire, heat);
        return new(color, 0.3 + 0.7 * heat);
    }
}

public sealed class LavaEffect : EffectBase
{
    public override Effect Id => Effect.Lava;
    public override EffectInfo Info { get; } = new("Lava", EffectCategory.Wave, "Slow, heavy blobs of molten color.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double heat = Noise.Periodic(position * 4, 4, phase * 0.35);
        var color = options.UseCustomColors
            ? Palettes.Blend(options.Secondary, options.Primary, heat, options)
            : Palettes.Ramp(Palettes.Lava, heat);
        return new(color, 0.5 + 0.5 * heat);
    }
}

public sealed class GradientEffect : EffectBase
{
    public override Effect Id => Effect.Gradient;
    public override EffectInfo Info { get; } = new("Gradient", EffectCategory.Wave, "A calm sunset gradient that slowly turns.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options) =>
        new(Palettes.Themed(Palettes.Sunset, position + phase * 0.03, options), 1);
}
