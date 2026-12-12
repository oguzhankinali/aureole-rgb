using Aureole.Core.Audio;
using Aureole.Core.Screen;
using Aureole.Core.Colors;
using Aureole.Core.Configuration;
using Aureole.Core.Devices;
using Aureole.Core.Effects;
using Aureole.Core.Rendering;

namespace Aureole.Core.Session;

/// <summary>
/// Renders and transmits frames until cancelled.
/// <list type="bullet">
/// <item>Constant effects are sent as one committed range update, then refreshed once per second.</item>
/// <item>Animated effects are staged in multi-update batches; only the last batch commits.</item>
/// <item>Commits are spaced at least one frame period apart (start to start), without catch-up bursts.</item>
/// </list>
/// </summary>
internal sealed class FrameLoop
{
    private const double KeepAliveMs = 1000;
    private const double IdlePollMs = 20;

    private readonly DeviceProfile profile;
    private readonly LampArrayPackets packets;
    private readonly FrameRenderer renderer;
    private readonly ILampArrayDevice device;
    private readonly IFrameClock clock;
    private readonly Func<Settings> getSettings;
    private readonly CancellationToken stop;
    private readonly Action<FramePreview> preview;
    private readonly Func<AudioLevels>? audio;
    private readonly Func<ScreenColors>? screen;

    private readonly byte[] packet;
    private readonly Rgb[] lamps;
    private readonly AnimationClock animation = new();
    private readonly FrameStatistics statistics;

    private Settings? settings;
    private int[] order = [];
    private Rgb[] slots = [];
    private IEffect? lastEffect;
    private Rgb? lastConstantColor;
    private double lastConstantSentMs = -1e9;
    private double lastCommitMs;
    private double lastTickMs;
    private double stagingLeadMs = 8;
    private double frameWorkMs;

    public FrameLoop(DeviceProfile profile, ILampArrayDevice device, IFrameClock clock,
        Func<Settings> getSettings, CancellationToken stop, Action<FramePreview> preview, Func<AudioLevels>? audio = null, Func<ScreenColors>? screen = null)
    {
        this.profile = profile;
        this.device = device;
        this.clock = clock;
        this.getSettings = getSettings;
        this.stop = stop;
        this.preview = preview;
        this.audio = audio;
        this.screen = screen;

        packets = new LampArrayPackets(profile.Format, profile.ChannelBudget);
        renderer = new FrameRenderer(profile);
        packet = packets.CreateBuffer();
        lamps = new Rgb[profile.Format.LampCount];

        double now = clock.NowMs;
        lastCommitMs = now - KeepAliveMs;
        lastTickMs = now;
        statistics = new FrameStatistics(now);
    }

    public void Run()
    {
        while (!stop.IsCancellationRequested)
        {
            var current = RefreshSettings();
            var effect = EffectCatalog.Get(current.Effect);
            double period = 1000.0 / current.Fps;

            // Animated frames wake a little early so staging finishes right at the commit time.
            double wake = effect.IsConstant ? lastCommitMs + period : lastCommitMs + period - stagingLeadMs;
            if (!clock.WaitUntil(wake) || stop.IsCancellationRequested) break;

            double now = clock.NowMs;
            animation.Advance((now - lastTickMs) / 1000, current);
            lastTickMs = now;
            var levels = audio != null && EffectCatalog.UsesAudio(current.Effect) ? audio() : default;
            var colors = screen != null && EffectCatalog.UsesScreen(current.Effect) ? screen() : default;
            renderer.RenderSlots(slots, current, animation.Phase, levels, colors);
            FrameRenderer.MapToLamps(lamps, slots, order);

            if (CanHoldConstantColor(effect, now))
            {
                if (statistics.IsPublishDue(now)) PublishPreview(now, current);
                if (!clock.WaitUntil(now + IdlePollMs)) break;
                continue;
            }

            frameWorkMs = 0;
            if (effect.IsConstant)
                SendConstant(period);
            else
                SendAnimated(effect, current, period);

            lastEffect = effect;
            statistics.AddFrame(frameWorkMs);
            if (statistics.IsPublishDue(clock.NowMs)) PublishPreview(clock.NowMs, current);
        }
    }

    private Settings RefreshSettings()
    {
        var current = getSettings();
        if (ReferenceEquals(settings, current)) return current;

        SettingsValidator.Validate(current, profile);
        order = SettingsValidator.ActiveOrder(current, profile);
        if (slots.Length != order.Length) slots = new Rgb[order.Length];
        settings = current;
        return current;
    }

    private bool CanHoldConstantColor(IEffect effect, double now) =>
        effect.IsConstant
        && lastEffect is { IsConstant: true }
        && slots[0] == lastConstantColor
        && now - lastConstantSentMs < KeepAliveMs;

    private void SendConstant(double period)
    {
        var color = slots[0];
        packets.Range(packet, 0, profile.Format.LampCount - 1, color, commit: true);
        Commit(period, recordGap: false);
        lastConstantColor = color;
        lastConstantSentMs = lastCommitMs;
    }

    private void SendAnimated(IEffect effect, Settings current, double period)
    {
        bool recordGap = lastEffect is { IsConstant: false };
        double start = clock.NowMs;

        // The first frame starts from a committed black. After a constant color, black is staged
        // with the frame (or committed separately in compatibility mode).
        if (lastEffect is null || (lastEffect.IsConstant && current.SeparateClear))
        {
            packets.Range(packet, 0, profile.Format.LampCount - 1, Rgb.Black, commit: true);
            Commit(period, recordGap);
        }
        else if (lastEffect.IsConstant)
        {
            packets.Range(packet, 0, profile.Format.LampCount - 1, Rgb.Black, commit: false);
            Transfer();
        }

        var ids = profile.TransmitIds;
        int batch = profile.Format.MultiUpdateBatch;
        for (int offset = 0; offset < ids.Length; offset += batch)
        {
            bool isLast = offset + batch == ids.Length;
            packets.Multi(packet, ids.AsSpan(offset, batch), lamps, commit: isLast);
            if (!isLast)
            {
                Transfer();
                continue;
            }

            stagingLeadMs = Math.Clamp(0.9 * stagingLeadMs + 0.1 * (clock.NowMs - start + 0.5), 1, period - 4);
            Commit(period, recordGap);
        }
    }

    private void Commit(double period, bool recordGap)
    {
        clock.WaitUntil(lastCommitMs + period, cancellable: false);
        double stamp = clock.NowMs;
        double gap = stamp - lastCommitMs;
        Transfer();
        if (recordGap) statistics.AddCommitGap(gap);
        lastCommitMs = stamp;
    }

    private void Transfer()
    {
        double start = clock.NowMs;
        device.SendFeatureReport(packet);
        frameWorkMs += clock.NowMs - start;
        statistics.CountReport();
    }

    private void PublishPreview(double now, Settings current) =>
        preview(statistics.Publish(now, (Rgb[])slots.Clone(), current));
}
