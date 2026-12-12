using Aureole.Core.Colors;

namespace Aureole.Core.Screen;

/// <summary>
/// Average screen colors around the screen's center, as <see cref="SectorCount"/> sectors going clockwise from the top.
/// Only these few colors leave the screen reader; no image is kept. Default (no data) samples as black.
/// </summary>
public readonly record struct ScreenColors(ColorF[]? Sectors)
{
    public const int SectorCount = 24;

    public bool HasData => Sectors is { Length: SectorCount };

    /// <summary>Color at a ring position (0 = top, clockwise), blended between neighboring sectors.</summary>
    public ColorF Sample(double position)
    {
        if (!HasData) return default;

        double scaled = (position - Math.Floor(position)) * SectorCount - 0.5;
        int first = (int)Math.Floor(scaled);
        double blend = scaled - first;
        var a = Sectors![(first % SectorCount + SectorCount) % SectorCount];
        var b = Sectors[((first + 1) % SectorCount + SectorCount) % SectorCount];
        return ColorF.Lerp(a, b, blend);
    }

    /// <summary>A slowly turning color wheel so the effect can be previewed without reading the screen.</summary>
    public static ScreenColors Demo(double seconds)
    {
        var sectors = new ColorF[SectorCount];
        for (int i = 0; i < SectorCount; i++)
        {
            double angle = 2 * Math.PI * i / SectorCount + seconds * 0.6;
            sectors[i] = new ColorF(0.5 + 0.5 * Math.Sin(angle), 0.5 + 0.5 * Math.Sin(angle + 2.1), 0.5 + 0.5 * Math.Sin(angle + 4.2));
        }

        return new ScreenColors(sectors);
    }
}
