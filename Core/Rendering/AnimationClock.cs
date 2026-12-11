using Biostar.Core.Configuration;
using Biostar.Core.Effects;

namespace Biostar.Core.Rendering;

/// <summary>
/// Integrates the animation phase over real elapsed time. Speed or direction changes take effect
/// from the next step, so the animation never jumps; switching effects restarts the phase.
/// </summary>
public sealed class AnimationClock
{
    private Settings? previous;

    public double Phase { get; private set; }

    public static double Rate(Settings settings)
    {
        var effect = EffectCatalog.Get(settings.Effect);
        double direction = settings.Reverse && effect.SupportsReverse ? -1 : 1;
        return effect.BaseRate(settings.Speed) * direction;
    }

    public void Advance(double elapsedSeconds, Settings settings)
    {
        if (previous is null || previous.Effect != settings.Effect)
            Phase = 0;
        else
            Phase += Math.Max(0, elapsedSeconds) * Rate(previous);

        previous = settings;
    }
}
