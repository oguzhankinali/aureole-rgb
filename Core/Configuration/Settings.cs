using Aureole.Core.Audio;
using Aureole.Core.Devices;
using Aureole.Core.Effects;

namespace Aureole.Core.Configuration;

/// <summary>
/// User settings. This record is serialized to settings.json, so property names and defaults are
/// part of the file format (schema version 3; Palette, CustomPalette and the tray/startup options
/// were added later with defaults, so older files still load unchanged).
/// </summary>
public sealed record Settings(
    Effect Effect = Effect.Aurora,
    int Speed = 4,
    int Brightness = 80,
    string Hex = "55C9EF",
    int Fps = 50,
    bool Reverse = false,
    int[]? Order = null,
    bool CustomColors = false,
    string SecondaryHex = "C296FF",
    LayoutKind Layout = LayoutKind.Ring20,
    int[]? LegacyOrder = null,
    int MeteorCount = 2,
    bool HueBlend = false,
    bool SeparateClear = false,
    int SchemaVersion = Settings.CurrentSchemaVersion,
    string Palette = PaletteLibrary.EffectDefaultKey,
    string[]? CustomPalette = null,
    bool CloseToTray = false,
    bool StartMinimized = false,
    bool StartLightingOnLaunch = false,
    bool ResumeAfterSleep = false,
    string Language = "",
    int BeatSensitivity = AudioAnalyzer.DefaultSensitivity)
{
    public const int CurrentSchemaVersion = 3;

    /// <summary>Language codes the interface offers. An empty setting follows the Windows language.</summary>
    public static IReadOnlyList<string> SupportedLanguages { get; } = ["en", "tr"];

    public static IReadOnlyList<int> SupportedFps { get; } = [30, 50];
    public static IReadOnlyList<int> SupportedMeteorCounts { get; } = [1, 2];

    /// <summary>The custom lamp order stored for a layout, or null for the default order.</summary>
    public int[]? OrderFor(LayoutKind layout) => layout == LayoutKind.Ring20 ? Order : LegacyOrder;

    public Settings WithOrder(LayoutKind layout, int[]? order) =>
        layout == LayoutKind.Ring20 ? this with { Order = order } : this with { LegacyOrder = order };
}
