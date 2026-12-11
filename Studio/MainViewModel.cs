using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Biostar.Core.Configuration;
using Biostar.Core.Devices;
using Biostar.Core.Effects;
using Biostar.Core.Session;
using Biostar.Infrastructure;
using HexColor = Biostar.Core.Colors.HexColor;

namespace Biostar.Studio;

public sealed record ColorSwatch(string Hex, Brush Brush);

public sealed class MainViewModel : INotifyPropertyChanged
{
    private const double SessionShutdownTimeoutMs = 5000;
    private static readonly TimeSpan FpsLogInterval = TimeSpan.FromSeconds(2);

    private static readonly string[] SwatchColors =
    [
        "FF0000", "8B0000", "FF6500", "FFCC00", "00DD55", "00FFFF", "0088FF",
        "0000FF", "6633FF", "AA66FF", "CCA8FF", "FF0080", "FFFFFF", "A0A0A0"
    ];

    private readonly DeviceProfile profile = KnownDevices.BiostarB850MT2EDJ;
    private readonly SettingsStore store;
    private readonly AppLog appLog;
    private readonly SystemAudioMonitor audio;
    private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;

    private Settings settings;
    private CancellationTokenSource? stop;
    private Task? running;
    private string status = "Ready — hardware is not connected";
    private string frameRate = "—";
    private string orderText;
    private bool consent;
    private bool busy;

