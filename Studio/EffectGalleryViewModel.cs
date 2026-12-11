using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Threading;
using Biostar.Core.Audio;
using Biostar.Core.Colors;
using Biostar.Core.Configuration;
using Biostar.Core.Devices;
using Biostar.Core.Effects;
using Biostar.Core.Rendering;

namespace Biostar.Studio;

public sealed class EffectCard(IEffect effect) : INotifyPropertyChanged
{
    private Rgb[] frame = [];
    private bool isSelected;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Effect Id => effect.Id;
    public string Name => effect.Info.Name;
    public string Description => effect.Info.Description;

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

public sealed record EffectGroup(string Name, IReadOnlyList<EffectCard> Cards);

/// <summary>
/// Animates a small preview of every effect using the user's current colors and speed.
/// Previews are rendered in software only; nothing is sent to the device. Music effects use live
/// levels while audio capture runs, otherwise a synthetic 120 BPM demo signal.
/// </summary>
public sealed class EffectGalleryViewModel
{
    private const int PreviewFps = 30;
    private const int ScreenChannelBudget = 765; // Show true colors on screen instead of the device's power-limited values.

    private readonly Func<Settings> settings;
    private readonly Func<AudioLevels?> liveAudio;
    private readonly FrameRenderer renderer;
    private readonly DeviceProfile profile;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly DispatcherTimer timer;
    private readonly IReadOnlyList<EffectCard> cards;

    public EffectGalleryViewModel(DeviceProfile profile, Func<Settings> settings, Func<AudioLevels?> liveAudio, Action<Effect> select)
    {
        this.profile = profile;
        this.settings = settings;
        this.liveAudio = liveAudio;
        renderer = new FrameRenderer(profile with { ChannelBudget = ScreenChannelBudget });

        cards = EffectCatalog.All.Select(effect => new EffectCard(effect)).ToArray();
        Groups = cards
            .GroupBy(card => EffectCatalog.Get(card.Id).Info.Category)
            .Select(group => new EffectGroup(group.Key.ToString(), group.ToArray()))
            .ToArray();
        Select = new RelayCommand(card => select(((EffectCard)card!).Id));

        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(1000.0 / PreviewFps), DispatcherPriority.Render, (_, _) => RenderAll(), Dispatcher.CurrentDispatcher);
        RenderAll();
        timer.Start();
    }

    public IReadOnlyList<EffectGroup> Groups { get; }

    public ICommand Select { get; }

    /// <summary>Stops the animation while the window is minimized.</summary>
    public bool IsActive
    {
        get => timer.IsEnabled;
        set => timer.IsEnabled = value;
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

        foreach (var card in cards)
        {
            var preview = current with { Effect = card.Id };
            var frame = new Rgb[slotCount];
            renderer.RenderSlots(frame, preview, seconds * AnimationClock.Rate(preview), audio);
            card.Frame = frame;
        }
    }
}
