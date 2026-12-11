using Biostar.Core.Colors;

namespace Biostar.Core.Effects;

// Effects where all lamps share one color at any moment.

public sealed class StaticEffect : EffectBase
{
    public override Effect Id => Effect.Static;
    public override EffectInfo Info { get; } = new("Static", EffectCategory.Solid, "One steady color on every lamp.");
    public override bool IsConstant => true;
    public override bool SupportsReverse => false;

    public override EffectSample Sample(double position, double phase, in EffectOptions options) => new(options.Primary, 1);
}

/// <summary>Primary color fading in and out; gamma 2.2 on the envelope keeps the dark end smooth.</summary>
public sealed class BreathingEffect : EffectBase
{
    private const double Floor = 0.015;
    private const double Range = 0.985;
    private const double Gamma = 2.2;

    public override Effect Id => Effect.Breathing;
    public override EffectInfo Info { get; } = new("Breathing", EffectCategory.Solid, "Primary color slowly fades in and out.");
    public override bool SupportsReverse => false;
    public override double BaseRate(int speed) => 0.6 + 0.45 * speed;

    public override EffectSample Sample(double position, double phase, in EffectOptions options) =>
        new(options.Primary, Envelope(phase));

    /// <summary>0.015..1, darkest at phase = 2πk.</summary>
    public static double Envelope(double phase) => Floor + Range * Math.Pow(0.5 - 0.5 * Math.Cos(phase), Gamma);
}

/// <summary>Breathing that changes hue (or swaps custom colors) at every dark point.</summary>
public sealed class BreathingRainbowEffect : EffectBase
{
    public override Effect Id => Effect.BreathingRainbow;
    public override EffectInfo Info { get; } = new("Breathing Rainbow", EffectCategory.Solid, "Breathes, with a new color on every breath.");
    public override bool SupportsReverse => false;
    public override double BaseRate(int speed) => 0.6 + 0.45 * speed;

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double breath = Math.Floor(phase / (2 * Math.PI));
        var color = options.UseCustomColors
            ? (breath % 2 == 0 ? options.Primary : options.Secondary)
            : Palettes.Sample(Palettes.Rainbow, breath * 0.17);
        return new(color, BreathingEffect.Envelope(phase));
    }
}

public sealed class ColorCycleEffect : EffectBase
{
    public override Effect Id => Effect.ColorCycle;
    public override EffectInfo Info { get; } = new("Color Cycle", EffectCategory.Solid, "All lamps glide through the palette together.");

    public override EffectSample Sample(double position, double phase, in EffectOptions options) =>
        new(Palettes.Themed(Palettes.Rainbow, phase * 0.1, options), 1);
}

public sealed class StrobeEffect : EffectBase
{
    private const double FlashesPerPhase = 1.5;
    private const double OnFraction = 0.12;

    public override Effect Id => Effect.Strobe;
    public override EffectInfo Info { get; } = new("Strobe", EffectCategory.Solid, "Short bright flashes (max ~3 per second). Avoid if sensitive to flashing light.");
    public override bool SupportsReverse => false;

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        bool on = Wave.Wrap(phase * FlashesPerPhase) < OnFraction;
        return new(Palettes.Primary(options, Palettes.White), on ? 1 : 0);
    }
}

/// <summary>Double pulse like a heartbeat: a strong beat followed by a softer one.</summary>
public sealed class HeartbeatEffect : EffectBase
{
    private static readonly ColorF DefaultColor = new(1, 0.02, 0.05);

    public override Effect Id => Effect.Heartbeat;
    public override EffectInfo Info { get; } = new("Heartbeat", EffectCategory.Solid, "Lub-dub double pulse.");
    public override bool SupportsReverse => false;

    public override EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double u = Wave.Wrap(phase * 0.35);
        double beat = Math.Max(Pulse(u, 0.08, 0.035), 0.65 * Pulse(u, 0.24, 0.045));
        return new(Palettes.Primary(options, DefaultColor), 0.04 + 0.96 * beat);
    }

    private static double Pulse(double u, double center, double width) => Math.Exp(-Math.Pow((u - center) / width, 2));
}