    public MainViewModel()
    {
        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BiostarRgbStudioV13");
        store = new SettingsStore(profile, directory);
        appLog = new AppLog(directory);

        var (loaded, message) = store.Load();
        settings = loaded;
        if (message != null) status = message;
        orderText = FormatOrder(SettingsValidator.ActiveOrder(settings, profile));
        ResetPreview();

        Swatches = SwatchColors.Select(CreateSwatch).ToArray();
        Start = new RelayCommand(StartSession, () => !Busy && Consent);
        Stop = new RelayCommand(() => stop?.Cancel(), () => Busy);
        Save = new RelayCommand(SaveSettings);
        ApplyOrder = new RelayCommand(ApplyLedOrder);
        ResetOrder = new RelayCommand(ResetLedOrder);
        PickPrimaryColor = new RelayCommand(hex => Hex = (string)hex!);
        PickSecondaryColor = new RelayCommand(hex => SecondaryHex = (string)hex!);

        audio = new SystemAudioMonitor(appLog.Info);
        Gallery = new EffectGalleryViewModel(profile, () => Volatile.Read(ref settings), () => audio.IsRunning ? audio.Current : null, effect => Mode = effect);
        Gallery.MarkSelected(settings.Effect);
        UpdateAudioCapture();
        PalettePicker = new PalettePickerViewModel(
            () => settings,
            next => { Update(next, null); Notify(nameof(CustomColors)); },
            message => Status = message);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string DeviceTitle => $"{profile.DisplayName}  /  {profile.UsbId}";
    public EffectGalleryViewModel Gallery { get; }
    public PalettePickerViewModel PalettePicker { get; }
    public EffectInfo SelectedEffect => EffectCatalog.Get(settings.Effect).Info;

    /// <summary>Shown under the selected effect while music sync is active.</summary>
    public string AudioStatus => !EffectCatalog.UsesAudio(settings.Effect) ? string.Empty
        : audio.IsRunning ? $"♪ Listening to {audio.DeviceName} — levels only, nothing is recorded."
        : "♪ No audio output found; previews use a demo beat.";
    public IReadOnlyList<int> Rates => Settings.SupportedFps;
    public IReadOnlyList<int> MeteorCounts => Settings.SupportedMeteorCounts;
    public IReadOnlyList<ColorSwatch> Swatches { get; }
    public ObservableCollection<SolidColorBrush> Lamps { get; } = [];

    public ICommand Start { get; }
    public ICommand Stop { get; }
    public ICommand Save { get; }
    public ICommand ApplyOrder { get; }
    public ICommand ResetOrder { get; }
    public ICommand PickPrimaryColor { get; }
    public ICommand PickSecondaryColor { get; }

    public Effect Mode
    {
        get => settings.Effect;
        set
        {
            if (!EffectCatalog.Contains(value)) return;
            Update(settings with { Effect = value });
            Gallery.MarkSelected(value);
            Notify(nameof(SelectedEffect));
            UpdateAudioCapture();
        }
    }

    public int Speed
    {
        get => settings.Speed;
        set => Update(settings with { Speed = Math.Clamp(value, 1, 5) });
    }

    public int Brightness
    {
        get => settings.Brightness;
        set => Update(settings with { Brightness = Math.Clamp(value, 0, 100) });
    }

    public int Fps
    {
        get => settings.Fps;
        set { if (Settings.SupportedFps.Contains(value)) Update(settings with { Fps = value }); }
    }

    public int MeteorCount
    {
        get => settings.MeteorCount;
        set { if (Settings.SupportedMeteorCounts.Contains(value)) Update(settings with { MeteorCount = value }); }
    }

    public bool SeparateClear
    {
        get => settings.SeparateClear;
        set => Update(settings with { SeparateClear = value });
    }

    public bool HueBlend
    {
        get => settings.HueBlend;
        set => Update(settings with { HueBlend = value });
    }

    public bool Reverse
    {
        get => settings.Reverse;
        set => Update(settings with { Reverse = value });
    }

    public bool CustomColors
    {
        get => settings.CustomColors;
        set => Update(settings with { CustomColors = value });
    }

    public bool LegacyLayout
    {
        get => settings.Layout == LayoutKind.Legacy24;
        set
        {
            var layout = value ? LayoutKind.Legacy24 : LayoutKind.Ring20;
            if (layout == settings.Layout) return;

            Update(settings with { Layout = layout });
            OrderText = FormatOrder(SettingsValidator.ActiveOrder(settings, profile));
            ResetPreview();
            Notify(nameof(ProfileDescription));
        }
    }

    public string ProfileDescription
    {
        get
        {
            var format = profile.Format;
            int packets = profile.TransmitIds.Length / format.MultiUpdateBatch;
            double maxFps = 1_000_000.0 / format.MinUpdateIntervalUs;
            return $"{profile.GetLayout(settings.Layout).Description} • {packets} × {format.MultiUpdateBatch} HID packets • {maxFps:0} FPS target";
        }
    }

    public string Hex
    {
        get => settings.Hex;
        set => SetColor(value, secondary: false);
    }

    public string SecondaryHex
    {
        get => settings.SecondaryHex;
        set => SetColor(value, secondary: true);
    }

    public string OrderText
    {
        get => orderText;
        set { orderText = value; Notify(); }
    }

    public bool Consent
    {
        get => consent;
        set
        {
            consent = value;
            Notify();
            if (!value) stop?.Cancel();
            RelayCommand.RefreshAll();
        }
    }

    public bool Busy
    {
        get => busy;
        private set { busy = value; Notify(); RelayCommand.RefreshAll(); }
    }

    public string Status
    {
        get => status;
        private set { status = value; Notify(); }
    }

    public string FrameRate
    {
        get => frameRate;
        private set { frameRate = value; Notify(); }
    }

    /// <summary>Stops a running session and waits for hardware restoration. Returns false if it did not finish in time.</summary>
    public async Task<bool> Shutdown()
    {
        stop?.Cancel();
        audio.Dispose();
        var task = running;
        if (task == null) return true;

        if (await Task.WhenAny(task, Task.Delay(TimeSpan.FromMilliseconds(SessionShutdownTimeoutMs))) == task)
        {
            await task;
            return true;
        }

        appLog.Error("Shutdown timeout: native operation not finished; restoration not confirmed.");
        return false;
    }

    private void Update(Settings next, [CallerMemberName] string? property = null)
    {
        if (next == settings) return;
        SettingsValidator.Validate(next, profile);
        Volatile.Write(ref settings, next); // Read by the session thread every frame.
        if (property != null) Notify(property);
    }

    private void SetColor(string value, bool secondary)
    {
        string property = secondary ? nameof(SecondaryHex) : nameof(Hex);
        try
        {
            string hex = HexColor.Normalize(value);
            var next = secondary
                ? settings with { SecondaryHex = hex, CustomColors = true }
                : settings with { Hex = hex, CustomColors = true };
            Update(next, property);
            Notify(nameof(CustomColors));
        }
        catch (Exception)
        {
            Status = "Use six valid hex digits (RRGGBB).";
        }

        // Re-read the value after the binding completes so an invalid entry snaps back.
        dispatcher.InvokeAsync(() => Notify(property));
    }

    private void ApplyLedOrder()
    {
        try
        {
            var order = OrderText.Split(',', StringSplitOptions.TrimEntries).Select(int.Parse).ToArray();
            order = profile.GetLayout(settings.Layout).ValidateOrder(order);
            if (!order.SequenceEqual(SettingsValidator.ActiveOrder(settings, profile)))
                Update(settings.WithOrder(settings.Layout, order), nameof(OrderText));

            OrderText = FormatOrder(order);
            Status = "LED order applied.";
        }
        catch (Exception e)
        {
            Status = e.Message;
        }
    }

    private void ResetLedOrder()
    {
        OrderText = FormatOrder(profile.GetLayout(settings.Layout).DefaultOrder());
        ApplyLedOrder();
    }

    private void SaveSettings()
    {
        try
        {
            store.Save(settings);
            Status = "Settings saved.";
        }
        catch (Exception e)
        {
            Status = e.Message;
        }
    }

    private void StartSession()
    {
        if (Busy || !Consent) return;
        Busy = true;
        Status = "Checking device...";
        stop = new CancellationTokenSource();
        running = RunSessionAsync(stop.Token);
    }

    private async Task RunSessionAsync(CancellationToken token)
    {
        try
        {
            var log = appLog.StartSession();
            var fpsLogger = new FpsLogger(log, FpsLogInterval);
            var session = new LightingSession(profile, log, () => audio.Current);

            await Task.Factory.StartNew(
                () => session.Run(
                    () => Volatile.Read(ref settings),
                    token,
                    text => dispatcher.InvokeAsync(() => Status = text),
                    preview =>
                    {
                        dispatcher.InvokeAsync(() => ShowPreview(preview));
                        fpsLogger.Record(preview);
                    }),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
        }
        catch (OperationCanceledException)
        {
            Status = "Stopped before hardware activation.";
        }
        catch (SessionFailedException e)
        {
            appLog.Error(e + "\nRestore: " + e.RestoreError);
            Status = e.Restored ? "Stopped: " + e.Message : "RESTORE NOT VERIFIED — check lighting; use Recovery if needed.";
        }
        catch (Exception e)
        {
            appLog.Error(e.ToString());
            Status = "Could not start / session ended: " + e.Message + ". Check lighting; retry after resolving.";
        }
        finally
        {
            stop?.Dispose();
            stop = null;
            Busy = false;
            FrameRate = "—";
            foreach (var lamp in Lamps) lamp.Color = Colors.DimGray;
        }
    }

    private void ShowPreview(FramePreview preview)
    {
        // Ignore frames rendered before the latest setting change reached the session.
        if (!Busy || preview.Layout != settings.Layout || preview.Effect != settings.Effect || preview.Colors.Length != Lamps.Count)
            return;

        for (int i = 0; i < preview.Colors.Length; i++)
        {
            var c = preview.Colors[i];
            Lamps[i].Color = Color.FromRgb(c.R, c.G, c.B);
        }

        FrameRate = preview.Effect == Effect.Static ? "Static · color held"
            : preview.Fps == 0 ? "Starting…"
            : $"{preview.Fps:F1} FPS · p95 {preview.P95Gap:F2} ms";
    }

    /// <summary>Listens to system audio only while a music effect is selected.</summary>
    private void UpdateAudioCapture()
    {
        if (EffectCatalog.UsesAudio(settings.Effect)) audio.Start();
        else audio.Stop();
        Notify(nameof(AudioStatus));
    }

    private void ResetPreview()
    {
        Lamps.Clear();
        for (int i = 0; i < profile.GetLayout(settings.Layout).Count; i++)
            Lamps.Add(new SolidColorBrush(Colors.DimGray));
    }

    private static ColorSwatch CreateSwatch(string hex)
    {
        var rgb = HexColor.Parse(hex);
        var brush = new SolidColorBrush(Color.FromRgb(rgb.R, rgb.G, rgb.B));
        brush.Freeze();
        return new ColorSwatch(hex, brush);
    }

    private static string FormatOrder(IEnumerable<int> order) => string.Join(", ", order);

    private void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Writes frame pacing to the session log on effect changes and at a fixed interval.</summary>
    private sealed class FpsLogger(Action<string> log, TimeSpan interval)
    {
        private DateTime lastLog = DateTime.MinValue;
        private Effect? lastEffect;

        public void Record(FramePreview p)
        {
            if (p.Effect == Effect.Static || p.Fps <= 0) return;
            if (p.Effect == lastEffect && DateTime.UtcNow - lastLog < interval) return;

            lastLog = DateTime.UtcNow;
            lastEffect = p.Effect;
            log($"{p.Effect} {p.Fps:F2} FPS; p95 gap={p.P95Gap:F2}ms; max gap={p.MaxGap:F2}ms; mean USB/frame={p.MeanWork:F2}ms; reports={p.Reports}");
        }
    }
}
