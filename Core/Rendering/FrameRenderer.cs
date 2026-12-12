using Aureole.Core.Audio;
using Aureole.Core.Colors;
using Aureole.Core.Configuration;
using Aureole.Core.Devices;
using Aureole.Core.Effects;
using Aureole.Core.Screen;

namespace Aureole.Core.Rendering;

/// <summary>Turns settings and an animation phase into device colors, first per slot and then per lamp ID.</summary>
public sealed class FrameRenderer(DeviceProfile profile)
{
    /// <summary>Renders one color per slot of the selected layout.</summary>
    public void RenderSlots(Span<Rgb> slots, Settings settings, double phase, AudioLevels audio = default, ScreenColors screen = default)
    {
        var layout = profile.GetLayout(settings.Layout);
        if (slots.Length != layout.Count) throw new ArgumentException("Slot buffer does not match the layout.");

        var effect = EffectCatalog.Get(settings.Effect);
        var options = CreateOptions(settings, audio, screen);

        for (int i = 0; i < slots.Length; i++)
        {
            var sample = effect.Sample(layout.Positions[i], phase, options);
            double level = sample.Intensity * settings.Brightness / 100.0;
            slots[i] = OutputColor.Scale(sample.Color, level, profile.ChannelBudget);
        }
    }

    /// <summary>Writes slot colors to their lamp IDs; every other lamp is black.</summary>
    public static void MapToLamps(Span<Rgb> lamps, ReadOnlySpan<Rgb> slots, IReadOnlyList<int> order)
    {
        if (slots.Length != order.Count) throw new ArgumentException("Slot count does not match the order.");

        lamps.Clear();
        for (int i = 0; i < slots.Length; i++)
            lamps[order[i]] = slots[i];
    }

    private static EffectOptions CreateOptions(Settings settings, AudioLevels audio, ScreenColors screen) => new(
        Primary: ColorF.FromRgb(HexColor.Parse(settings.Hex)),
        Secondary: ColorF.FromRgb(HexColor.Parse(settings.SecondaryHex)),
        UseCustomColors: settings.CustomColors,
        MeteorCount: settings.MeteorCount,
        HueBlend: settings.HueBlend,
        Palette: PaletteLibrary.Resolve(settings),
        Audio: audio,
        Screen: screen);
}
