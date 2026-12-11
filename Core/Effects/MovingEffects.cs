using Biostar.Core.Colors;

namespace Biostar.Core.Effects;

public sealed class RainbowEffect : MovingEffect
{
    public override Effect Id => Effect.Rainbow;

    public override EffectSample Sample(double position, double phase, in EffectOptions options) =>
        new(Palettes.Themed(Palettes.Rainbow, position - phase * 0.22, options), 1);
}

public sealed class MeteorEffect : MovingEffect
{
    private static readonly ColorF DefaultColor = new(0.18, 0.72, 1);

    public override Effect Id => Effect.Meteor;

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        var color = options.UseCustomColors ? options.Primary : DefaultColor;
        return new(color, Envelope(phase * 0.42 - position * options.MeteorCount));
    }

    /// <summary>Bright head with an exponential tail; continuous across the 0/1 seam.</summary>
    public static double Envelope(double u)
    {
        u = Wave.Wrap(u);
        double tail = Math.Exp(-u / 0.18) * (1 - Wave.SmoothStep((u - 0.35) / 0.35));
        double lead = Wave.SmoothStep((u - 0.84) / 0.16);
        return Math.Max(tail, lead);
    }
}

public sealed class ScannerEffect : MovingEffect
{
    private static readonly ColorF DefaultColor = new(1, 0.035, 0.015);

    public override Effect Id => Effect.Scanner;

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        var color = options.UseCustomColors ? options.Primary : DefaultColor;
        double center = 0.5 + 0.43 * Math.Sin(phase * 2.4);
        double intensity = 1 - Wave.SmoothStep(Wave.RingDistance(position * 2, center) / 0.31);
        return new(color, intensity);
    }
}

public sealed class ChaseEffect : MovingEffect
{
    public override Effect Id => Effect.Chase;

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double local = Wave.Wrap(position * 3 - phase * 0.47);
        double intensity = Math.Pow(0.5 + 0.5 * Math.Cos(2 * Math.PI * local), 2);
        var color = Palettes.Themed(Palettes.Rainbow, 0.65 + 0.16 * Math.Sin(2 * Math.PI * local), options);
        return new(color, intensity);
    }
}

/// <summary>Two soft Gaussian light bands drifting in opposite directions.</summary>
public sealed class AuroraEffect : MovingEffect
{
    public override Effect Id => Effect.Aurora;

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
