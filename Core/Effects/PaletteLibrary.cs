using Aureole.Core.Colors;
using Aureole.Core.Configuration;

namespace Aureole.Core.Effects;

public sealed record NamedPalette(string Name, ColorF[] Colors);

/// <summary>
/// Palettes the user can apply to any effect. The setting value is either empty (each effect uses
/// its own colors), a palette name from this library, or <see cref="CustomKey"/>.
/// </summary>
public static class PaletteLibrary
{
    public const string EffectDefaultKey = "";
    public const string CustomKey = "Custom";
    public const int MinCustomColors = 2;
    public const int MaxCustomColors = 5;

    public static IReadOnlyList<NamedPalette> BuiltIn { get; } =
    [
        new("Rainbow", Palettes.Rainbow),
        new("Aurora", Palettes.Aurora),
        new("Ocean", Palettes.Ocean),
        new("Sunset", Palettes.Sunset),
        new("Fire", Palettes.Fire),
        new("Lava", Palettes.Lava),
        new("Neon", [new(1, 0, 0.6), new(0, 1, 1), new(0.6, 0, 1), new(0.2, 1, 0.2)]),
        new("Cyberpunk", [new(1, 0, 0.5), new(0.1, 0, 1), new(0, 0.9, 1), new(1, 0.9, 0)]),
        new("Vaporwave", [new(1, 0.4, 0.8), new(0.5, 0.3, 1), new(0.2, 0.9, 1)]),
        new("Pastel", [new(1, 0.6, 0.7), new(1, 0.85, 0.6), new(0.7, 1, 0.75), new(0.65, 0.8, 1), new(0.85, 0.7, 1)]),
        new("Forest", [new(0, 0.35, 0.05), new(0.2, 0.7, 0.1), new(0.6, 0.85, 0.2), new(0.05, 0.5, 0.3)]),
        new("Ice", [new(0.6, 0.9, 1), new(0.2, 0.5, 1), new(1, 1, 1), new(0.4, 0.7, 1)]),
        new("Toxic", [new(0.4, 1, 0), new(0, 1, 0.4), new(0.8, 1, 0)]),
        new("Gold", [new(1, 0.6, 0), new(1, 0.8, 0.3), new(0.8, 0.4, 0), new(1, 0.95, 0.7)]),
        new("Royal", [new(0.3, 0, 0.8), new(1, 0.75, 0), new(0.1, 0.1, 0.6)]),
        new("Festive", [new(1, 0, 0), new(0, 0.8, 0.1), new(1, 1, 1)]),
        new("Crimson & White", [new(1, 0, 0), new(1, 1, 1)])
    ];

    public static bool IsValidKey(string key) =>
        key == EffectDefaultKey || key == CustomKey || BuiltIn.Any(p => p.Name == key);

    /// <summary>The palette effects should use, or null when each effect keeps its own colors.</summary>
    public static ColorF[]? Resolve(Settings settings) => settings.Palette switch
    {
        EffectDefaultKey => null,
        CustomKey => ParseCustom(settings.CustomPalette),
        var name => BuiltIn.FirstOrDefault(p => p.Name == name)?.Colors
                    ?? throw new ArgumentException($"Unknown palette '{name}'.")
    };

    /// <summary>Parses 2..5 hex colors. Throws <see cref="ArgumentException"/> when the list is invalid.</summary>
    public static ColorF[] ParseCustom(IReadOnlyList<string>? hexColors)
    {
        if (hexColors is null || hexColors.Count is < MinCustomColors or > MaxCustomColors)
            throw new ArgumentException($"A custom palette needs {MinCustomColors} to {MaxCustomColors} colors.");
        return hexColors.Select(hex => ColorF.FromRgb(HexColor.Parse(hex))).ToArray();
    }
}
