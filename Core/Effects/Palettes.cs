using Biostar.Core.Colors;

namespace Biostar.Core.Effects;

/// <summary>Built-in palettes and the shared rules for replacing them with the user's custom colors.</summary>
public static class Palettes
{
    public static readonly ColorF[] Rainbow =
    [
        new(1, 0, 0), new(1, 0.75, 0), new(0, 1, 0), new(0, 1, 1), new(0, 0, 1), new(0.8, 0, 1)
    ];

    public static readonly ColorF[] Aurora =
    [
        new(0, 0.15, 0.12), new(0, 1, 0.4), new(0, 0.65, 1), new(0.38, 0.03, 1), new(0.7, 0.03, 0.45), new(0, 0.35, 0.25)
    ];

    public static readonly ColorF[] Ocean =
    [
        new(0, 0.05, 0.35), new(0, 0.35, 0.8), new(0, 0.8, 0.9), new(0.4, 1, 0.95)
    ];

    public static readonly ColorF[] Sunset =
    [
        new(1, 0.1, 0.3), new(1, 0.45, 0), new(1, 0.8, 0.2), new(0.6, 0.1, 0.8)
    ];

    /// <summary>Dark red to yellow; used as a ramp (not looped).</summary>
    public static readonly ColorF[] Fire =
    [
        new(0.35, 0, 0), new(1, 0.12, 0), new(1, 0.42, 0), new(1, 0.72, 0.08)
    ];

    /// <summary>Deep magenta to orange; used as a ramp (not looped).</summary>
    public static readonly ColorF[] Lava =
    [
        new(0.35, 0, 0.12), new(0.85, 0.05, 0.1), new(1, 0.35, 0), new(1, 0.6, 0.05)
    ];

    public static readonly ColorF White = new(1, 1, 1);

    /// <summary>Samples a looping palette at position x with linear blending between neighbours.</summary>
    public static ColorF Sample(ColorF[] palette, double x)
    {
        double scaled = Wave.Wrap(x) * palette.Length;
        int index = (int)scaled;
        return ColorF.Lerp(palette[index], palette[(index + 1) % palette.Length], scaled - index);
    }

    /// <summary>Samples a palette from its first to its last entry, clamping t to 0..1.</summary>
    public static ColorF Ramp(ColorF[] palette, double t)
    {
        double scaled = Math.Clamp(t, 0, 1) * (palette.Length - 1);
        int index = Math.Min((int)scaled, palette.Length - 2);
        return ColorF.Lerp(palette[index], palette[index + 1], scaled - index);
    }

    /// <summary>
    /// Uses the built-in palette, or—when custom colors are enabled—a primary→secondary→primary
    /// gradient over the same position.
    /// </summary>
    public static ColorF Themed(ColorF[] builtIn, double x, in EffectOptions options)
    {
        if (!options.UseCustomColors) return Sample(builtIn, x);

        double q = Wave.Wrap(x) * 2;
        double t = q < 1 ? q : 2 - q;
        return options.HueBlend
            ? ColorF.HueLerp(options.Primary, options.Secondary, t)
            : ColorF.Lerp(options.Primary, options.Secondary, t);
    }

    /// <summary>The user's primary color when custom colors are enabled, otherwise the effect's default.</summary>
    public static ColorF Primary(in EffectOptions options, ColorF fallback) =>
        options.UseCustomColors ? options.Primary : fallback;

    /// <summary>The user's two colors when custom colors are enabled, otherwise the effect's defaults.</summary>
    public static (ColorF First, ColorF Second) Pair(in EffectOptions options, ColorF first, ColorF second) =>
        options.UseCustomColors ? (options.Primary, options.Secondary) : (first, second);

    /// <summary>Blends between two colors in RGB or—if the user enabled it—through the hue wheel.</summary>
    public static ColorF Blend(ColorF a, ColorF b, double t, in EffectOptions options) =>
        options.UseCustomColors && options.HueBlend ? ColorF.HueLerp(a, b, t) : ColorF.Lerp(a, b, t);
}
