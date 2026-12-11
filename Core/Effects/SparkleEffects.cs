using Biostar.Core.Colors;

namespace Biostar.Core.Effects;

// Effects where individual lamps light up independently.

/// <summary>Every lamp twinkles on its own rhythm, derived from a hash of its position.</summary>
public sealed class TwinkleEffect : EffectBase
{
    public override Effect Id => Effect.Twinkle;
    public override EffectInfo Info { get; } = new("Twinkle", EffectCategory.Sparkle, "Lamps light up one by one like stars.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double seed = Noise.Hash(Math.Round(position * 997));
        double tempo = 0.6 + 0.8 * Noise.Hash(seed * 31);
        double glow = Spark.Glow(Wave.Wrap(phase * 0.3 * tempo + seed), 0.25);
        var color = options.UseCustomColors ? options.Primary : Palettes.Sample(Palettes.Rainbow, Noise.Hash(seed * 77));
        return new(color, glow);
    }
}

/// <summary>A dim base color with short white glints.</summary>
public sealed class SparkleEffect : EffectBase
{
    private static readonly ColorF DefaultBase = new(0.05, 0.15, 1);
    private const double BaseLevel = 0.12;

    public override Effect Id => Effect.Sparkle;
    public override EffectInfo Info { get; } = new("Sparkle", EffectCategory.Sparkle, "A dim background with quick white glints.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        var (background, glint) = Palettes.Pair(options, DefaultBase, Palettes.White);
        double seed = Noise.Hash(Math.Round(position * 991) + 0.5);
        double tempo = 0.7 + 0.9 * Noise.Hash(seed * 17);
        double glow = Spark.Glow(Wave.Wrap(phase * 0.5 * tempo + seed), 0.12);

        // The glint color carries the light; the dim base is mixed in so the ring never goes fully dark.
        var color = Palettes.Blend(background, glint, glow, options);
        return new(color, BaseLevel + (1 - BaseLevel) * glow);
    }
}

internal static class Spark
{
    /// <summary>Smooth rise and fall during the first <paramref name="window"/> of the cycle, zero otherwise.</summary>
    public static double Glow(double cycle, double window) =>
        cycle < window ? Math.Pow(Math.Sin(Math.PI * cycle / window), 2) : 0;
}
