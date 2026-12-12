using Aureole.Core.Audio;
using Aureole.Core.Colors;
using Aureole.Core.Screen;

namespace Aureole.Core.Effects;

/// <summary>Color and intensity (0..1) of one slot before brightness and the channel budget are applied.</summary>
public readonly record struct EffectSample(ColorF Color, double Intensity);

/// <summary>Per-frame user choices that effects may read.</summary>
/// <param name="Palette">Palette chosen by the user, or null to let each effect use its own colors.</param>
/// <param name="Audio">Current music levels; silence unless a music effect is active.</param>
/// <param name="Screen">Current screen colors; no data unless the screen effect is active.</param>
public readonly record struct EffectOptions(
    ColorF Primary,
    ColorF Secondary,
    bool UseCustomColors,
    int MeteorCount,
    bool HueBlend,
    ColorF[]? Palette = null,
    AudioLevels Audio = default,
    ScreenColors Screen = default);

public enum EffectCategory
{
    Solid,
    Wave,
    Motion,
    Sparkle,
    Music,
    Screen
}

/// <summary>Text shown in the effect gallery.</summary>
public sealed record EffectInfo(string Name, EffectCategory Category, string Description);

public interface IEffect
{
    Effect Id { get; }

    EffectInfo Info { get; }

    /// <summary>True when every lamp shows one unchanging color, which can be sent as a single range update.</summary>
    bool IsConstant { get; }

    bool SupportsReverse { get; }

    /// <summary>True when the effect reads the number of meteor repeats.</summary>
    bool UsesMeteorCount { get; }

    /// <summary>True when the speed setting changes how the effect looks.</summary>
    bool UsesSpeed { get; }

    /// <summary>True when the effect can use a second color; false when only the primary color matters.</summary>
    bool UsesSecondaryColor { get; }

    /// <summary>Phase advance per second for the given speed level (1..5).</summary>
    double BaseRate(int speed);

    /// <summary>
    /// Pure function of position and phase: the same inputs always give the same output,
    /// so effects can be previewed without hardware and tested deterministically.
    /// </summary>
    /// <param name="position">Slot position along the layout, 0..1 (the layout is a closed ring).</param>
    /// <param name="phase">Accumulated animation phase.</param>
    EffectSample Sample(double position, double phase, in EffectOptions options);
}

/// <summary>Defaults shared by most effects: animated, reversible, standard speed curve.</summary>
public abstract class EffectBase : IEffect
{
    public abstract Effect Id { get; }
    public abstract EffectInfo Info { get; }
    public virtual bool IsConstant => false;
    public virtual bool SupportsReverse => true;
    public virtual bool UsesMeteorCount => false;
    public virtual bool UsesSecondaryColor => true;
    public virtual bool UsesSpeed => !IsConstant;
    public virtual double BaseRate(int speed) => 0.45 + 0.19 * speed;
    public abstract EffectSample Sample(double position, double phase, in EffectOptions options);
}
