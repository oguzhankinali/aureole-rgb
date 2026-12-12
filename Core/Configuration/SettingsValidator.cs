using Aureole.Core.Audio;
using Aureole.Core.Colors;
using Aureole.Core.Devices;
using Aureole.Core.Effects;

namespace Aureole.Core.Configuration;

public static class SettingsValidator
{
    /// <summary>Throws <see cref="ArgumentException"/> if any value is outside what the engine and device accept.</summary>
    public static void Validate(Settings settings, DeviceProfile profile)
    {
        bool valid = EffectCatalog.Contains(settings.Effect)
            && profile.HasLayout(settings.Layout)
            && settings.Speed is >= 1 and <= 5
            && settings.Brightness is >= 0 and <= 100
            && settings.BeatSensitivity is >= AudioAnalyzer.MinSensitivity and <= AudioAnalyzer.MaxSensitivity
            && Settings.SupportedFps.Contains(settings.Fps)
            && Settings.SupportedMeteorCounts.Contains(settings.MeteorCount)
            && settings.SchemaVersion == Settings.CurrentSchemaVersion
            && (settings.Language == "" || Settings.SupportedLanguages.Contains(settings.Language));
        if (!valid) throw new ArgumentException("Invalid settings.");

        HexColor.Parse(settings.Hex);
        HexColor.Parse(settings.SecondaryHex);
        if (!PaletteLibrary.IsValidKey(settings.Palette)) throw new ArgumentException("Unknown palette.");
        if (settings.CustomPalette != null) PaletteLibrary.ParseCustom(settings.CustomPalette);
        PaletteLibrary.Resolve(settings);
        foreach (var layout in profile.Layouts)
            layout.ValidateOrder(settings.OrderFor(layout.Kind));
    }

    /// <summary>The validated lamp order for the currently selected layout.</summary>
    public static int[] ActiveOrder(Settings settings, DeviceProfile profile) =>
        profile.GetLayout(settings.Layout).ValidateOrder(settings.OrderFor(settings.Layout));
}
