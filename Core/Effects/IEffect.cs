using Biostar.Core.Colors;

namespace Biostar.Core.Effects;

/// <summary>Color and intensity (0..1) of one slot before brightness and the channel budget are applied.</summary>
public readonly record struct EffectSample(ColorF Color, double Intensity);

/// <summary>Per-frame user choices that effects may read.</summary>
public readonly record struct EffectOptions(
    ColorF Primary,
    ColorF Secondary,
    bool UseCustomColors,
    int MeteorCount,
    bool HueBlend);

public interface IEffect
{
    Effect Id { get; }

    /// <summary>True when every lamp shows one unchanging color, which can be sent as a single range update.</summary>
    bool IsConstant { get; }

    bool SupportsReverse { get; }

    /// <summary>Phase advance per second for the given speed level (1..5).</summary>
    double BaseRate(int speed);

    /// <param name="position">Slot position along the layout, 0..1.</param>
    /// <param name="phase">Accumulated animation phase.</param>
    EffectSample Sample(double position, double phase, in EffectOptions options);
}

/// <summary>Common defaults for effects that travel along the layout.</summary>
public abstract class MovingEffect : IEffect
{
    public abstract Effect Id { get; }
    public bool IsConstant => false;
    public bool SupportsReverse => true;
    public double BaseRate(int speed) => 0.45 + 0.19 * speed;
    public abstract EffectSample Sample(double position, double phase, in EffectOptions options);
}
