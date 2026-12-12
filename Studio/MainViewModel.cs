using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Aureole.Core.Configuration;
using Aureole.Core.Devices;
using Aureole.Core.Effects;
using Aureole.Core.Session;
using Aureole.Infrastructure;
using Aureole.Studio.Localization;
using Microsoft.Win32;
using HexColor = Aureole.Core.Colors.HexColor;

namespace Aureole.Studio;

public sealed record ColorSwatch(string Hex, Brush Brush);

public sealed class MainViewModel : INotifyPropertyChanged
{
    private const double SessionShutdownTimeoutMs = 5000;
    private const int ResumeAttempts = 3;
    private static readonly TimeSpan AutoSaveDelay = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan ResumeDelay = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan ResumeStartCheck = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan FpsLogInterval = TimeSpan.FromSeconds(2);

    private static readonly string[] SwatchColors =
    [
        "FF0000", "8B0000", "FF6500", "FFCC00", "00DD55", "00FFFF", "0088FF",
        "0000FF", "6633FF", "AA66FF", "CCA8FF", "FF0080", "FFFFFF", "A0A0A0"
    ];

    private readonly DeviceCatalog catalog;
    private readonly DeviceProfile profile;
    private readonly SettingsStore store;
    private readonly AppLog appLog;
    private readonly SystemAudioMonitor audio;
    private readonly ScreenColorMonitor screen;
    private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;

    private readonly DispatcherTimer autoSave;
    private readonly StartupRegistration startup = new("Aureole");

    private Settings settings;
    private CancellationTokenSource? stop;
    private Task? running;
    private Task? hardwareSession;
    private bool lastSessionFailed;
    private bool resumeAfterWake;
    private string status = string.Empty;
    private string frameRate = "—";
    private string orderText;
    private bool consent;
    private bool busy;

