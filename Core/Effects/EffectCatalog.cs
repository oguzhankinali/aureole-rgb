namespace Biostar.Core.Effects;

/// <summary>Registry of all available effects. Adding an effect means adding one class and one line here.</summary>
public static class EffectCatalog
{
    private static readonly Dictionary<Effect, IEffect> Effects = new IEffect[]
    {
        new RainbowEffect(),
        new MeteorEffect(),
        new ScannerEffect(),
        new ChaseEffect(),
        new AuroraEffect(),
        new StaticEffect(),
        new BreathingEffect()
    }.ToDictionary(effect => effect.Id);

    public static IReadOnlyList<Effect> All { get; } = Enum.GetValues<Effect>();

    public static bool Contains(Effect id) => Effects.ContainsKey(id);

    public static IEffect Get(Effect id) =>
        Effects.TryGetValue(id, out var effect) ? effect : throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown effect.");
}
