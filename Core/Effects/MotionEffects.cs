using Biostar.Core.Colors;

namespace Biostar.Core.Effects;

// Effects built from shapes that travel around the ring.

public sealed class MeteorEffect : EffectBase
{
    private static readonly ColorF DefaultColor = new(0.18, 0.72, 1);

    public override Effect Id => Effect.Meteor;
    public override EffectInfo Info { get; } = new("Meteor", EffectCategory.Motion, "Bright heads with fading tails; set 1 or 2 repeats.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options) =>
        new(Palettes.Primary(options, DefaultColor), Envelope(phase * 0.42 - position * options.MeteorCount));

    /// <summary>Bright head with an exponential tail; continuous across the 0/1 seam.</summary>
    public static double Envelope(double u)
    {
        u = Wave.Wrap(u);
        double tail = Math.Exp(-u / 0.18) * (1 - Wave.SmoothStep((u - 0.35) / 0.35));
        double lead = Wave.SmoothStep((u - 0.84) / 0.16);
        return Math.Max(tail, lead);
    }
}

public sealed class ScannerEffect : EffectBase
{
    private static readonly ColorF DefaultColor = new(1, 0.035, 0.015);

    public override Effect Id => Effect.Scanner;
    public override EffectInfo Info { get; } = new("Scanner", EffectCategory.Motion, "A glowing eye sweeping back and forth.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double center = 0.5 + 0.43 * Math.Sin(phase * 2.4);
        double intensity = 1 - Wave.SmoothStep(Wave.RingDistance(position * 2, center) / 0.31);
        return new(Palettes.Primary(options, DefaultColor), intensity);
    }
}

public sealed class ChaseEffect : EffectBase
{
    public override Effect Id => Effect.Chase;
    public override EffectInfo Info { get; } = new("Chase", EffectCategory.Motion, "Three soft light groups chasing each other.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double local = Wave.Wrap(position * 3 - phase * 0.47);
        double intensity = Math.Pow(0.5 + 0.5 * Math.Cos(2 * Math.PI * local), 2);
        var color = Palettes.Themed(Palettes.Rainbow, 0.65 + 0.16 * Math.Sin(2 * Math.PI * local), options);
        return new(color, intensity);
    }
}

/// <summary>The ring fills with a new color, one lamp after another, then the next color fills over it.</summary>
public sealed class FillEffect : EffectBase
{
    private const double EdgeWidth = 0.06;

    public override Effect Id => Effect.Fill;
    public override EffectInfo Info { get; } = new("Fill", EffectCategory.Motion, "Each new color pours around the ring over the previous one.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double u = phase * 0.22;
        double round = Math.Floor(u);
        // Stretch the front slightly past both ends so it starts and finishes fully off the ring.
        double front = (u - round) * (1 + 2 * EdgeWidth) - EdgeWidth;
        double filled = Wave.SmoothStep((front - position) / EdgeWidth + 0.5);

        var previous = ColorOfRound(round, options);
        var next = ColorOfRound(round + 1, options);
        return new(Palettes.Blend(previous, next, filled, options), 1);
    }

    private static ColorF ColorOfRound(double round, in EffectOptions options) =>
        options.UseCustomColors
            ? (Math.Abs(round % 2) < 0.5 ? options.Primary : options.Secondary)
            : Palettes.Sample(Palettes.Rainbow, round * 0.17);
}

/// <summary>Rings of light expanding from one point to the opposite side.</summary>
public sealed class PulseOutEffect : EffectBase
{
    public override Effect Id => Effect.PulseOut;
    public override EffectInfo Info { get; } = new("Pulse Out", EffectCategory.Motion, "Waves burst from one point and spread around the ring. Reverse pulls them in.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double travel = phase * 0.35;
        double u = Wave.Wrap(travel);
        double distance = Wave.RingDistance(position, 0) * 2;
        double band = Math.Exp(-Math.Pow((distance - u) / 0.12, 2));
        double fade = 1 - Wave.SmoothStep((u - 0.7) / 0.3);

        double pulse = Math.Floor(travel);
        var color = options.UseCustomColors
            ? (Math.Abs(pulse % 2) < 0.5 ? options.Primary : options.Secondary)
            : Palettes.Sample(Palettes.Rainbow, pulse * 0.17);
        return new(color, band * fade);
    }
}

public sealed class RainbowCometEffect : EffectBase
{
    public override Effect Id => Effect.RainbowComet;
    public override EffectInfo Info { get; } = new("Rainbow Comet", EffectCategory.Motion, "A comet whose tail leaves a trail of colors.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options) =>
        new(Palettes.Themed(Palettes.Rainbow, position + phase * 0.05, options), MeteorEffect.Envelope(phase * 0.42 - position));
}

public sealed class TwinCometsEffect : EffectBase
{
    private static readonly ColorF DefaultFirst = new(0, 0.8, 1);
    private static readonly ColorF DefaultSecond = new(1, 0, 0.6);

