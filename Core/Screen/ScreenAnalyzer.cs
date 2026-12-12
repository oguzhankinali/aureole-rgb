using Aureole.Core.Colors;

namespace Aureole.Core.Screen;

/// <summary>Reduces a small screenshot to the average colors of <see cref="ScreenColors.SectorCount"/> sectors around its center.</summary>
public static class ScreenAnalyzer
{
    /// <summary>Pixels closer to the center than this fraction of the half-diagonal are ignored, so the edges decide the color.</summary>
    private const double InnerCutoff = 0.25;

    /// <param name="bgra">Rows of 4-byte pixels in blue, green, red, unused order.</param>
    public static ColorF[] Sectors(ReadOnlySpan<byte> bgra, int width, int height, int stride)
    {
        if (width < 2 || height < 2 || stride < width * 4 || bgra.Length < stride * (height - 1) + width * 4)
            throw new ArgumentException("Image size does not match the buffer.");

        var red = new double[ScreenColors.SectorCount];
        var green = new double[ScreenColors.SectorCount];
        var blue = new double[ScreenColors.SectorCount];
        var weight = new double[ScreenColors.SectorCount];

        for (int y = 0; y < height; y++)
        {
            double dy = (y + 0.5) / height * 2 - 1;
            for (int x = 0; x < width; x++)
            {
                double dx = (x + 0.5) / width * 2 - 1;
                double radius = Math.Sqrt(dx * dx + dy * dy) / Math.Sqrt(2);
                if (radius < InnerCutoff) continue;

                double angle = Math.Atan2(dx, -dy); // 0 at the top, increasing clockwise.
                if (angle < 0) angle += 2 * Math.PI;
                int sector = Math.Min((int)(angle / (2 * Math.PI) * ScreenColors.SectorCount), ScreenColors.SectorCount - 1);

                int offset = y * stride + x * 4;
                blue[sector] += bgra[offset] * radius;
                green[sector] += bgra[offset + 1] * radius;
                red[sector] += bgra[offset + 2] * radius;
                weight[sector] += radius;
            }
        }

        var result = new ColorF[ScreenColors.SectorCount];
        for (int i = 0; i < result.Length; i++)
            result[i] = weight[i] > 0 ? new ColorF(red[i] / weight[i] / 255, green[i] / weight[i] / 255, blue[i] / weight[i] / 255) : default;
        return result;
    }
}