    public MainViewModel()
    {
        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aureole");
        appLog = new AppLog(directory);
        catalog = UserDeviceProfiles.Load(Path.Combine(directory, "devices"), appLog.Info);
        profile = ChooseProfile();
        store = new SettingsStore(profile, directory);

        var (loaded, messageKey, detail) = store.Load();
        settings = loaded;
        Localizer.Instance.SetLanguage(Localizer.Resolve(settings.Language));
        status = messageKey == null ? Localizer.Instance["st.ready"] : Localizer.Instance.Format(messageKey, detail ?? string.Empty);
        Localizer.Instance.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Localizer.Language)) NotifyLanguageChanged(); };
        orderText = FormatOrder(SettingsValidator.ActiveOrder(settings, profile));
        ResetPreview();

        Swatches = SwatchColors.Select(CreateSwatch).ToArray();
        Start = new RelayCommand(StartSession, () => !Busy && Consent);
        Stop = new RelayCommand(() => stop?.Cancel(), () => Busy);
        ScanDevices = new RelayCommand(RefreshDevices);
        ApplyOrder = new RelayCommand(ApplyLedOrder);
        ResetOrder = new RelayCommand(ResetLedOrder);
        PickPrimaryColor = new RelayCommand(hex => Hex = (string)hex!);
        PickSecondaryColor = new RelayCommand(hex => SecondaryHex = (string)hex!);

        audio = new SystemAudioMonitor(appLog.Info);
        screen = new ScreenColorMonitor(appLog.Info);
        audio.BeatSensitivity = settings.BeatSensitivity;
        Gallery = new EffectGalleryViewModel(profile, () => Volatile.Read(ref settings), () => audio.IsRunning ? audio.Current : null, () => screen.IsRunning ? screen.Current : null, effect => Mode = effect);
        Gallery.MarkSelected(settings.Effect);
        UpdateLiveInputs();
        RefreshDevices();
        PalettePicker = new PalettePickerViewModel(
            () => settings,
            next => { Update(next, null); Notify(nameof(CustomColors)); },
            message => Status = message);

        autoSave = new DispatcherTimer(AutoSaveDelay, DispatcherPriority.Background, (_, _) => SaveSettings(), dispatcher) { IsEnabled = false };
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised on the UI thread when the session starts or stops, so the tray can follow.</summary>
    public event Action? SessionStateChanged;

    public bool IsUnverifiedProfile => !profile.Verified;
    public bool HasLegacyLayout => profile.HasLayout(LayoutKind.Legacy24);
    public string DeviceTitle => $"{profile.DisplayName}  /  {profile.UsbId}";
    public EffectGalleryViewModel Gallery { get; }
    public PalettePickerViewModel PalettePicker { get; }
    private IEffect CurrentEffect => EffectCatalog.Get(settings.Effect);

    public string SelectedEffectName => Localizer.Instance[$"effect.{settings.Effect}.name"];
    public string SelectedEffectDescription => Localizer.Instance[$"effect.{settings.Effect}.desc"];

    // Options are shown only when the selected effect actually reads them.
    public bool ShowSpeed => CurrentEffect.UsesSpeed;
    public bool ShowReverse => CurrentEffect.SupportsReverse;
    public bool ShowMeteorCount => CurrentEffect.UsesMeteorCount;
    public bool ShowSecondary => CurrentEffect.UsesSecondaryColor;
    public bool ShowBeatSensitivity => EffectCatalog.UsesAudio(settings.Effect);
    public bool ShowHueBlend => settings.CustomColors && CurrentEffect.UsesSecondaryColor;

    public ObservableCollection<DeviceRow> Devices { get; } = [];
    public ICommand ScanDevices { get; }

    public IReadOnlyList<LanguageOption> Languages => LanguageOption.All;

    public LanguageOption SelectedLanguage
    {
        get => Languages.First(language => language.Code == Localizer.Instance.Language);
        set
        {
            if (value == null) return;
            Update(settings with { Language = value.Code });
            Localizer.Instance.SetLanguage(value.Code);
        }
    }

    /// <summary>Shown under the selected effect while music or screen sync is active.</summary>
    public string LiveInputStatus => EffectCatalog.UsesScreen(settings.Effect) ? Localizer.Instance[screen.IsRunning ? "screen.reading" : "screen.none"]
        : !EffectCatalog.UsesAudio(settings.Effect) ? string.Empty
        : audio.IsRunning ? Localizer.Instance.Format("audio.listening", audio.DeviceName ?? string.Empty)
        : Localizer.Instance["audio.none"];
    public IReadOnlyList<int> Rates => Settings.SupportedFps;
    public IReadOnlyList<int> MeteorCounts => Settings.SupportedMeteorCounts;
    public IReadOnlyList<ColorSwatch> Swatches { get; }
    public ObservableCollection<SolidColorBrush> Lamps { get; } = [];

    public ICommand Start { get; }
    public ICommand Stop { get; }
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
            NotifyEffectOptions();
            UpdateLiveInputs();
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

    public int BeatSensitivity
    {
        get => settings.BeatSensitivity;
        set
        {
            Update(settings with { BeatSensitivity = value });
            audio.BeatSensitivity = settings.BeatSensitivity;
        }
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
            return Localizer.Instance.Format("profile.format", profile.GetLayout(settings.Layout).Description, packets, format.MultiUpdateBatch, maxFps.ToString("0"));
        }
    }

    public bool CloseToTray
    {
        get => settings.CloseToTray;
        set => Update(settings with { CloseToTray = value });
    }

    public bool StartMinimized
    {
        get => settings.StartMinimized;
        set => Update(settings with { StartMinimized = value });
    }

    public bool StartLightingOnLaunch
    {
        get => settings.StartLightingOnLaunch;
        set => Update(settings with { StartLightingOnLaunch = value });
    }

    public bool ResumeAfterSleep
    {
        get => settings.ResumeAfterSleep;
        set => Update(settings with { ResumeAfterSleep = value });
    }

    /// <summary>Reads and writes the per-user Run key; the registry is the single source of truth.</summary>
    public bool StartWithWindows
    {
        get
        {
            try { return startup.IsEnabled; }
            catch (Exception) { return false; }
        }
        set
        {
            try
            {
                if (value) startup.Enable($"\"{Environment.ProcessPath}\" --minimized");
                else startup.Disable();
            }
            catch (Exception e)
            {
                Status = Localizer.Instance.Format("st.startupFailed", e.Message);
            }

            Notify();
        }
    }

    public bool StartsMinimized => settings.StartMinimized;
    public bool IsRunning => Busy;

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
        private set { busy = value; Notify(); RelayCommand.RefreshAll(); SessionStateChanged?.Invoke(); }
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
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        if (autoSave.IsEnabled) SaveSettings();
        resumeAfterWake = false;
        stop?.Cancel();
        audio.Dispose();
        screen.Dispose();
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

    /// <summary>Starts lighting at launch when the user enabled it; enabling that option is the consent.</summary>
    public void StartOnLaunchIfEnabled()
    {
        if (!settings.StartLightingOnLaunch) return;
        Consent = true;
        StartSession();
    }

    /// <summary>
    /// Stops the hardware session on the calling thread and waits until the controller is handed back.
    /// Used where the UI cannot await: system suspend and Windows sign-out.
    /// </summary>
    public bool StopHardwareAndWait(TimeSpan timeout)
    {
        var cancellation = stop;
        var session = Volatile.Read(ref hardwareSession);
        if (session == null) return true;

        try { cancellation?.Cancel(); }
        catch (ObjectDisposedException) { /* The session already ended. */ }

        try { return session.Wait(timeout); }
        catch (AggregateException) { return true; } // Failures are logged by the session task itself.
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        // Runs on a system thread. Suspend must finish its work before the machine sleeps.
        if (e.Mode == PowerModes.Suspend) PrepareForSuspend();
        else if (e.Mode == PowerModes.Resume) dispatcher.InvokeAsync(ResumeAfterWakeAsync);
    }

    /// <summary>Always hands the lights back to the controller before sleep; resuming is opt-in.</summary>
    private void PrepareForSuspend()
    {
        bool wasRunning = Volatile.Read(ref hardwareSession) is { IsCompleted: false };
        resumeAfterWake = wasRunning && Volatile.Read(ref settings).ResumeAfterSleep;
        if (!wasRunning) return;

        appLog.Info("Suspend: stopping lighting before sleep.");
        bool restored = StopHardwareAndWait(TimeSpan.FromMilliseconds(SessionShutdownTimeoutMs));
        appLog.Info(restored ? "Suspend: lighting stopped." : "Suspend: stop did not finish in time.");
    }

    private async Task ResumeAfterWakeAsync()
    {
        if (!resumeAfterWake) return;
        resumeAfterWake = false;
        appLog.Info("Resume: restarting lighting.");

        // USB devices re-enumerate after wake, so the first attempt may find the controller not ready.
        for (int attempt = 1; attempt <= ResumeAttempts; attempt++)
        {
            Status = Localizer.Instance.Format("st.resuming", attempt, ResumeAttempts);
            await Task.Delay(ResumeDelay);
            if (running != null) await running;
            if (!Consent || Busy) return;

            StartSession();

            // A session that fails to start ends within moments; one that is still running has started.
            var session = running!;
            bool ended = await Task.WhenAny(session, Task.Delay(ResumeStartCheck)) == session;
            if (!ended || !lastSessionFailed)
            {
                appLog.Info($"Resume: lighting restarted on attempt {attempt}.");
                return;
            }

            appLog.Info($"Resume: attempt {attempt} failed.");
        }
    }

    private void Update(Settings next, [CallerMemberName] string? property = null)
    {
        if (next == settings) return;
        SettingsValidator.Validate(next, profile);
        Volatile.Write(ref settings, next); // Read by the session thread every frame.
        ScheduleSave();
        Notify(nameof(ShowHueBlend));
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
            Status = Localizer.Instance["st.badHex"];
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
            Status = Localizer.Instance["st.orderApplied"];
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

    /// <summary>Saves shortly after the last change, so dragging a slider writes the file only once.</summary>
    private void ScheduleSave()
    {
        autoSave.Stop();
        autoSave.Start();
    }

    private void SaveSettings()
    {
        autoSave.Stop();
        try
        {
            store.Save(settings);
        }
        catch (Exception e)
        {
            Status = Localizer.Instance.Format("st.notSaved", e.Message);
        }
    }

    private void StartSession()
    {
        if (Busy || !Consent) return;
        Busy = true;
        Status = Localizer.Instance["st.checking"];
        stop = new CancellationTokenSource();
        running = RunSessionAsync(stop.Token);
    }

    private async Task RunSessionAsync(CancellationToken token)
    {
        try
        {
            var log = appLog.StartSession();
            var fpsLogger = new FpsLogger(log, FpsLogInterval);
            var session = new LightingSession(profile, log, () => audio.Current, () => screen.Current);

            lastSessionFailed = false;
            var hardware = Task.Factory.StartNew(
                () => session.Run(
                    () => Volatile.Read(ref settings),
                    token,
                    text => dispatcher.InvokeAsync(() => Status = Localizer.Instance.Translate(text)),
                    preview =>
                    {
                        dispatcher.InvokeAsync(() => ShowPreview(preview));
                        fpsLogger.Record(preview);
                    }),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
            Volatile.Write(ref hardwareSession, hardware);
            await hardware;
        }
        catch (OperationCanceledException)
        {
            Status = Localizer.Instance["st.cancelled"];
        }
        catch (SessionFailedException e)
        {
            lastSessionFailed = true;
            appLog.Error(e + "\nRestore: " + e.RestoreError);
            Status = e.Restored ? Localizer.Instance.Format("st.stopped", e.Message) : Localizer.Instance["st.notRestored"];
        }
        catch (Exception e)
        {
            lastSessionFailed = true;
            appLog.Error(e.ToString());
            Status = Localizer.Instance.Format("st.failed", e.Message);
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

    /// <summary>The profile of the first detected device that has one (verified profiles first); the BIOSTAR board when nothing matches.</summary>
    private DeviceProfile ChooseProfile()
    {
        try
        {
            var match = LampArrayScanner.Scan().Select(catalog.Find).OfType<DeviceProfile>().OrderByDescending(p => p.Verified).FirstOrDefault();
            if (match != null) return match;
        }
        catch (Exception error)
        {
            appLog.Info($"Device scan failed, using the default profile: {error.Message}");
        }

        return KnownDevices.BiostarB850MT2EDJ;
    }

    /// <summary>Lists lighting devices on a worker thread; scanning only reads report descriptors.</summary>
    private async void RefreshDevices()
    {
        var found = await Task.Run(LampArrayScanner.Scan);
        Devices.Clear();
        foreach (var device in found) Devices.Add(new DeviceRow(device, catalog));
        Notify(nameof(NoDevices));
    }

    public bool NoDevices => Devices.Count == 0;

    private void NotifyEffectOptions()
    {
        foreach (var property in new[]
        {
            nameof(SelectedEffectName), nameof(SelectedEffectDescription), nameof(ShowSpeed), nameof(ShowReverse),
            nameof(ShowMeteorCount), nameof(ShowSecondary), nameof(ShowHueBlend), nameof(ShowBeatSensitivity)
        })
            Notify(property);
    }

    private void NotifyLanguageChanged()
    {
        NotifyEffectOptions();
        Notify(nameof(LiveInputStatus));
        Notify(nameof(ProfileDescription));
        Notify(nameof(SelectedLanguage));
        foreach (var row in Devices) row.Refresh();
    }

    /// <summary>Listens to system audio only for music effects and reads the screen only for the screen effect.</summary>
    private void UpdateLiveInputs()
    {
        if (EffectCatalog.UsesAudio(settings.Effect)) audio.Start();
        else audio.Stop();
        if (EffectCatalog.UsesScreen(settings.Effect)) screen.Start();
        else screen.Stop();
        Notify(nameof(LiveInputStatus));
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
