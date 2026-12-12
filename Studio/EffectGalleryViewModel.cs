using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Threading;
using Aureole.Core.Audio;
using Aureole.Core.Screen;
using Aureole.Core.Colors;
using Aureole.Core.Configuration;
using Aureole.Core.Devices;
using Aureole.Core.Effects;
using Aureole.Core.Rendering;
using Aureole.Studio.Localization;

namespace Aureole.Studio;

public sealed class EffectCard : INotifyPropertyChanged
{
    private readonly IEffect effect;
    private Rgb[] frame = [];
    private bool isSelected;

    public EffectCard(IEffect effect)
    {
        this.effect = effect;
        Localizer.Instance.PropertyChanged += (_, _) =>
        {
            Notify(nameof(Name));
            Notify(nameof(Description));
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Effect Id => effect.Id;
    public string Name => Localizer.Instance[$"effect.{effect.Id}.name"];
    public string Description => Localizer.Instance[$"effect.{effect.Id}.desc"];

    public Rgb[] Frame
    {
        get => frame;
        set { frame = value; Notify(); }
    }

    public bool IsSelected
    {
        get => isSelected;
        set { if (isSelected != value) { isSelected = value; Notify(); } }
    }

    private void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class EffectGroup : INotifyPropertyChanged
{
    private readonly EffectCategory category;

    public EffectGroup(EffectCategory category, IReadOnlyList<EffectCard> cards)
    {
        this.category = category;
        Cards = cards;
        Localizer.Instance.PropertyChanged += (_, _) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name => Localizer.Instance[$"category.{category}"];
    public IReadOnlyList<EffectCard> Cards { get; }
}

/// <summary>
/// Animates a small preview of every effect using the user's current colors and speed.
/// Previews are rendered in software only; nothing is sent to the device. Music effects use live
/// levels while audio capture runs, otherwise a synthetic 120 BPM demo signal; the screen effect likewise shows a demo color wheel until the screen is read.
/// </summary>
public sealed class EffectGalleryViewModel
{
    private const int PreviewFps = 20;
    private const int ScreenChannelBudget = 765; // Show true colors on screen instead of the device's power-limited values.

    private readonly Func<Settings> settings;
    private readonly Func<AudioLevels?> liveAudio;
    private readonly Func<ScreenColors?> liveScreen;
    private readonly FrameRenderer renderer;
    private readonly DeviceProfile profile;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly DispatcherTimer timer;
    private readonly IReadOnlyList<EffectCard> cards;

    public EffectGalleryViewModel(DeviceProfile profile, Func<Settings> settings, Func<AudioLevels?> liveAudio, Func<ScreenColors?> liveScreen, Action<Effect> select)
    {
        this.profile = profile;
        this.settings = settings;
        this.liveAudio = liveAudio;
        this.liveScreen = liveScreen;
        renderer = new FrameRenderer(profile with { ChannelBudget = ScreenChannelBudget });

        cards = EffectCatalog.All.Select(effect => new EffectCard(effect)).ToArray();
        Groups = cards
            .GroupBy(card => EffectCatalog.Get(card.Id).Info.Category)
            .Select(group => new EffectGroup(group.Key, group.ToArray()))
            .ToArray();
        Select = new RelayCommand(card => select(((EffectCard)card!).Id));

        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(1000.0 / PreviewFps), DispatcherPriority.Render, (_, _) => RenderAll(), Dispatcher.CurrentDispatcher);
        RenderAll();
        timer.Start();
    }

    public IReadOnlyList<EffectGroup> Groups { get; }

    public ICommand Select { get; }

    /// <summary>Stops the animation while the previews cannot be seen.</summary>
    public bool IsActive
    {
        get => timer.IsEnabled;
        set
        {
            if (value && !timer.IsEnabled) RenderAll();
            timer.IsEnabled = value;
        }
    }

    public void MarkSelected(Effect selected)
    {
        foreach (var card in cards) card.IsSelected = card.Id == selected;
    }

    private void RenderAll()
    {
        var current = settings() with { Brightness = 100 };
        double seconds = clock.Elapsed.TotalSeconds;
        int slotCount = profile.GetLayout(current.Layout).Count;
        var audio = liveAudio() ?? AudioLevels.Demo(seconds);
        var screen = liveScreen() ?? ScreenColors.Demo(seconds);

        foreach (var card in cards)
        {
            var preview = current with { Effect = card.Id };
            var frame = new Rgb[slotCount];
            renderer.RenderSlots(frame, preview, seconds * AnimationClock.Rate(preview), audio, screen);
            card.Frame = frame;
        }
    }
}
