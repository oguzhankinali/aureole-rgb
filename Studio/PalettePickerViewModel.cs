using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Media;
using Aureole.Core.Colors;
using Aureole.Core.Configuration;
using Aureole.Core.Effects;
using Aureole.Studio.Localization;

namespace Aureole.Studio;

public sealed class PaletteOption : INotifyPropertyChanged
{
    private Brush preview;
    private bool isSelected;

    public PaletteOption(string key, Brush preview)
    {
        Key = key;
        this.preview = preview;
        Localizer.Instance.PropertyChanged += (_, _) => Notify(nameof(Name));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Key { get; }

    public string Name => Localizer.Instance[Key switch
    {
        PaletteLibrary.EffectDefaultKey => "palette.default",
        _ => $"palette.{Key}"
    }];

    public Brush Preview
    {
        get => preview;
        set { preview = value; Notify(); }
    }

    public bool IsSelected
    {
        get => isSelected;
        set { if (isSelected != value) { isSelected = value; Notify(); } }
    }

    private void Notify([CallerMemberName] string? property = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}

/// <summary>Lists the palettes and edits the custom palette. Choosing a palette turns off the two custom colors.</summary>
public sealed class PalettePickerViewModel : INotifyPropertyChanged
{
    private static readonly string[] DefaultCustomPalette = ["FF0080", "00FFFF", "6633FF"];

    private readonly Func<Settings> settings;
    private readonly Action<Settings> apply;
    private readonly Action<string> status;
    private readonly PaletteOption custom;
    private string customText;

    public PalettePickerViewModel(Func<Settings> settings, Action<Settings> apply, Action<string> status)
    {
        this.settings = settings;
        this.apply = apply;
        this.status = status;

        var current = settings();
        var customColors = current.CustomPalette ?? DefaultCustomPalette;
        customText = string.Join(", ", customColors);
        custom = new PaletteOption(PaletteLibrary.CustomKey, GradientOf(PaletteLibrary.ParseCustom(customColors)));

        Options =
        [
            new PaletteOption(PaletteLibrary.EffectDefaultKey, Freeze(new SolidColorBrush(Color.FromRgb(0x39, 0x47, 0x5C)))),
            .. PaletteLibrary.BuiltIn.Select(p => new PaletteOption(p.Name, GradientOf(p.Colors))),
            custom
        ];
        Select = new RelayCommand(option => Choose(((PaletteOption)option!).Key));
        ApplyCustom = new RelayCommand(ApplyCustomPalette);
        MarkSelected(current.Palette);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<PaletteOption> Options { get; }
    public ICommand Select { get; }
    public ICommand ApplyCustom { get; }

    public string CustomText
    {
        get => customText;
        set { customText = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CustomText))); }
    }

    private void Choose(string key)
    {
        var current = settings();
        if (key == PaletteLibrary.CustomKey)
        {
            ApplyCustomPalette();
            return;
        }

        apply(current with { Palette = key, CustomColors = false });
        MarkSelected(key);
    }

    private void ApplyCustomPalette()
    {
        try
        {
            var colors = CustomText
                .Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries)
                .Select(HexColor.Normalize)
                .ToArray();
            var parsed = PaletteLibrary.ParseCustom(colors);

            apply(settings() with { Palette = PaletteLibrary.CustomKey, CustomPalette = colors, CustomColors = false });
            custom.Preview = GradientOf(parsed);
            CustomText = string.Join(", ", colors);
            MarkSelected(PaletteLibrary.CustomKey);
            status(Localizer.Instance["st.paletteApplied"]);
        }
        catch (Exception e) when (e is ArgumentException or FormatException)
        {
            status(Localizer.Instance.Format("st.paletteInvalid", PaletteLibrary.MinCustomColors, PaletteLibrary.MaxCustomColors));
        }
    }

    private void MarkSelected(string key)
    {
        foreach (var option in Options) option.IsSelected = option.Key == key;
    }

    private static Brush GradientOf(IReadOnlyList<ColorF> colors)
    {
        var stops = new GradientStopCollection();
        for (int i = 0; i < colors.Count; i++)
        {
            var c = colors[i];
            var color = Color.FromRgb(ToByte(c.R), ToByte(c.G), ToByte(c.B));
            stops.Add(new GradientStop(color, colors.Count == 1 ? 0 : (double)i / (colors.Count - 1)));
        }
        return Freeze(new LinearGradientBrush(stops, 0));
    }

    private static byte ToByte(double channel) => (byte)Math.Round(Math.Clamp(channel, 0, 1) * 255);

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
