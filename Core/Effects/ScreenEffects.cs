namespace Aureole.Core.Effects;

/// <summary>The ring shows the colors around the edges of the screen, smoothed over time.</summary>
public sealed class ScreenSyncEffect : EffectBase
{
    public override Effect Id => Effect.ScreenSync;
    public override EffectInfo Info { get; } = new("Screen Sync", EffectCategory.Screen, "The ring follows the colors around the edges of your main screen.");
    public override bool UsesSecondaryColor => false;
    public override bool UsesSpeed => false;
    public override double BaseRate(int speed) => 1;

    public override EffectSample Sample(double position, double phase, in EffectOptions options) =>
        new(options.Screen.Sample(position), 1);
}
