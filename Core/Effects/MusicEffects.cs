using Aureole.Core.Colors;

namespace Aureole.Core.Effects;

// Effects driven by the music levels in EffectOptions.Audio. Positions: 0 is the top of the ring,
// 0.5 the bottom, so "height" below means 0 at the bottom and 1 at the top.

/// <summary>Bass at the bottom of the ring, mids on the sides, treble at the top.</summary>
public sealed class SpectrumEffect : EffectBase
{
    public override Effect Id => Effect.Spectrum;
    public override EffectInfo Info { get; } = new("Spectrum", EffectCategory.Music, "Bass lights the bottom, mids the sides, treble the top.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        var audio = options.Audio;
        double height = Ring.Height(position);
        double value = height < 0.5
            ? audio.Bass + (audio.Mid - audio.Bass) * height * 2
            : audio.Mid + (audio.Treble - audio.Mid) * (height - 0.5) * 2;
        var color = Palettes.Themed(Palettes.Rainbow, height * 0.8 + phase * 0.02, options);
        return new(color, 0.04 + 0.96 * Math.Pow(value, 1.5));
    }
}

public sealed class BassPulseEffect : EffectBase
{
    public override Effect Id => Effect.BassPulse;
    public override EffectInfo Info { get; } = new("Bass Pulse", EffectCategory.Music, "The whole ring breathes with the bass while the color slowly drifts.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options) =>
        new(Palettes.Themed(Palettes.Rainbow, phase * 0.04, options), 0.06 + 0.94 * options.Audio.Bass);
}

public sealed class BeatFlashEffect : EffectBase
{
    public override Effect Id => Effect.BeatFlash;
    public override EffectInfo Info { get; } = new("Beat Flash", EffectCategory.Music, "Flashes on every beat, with the next color each time.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options) =>
        new(Palettes.Step(options, options.Audio.BeatCount), 0.05 + 0.95 * options.Audio.Beat);
}

/// <summary>Classic level meter rising from the bottom on both sides.</summary>
public sealed class VuMeterEffect : EffectBase
{
    private static readonly ColorF[] Meter = [new(0, 1, 0.2), new(1, 0.85, 0), new(1, 0.05, 0)];

    public override Effect Id => Effect.VuMeter;
    public override EffectInfo Info { get; } = new("VU Meter", EffectCategory.Music, "Loudness fills the ring from the bottom: green, yellow, red.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double height = Ring.Height(position);
        double lit = Wave.SmoothStep((options.Audio.Level - height) / 0.06 + 0.5);
        return new(Palettes.Heat(Meter, height, options), lit);
    }
}

/// <summary>Every beat sends a ring of light from the top down both sides.</summary>
public sealed class BeatRippleEffect : EffectBase
{
    private const double SpeedPerSecond = 1.6;
    private const double FadeSeconds = 0.6;

    public override Effect Id => Effect.BeatRipple;
    public override EffectInfo Info { get; } = new("Beat Ripple", EffectCategory.Music, "Each beat sends a wave from the top down both sides.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double since = options.Audio.SecondsSinceBeat;
        double distance = 1 - Ring.Height(position);
        double band = Math.Exp(-Math.Pow((distance - since * SpeedPerSecond) / 0.1, 2));
        double intensity = band * Math.Exp(-since / FadeSeconds);
        return new(Palettes.Step(options, options.Audio.BeatCount), double.IsFinite(intensity) ? intensity : 0);
    }
}

/// <summary>Lamps glint more often and brighter the more treble there is.</summary>
public sealed class TrebleSparkleEffect : EffectBase
{
    public override Effect Id => Effect.TrebleSparkle;
    public override EffectInfo Info { get; } = new("Treble Sparkle", EffectCategory.Music, "Hi-hats and cymbals make the lamps glitter.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double seed = Noise.Hash(Math.Round(position * 983) + 0.25);
        double tempo = 0.8 + 0.8 * Noise.Hash(seed * 13);
        double glow = Spark.Glow(Wave.Wrap(phase * 0.9 * tempo + seed), 0.2);
        return new(Palettes.Random(options, Noise.Hash(seed * 59)), glow * Math.Min(1, options.Audio.Treble * 1.3));
    }
}

internal static class Ring
{
    /// <summary>0 at the bottom of the ring (position 0.5), 1 at the top (position 0), symmetric left/right.</summary>
    public static double Height(double position) => 1 - Wave.RingDistance(position, 0) * 2;
}