    public override Effect Id => Effect.TwinComets;
    public override EffectInfo Info { get; } = new("Twin Comets", EffectCategory.Motion, "Two comets racing in opposite directions.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        var (first, second) = Palettes.Pair(options, DefaultFirst, DefaultSecond);
        double a = MeteorEffect.Envelope(phase * 0.42 - position);
        double b = MeteorEffect.Envelope(phase * 0.42 + position + 0.5);
        return Mix.Weighted([(first, a), (second, b)]);
    }
}

/// <summary>Three points orbiting at different speeds and directions.</summary>
public sealed class OrbitPointsEffect : EffectBase
{
    private static readonly (double Speed, double Offset)[] Orbits = [(0.21, 0), (-0.13, 0.33), (0.34, 0.66)];

    public override Effect Id => Effect.OrbitPoints;
    public override EffectInfo Info { get; } = new("Orbit Points", EffectCategory.Motion, "Three colored points orbiting at different speeds.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        Span<(ColorF, double)> points = stackalloc (ColorF, double)[Orbits.Length];
        for (int i = 0; i < Orbits.Length; i++)
        {
            double center = Wave.Wrap(phase * Orbits[i].Speed + Orbits[i].Offset);
            double weight = Math.Exp(-Math.Pow(Wave.RingDistance(position, center) / 0.06, 2));
            points[i] = (ColorOf(i, options), weight);
        }
        return Mix.Weighted(points);
    }

    private static ColorF ColorOf(int index, in EffectOptions options) =>
        options.UseCustomColors
            ? index switch
            {
                0 => options.Primary,
                1 => options.Secondary,
                _ => Palettes.Blend(options.Primary, options.Secondary, 0.5, options)
            }
            : Palettes.Sample(Palettes.Rainbow, index / 3.0);
}

/// <summary>A dash runs one lap; when it completes the lap the whole ring flashes.</summary>
public sealed class LapFlashEffect : EffectBase
{
    private static readonly ColorF DefaultDash = new(0, 0.9, 1);

    public override Effect Id => Effect.LapFlash;
    public override EffectInfo Info { get; } = new("Lap Flash", EffectCategory.Motion, "A dash runs around the ring and flashes when it finishes a lap.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        var (dashColor, flashColor) = Palettes.Pair(options, DefaultDash, Palettes.White);
        double u = Wave.Wrap(phase * 0.3);
        double dash = Math.Exp(-Math.Pow(Wave.RingDistance(position, u) / 0.05, 2));
        double flash = 0.9 * Math.Exp(-u / 0.05);
        return Mix.Weighted([(dashColor, dash), (flashColor, flash)]);
    }
}

public sealed class CandyStripeEffect : EffectBase
{
    private static readonly ColorF DefaultFirst = new(1, 0, 0);

    public override Effect Id => Effect.CandyStripe;
    public override EffectInfo Info { get; } = new("Candy Stripe", EffectCategory.Motion, "Two-color stripes sliding around the ring.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        var (first, second) = Palettes.Pair(options, DefaultFirst, Palettes.White);
        double s = Wave.Wrap(position * 4 - phase * 0.3);
        double edge = Math.Abs(s - 0.5) * 2;
        double t = Wave.SmoothStep((edge - 0.5) / 0.12 + 0.5);
        return new(Palettes.Blend(first, second, t, options), 1);
    }
}

/// <summary>Two halves taking turns with double flashes.</summary>
public sealed class PoliceEffect : EffectBase
{
    private static readonly ColorF DefaultFirst = new(1, 0, 0);
    private static readonly ColorF DefaultSecond = new(0, 0.1, 1);

    public override Effect Id => Effect.Police;
    public override EffectInfo Info { get; } = new("Police", EffectCategory.Motion, "Left and right halves alternate with double flashes.");
    public override bool SupportsReverse => false;

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        var (first, second) = Palettes.Pair(options, DefaultFirst, DefaultSecond);
        double u = Wave.Wrap(phase * 0.6);
        bool firstHalf = position < 0.5;
        bool firstTurn = u < 0.5;
        double local = Wave.Wrap(u * 2);
        bool flashing = local < 0.15 || (local > 0.25 && local < 0.4);
        double intensity = firstHalf == firstTurn && flashing ? 1 : 0;
        return new(firstHalf ? first : second, intensity);
    }
}

/// <summary>Combines several weighted colors into one sample.</summary>
internal static class Mix
{
    public static EffectSample Weighted(ReadOnlySpan<(ColorF Color, double Weight)> parts)
    {
        double total = 0, r = 0, g = 0, b = 0;
        foreach (var (color, weight) in parts)
        {
            total += weight;
            r += color.R * weight;
            g += color.G * weight;
            b += color.B * weight;
        }

        if (total < 1e-9) return new(parts[0].Color, 0);
        return new(new ColorF(r / total, g / total, b / total), Math.Min(1, total));
    }
}
