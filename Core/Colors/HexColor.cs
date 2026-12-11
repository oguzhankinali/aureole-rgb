namespace Biostar.Core.Colors;

public static class HexColor
{
    /// <summary>Parses "RRGGBB" (optionally prefixed with '#').</summary>
    public static Rgb Parse(string hex)
    {
        hex = hex.Trim().TrimStart('#');
        if (hex.Length != 6) throw new ArgumentException("Use RRGGBB hex color.");

        var bytes = Convert.FromHexString(hex);
        return new Rgb(bytes[0], bytes[1], bytes[2]);
    }

    public static string Format(Rgb color) => $"{color.R:X2}{color.G:X2}{color.B:X2}";

    public static string Normalize(string hex) => Format(Parse(hex));
}
