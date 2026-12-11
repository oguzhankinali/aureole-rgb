using Biostar.Core.Colors;

namespace Biostar.Core.Effects;

/// <summary>Built-in palettes and the shared rule for replacing them with the user's two custom colors.</summary>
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

    /// <summary>Samples a looping palette at position x with linear blending between neighbours.</summary>
    public static ColorF Sample(ColorF[] palette, double x)
    {
        double scaled = Wave.Wrap(x) * palette.Length;
        int index = (int)scaled;
        return ColorF.Lerp(palette[index], palette[(index + 1) % palette.Length], scaled - index);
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
}
