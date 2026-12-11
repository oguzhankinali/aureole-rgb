namespace Biostar.Core.Colors;

/// <summary>
/// Converts rendered colors to device bytes. The channel budget is a numerical per-lamp
/// guard (R+G+B), not an electrical power rating.
/// </summary>
public static class OutputColor
{
    public static Rgb Scale(ColorF color, double level, int channelBudget)
    {
        double r = Math.Clamp(color.R, 0, 1) * 255;
        double g = Math.Clamp(color.G, 0, 1) * 255;
        double b = Math.Clamp(color.B, 0, 1) * 255;

        // Normalize the hue to the budget first, then apply brightness, so the slider stays linear.
        double factor = Math.Min(1, channelBudget / Math.Max(1, r + g + b)) * Math.Clamp(level, 0, 1);

        return new Rgb(ToByte(r * factor), ToByte(g * factor), ToByte(b * factor));
    }

    public static bool IsWithinBudget(Rgb color, int channelBudget) => color.ChannelSum <= channelBudget;

    private static byte ToByte(double value) => (byte)Math.Floor(value + 1e-9);
}
