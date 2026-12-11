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

    // Color source precedence for every helper below:
    //   1. custom colors enabled  -> the user's primary/secondary colors
    //   2. a palette is selected  -> that palette
    //   3. otherwise              -> the effect's own default colors

    /// <summary>A continuous color along x: a primary→secondary→primary gradient, the selected palette, or the built-in one.</summary>
    public static ColorF Themed(ColorF[] builtIn, double x, in EffectOptions options)
    {
        if (!options.UseCustomColors) return Sample(options.Palette ?? builtIn, x);

        double q = Wave.Wrap(x) * 2;
        double t = q < 1 ? q : 2 - q;
        return options.HueBlend
            ? ColorF.HueLerp(options.Primary, options.Secondary, t)
            : ColorF.Lerp(options.Primary, options.Secondary, t);
    }

    /// <summary>The main color of single-color effects.</summary>
    public static ColorF Primary(in EffectOptions options, ColorF fallback) =>
        options.UseCustomColors ? options.Primary
        : options.Palette is { } palette ? palette[0]
        : fallback;

    /// <summary>The two colors of two-color effects. With a palette: its first and middle colors.</summary>
    public static (ColorF First, ColorF Second) Pair(in EffectOptions options, ColorF first, ColorF second) =>
        options.UseCustomColors ? (options.Primary, options.Secondary)
        : options.Palette is { } palette ? (palette[0], palette[palette.Length / 2])
        : (first, second);

    /// <summary>
    /// The color for step <paramref name="index"/> of a repeating sequence (breaths, fills, pulses):
    /// alternating custom colors, the palette's colors in order, or hues around the rainbow.
    /// </summary>
    public static ColorF Step(in EffectOptions options, double index)
    {
        if (options.UseCustomColors) return Mod(index, 2) == 0 ? options.Primary : options.Secondary;
        if (options.Palette is { } palette) return palette[Mod(index, palette.Length)];
        return Sample(Rainbow, index * 0.17);
    }

    /// <summary>A cold→hot ramp for heat-like effects (Fire, Lava). Custom colors run secondary→primary.</summary>
    public static ColorF Heat(ColorF[] builtIn, double t, in EffectOptions options) =>
        options.UseCustomColors ? Blend(options.Secondary, options.Primary, t, options)
        : Ramp(options.Palette ?? builtIn, t);

    /// <summary>Picks a distinct color for a random value in 0..1 (e.g. each twinkling lamp).</summary>
    public static ColorF Random(in EffectOptions options, double random) =>
        options.UseCustomColors ? options.Primary
        : options.Palette is { } palette ? palette[Math.Min((int)(random * palette.Length), palette.Length - 1)]
        : Sample(Rainbow, random);

    /// <summary>Blends between two colors in RGB or—if the user enabled it—through the hue wheel.</summary>
    public static ColorF Blend(ColorF a, ColorF b, double t, in EffectOptions options) =>
        options.UseCustomColors && options.HueBlend ? ColorF.HueLerp(a, b, t) : ColorF.Lerp(a, b, t);

    private static int Mod(double index, int length) => (int)(((long)Math.Floor(index) % length + length) % length);
}