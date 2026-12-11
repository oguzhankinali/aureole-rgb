namespace Biostar.Core.Effects;

/// <summary>Single primary color on every lamp.</summary>
public sealed class StaticEffect : IEffect
{
    public Effect Id => Effect.Static;
    public bool IsConstant => true;
    public bool SupportsReverse => false;
    public double BaseRate(int speed) => 0.45 + 0.19 * speed;

    public EffectSample Sample(double position, double phase, in EffectOptions options) => new(options.Primary, 1);
}

/// <summary>Primary color fading in and out; gamma 2.2 on the envelope keeps the dark end smooth.</summary>
public sealed class BreathingEffect : IEffect
{
    private const double Floor = 0.015;
    private const double Range = 0.985;
    private const double Gamma = 2.2;

    public Effect Id => Effect.Breathing;
    public bool IsConstant => false;
    public bool SupportsReverse => false;
    public double BaseRate(int speed) => 0.6 + 0.45 * speed;

    public EffectSample Sample(double position, double phase, in EffectOptions options)
    {
        double envelope = Floor + Range * Math.Pow(0.5 - 0.5 * Math.Cos(phase), Gamma);
        return new(options.Primary, envelope);
    }
}
