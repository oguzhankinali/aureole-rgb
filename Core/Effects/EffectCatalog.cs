namespace Aureole.Core.Effects;

/// <summary>Registry of all effects, in gallery order. Adding an effect means one class and one line here.</summary>
public static class EffectCatalog
{
    private static readonly IEffect[] Ordered =
    [
        // Solid
        new StaticEffect(),
        new BreathingEffect(),
        new BreathingRainbowEffect(),
        new ColorCycleEffect(),
        new HeartbeatEffect(),
        new StrobeEffect(),
        // Wave
        new RainbowEffect(),
        new AuroraEffect(),
        new OceanEffect(),
        new PlasmaEffect(),
        new FireEffect(),
        new LavaEffect(),
        new GradientEffect(),
        // Motion
        new MeteorEffect(),
        new RainbowCometEffect(),
        new TwinCometsEffect(),
        new ScannerEffect(),
        new ChaseEffect(),
        new OrbitPointsEffect(),
        new FillEffect(),
        new PulseOutEffect(),
        new LapFlashEffect(),
        new CandyStripeEffect(),
        new PoliceEffect(),
        // Sparkle
        new TwinkleEffect(),
        new SparkleEffect(),
        // Music
        new SpectrumEffect(),
        new BassPulseEffect(),
        new BeatFlashEffect(),
        new VuMeterEffect(),
        new BeatRippleEffect(),
        new TrebleSparkleEffect(),
        // Screen
        new ScreenSyncEffect()
    ];

    private static readonly Dictionary<Effect, IEffect> ById = Ordered.ToDictionary(effect => effect.Id);

    public static IReadOnlyList<IEffect> All => Ordered;

    public static bool Contains(Effect id) => ById.ContainsKey(id);

    /// <summary>True for effects that react to music, so audio capture only runs when needed.</summary>
    public static bool UsesAudio(Effect id) => Get(id).Info.Category == EffectCategory.Music;

    /// <summary>True for effects that follow the screen, so the screen is only read when needed.</summary>
    public static bool UsesScreen(Effect id) => Get(id).Info.Category == EffectCategory.Screen;

    public static IEffect Get(Effect id) =>
        ById.TryGetValue(id, out var effect) ? effect : throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown effect.");
}
