namespace Biostar.Core.Colors;

/// <summary>Floating point color with channels in the 0..1 range, used while rendering effects.</summary>
public readonly record struct ColorF(double R, double G, double B)
{
    public static ColorF FromRgb(Rgb color) => new(color.R / 255.0, color.G / 255.0, color.B / 255.0);

    public static ColorF Lerp(ColorF a, ColorF b, double t) =>
        new(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    /// <summary>Interpolates through HSV so that complementary colors do not pass through gray.</summary>
    public static ColorF HueLerp(ColorF a, ColorF b, double t)
    {
        var x = ToHsv(a);
        var y = ToHsv(b);
        if (x.S < 1e-9) x.H = y.H;
        if (y.S < 1e-9) y.H = x.H;

        double hueDelta = Wave.Wrap(y.H - x.H + 0.5) - 0.5;
        return FromHsv(x.H + hueDelta * t, x.S + (y.S - x.S) * t, x.V + (y.V - x.V) * t);
    }

    private static (double H, double S, double V) ToHsv(ColorF c)
    {
        double max = Math.Max(c.R, Math.Max(c.G, c.B));
        double min = Math.Min(c.R, Math.Min(c.G, c.B));
        double delta = max - min;

        double hue = delta == 0 ? 0
            : max == c.R ? (c.G - c.B) / delta
            : max == c.G ? (c.B - c.R) / delta + 2
            : (c.R - c.G) / delta + 4;

        return (Wave.Wrap(hue / 6), max == 0 ? 0 : delta / max, max);
    }

    private static ColorF FromHsv(double h, double s, double v)
    {
        double sector = Wave.Wrap(h) * 6;
        int index = (int)sector;
        double f = sector - index;
        double p = v * (1 - s);
        double q = v * (1 - s * f);
        double t = v * (1 - s * (1 - f));

        return index switch
        {
            0 => new(v, t, p),
            1 => new(q, v, p),
            2 => new(p, v, t),
            3 => new(p, q, v),
            4 => new(t, p, v),
            _ => new(v, p, q)
        };
    }
}
